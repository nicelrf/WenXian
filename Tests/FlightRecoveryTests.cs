namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckFlightRecovery(Rules rules,Action<bool,string> check){
        const int size=64,mid=32*size+32;
        static bool Near(double x,double y)=>Math.Abs(x-y)<1e-7;
        World New(int rank){
            var map=Region.Generate(418,0,size,size,pixels:Enumerable.Repeat((byte)1,size*size).ToArray());
            for(int i=0;i<size*size;i++)map.SuppressedTrees.Add(i);
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["insight"]=0,
                ["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["pace"]=3},[map]);
            var p=w.SpawnAt(0,mid,new BirthPlan{Roots=1});
            for(int i=0;i<rank;i++)w.Promote(p,true);
            w.GiveSword(p);w.GiveBoat(p);w.Possess(p);
            return w;
        }
        World Round(World w){
            var copy=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(w)==Storage.Hash(copy),"飞行余额存读一致");
            return copy;
        }
        void AdvanceRecovery(World w,int ticks){
            // Measure uninterrupted ground recovery on current terrain, with
            // no wildlife encounters during the long rest or its saved replay.
            while(ticks>0){
                w.MountainLife!.Brood[0]=w.Tick+24*Month;
                int span=Math.Min(ticks,Year);
                w.Advance(span);ticks-=span;
            }
        }
        void Fly(World w,Way mode,int cells){
            var p=w.Get(1)!;
            var at=w.MotionAt(p);
            check(w.ToggleFlight(mode)==null&&w.LandThere(at.X+cells*CellSpan,at.Y)==null,"可指定落点 · "+mode);
            for(int i=0;i<Year&&w.Piloting;i++)w.Advance(1);
            check(!w.Piloting&&Near(p.X,at.X+cells*CellSpan),"飞到原定落点 · "+mode);
        }
        {
            var w=New(3);var p=w.Get(1)!;
            Fly(w,Way.Sword,12);
            check(Near(w.FlightLeft(p,Way.Boat),88)&&w.FlightLeft(p,Way.Escape)==900,"御剑十二格，飞舟剩八十八，遁术仍满");
            Fly(w,Way.Boat,-8);
            check(Near(w.FlightLeft(p,Way.Sword),80)&&w.FlightLeft(p,Way.Escape)==900,"乘舟再飞八格，御剑也只余八十");
            Fly(w,Way.Escape,10);
            check(Near(w.FlightLeft(p,Way.Sword),80)&&Near(w.FlightLeft(p,Way.Escape),890),"遁术与工具独立，空中两项均不恢复");
            check(w.ToggleFlight(Way.Sword)==null,"再次御剑");
            w.Advance(Year);
            check(Near(p.Pilot!.Remaining,80)&&Near(p.EscapeSpent,10),"悬停一年也不恢复任一项");
            w.ToggleFlight(Way.Sword);w.Advance(Year/20);
            check(Near(p.ToolSpent,15)&&Near(p.EscapeSpent,5),"落地三十刻，工具、遁术各恢复五格");
            w.DirectX=1;w.Advance(3);w.DirectX=0;
            check(Near(p.ToolSpent,14.5)&&Near(p.EscapeSpent,4.5),"地面行走时逐刻恢复");
            var copy=Round(w);
            w.Advance(Year);copy.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(copy)&&p.ToolSpent==0&&p.EscapeSpent==0,"读档后续推一致，恢复至上限");
        }
        {
            var w=New(3);var p=w.Get(1)!;
            p.EscapeSpent=900;
            check(w.ToggleFlight(Way.Escape)!=null&&!w.Piloting&&w.FlightForDistance(p,30)==Way.Sword,
                "遁术用尽时拒绝空飞，可改用飞行工具");
            AdvanceRecovery(w,1);
            check(Near(w.FlightLeft(p,Way.Escape),100d/Year),"元婴落地首刻只恢复六分之一里");
            w.Advance(Year-1);
            check(Near(w.FlightLeft(p,Way.Escape),100)&&w.FlightForDistance(p,100)==Way.Escape&&
                w.FlightForDistance(p,100.01)==Way.Road,"元婴一年恢复一百，不能透支");
            var copy=Round(w);AdvanceRecovery(w,8*Year-1);AdvanceRecovery(copy,8*Year-1);
            check(w.Get(p.Id)==p&&Near(w.FlightLeft(p,Way.Escape),900-100d/Year)&&Storage.Hash(copy)==Storage.Hash(w),
                "第九年最后一刻前仍差一刻余程，续推一致");
            w.Advance(1);
            check(w.FlightLeft(p,Way.Escape)==900,"元婴九年回满九百里");
        }
        int[] rates=[10,20,50,100,200];
        for(int rank=0;rank<5;rank++){
            var w=New(rank);var p=w.Get(1)!;
            p.ToolSpent=100;w.Advance(Year/4);
            check(w.FlightPerYear(p)==rates[rank]&&Near(w.FlightLeft(p,Way.Sword),rates[rank]*.25),
                $"第 {rank+1} 境每年 {rates[rank]}，三个月恢复 {rates[rank]*.25} 格");
            if(rank==4){
                Fly(w,Way.Escape,9);
                check(p.EscapeSpent==0&&w.FlightLeft(p,Way.Escape)==int.MaxValue&&Near(p.ToolSpent,50),
                    "化神遁术不限距离，飞行中工具不恢复");
            }
        }
        {
            var w=New(0);var p=w.Get(1)!;
            w.Apply(rules,new(w.Config){["boatRange"]=12,["swordRange"]=12});
            Fly(w,Way.Sword,12);
            check(w.ToggleFlight(Way.Boat)!=null&&w.ToggleFlight(Way.Sword)!=null&&w.ControlFly(0,mid)!="",
                "实际用尽后，换工具和指定路线均不能立即再飞");
            w.Advance(Year/2);
            check(Near(w.FlightLeft(p,Way.Boat),5),"炼气半年回五格");
            w.Promote(p,true);
            check(Near(w.FlightLeft(p,Way.Boat),5),"晋升不清除工具消耗");
            w.Advance(Year/4);
            check(Near(w.FlightLeft(p,Way.Boat),10),"筑基后按新速度恢复");
            w.Apply(rules,new(w.Config){["flightRecovery1"]=60});
            w.Advance(10);
            check(Near(w.FlightLeft(p,Way.Sword),11),"修改恢复速度不追溯已过时间");
            var bad=Round(w);bad.Get(1)!.ToolSpent=-1;
            bool rejected=false;
            try{Storage.Decode(Storage.Encode(bad),rules);}catch(InvalidDataException){rejected=true;}
            check(rejected,"拒绝负数消耗");
        }
    }
}
