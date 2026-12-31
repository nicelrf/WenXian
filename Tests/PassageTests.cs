namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckPassages(Rules rules,Action<bool,string> check){
        const int n=128,peak=64*n+63,mouth=peak+1;
        World New(bool natural=false,int seed=418){
            Region land;
            if(natural)land=Region.Generate(seed,0,n,n);
            else{
                var terrain=Enumerable.Repeat((byte)Ground.Grass,n*n).ToArray();
                terrain[peak]=(byte)Ground.Peak;
                land=Region.Generate(seed,0,n,n,pixels:terrain);
                land.Manual.Add(new(peak,mouth,3,0));
            }
            return new World(seed,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["settle"]=0,["sectChance"]=0,["artisanRate"]=0,["shopChance"]=0,
                ["mineWill"]=0,["plunder"]=0,["wildsVisit"]=0
            },[land],greatWild:natural);
        }
        static Actor Place(World w,int cell){
            var p=w.SpawnAt(0,cell);
            p.Until=5*Year;
            return p;
        }
        static string Details(World w,IEnumerable<Actor> left)=>string.Join(" ",left.Take(8).Select(p=>{
            var f=w.MotionAt(p);int k=w.Maps[0].CellAt(f.X,f.Y);
            return $"#{p.Id} {p.Action()} {k%n},{k/n} ({f.X:F1},{f.Y:F1}) → {p.Step?.Passage?.Turn} / {p.Step?.Passage?.Stalled} {p.Step?.Passage?.Retry} {p.Step?.Passage?.Remaining} {p.Why}";
        }));
        var scene=New();var m=scene.Maps[0];var door=m.Point(mouth);
        check(scene.I("passageRadius")==8&&scene.PassageCell(0,mouth+8)&&scene.PassageCell(0,mouth-8*n)&&
            scene.PassageCell(0,mouth-5*n+6)&&!scene.PassageCell(0,mouth+8+n)&&!scene.PassageCell(0,mouth-9),
            "矿口半径八格，含边界，斜向按圆形判定");
        var rush=New();var shaft=rush.Mines.Values.Single();
        var entrants=Enumerable.Range(0,24).Select(_=>Place(rush,mouth+3)).ToArray();
        check(entrants.All(p=>rush.Go(p,shaft.Mouth,"同时穿过矿口")),"24 人同时向同一入口行走");
        bool held=false;
        for(int i=0;i<Month*3&&entrants.Any(a=>a.Moving);i++){
            rush.Advance(1);
            if(entrants.Any(a=>a.Moving&&a.Step?.Wait==true))held=true;
        }
        check(!held&&entrants.All(a=>!a.Moving&&a.Site==shaft.Mouth),"门内外通行不因同行者排队");
        check(!rush.Passages(0).SharedEntry(door.X+9*CellSpan,door.Y),"普通野外仍保留碰撞");
        var care=New();
        var patient=Place(care,mouth+6);var helper=Place(care,mouth+19);
        patient.PreviouslyMet(helper);patient.Act=Work.Heal;
        care.Advance(1);
        int oldSite=patient.Site;
        patient.Mind.Request=helper.Alert=new(patient.Id,helper.Id,0,care.Tick,oldSite);
        patient.Mind.Rescuer=helper.Id;
        for(int i=0;i<Year&&patient.Site==oldSite;i++)care.Advance(1);
        check(patient.Site!=oldSite&&patient.Mind.Request==null&&helper.Alert==null&&patient.Act==Work.Heal,
            "让出入口后撤回旧地点的求援，伤者继续养伤");
        var savedCare=Storage.Decode(Storage.Encode(care),rules);
        care.Advance(Month);savedCare.Advance(Month);
        check(Storage.Hash(savedCare)==Storage.Hash(care),"移出通路后的养伤可存读续推");
        check(scene.InPassage(0,door.X,door.Y+4*CellSpan)&&!scene.InPassage(0,door.X,door.Y+4*CellSpan+.01)&&
            scene.InPassage(0,door.X+8*CellSpan,door.Y)&&!scene.InPassage(0,door.X+8*CellSpan+.01,door.Y),
            "同一格的内外两点按真实脚底区分");
        foreach(double bad in new[]{0,1.5,17}){
            bool rejected=false;
            try{rules.Validate(new(rules.Default){["passageRadius"]=bad});}catch(InvalidDataException){rejected=true;}
            check(rejected,"拒绝无效半径 "+bad);
        }
        var edge=Place(scene,mouth+8);
        check(scene.Possess(edge)&&new[]{Work.Rest,Work.Meditate,Work.Calm,Work.Retreat}.All(k=>scene.ControlWork(k)==PassageNotice)&&
            scene.ControlLivelihood("百工")==PassageNotice,"附身在第八格不能歇脚、打坐、静心、闭关或开工");
        scene.StandAtFoot(edge,0,mouth+7,new(door.X+7*32,door.Y+7*16,Facing.South));
        scene.Advance(1);
        check(scene.SteppingAside(edge)&&scene.ControlStop()==""&&scene.OnPassage(edge),"手动停步不会取消让路");
        scene.Advance(30);
        check(!scene.OnPassage(edge)&&scene.ControlWork(Work.Meditate)=="","走出通道才能打坐");
        scene.Apply(rules,new(scene.Config){["passageRadius"]=12});
        scene.Advance(1);
        check(edge.Act!=Work.Meditate&&scene.SteppingAside(edge),"扩大范围后，已在打坐的人立即起身");
        scene.Advance(120);
        check(!scene.OnPassage(edge)&&edge.Xp==0,"让路期间无打坐收益");

        scene=New();
        var traveler=Place(scene,mouth+2*n-10);
        check(scene.Possess(traveler)&&scene.ControlMove(0,mouth+2*n+10)=="","可正常下达穿过通路的移动指令");
        int passing=0;
        for(int i=0;i<600&&traveler.Moving;i++){
            scene.Advance(1);
            var at=scene.MotionAt(traveler);
            if(scene.InPassage(0,at.X,at.Y))passing++;
        }
        check(passing>0&&!traveler.Moving&&scene.Cell(traveler.Site)==mouth+2*n+10,"穿行矿口不改目的地、不被中途驱离");
        scene=New();
        traveler=Place(scene,mouth+4);
        scene.Possess(traveler);scene.DirectX=1;scene.Advance(2);
        check(scene.DirectWalking(traveler)&&scene.OnPassage(traveler),"附身按键可在禁停区正常走动");
        scene.DirectX=0;scene.Advance(1);
        check(!scene.DirectWalking(traveler)&&scene.SteppingAside(traveler),"松键后自动让路");
        scene.Advance(140);
        check(!scene.OnPassage(traveler),"手动行走后不会在入口挂机");

        scene=New();m=scene.Maps[0];
        var resident=Place(scene,mouth+12);
        var waiting=Place(scene,mouth+7);
        check(!scene.PassageCell(0,mouth+12),"建府前此地允许停留");
        var home=new Cave{Site=resident.Site};
        scene.Caves.Add(resident.Site,home);m.OccupiedPlots.Add(mouth+12);
        scene.Own(resident,home,"开辟洞府");
        var threshold=scene.Sites[home.Site];
        check(scene.Passages(0).SharedEntry(threshold.X,threshold.Y),"洞府入口允许重叠");
        check(scene.Possess(resident)&&scene.ControlWork(Work.Meditate)==""&&scene.IndoorAt(resident)!=null,"自家洞府室内可打坐");
        scene.Advance(180);
        check(!scene.OnPassage(waiting)&&resident.Xp>0,"重叠范围须全部走出，室内修炼正常");
        scene.ReleasePossession();
        int founding=mouth+33;
        var head=Place(scene,founding);scene.Promote(head,true);head.Stones=1000;
        check(scene.FoundSect(head),"当场开宗");
        var s=scene.Leads(head)!;
        var center=scene.Sites[s.Site];
        check(s.Buildings.Count>1&&s.Buildings.All(b=>{
            var (x,y)=b.Anchor;return scene.InPassage(0,center.X+x,center.Y+y)&&scene.Passages(0).SharedEntry(center.X+x,center.Y+y);
        }),"开宗即生效，逐栋按正门判定");
        var visitor=Place(scene,founding+1);
        scene.Advance(360);
        check(!scene.OnPassage(visitor),"访客走出整个建筑群的禁停区 "+Details(scene,[visitor]));
        int side=s.Land.First(k=>{
            var pt=m.Point(k);
            return scene.Passages(0).CourtSide(s,pt.X,pt.Y)&&scene.GroundClear(0,pt.X,pt.Y,pt.X,pt.Y)&&
                scene.People.All(q=>CellsApart(q.X-pt.X,q.Y-pt.Y)>3);
        });
        var member=Place(scene,side);
        check(scene.Admit(s,member)&&scene.Possess(member)&&scene.ControlWork(Work.Rest)==""&&
            scene.ControlWork(Work.Meditate)==PassageNotice,"本宗门人可以在自家路旁短歇，不能坐下修炼");
        s.Trail.Add(side);
        check(scene.ControlWork(Work.Rest)==PassageNotice,"同一落脚点划入宗内通路后不再允许短歇");
        s.Trail.Remove(side);
        scene.Advance(15);
        check(scene.OnPassage(member)&&member.Step is {Passage:null,CourtPauseUntil:>0},"本宗路旁无人经过时保留短歇");
        var resume=Storage.Decode(Storage.Encode(scene),rules);
        scene.Advance(Month-15+1);
        check(scene.SteppingAside(member)&&scene.ControlWork(Work.Rest)==PassageNotice,"短歇最长一个月，不能用休息指令连续占位");
        var waitingMember=resume.Get(member.Id)!;
        var peer=Place(resume,side);
        check(resume.ControlWork(Work.Rest)==PassageNotice,"来人刚到身旁，暂停中也不能再下令占位");
        resume.Advance(1);
        check(resume.SteppingAside(waitingMember)&&resume.SteppingAside(peer),"读档后有来人时本宗门人提前让路，访客不得停留");
        scene.StandAtFoot(member,0,founding,new(center.X,center.Y+10,Facing.South));
        check(scene.IndoorAt(member)==null&&scene.ControlWork(Work.Rest)==PassageNotice,"本宗大殿门前也不能短歇");

        scene=New();m=scene.Maps[0];
        int span=mouth+30*n;
        for(int i=-10;i<=10;i++){
            m.Cells[span+i]=0;m.Steps.Add(span+i);m.Bridges.Add(span+i);
        }
        m.ResetLand();
        check(scene.PassageCell(0,span-19)&&scene.PassageCell(0,span+19)&&scene.PassageCell(0,span),"长桥两岸和桥面均禁停");
        m.Steps.Clear();m.Bridges.Clear();m.ResetLand();
        check(!scene.PassageCell(0,span-19),"撤桥后原桥头解除禁停");

        scene=New();var mine=scene.Mines.Values.Single();
        var miners=Enumerable.Range(0,mine.Capacity+1).Select(_=>Place(scene,mouth)).ToArray();
        check(miners.All(p=>scene.QueueShift(p,mine,true)),"同刻申请矿位");
        var last=miners[^1];scene.Advance(1);
        check(last.QueueMine<0&&last.InMine<0&&last.Worked==0&&mine.Queue.Count==0&&mine.Workers.Count==mine.Capacity,
            "同班超额立即另择去处，不排队、不计工");
        var restored=Storage.Decode(Storage.Encode(scene),rules);
        scene.Advance(3*Month-1);restored.Advance(3*Month-1);
        check(miners.Take(mine.Capacity).All(p=>p.Worked==3*Month&&p.InMine<0)&&last.Worked==0&&
            Storage.Hash(scene)==Storage.Hash(restored),"整班同刻出洞、读档续推一致");

        foreach(int seed in new[]{418,119,831}){
            var w=New(true,seed);var land=w.Maps[0];
            var gate=w.HumanMountainGates.First();
            check(w.HumanMountainGates.Concat(w.MountainGates).All(g=>w.Passages(w.Area[g]).SharedEntry(w.Sites[g].X,w.Sites[g].Y)),
                "人界和十万大山两侧的门都可重叠通行 "+seed);
            check(w.MountainGates.All(g=>w.PassageCell(w.GreatWildMap,w.Cell(g)))&&w.PassageCell(0,w.Cell(gate)),"两界门双向禁停 "+seed);
            var crew=new List<Actor>();
            foreach(int site in new[]{gate,w.Mines.Values.First().Mouth}){
                for(int j=0;j<18;j++){
                    var p=Place(w,w.Cell(site));
                    if((j&1)==0)p.Act=Work.Meditate;
                    crew.Add(p);
                }
            }
            w.Advance(3);
            check(crew.All(p=>p.Act!=Work.Meditate||!w.OnPassage(p)),"现行山野两处聚集，36 人全部停止占道打坐 "+seed);
            var copy=Storage.Decode(Storage.Encode(w),rules);
            bool InZone(Actor p){
                var f=w.MotionAt(p);
                return w.InPassage(0,f.X,f.Y);
            }
            int longest=0,paused=0;
            int[] stationary=new int[crew.Count];
            for(int tick=0;tick<2*Year;tick++){
                if(crew.Any(InZone))longest=tick+1;
                for(int j=0;j<crew.Count;j++){
                    var p=crew[j];
                    stationary[j]=InZone(p)&&!p.Moving&&!w.SteppingAside(p)?stationary[j]+1:0;
                    paused=Math.Max(paused,stationary[j]);
                }
                w.Advance(1);
            }
            copy.Advance(2*Year);
            var left=crew.Where(InZone).ToList();
            check(paused<Month,$"山野 {seed} 人群避让时最长连续等候 {paused} 刻");
            check(Storage.Hash(copy)==Storage.Hash(w),"疏散途中存读续推一致 "+seed);
            check(left.Count==0,$"山野 {seed} 两处 36 人，最后离开用时 {longest+3} 刻，滞留 {left.Count} 人 "+Details(w,left));
        }
    }
}
