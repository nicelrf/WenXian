using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckPossessionOrders(Rules rules,Action<bool,string> check){
        const int n=64,mid=32*n+32;
        World New(int seed=418,bool water=false,bool lake=false){
            var pixels=Enumerable.Repeat((byte)1,n*n).ToArray();
            if(water)for(int j=3;j<=9;j++)pixels[mid+j]=0;
            if(lake)for(int row=8;row<56;row++)for(int col=35;col<54;col++)pixels[row*n+col]=0;
            var map=Region.Generate(seed,0,n,n,pixels:pixels);
            foreach(var (first,last) in TerrainBrush.Rows(map,mid,18))
                for(int k=first;k<=last;k++)map.SuppressedTrees.Add(k);
            return new(seed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["insight"]=0,["sectChance"]=0,
                ["shopChance"]=0,["artisanRate"]=0,["disciples"]=0,["take"]=100,["rounds"]=8,["duelForce"]=1,["pace"]=3},[map]);
        }
        static Actor Add(World w,int offset=0){
            var p=w.SpawnAt(0,mid+offset,new BirthPlan{Roots=1});
            p.Until=p.Shop.Next=10*Year;p.Stones=100;return p;
        }
        static void Like(World w,Actor a,Actor b){
            a.PreviouslyMet(b);w.Link(a,b).Like=w.Link(b,a).Like=86;w.Attune(b,Keep,1);
        }
        static void ArmedTest(World w,Actor a){
            a.Bag.AddPaper(Design.Fire,0,2,24);w.RefreshOffers(a);
        }
        static void Until(World w,Func<bool> done){
            long end=w.Tick+4*Year;
            while(w.Tick<end&&!done())w.Advance(1);
            if(!done())throw new Exception("超时 "+string.Join(" | ",w.People.Select(p=>p.Name+" "+p.Why)));
        }
        World Round(World w,string label){
            var clone=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(w)==Storage.Hash(clone),"读回一致 · "+label);
            return clone;
        }
        void Ok(string error,string label)=>check(error=="",label+(error==""?"":" · "+error));
        void Same(World w,World copy,string label){
            copy.Advance(w.Tick-copy.Tick);
            check(Storage.Hash(w)==Storage.Hash(copy)&&w.Get(w.PossessedId)?.Voice==null,"续推与心声 · "+label);
        }
        {
            var w=New();var p=Add(w);w.Possess(p);
            var start=w.MotionAt(p);
            check(w.FlyingWays().Length==0&&w.ToggleFlight(Way.Road)!=null,"无飞行方式时原地提示");
            w.DirectX=1;w.Advance(1);
            var first=w.MotionAt(p);
            check(first.X>start.X&&first.Y==start.Y&&!p.Moving&&p.Route==null&&p.Footpath==null&&
                w.DirectWalking(p)&&w.DisplayMotion(p,0).X==start.X,"按键首刻移动，不创建格点路线");
            w.DirectX=0;w.DirectY=-1;w.Advance(1);
            var second=w.MotionAt(p);
            check(second.X==first.X&&second.Y<first.Y&&Math.Abs(first.X-start.X+2*(second.Y-first.Y))<1e-7,"在当前脚下即时转向");
            w.DirectX=1;w.Advance(1);
            var third=w.MotionAt(p);
            check(Math.Abs(CellsApart(third.X-second.X,third.Y-second.Y)-CellsApart(first.X-start.X,0))<1e-7,"斜行不会提速");
            w.DirectX=w.DirectY=0;w.Advance(4);
            check(w.MotionAt(p)==third&&!w.Steering,"松键立即停住，不朝格心补步");
            w.Control!.Run=true;w.DirectX=-1;w.Advance(1);
            var run=w.MotionAt(p);
            check(third.X-run.X>first.X-start.X&&p.Fatigue>0&&w.Footwork(p).Style==Gait.Run,"切换奔跑后按实际距离扣体力");
            var other=Round(w,"手动行走");
            check(other.DirectX==0&&other.DirectY==0&&other.Control!.Run,"存档保留步跑开关，不保留物理按键");
            w.DirectX=0;w.Advance(2);Same(w,other,"松键接续");
            Ok(w.ControlMove(0,mid+13),"手动行走后右键寻路");
            w.Advance(2);var foot=w.MotionAt(p);
            w.DirectY=-1;w.Advance(1);
            check(!p.Moving&&p.X==foot.X&&p.Y<foot.Y&&p.Route==null,"手动控制从右键路线的实际脚下接管");
            w.DirectY=0;w.GiveSword(p);
            check(w.FlyingWays().SequenceEqual([Way.Sword])&&w.ToggleFlight(Way.Road)==null&&p.Mode==Way.Sword,"仅有飞剑时自动御剑");
            var origin=w.MotionAt(p);w.DirectX=1;w.Advance(3);
            var manual=w.MotionAt(p);double traveled=p.Pilot!.Distance;
            check(manual.Airborne&&manual.X>origin.X&&traveled>0&&w.Piloting,"方向键自由飞行");
            w.DirectX=0;w.Advance(3);
            check(w.MotionAt(p)==manual&&p.Pilot.Distance==traveled,"松键悬停，不消耗航程");
            var dest=w.Maps[0].Point(mid+11);
            check(w.LandThere(dest.X,dest.Y)==null&&p.Pilot.Destination,"转入指定落点飞行");
            w.DirectY=-1;w.BeginControlTravel();w.DirectY=0;
            check(!p.Pilot.Destination&&p.Pilot.Distance==traveled&&w.MotionAt(p)==manual,"不足一刻的按键也立即取消落点");
            check(w.LandThere(dest.X,dest.Y)==null,"悬停后重新指定落点");
            w.Advance(2);var at=w.MotionAt(p);w.DirectY=-1;w.Advance(1);
            check(!p.Pilot.Destination&&p.Pilot.Distance>traveled&&p.Pilot.X==at.X&&p.Pilot.Y<at.Y,"方向键立即打断指定落点，不重置已飞里程");
            w.DirectY=0;other=Round(w,"飞行转向后悬停");
            w.Advance(5);Same(w,other,"飞行悬停");
            var land=w.MotionAt(p);
            double traveledLeft=p.Pilot.Remaining;
            check(w.ToggleFlight(p.Mode)==null&&!w.Piloting&&p.X==land.X&&p.Y==land.Y&&p.Mode==Way.Road,"空格在当前脚下安全降落");
            Round(w,"自由飞行着陆");
            check(w.ToggleFlight(Way.Sword)==null&&Math.Abs(p.Pilot!.Remaining-traveledLeft)<1e-7,
                $"同刻再次御剑沿用余程，落地前 {traveledLeft:0.000}，再起飞 {p.Pilot?.Remaining:0.000}");
        }
        {
            var w=New();var p=Add(w);Add(w,2);
            w.Possess(p);p.Hidden=true;
            Ok(w.ControlMove(0,mid+8),"实机同场景起步");
            w.Advance(1);var foot=w.MotionAt(p);
            w.DirectY=-1;w.Advance(1);w.DirectY=0;
            check(!p.Moving&&p.X==foot.X&&p.Y<foot.Y,"实机同场景按 W，当前落脚不多走一刻");
        }
        {
            var w=New();var p=Add(w);var other=Add(w,1-n);w.Possess(p);
            var stand=w.MotionAt(other);
            w.DirectX=1;w.Advance(18);
            check(w.MotionAt(other)==stand&&p.X<stand.X-17.49,"直走不穿过或推走站立的路人");
            w.DirectX=-1;p.Fatigue=1;w.Control!.Run=true;
            w.Advance(4);
            check(w.Footwork(p).Style==Gait.Stroll&&p.Fatigue==1,"力竭后持续按方向时保持步行");
            w.DirectX=0;w.Advance(1);
            check(p.Fatigue<1,"停步恢复体力");
        }
        {
            var w=New(water:true);var p=Add(w);
            w.Promote(p,true);w.Promote(p,true);
            w.GiveSword(p);w.GiveBoat(p);w.Possess(p);
            p.Spirit=w.Stats(p).Spirit;
            var m=w.Maps[0];var water=m.Point(mid+5);var shore=m.Point(mid+11);
            check(w.FlyingWays().SequenceEqual([Way.Sword,Way.Boat,Way.Escape])&&w.ToggleFlight(Way.Escape)==null,
                "多种飞行方式可指定遁术");
            check(w.LandThere(water.X,water.Y)!=null&&w.LandThere(shore.X,shore.Y)==null,"禁选水面，允许指定对岸");
            double spirit=p.Spirit;
            Until(w,()=>w.ActualCell(p)==mid+5);
            check(w.ToggleFlight(Way.Escape)!=null&&w.Piloting&&p.Spirit<spirit,"水面遁术按实耗灵，不允许中途落水");
            var save=Round(w,"跨水自动航行");
            check(w.ReleasePossession()&&save.ReleasePossession(),"带指定落点退出附身");
            Until(w,()=>p.Pilot==null);Same(w,save,"脱离附身后继续既定航程");
            check(w.Cell(p.Site)==mid+11&&p.Water==null&&Math.Abs(spirit-p.Spirit-7*w.C("waterMana"))<1e-6,
                "安全抵岸，仅扣除水面经过的七格");
            var wet=New(water:true);p=Add(wet);wet.GiveBoat(p);wet.Possess(p);
            wet.Config["boatRange"]=7;
            check(wet.ToggleFlight(Way.Boat)==null&&wet.LandThere(shore.X,shore.Y)!=null,"拒绝超过所选飞舟航程的落点");
            wet.DirectX=wet.DirectY=1;
            Until(wet,()=>wet.ActualCell(p)==mid+4);
            wet.DirectX=wet.DirectY=0;
            var here=wet.MotionAt(p);save=Round(wet,"水上自由飞行");
            check(wet.ReleasePossession()&&save.ReleasePossession()&&wet.MotionAt(p)==here,"水上退出不瞬移");
            Until(wet,()=>p.Pilot==null);Same(wet,save,"水上退出自动返岸");
            check(m.Land(wet.ActualCell(p))&&p.Water==null,"返岸落点可站立");
        }
        {
            var w=New(lake:true);var p=Add(w);w.GiveSword(p);w.Possess(p);
            w.Config["swordRange"]=7;
            w.DirectX=w.DirectY=1;w.Advance(15);
            check(w.ActualCell(p)%n<35&&p.Water==null,"手动地面移动不能穿越岸线");
            check(w.ToggleFlight(Way.Sword)==null,"从岸边起飞");
            Until(w,()=>p.Pilot is not {Returning:false});
            check(p.Pilot is {Returning:true}&&w.TakeFlightNotice().Contains("安全落点"),"预留航程不足时自动返航并提示");
            var copy=Round(w,"自动安全返航中");
            Until(w,()=>p.Pilot==null);Same(w,copy,"持续按键也不打断返航");
            check(w.Maps[0].Land(w.ActualCell(p))&&p.Water==null,"抵达安全落点");
            var wet=New(water:true);p=Add(wet);wet.Promote(p,true);wet.Promote(p,true);
            wet.Possess(p);p.Spirit=.01;
            var shore=wet.Maps[0].Point(mid+11);
            check(wet.ToggleFlight(Way.Escape)==null&&wet.LandThere(shore.X,shore.Y)==null,"低灵力依旧可选跨水遁术");
            Until(wet,()=>p.Pilot==null);
            check(p.Spirit==0&&wet.ActualCell(p)==mid+11,"遁术按经过水面扣灵至零，不因灵力低而落水");
        }
        {
            var w=New(water:true);var p=Add(w);w.GiveBoat(p);w.Possess(p);
            var origin=w.MotionAt(p);
            Ok(w.ControlFly(0,mid+11),"既有飞舟航段");
            Until(w,()=>w.ActualCell(p)==mid+5);
            var now=w.MotionAt(p);
            w.DirectX=1;w.BeginControlTravel();w.DirectX=0;
            check(w.Piloting&&w.MotionAt(p).X==now.X&&w.MotionAt(p).Y==now.Y&&
                Math.Abs(p.Pilot!.Distance-CellsApart(now.X-origin.X,now.Y-origin.Y))<1e-7,
                "从原有空中航段接手，不回起点或重置航程");
            check(Math.Abs(p.Pilot!.Limit-w.I("boatRange"))<1e-7&&Math.Abs(p.Pilot.Distance-p.ToolSpent)<1e-7,
                "接手时已经飞过的路程只扣一次");
            var copy=Round(w,"接手飞舟");
            w.Advance(2);Same(w,copy,"原航段接手悬停");
        }
        {
            var w=New();var a=w.SpawnAt(0,mid,new BirthPlan{Woman=true});var b=w.SpawnAt(0,mid,new BirthPlan{Woman=false});
            w.Apply(rules,new(w.Config){["consentChild"]=100});
            a.PreviouslyMet(b);w.Link(a,b).Like=w.Link(b,a).Like=w.Link(a,b).Trust=w.Link(b,a).Trust=100;b.Until=50*Year;
            w.Possess(a);Ok(w.ControlSocial(b,Court),"结缘");
            w.Advance(w.NextChild(a.Family!)-w.Tick);Ok(w.ControlSocial(b,Raise),"育子");w.ReleasePossession();
            var child=w.Get(a.Family!.Children.Single())!;
            check(child.Child&&w.Possess(child),"接管幼年修士");
            string hash=Storage.Hash(w);
            check(w.ControlStep(1,0)!=""&&w.ControlMove(0,mid+1)!=""&&w.ControlFlight()!=""&&w.ControlFly(0,mid+1)!="","幼年不独行或自驾");
            check(w.ControlOuting(OutingKind.Ramble,[a])!=""&&w.ControlJoint(b)!=""&&w.ControlAnswer(b)!=""&&
                w.ControlPlea()!=""&&w.ControlRespond(a)!=""&&w.ControlEnlist()!="","幼年不能结伴召徒或参战施救");
            check(Storage.Hash(w)==hash&&child.Guardian==a.Id,"非法指令不消耗或脱离监护");
            Round(w,"监护中");
        }
        {
            var w=New();var p=Add(w);w.Possess(p);
            var invalid=Round(w,"空闲待令");invalid.Control!.AwaitReply=Year;
            bool rejected=false;
            try{Storage.Decode(Storage.Encode(invalid),rules);}catch(InvalidDataException){rejected=true;}
            check(rejected,"拦下无来信的答复期限");
            check(w.ControlFlight()!=""&&!p.Moving,"无器具和遁术不能起飞");
            Ok(w.ControlStep(1,0),"右方向键真实走路");var clone=Round(w,"方向键");
            Until(w,()=>!p.Moving);Same(w,clone,"走一格");
            check(w.Cell(p.Site)==mid-n+1&&p.Fatigue>0,"画面向右与体力");
            check(!p.History.Any(h=>h.Type==Deed.Reach)&&p.Trips==0,"步行不按每格刷生平与游历次数");
            w.GiveSword(p);Ok(w.ControlFlight(),"御剑待命");Round(w,"待选落点");
            Ok(w.ControlMove(0,mid+6),"右键指定直飞");
            check(p.Mode==Way.Sword&&p.AirStep==0&&w.MotionAt(p).Airborne,"陆地也可直飞");
            w.Advance(Math.Max(1,(p.Until-w.Tick)/2));var at=w.MotionAt(p);
            clone=Round(w,"御剑中段");Ok(w.ControlFlight(),"安全处中途降落");
            check(!p.Moving&&p.X==at.X&&p.Y==at.Y&&w.Cell(p.Site)==w.Maps[0].CellAt(at.X,at.Y),"不瞬移到起点或终点");
            Round(w,"落地");var q=clone.Get(p.Id)!;var landing=Round(clone,"继续全程");
            Until(clone,()=>!q.Moving);Same(clone,landing,"御剑到达");
            check(clone.Cell(q.Site)==mid+6&&q.Sword>0,"不消耗飞剑、不折返");
            var wet=New(water:true);p=Add(wet);wet.GiveBoat(p);wet.Possess(p);
            check(wet.ControlFly(0,mid+5)!="","禁止选择水面降落");
            Ok(wet.ControlFly(0,mid+11),"飞舟跨水");
            Until(wet,()=>wet.ActualCell(p)==mid+5);
            check(wet.ControlFlight()!=""&&p.Moving&&p.Mode==Way.Boat,"水面不能强行着陆");
            clone=Round(wet,"水面");Until(wet,()=>!p.Moving);Same(wet,clone,"飞舟到岸");
            wet.Config["boatRange"]=1;
            check(wet.ControlFly(0,mid)!=""&&!p.Moving,"超航程不动身");
        }
        {
            var w=New();var a=Add(w);var b=Add(w,2);var c=Add(w,3);
            Like(w,a,b);Like(w,a,c);w.Possess(a);w.Attune(a,Invite,2);
            check(w.ControlOuting(OutingKind.Ramble,[b,b])!=""&&w.Outings.Count==0,"不得重复署名");
            Ok(w.ControlOuting(OutingKind.Ramble,[b,c]),"结伴游山");
            w.Attune(c,Keep,2);var copy=Round(w,"等同行回音");
            Until(w,()=>a.Moving);Same(w,copy,"会合与启程");
            check(a.Party?.Members.Count==2&&b.Party==a.Party&&c.Party==null&&a.Voice==null,"一人拒绝不妨碍其他人同行");
            check(w.ControlMove(0,mid+1)!=""&&a.Party!=null,"右键不暗中毁约");
            copy=Round(w,"游山途中");Until(w,()=>a.Party==null);
            Same(w,copy,"结伴到站");check(a.History.Any(f=>f.Type==Deed.Meet&&f.Text.Contains("结伴游山")),"行程写入本人经历");
            w=New();a=Add(w);b=Add(w);Like(w,a,b);w.Possess(a);
            Ok(w.ControlSocial(b,Invite),"邀请同地好友");w.Advance(1);w.ReleasePossession();w.Possess(b);
            check(a.Party!=null&&b.Party==a.Party,"接管同行者保留行程");
            Ok(w.ControlStop(),"明确辞别");check(w.Outings.Count==0&&a.Party==null&&b.Party==null,"辞别不残留同行引用");
            Round(w,"辞别");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);Like(w,a,b);
            w.Possess(b);var o=new Outing{Origin=a.Site,Destination=a.Site,Leader=a.Id,Asked=[b.Id]};
            check(w.CanAsk(a,b),"附身好友可收到结伴来信");
            w.SendOuting(a,o,new());w.Advance(1);
            check(w.ControlRequest(b)==a&&b.Party==null&&o.PendingGuest==b.Id,"不替本人接受游山");
            var copy=Round(w,"游山来信");Ok(copy.ControlAnswer(copy.Get(a.Id)!,false),"婉拒游山");
            check(copy.Outings.Count==0&&copy.Get(b.Id)!.Party==null,"婉拒不会出游");
            copy=Round(w,"邀约到期");copy.Advance(o.Deadline-copy.Tick);
            check(copy.Outings.Count==0&&copy.Get(b.Id)!.Party==null,"未回复不视为同意");
            Ok(w.ControlAnswer(a),"手动接受游山");check(b.Party==o&&o.Stage==OutingStage.Walk&&b.Voice==null,"玩家作为同行者");
            copy=Round(w,"加入队列");Until(w,()=>b.Party==null);Same(w,copy,"同行者完整走完行程");
        }
        {
            bool asked=false;
            for(int seed=418;seed<433&&!asked;seed++){
                var w=New(seed);var a=Add(w);var b=Add(w);Like(w,a,b);var lost=Add(w,3);w.Die(lost,"寿尽");
                w.Possess(b);w.SuggestOuting(a,new());
                if(a.Party?.Kind!=OutingKind.Treasure)continue;
                asked=true;w.Advance(1);
                check(w.ControlRequest(b)==a&&b.Party==null,"NPC 主动邀约附身者取遗物");
                Ok(w.ControlAnswer(a),"应约取遗物");var copy=Round(w,"受邀寻遗物");
                Until(w,()=>b.Party==null);Same(w,copy,"作为受邀者分账");
                check(a.Stones+b.Stones==300&&b.History.Count(h=>h.Type==Deed.Expedition)==1,"受邀取遗物只分账一次");
            }
            check(asked,"实际出现寻遗物来信");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);Like(w,a,b);var lost=Add(w,3);lost.Stones=101;w.Die(lost,"寿尽");
            w.Possess(a);Ok(w.ControlOuting(OutingKind.Treasure,[b]),"相邀取遗物");
            var copy=Round(w,"探遗信件");Until(w,()=>a.Party==null);Same(w,copy,"分遗物");
            check(a.Stones+b.Stones==301&&a.History.Count(f=>f.Type==Deed.Expedition)==1,"唯一遗物按原规则分账");
            w=New();a=Add(w);b=Add(w);Like(w,a,b);w.Possess(a);
            var fair=new Fair{Site=w.Locate(0,mid+3),Open=true};w.AddFair(fair);
            check(w.ControlOuting(OutingKind.Market,[b])!="","未知集市不能隔空相邀");
            fair.Informed.Add(a.Id);
            if(FairsEnabled){
                Ok(w.ControlOuting(OutingKind.Market,[b]),"已闻开市后相邀");
                w.EndFair(fair);copy=Round(w,"途中市散");Until(w,()=>a.Party==null);Same(w,copy,"散市");
                check(a.History.Any(h=>h.Text.Contains("集市已散"))&&a.Stones==100,"市散不强制成交");
            }else{
                w.Fairs.Add(fair);
                check(w.ControlOuting(OutingKind.Market,[b]).Contains("交易行")&&w.Outings.Count==0,"附身时不能邀约赴集");
            }
        }
        {
            var w=New();var a=Add(w);var b=Add(w);w.Apprentice(a,b,true);w.SeedHistoricalArt(a);
            w.Send(b,w.Locate(0,mid+4),false);Until(w,()=>!b.Moving);b.Until=w.Tick+Year*3;w.Attune(b,Keep,1);
            w.Possess(a);Ok(w.ControlSocial(b,Summon),"师父手动召徒");
            var copy=Round(w,"师父待回音");Until(w,()=>b.Moving);Same(w,copy,"弟子动身");
            copy=Round(w,"弟子归门");Until(w,()=>a.Plan==null);Same(w,copy,"归门相见");
            check(a.Site==b.Site&&a.Act!=Teach&&a.History.Count(h=>h.Type==Deed.Reunion)==1,"相见不替玩家自动授业");
            w=New();a=Add(w);b=Add(w);w.Apprentice(a,b,true);w.Send(b,w.Locate(0,mid+4),false);
            Until(w,()=>!b.Moving);b.Until=w.Tick+10*Year;w.Possess(b);
            check(w.CanCall(a,b),"附身弟子可收到真实召令");
            w.StartJoint(a,new(){Disciple=b.Id},Summon);
            check(w.ControlAnswer(a)!="","信未送达不能先应约");
            w.Advance(a.Until-w.Tick);check(!b.Moving&&w.ControlRequest(b)==a,"信到等待本人选择");
            copy=Round(w,"弟子收到召令");Ok(copy.ControlAnswer(copy.Get(a.Id)!,false),"婉拒师命");
            check(copy.Get(a.Id)!.Plan==null&&!copy.Get(b.Id)!.Moving,"拒绝后不动身");
            copy=Round(w,"师父来信逾期");copy.Advance(copy.Control!.AwaitReply-copy.Tick);
            check(copy.Control.AwaitReply==0&&copy.Get(a.Id)!.Plan==null&&!copy.Get(b.Id)!.Moving,"未回应召令自动失效");
            Round(copy,"过期召令");
            Ok(w.ControlSocial(a,Keep),"亲自应约");copy=Round(w,"应约途中");
            Until(w,()=>!b.Moving);Same(w,copy,"亲自应约归来");
            check(b.Site==a.Site&&b.History.Any(e=>e.Type==Deed.Reunion),"弟子抵达后才团聚");
        }
        foreach(bool divide in new[]{true,false}){
            var w=New();var a=Add(w);var b=Add(w);Like(w,a,b);var maker=Add(w,4);
            w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");w.Possess(a);
            Ok(w.ControlJoint(b,true),"同探遗法");Ok(w.ControlSocial(b,divide?Share:Hoard),"本人决定遗法归属");
            w.Advance(1);
            check(a.Plan?.Depart>0&&b.Plan==a.Plan&&a.Moving&&b.Moving,"同探双方各自赶路");
            var copy=Round(w,"共探遗法");Until(w,()=>a.Plan==null);Same(w,copy,"共参完成");
            check(w.Laws[0].Holders==(divide?2:1)&&a.Act==(divide?Share:Hoard)&&
                (divide?Owed(b,a.Id)?.Kind==Grace.SharedLaw:b.Ties?.Cases?.Any(d=>d.Cause==Offense.Breach)==true),
                divide?"分享有授受与恩情":"背约独留会结怨");
            Round(w,"遗法结算");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);w.Possess(a);w.Resent(a,b,Offense.Assault,w.Tick,a.Site,-1);
            Ok(w.ControlSocial(b,Reconcile),"本人化解旧怨");
            check(!Shuns(a,b.Id)&&a.Ties!.Cases!.Single().State==Response.Forgiven&&a.Voice==null,"化解只处理真实案由");Round(w,"化解");
        }
        {
            var w=New();var a=Add(w);var b=Add(w,3);Like(w,a,b);w.Attune(b,Aid,1);w.Possess(a);
            w.RoadWound(a);long end=a.Until;
            check(a.Mind.Request==null,"附身不自动求助");Ok(w.ControlSocial(b,Plea),"养伤时定向求助");
            check(a.Until==end&&w.ControlPlea()!=""&&a.Mind.Request!=null,"不改变疗伤期限，不重复传讯");
            var copy=Round(w,"求援途中");Until(w,()=>a.Mind.Tended||w.Tick>=end);Same(w,copy,"伤者等援");
            check(a.Mind.Tended&&a.Until<end&&a.Mind.Request==null,"援手抵达才缩短伤期");
            w=New();a=Add(w);b=Add(w,3);Like(w,a,b);w.Attune(a,Plea,1);w.Possess(b);w.RoadWound(a);
            check(a.Mind.Request!=null&&w.ControlRespond(a)!="","本人未收到远方求援时不得提前出发");
            w.Advance(a.Mind.Request!.Delivered-w.Tick);
            check(!b.Moving&&w.ControlRequest(b)==a,"救援信到不强制赶路");
            copy=Round(w,"收求救信");Ok(copy.ControlRespond(copy.Get(a.Id)!,false),"拒绝救援");
            var release=Round(w,"尚未回信时退出");release.ReleasePossession();
            var fresh=Round(release,"交还待答求援");release.Advance(10);fresh.Advance(10);
            check(Storage.Hash(release)==Storage.Hash(fresh),"交还后仍按本人意愿选择，读档不丢求援");
            Ok(w.ControlRespond(a),"答应赴援");copy=Round(w,"赴援在途");Until(w,()=>!b.Moving);Same(w,copy,"救护");
            check(a.Mind.Tended&&a.Site==b.Site&&b.Alert==null,"异地亲手救护且清除信件");
        }
        {
            var w=New(423);var thief=Add(w);var victim=Add(w);var helper=Add(w,1);
            foreach(var p in w.People)ArmedTest(w,p);
            Like(w,victim,helper);w.Attune(helper,Aid,1);w.Advance(1);w.Possess(thief);
            Ok(w.PlayerChallenge(thief,victim,DuelMotive.Wealth),"附身发起单人争财");
            check(w.RobberyOf(victim)!=null,"被劫者仍可求救");w.Advance(1);
            check(helper.Encounter?.RaidLeader==thief.Id&&thief.Encounter!.Live!.A.Casts==0,"对方好友可来助阵，本人招式不自动释放");
            Round(w,"附身争财转援战");
        }
        foreach(bool volunteer in new[]{false,true}){
            var w=New(423);var thief=Add(w);var owner=Add(w);var help=Add(w,volunteer?1:9);
            foreach(var p in w.People)ArmedTest(w,p);
            Like(w,owner,help);w.Attune(help,Aid,1);w.Advance(1);
            w.Possess(volunteer?help:owner);w.Fight(thief,owner,DuelMotive.Wealth,false);
            if(volunteer){
                w.Advance(1);
                check(help.Encounter==null&&w.ControlRequest(help)==owner,"亲见遭劫不擅自代玩家出手");
                Ok(w.ControlRespond(owner),"目击后援战");
            }else{
                Ok(w.ControlPlea(help),"遭劫时手动传讯");
                check(w.ControlPlea(help)!=""&&thief.Encounter!.Relief!.Letters.Count==1,"同场不重复求援");
            }
            var copy=Round(w,"紧急传讯");Until(w,()=>help.Encounter!=null||owner.Encounter==null);
            Same(w,copy,"加入劫战");check(help.Encounter?.Unit is {Red:false}&&help.Encounter.RaidLeader==thief.Id,"援手到场加入同一战场");
            Round(w,"援战中");
        }
        {
            var w=New(423);var thief=Add(w);var victim=Add(w);var helper=Add(w,9);
            foreach(var p in w.People)ArmedTest(w,p);
            Like(w,victim,helper);w.Advance(1);w.Possess(helper);w.Fight(thief,victim,DuelMotive.Wealth,false);
            check(w.ControlRespond(victim)!="","未亲见且信未到不得隔空参战");
            Until(w,()=>w.ControlRequest(helper)!=null||victim.Encounter==null);
            check(!helper.Moving&&w.ControlRequest(helper)==victim,"远处收到遇袭求救，保持玩家控制");
            Ok(w.ControlRespond(victim),"收到传讯主动驰援");w.Advance(1);
            check(helper.Moving&&helper.Act==Aid&&helper.Encounter==null,"先实际赶赴遇袭地");
            var copy=Round(w,"援战途中");Until(w,()=>helper.Encounter!=null||victim.Encounter==null);
            Same(w,copy,"赶赴劫战");check(helper.Encounter?.RaidLeader==thief.Id,"接近后加入援战");
            Round(w,"远方援兵参战后");
        }
        {
            var w=New(463);w.Config["plunder"]=100;w.Config["ransom"]=17;
            var p=w.SpawnAt(0,mid,new BirthPlan{NatureIds=[HeartId("贪婪")]});
            var people=new List<Actor>();
            foreach(int offset in new[]{-1,-64,-2}){
                var b=w.SpawnAt(0,mid+offset,new BirthPlan{NatureIds=[HeartId("残暴")]});
                Like(w,p,b);people.Add(b);
            }
            var t=w.SpawnAt(0,mid+3,new BirthPlan{NatureIds=[HeartId("质朴")]});
            foreach(var a in w.People){a.Until=Year*3;a.Stones=100;ArmedTest(w,a);}
            t.Xp=w.Need(t)*.21;w.AcquireWear(t,Armory.Get(0,BodySlot.Robe,Affinity.Myth),true);
            w.Advance(1);w.Possess(p);
            Ok(w.ControlOuting(OutingKind.Raid,people,t),"指定宝主与三名帮手");
            var copy=Round(w,"合谋夺宝信件");Until(w,()=>p.Party==null);
            Same(w,copy,"合谋抵达");check(p.Encounter?.RaidLeader==p.Id&&t.Encounter!=null,"实际截住宝主进入混战");
            Round(w,"合抢开战");w.Advance(4);check(p.Encounter!.Live!.A.Casts==0,"合抢不代玩家出招");
        }
        {
            var w=New(322);var a=Add(w,-15);var b=Add(w,15);
            foreach(var chief in new[]{a,b}){
                w.PlanPath(chief,Discipline.Body);w.Promote(chief,true);chief.Stones=2000;
                check(w.FoundSect(chief),"建立本宗战斗场景");ArmedTest(w,chief);
            }
            var p=Add(w,-4);ArmedTest(w,p);w.Register(w.Leads(a)!,p,null);
            w.Possess(p);check(w.ControlEnlist()!="","未开战不能参军");
            check(w.DeclareWar(w.Leads(a)!,w.Leads(b)!,"战场测试",w.Locate(0,mid)),"附身后本宗开战");
            var c=w.Campaigns.Single();Ok(w.ControlEnlist(),"主动报名");check(c.SideA.Contains(p.Id)&&p.Moving&&w.ControlEnlist()!="","入本宗名册且不重复");
            var copy=Round(w,"行军中");Until(w,()=>p.Encounter!=null||!w.Campaigns.Contains(c));Same(w,copy,"宗战接敌");
            check(p.Encounter?.CampaignId==c.Id&&p.Encounter!.Live!.A.Casts==0,"报名后由本人掌控招式");
            Ok(w.ControlPlea(),"战中传警");Round(w,"战中传警");
            w.EndWar(c);check(w.IsPossessed(p)&&p.Encounter==null&&!w.InCampaign(p),"停战不失去控制");
        }
        CheckGreeting(rules,check);
        CheckBorderFlight(rules,check);
    }
}
