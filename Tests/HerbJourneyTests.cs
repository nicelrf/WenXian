using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    // Directed checks. Find a real generated patch on imported terrain, then
    // branch from the same conversation. No herb is planted by the fixture.
    internal static void CheckHerbJourney(Rules rules,Action<bool,string> check){
        const int side=96,mid=48*side+48;
        var pixels=Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray();
        for(int y=0;y<side;y++){
            pixels[y*side+48]=(byte)Ground.Sea;
            pixels[y*side+18]=pixels[y*side+72]=(byte)Ground.Peak;
        }
        World Fresh(int seed){
            var w=new World(seed,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["sectChance"]=0,["artisanRate"]=0,["shopChance"]=0,
                ["medicineEffort"]=100,["produceEffort"]=0,["insight"]=0,["socialWalk"]=0,
                ["mountainBroodMonths"]=24
            },[Region.Generate(seed,0,side,side,pixels:pixels)]);
            w.SetTreasuryClosed(true);
            if(w.MountainLife!=null)Array.Fill(w.MountainLife.Brood,24*Month);
            return w;
        }
        Actor Add(World w,int cell,bool needsFlower=false){
            var p=w.SpawnAt(0,cell,new BirthPlan{Type=14,Goal=2,Roots=1,NatureIds=[HeartId("执着")]});
            p.Until=w.Tick+10*Year;
            w.SetConsignment(p,false);
            if(needsFlower){
                w.MakeDrug(p,Root,0,cell,2);w.MakeDrug(p,Orchid,0,cell,2);
                if(!w.ReserveMedicine(p,3))throw new Exception("未能预留续脉方");
            }
            return p;
        }
        List<HerbSpot> Plots(World w){
            List<HerbSpot> result=[];w.NearbyHerbs(0,mid,75,result);return result;
        }
        List<HerbNote> Known(World w,Actor p){
            List<HerbNote> list=[];w.KnownHerbNotes(p,list);return list;
        }
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World Round(World w,string label){
            var copy=Read(w);
            check(copy.TreasuryClosed&&Storage.Hash(w)==Storage.Hash(copy),"关阁存读一致 · "+label);
            return copy;
        }
        bool Reject(World w){
            try{Read(w);return false;}catch(InvalidDataException){return true;}
        }
        void Wait(World w,Actor p){
            for(int i=0;i<2*Year&&p.Moving;i++)w.Advance(1);
            if(p.Moving)throw new Exception("行程超时 · "+p.Why);
        }
        void Walk(World w,Actor p,int cell,Actor? listener=null){
            int site=w.Locate(0,cell);
            if(!w.Send(p,site,false,out string error))throw new Exception(error);
            Wait(w,p);
            // A person already occupies the meeting point. Require a real
            // unobstructed conversation distance, just as for a greeting.
            bool reached=listener==null?w.ActualCell(p)==cell:
                listener.Site==site&&w.FaceToFace(p,w.MotionAt(p),w.MotionAt(listener));
            if(p.Site!=site||!reached)throw new Exception($"未走到指定地点，目标 {cell}，站点 {w.Cell(p.Site)}，实际 {w.ActualCell(p)} · "+p.Why);
            p.Until=w.Tick+10*Year;
        }
        {
            var early=Fresh(418);var green=Plots(early).First(h=>!h.Ready(early.Tick));
            var eye=Add(early,green.Cell);
            early.ObserveLocalHerbs(eye);early.ObserveLocalHerbs(eye);
            var notes=Known(early,eye);
            check(notes.Count is >0 and <=10&&notes.All(n=>n.Source==0&&n.Seen==early.Tick&&
                early.Maps[0].DistanceSquared(n.Cell,green.Cell)<=64)&&
                notes.Single(n=>n.Cell==green.Cell).Ripe==green.Ripe&&
                early.GatherMedicine(eye,0,green.Cell)!=""&&eye.Bag.Doses(green.Kind)==0,
                "目击未熟灵植可记成熟期，限八格内，重复察看不重复记，也不能提前采");
            var invalid=Round(early,"未熟药讯");
            invalid.Get(eye.Id)!.HerbNotes![0]=notes[0] with{Seen=early.Tick+1};
            check(Reject(invalid),"读档拒绝来自未来的目击");
        }

        (World world,HerbSpot flower,int home) Scenario(){
            for(int seed=418;seed<434;seed++){
                var w=Fresh(seed);w.Advance(6*Month);
                var map=w.Maps[0];var all=Plots(w);
                foreach(var h in all){
                    if(h.Kind!=Stone||h.Habitat!="山麓"||!h.Ready(w.Tick)||h.Cell/side<5||h.Cell/side>=side-5)continue;
                    int home=h.Cell+(h.Cell%side is 17 or 71?-12:12);
                    if(!map.ClearPatch(home,h.Cell)||all.Any(other=>other.Kind==Stone&&other.Cell!=h.Cell&&
                        (map.DistanceSquared(other.Cell,h.Cell)<=64||map.DistanceSquared(other.Cell,home)<=64)))continue;
                    return (w,h,home);
                }
            }
            throw new Exception("当前地形未生成可独立核对的山麓石髓花");
        }
        var (world,flower,home)=Scenario();
        int target=flower.Cell;
        var witness=Add(world,target);
        world.ObserveLocalHerbs(witness);
        var sight=Known(world,witness).Single(n=>n.Cell==target);
        var seeker=Add(world,home,true);
        world.ObserveLocalHerbs(seeker);
        check(world.HerbRange(seeker)==8&&world.NeedsDrug(seeker,Stone)&&
            Known(world,seeker).All(n=>n.Kind!=Stone)&&!world.TellHerbs(witness,seeker)&&
            world.GatherMedicine(seeker,0,target)!=""&&!world.TravelForHerb(seeker,Stone,target,true),
            $"种子 {world.Seed}，缺石髓花者距生处十二格，异地无法口授或隔空锁定");
        {
            var search=Read(world);var p=search.Get(seeker.Id)!;
            for(int i=0;i<12&&!search.SeekHerb(p,Stone);i++)search.Advance(Month);
            check(p.Moving&&p.HerbTrip is {Scout:true}&&p.SearchHerb is {Result:HerbResult.Seeking} walk&&
                search.Maps[0].DistanceSquared(home,walk.Cell)<=64&&p.Bag.Doses(Stone)==0,
                "无线索时可主动去附近探寻生境，出发时尚未得药");
        }
        Walk(world,witness,home,seeker);
        int before=Known(world,seeker).Count;
        check(world.Tick>sight.Seen&&world.TellHerbs(witness,seeker)&&
            Known(world,seeker).Count==Math.Min(10,before+1)&&
            Known(world,seeker).Single(n=>n.Cell==target)==(sight with{Source=witness.Id}),
            "目击者实际走到同地，只传一则，优先告知缺花者，保留初见日期与成熟期");
        var saved=Round(world,"当面获悉远地花讯");
        {
            var relay=saved.Get(seeker.Id)!;
            var third=Add(saved,home,true);
            check(!saved.TellHerbs(seeker,third)&&!world.TellHerbs(witness,third),
                "异世界同编号修士不能代替本人传递或接收消息");
            check(saved.TellHerbs(relay,third)&&
                Known(saved,third).Single(n=>n.Cell==target)==(sight with{Source=relay.Id}),
                "再转述只改传话人，不延长药讯寿命");
            // Isolate the age boundary without generating new observations.
            saved.Tick=sight.Seen+5*Year-1;
            check(Known(saved,third).Any(n=>n.Cell==target),"满五年前一刻仍记得原讯");
            saved.Tick++;
            check(Known(saved,third).All(n=>n.Cell!=target)&&!saved.TravelForHerb(third,Stone,target,true),
                "五年期满，转述消息失效，不能再据此启程");
        }
        {
            var off=Read(world);var p=off.Get(seeker.Id)!;
            off.Apply(rules,new(off.Config){["medicineEffort"]=0});
            check(!off.SeekHerb(p,Stone)&&!off.TravelForHerb(p,Stone,target,true)&&!p.Moving&&p.SearchHerb==null,
                "采药意愿为零，有缺口也不主动寻访");
            off.Apply(rules,new(off.Config){["medicineEffort"]=100});
            off.MakeDrug(p,Stone,0,home,2);off.RefreshOffers(p);
            check(!off.NeedsDrug(p,Stone)&&!off.SeekHerb(p,Stone)&&!off.TravelForHerb(p,Stone,target,true),
                "已经备齐方中所需，不重复启程");
        }
        {
            var blocked=Read(world);var p=blocked.Get(seeker.Id)!;
            var layout=blocked.Maps[0].Cells.ToArray();
            for(int y=0;y<side;y++)layout[y*side+(target%side+home%side)/2]=(byte)Ground.Sea;
            blocked.Reshape(0,layout);
            check(!blocked.Maps[0].Connected(home,target)&&Known(blocked,p).Any(n=>n.Cell==target)&&
                !blocked.TravelForHerb(p,Stone,target,true)&&!p.Moving&&p.Bag.Doses(Stone)==0,
                "获讯后山路被水截断，炼气步行者不能穿水抵达");
        }
        var missed=Read(world);
        for(int i=0;i<12&&!world.SeekHerb(seeker,Stone);i++)world.Advance(Month);
        check(seeker.Moving&&seeker.HerbTrip is {Scout:true}&&
            seeker.SearchHerb is {Result:HerbResult.Following} route&&route.Cell==target&&
            seeker.Bag.Doses(Stone)==0&&world.Regrowth.Count==0,
            "循旧闻出发，尚未采得也未占用药点");
        string hash=Storage.Hash(world);int addresses=world.Locations.Count;
        for(int i=0;i<10;i++){Known(world,seeker);world.HerbSearchStatus(seeker);}
        check(world.HerbSearchStatus(seeker).Contains("石髓花")&&hash==Storage.Hash(world)&&world.Locations.Count==addresses,
            "查看药讯与行程不改变世界、站点和随机序列");
        world.Advance(1);
        check(seeker.Moving&&seeker.Bag.Doses(Stone)==0,"途中仍未获得药材");
        var resumed=Round(world,"循闻寻花途中");
        var broken=Read(world);var invalidTrip=broken.Get(seeker.Id)!;
        invalidTrip.SearchHerb=invalidTrip.SearchHerb! with{Cell=home};
        check(Reject(broken),"拒绝行程与寻访足迹不一致的存档");
        {
            var stopped=Read(world);var p=stopped.Get(seeker.Id)!;
            long due=p.Until;
            check(stopped.Possess(p)&&!p.Moving&&p.HerbTrip==null&&p.SearchHerb?.Result==HerbResult.Interrupted&&
                stopped.ActualCell(p)!=target&&p.Bag.Doses(Stone)==0,"途中附身就地停步，撤回寻药行程");
            var copy=Round(stopped,"附身中止寻药");
            long elapsed=due-stopped.Tick+Month;
            stopped.Advance(elapsed);copy.Advance(elapsed);
            check(Storage.Hash(stopped)==Storage.Hash(copy)&&stopped.Regrowth.Count==0&&p.Bag.Doses(Stone)==0&&
                p.HerbTrip==null&&p.SearchHerb?.Result==HerbResult.Interrupted,
                "读档续推超过旧行程原定抵达时间，未自动采收或重启寻访");
        }
        Wait(world,seeker);Wait(resumed,resumed.Get(seeker.Id)!);
        check(Storage.Hash(world)==Storage.Hash(resumed)&&world.ActualCell(seeker)==target&&
            seeker.SearchHerb?.Result==HerbResult.Collected&&seeker.Bag.Doses(Stone)==flower.Yield&&
            seeker.Bag.Medicines!.Where(u=>u.Kind==Stone).All(u=>u.Cell==target&&u.Maker==seeker.Id)&&
            Known(world,seeker).Single(n=>n.Cell==target) is {Source:0} collected&&collected.Ripe==world.Regrowth.Single().Value,
            "抵达采得真实产量，来源和再生期吻合，途中读档续推一致");

        var late=missed.Get(seeker.Id)!;var first=Add(missed,target);
        check(missed.GatherMedicine(first,0,target)==""&&first.Bag.Doses(Stone)==flower.Yield,"分支对照，由旁人先在原地采下");
        Walk(missed,first,target+3*side);
        long regrow=missed.Regrowth.Single().Value;
        missed.ObserveLocalHerbs(late);
        check(regrow>missed.Tick&&Known(missed,late).Single(n=>n.Cell==target)==(sight with{Source=witness.Id})&&
            missed.TravelForHerb(late,Stone,target,true)&&late.Moving&&late.Bag.Doses(Stone)==0,
            "远方被抢采后，缺花者仍按旧消息启程，未隔空刷新成熟期");
        Wait(missed,late);
        check(missed.ActualCell(late)==target&&late.Bag.Doses(Stone)==0&&first.Bag.Doses(Stone)==flower.Yield&&
            missed.Regrowth.Single().Value==regrow&&late.SearchHerb?.Result==HerbResult.Waiting&&
            Known(missed,late).Single(n=>n.Cell==target) is {Source:0} updated&&updated.Ripe==regrow&&
            updated.Seen>sight.Seen&&!missed.TellHerbs(late,missed.Get(witness.Id)!),
            "到场才得知药未再熟，空手而归，无保底、无重复采收，也不远程告知旁人");
        Round(missed,"落空后亲见的新成熟期");
    }
}
