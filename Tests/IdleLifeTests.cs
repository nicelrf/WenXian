using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckIdleLife(Rules rules,Action<bool,string> check){
        const int seed=7214,n=128;
        World New()=>new(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["wildsVisit"]=0,
            ["plunder"]=0,["mineWill"]=0,["risk"]=0
        },[Region.Generate(seed,0,n,n)],greatWild:true);
        var w=New();var m=w.Maps[0];
        check(w.I("idleYears")==1,"默认无效等待上限为一年");
        foreach(double v in new[]{0,1.5,11}){
            bool rejected=false;
            try{rules.Validate(new(rules.Default){["idleYears"]=v});}catch(InvalidDataException){rejected=true;}
            check(rejected,"拒绝非法等待年限 "+v);
        }
        int normal=Enumerable.Range(0,n*n).First(k=>m.OpenGround(k)&&m.LandSize(k)>100&&
            !w.PassageCell(0,k)&&Enumerable.Range(0,4).All(d=>m.Land(m.Step(k,d)))&&w.ArrivalGround(0,k)==k);
        foreach(int k in new[]{63*n+50,53*n+102,41*n+96,55*n+81}){
            int landed=w.ArrivalGround(0,k);
            check(m.OpenGround(k)&&m.LandSize(k)<=2&&m.LandSize(landed)>=4&&NearbyWalk(m,landed,w.I("radius"))>=0,
                $"随机入世避开孤地 {k%n},{k/n}");
        }
        {
            // Several people can rest at the same address but be drawn far
            // enough apart that a static offset exceeds the half-cell limit.
            var crowd=New();
            for(int i=0;i<4;i++)crowd.SpawnAt(0,normal).Until=Year;
            crowd.Advance(7);
            var still=crowd.People.First(p=>p.Step is {HasStride:false} step&&
                CellsApart(step.NextX-p.X,step.NextY-p.Y)>=.5);
            crowd.Halt(still,"原地稍候");
            var copy=Storage.Decode(Storage.Encode(crowd),rules);
            crowd.Advance(1);copy.Advance(1);
            check(still.IdleFoot?.From==7&&Storage.Hash(crowd)==Storage.Hash(copy),
                "同格静止错位不算行走，存读下一刻不重置等待");
        }
        var p=w.SpawnAt(0,normal);
        w.Halt(p,"停步等待");
        w.Advance(1);
        for(int i=1;i<Year;i++){
            if(i%23==0)w.Halt(p,"重新等待");
            w.Advance(1);
        }
        check(p.IdleFoot is {From:0}&&p.Act==Rest&&!p.Moving&&w.Tick==Year,"刷新任务不重置停步时间，满一年仍保留原任务");
        var restored=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(1);restored.Advance(1);
        check(w.Tick==Year+1&&p.Moving&&p.Act==Stroll&&p.IdleFoot==null,"超过一年的第一刻放弃空等，另选可走的散步路线");
        check(Storage.Hash(w)==Storage.Hash(restored),"等待截止前存读后行动一致");
        var foot=w.MotionAt(p);
        w.Advance(5);restored.Advance(5);
        var after=w.MotionAt(p);
        check(CellsApart(foot.X-after.X,foot.Y-after.Y)>0&&Storage.Hash(w)==Storage.Hash(restored),"新路线有实际脚步，读档续推一致");

        w=New();p=w.SpawnAt(0,normal);
        var turn=w.Maps[0].Adjacent(normal,1);
        int dest=w.Locate(0,turn);
        w.RememberBlockedRoad(p,dest);
        check(!w.Go(p,dest,"重试")&&w.AvoidRoad(p,dest),"受阻后短期内不再接同一目的地");
        var road=Storage.Decode(Storage.Encode(w),rules);
        check(road.AvoidRoad(road.Get(p.Id)!,dest),"受阻目的地冷却随档保存");
        w.Set(p,Meditate,3*Year,"静修");
        w.Advance(Year+1);
        check(p.Act==Meditate&&p.Until==3*Year&&p.Xp>0&&p.IdleFoot==null&&!w.AvoidRoad(p,dest),
            "多年打坐照常积累修为，失败冷却按期结束");
        w.Set(p,Retreat,10*Year,"闭关");
        long due=p.Until;
        w.Advance(2*Year);
        check(p.Act==Retreat&&p.Until==due&&p.IdleFoot==null,"闭关不触发等待超时，也不改出关时刻");
        w.Set(p,Heal,2*Year,"养伤");w.Advance(Year+1);
        check(p.Act==Heal&&p.IdleFoot==null,"长期疗伤不受影响");

        w=New();p=w.SpawnAt(0,normal);
        w.Set(p,Rest,Year*3,"有期事务");
        w.Advance(Year+1);
        check(p.Until==3*Year&&p.IdleFoot==null,"有明确工期的休整不因站立被取消");
        long from=w.Tick-Year-1;
        p.IdleFoot=new(from,0,p.X,p.Y);
        check(w.StillWaiting(p,p.X+1,p.Y,from),"微小挪动不会清除停滞记录");
        check(!w.StillWaiting(p,p.X+32,p.Y+16,w.Tick)&&p.IdleFoot!.From==w.Tick,"走离原地后独立计时");

        w=New();p=w.SpawnAt(0,normal);
        w.Set(p,Rest,Year*3,"准备出发");w.Advance(Year);
        dest=w.Locate(0,turn);
        check(w.Go(p,dest,"前去探路"),"当前地图可行的普通行程");
        // Reproduce the queue tail's committed standstill. Its local
        // Delayed counter has just been cleared by a moving leader.
        p.IdleFoot=new(0,0,p.X,p.Y);
        p.Step=new(){Start=w.Tick,Site=p.Site,Target=p.Target,X=p.X,Y=p.Y,
            AnchorX=p.X,AnchorY=p.Y,NextX=p.X,NextY=p.Y,Wait=true};
        w.walking.MayWait=true;
        w.Advance(1);
        check(p.History.Any(f=>f.Type==Deed.Blocked&&f.Tick==Year+1)&&w.AvoidRoad(p,dest)&&
            p.Target!=dest&&p.IdleFoot==null,"队首前进不能重置个人上限，超时放弃原路并冷却");

        w=New();p=w.SpawnAt(0,normal);
        w.WaitAfter(p,Visit,Inhibit.Road,"访友受阻");
        check(p.Act==Stroll&&w.RetryAfter(p,Visit)>w.Tick,"访友失败先去附近散心，保留访友冷却");
        foreach(int cell in new[]{63*n+50,53*n+102}){
            w=New();p=w.SpawnAt(0,cell);
            check(w.ActualCell(p)==cell,"保留玩家选定的孤地落点");
            w.Advance(3*Year);
            check(p.Xp>0||w.ActualCell(p)!=cell&&p.Step?.Passage==null,
                $"旧受困地点 {cell%n},{cell/n} 可正常修行或离开，当前 {p.Action()} 修为 {p.Xp:0.##}");
        }
        w=New();p=w.SpawnAt(0,63*n+50);
        w.GiveSword(p,true);
        check(w.LeaveIslet(p)&&p.Moving&&p.AirStep>=0&&w.Maps[0].LandSize(w.Cell(p.Target))>=4,
            "可用飞剑时安排真实离岛行程");
    }
}
