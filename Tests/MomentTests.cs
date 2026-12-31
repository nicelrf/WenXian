using static WenXian.Sim.Work;
using static WenXian.Sim.World;

namespace WenXian.Sim;

static class MomentTests {
    internal static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(72190,0,rules,new(rules.Default){
            ["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,["copyTurns"]=0,["risk"]=0
        });
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        {
            var w=New();
            var kinds=Enum.GetValues<Gesture>().Where(k=>k!=Gesture.None).ToArray();
            var pairs=kinds.Select(k=>(k,a:w.SpawnOnLand(),b:w.SpawnOnLand())).ToArray();
            foreach(var p in w.People)p.Until=Year;
            var control=Round(w);
            ulong state=w.State;
            foreach(var (k,a,b) in pairs)w.ShowMoment(k,a,b);
            check(pairs.All(t=>w.TryMoment(t.a,out var m)&&w.TryMoment(t.b,out var other)&&
                m==other&&m.Kind==t.k&&m.Start==w.Tick&&m.Duration>0&&m.Lead==t.a.Id&&m.Peer==t.b.Id),
                $"{kinds.Length} 种当面动作各有发起方、回应方和共同起点");
            string hash=Storage.Hash(w);
            for(int i=0;i<30;i++)foreach(var p in w.People)w.TryMoment(p,out _);
            check(w.State==state&&Storage.Hash(w)==hash&&w.People.All(p=>p.Until==Year),
                "反复观看不改随机、行为时限或世界状态");
            w.Advance(7);var copy=Round(w);
            check(Storage.Hash(copy)==Storage.Hash(w)&&copy.People.All(p=>copy.TryMoment(p,out var m)&&m.Start==0),
                "中途存读后双方仍在原有节拍");
            w.Advance(Month-7);copy.Advance(Month-7);control.Advance(Month);
            check(w.People.All(p=>p.Moment==default)&&Storage.Hash(w)==Storage.Hash(copy)&&
                Storage.Hash(w)==Storage.Hash(control),"到时自动清理，续推与完全没有演出的对照状态一致");
        }
        {
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();var c=w.SpawnOnLand();var far=w.SpawnOnLand(1);
            w.ShowMoment(Gesture.Scroll,a,far);w.ShowMoment(Gesture.Gift,b,b);
            check(w.People.All(p=>p.Moment==default),"不同地点、自身不能触发当面动作");
            w.ShowMoment(Gesture.Trade,a,b);w.ShowMoment(Gesture.Gift,c,b);
            w.ShowMoment(Gesture.Trade,b,a);
            check(a.Moment==default&&w.TryMoment(c,out var m)&&m.Kind==Gesture.Gift&&m.Peer==b.Id,
                "同刻赠礼优先于交易，原交易对象同步退出");
            check(w.Send(c,1,false)&&!w.TryMoment(b,out _)&&!w.TryMoment(c,out _),
                "一方启程立即取消双方演出");
            w.ShowMoment(Gesture.Trade,a,b);w.Die(b,"测试");
            check(a.Moment==default&&!w.TryMoment(b,out _)&&Storage.Hash(w)==Storage.Hash(Round(w)),
                "故人不再占用互动位置，保存没有孤立关系");
        }
        {
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();a.Until=b.Until=Year;
            w.ShowMoment(Gesture.Explore,a,b);
            check(w.BeginTalk(a,b,Month)&&!w.TryMoment(a,out _)&&!w.TryMoment(b,out _),
                "双人论道抢占短动作");
            var copy=Round(w);
            w.Advance(2*Month);copy.Advance(2*Month);
            check(Storage.Hash(w)==Storage.Hash(copy),"论道取代短动作后继续推演可复现");
        }
        CheckMomentEvents(rules,check);
    }
}

public sealed partial class World {
    internal static void CheckMomentEvents(Rules rules,Action<bool,string> check){
        World New()=>new(72190,0,rules,new(rules.Default){
            ["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,["copyTurns"]=0,["risk"]=0,
            ["consent"]=100,["consentChild"]=100
        }){Tick=1};
        static bool Acting(World w,Actor lead,Actor peer,Gesture kind)=>
            w.TryMoment(lead,out var m)&&m.Kind==kind&&m.Lead==lead.Id&&m.Peer==peer.Id&&
            w.TryMoment(peer,out var other)&&m==other;
        {
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            check(w.Apprentice(a,b,true)&&Acting(w,b,a,Gesture.Apprentice),"拜师由弟子行礼");
            check(w.SeedHistoricalArt(a)&&w.BeginLesson(a,b,a.Arts[0])&&!w.TryMoment(a,out _),
                "立即传法时由持续授业接手");
            w.CompleteLesson(a);
            check(Acting(w,b,a,Gesture.Learned)&&b.Arts.Contains(a.Arts[0]),"传法完成才有谢师礼");
        }
        {
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            b.Act=Heal;b.Until=w.Tick+Year;
            w.Tend(a,b);
            check(Acting(w,a,b,Gesture.Tend)&&a.Moment.Duration==Month&&b.Mind.Tended&&
                a.Until==w.Tick+Month&&b.Until<w.Tick+Year,"疗伤动作随救护持续，保持原有疗效和工期");
        }
        {
            var w=New();var a=w.SpawnOnLand(0,new BirthPlan{Woman=false});
            var b=w.SpawnOnLand(0,new BirthPlan{Woman=true});
            a.Links[b.Id]=new(){Like=100,Trust=100};b.Links[a.Id]=new(){Like=100,Trust=100};
            a.PreviouslyMet(b);a.Beloved=b.Id;b.Beloved=a.Id;
            var f=new MindFrame{Choice=Court,CompanionId=b.Id};
            var decline=Storage.Decode(Storage.Encode(w),rules);
            decline.Get(b.Id)!.Links[a.Id].Like=0;
            decline.ChooseFamily(decline.Get(a.Id)!,f);
            check(Acting(decline,decline.Get(a.Id)!,decline.Get(b.Id)!,Gesture.Decline),
                "未应允只演婉拒");
            w.ChooseFamily(a,f);
            check(Acting(w,a,b,Gesture.Couple)&&a.Moment.Duration==Month,"应允后双方结侣");
            a.Act=Rest;a.Until=b.Until=50*Year;
            w.Advance(w.NextChild(a.Family!)-w.Tick);
            w.ChooseFamily(a,new MindFrame{Choice=Raise,CompanionId=b.Id});
            check(Acting(w,a,b,Gesture.Newborn)&&w.People.Count(p=>p.Child)==1,"新生儿出生后由双亲共同照看");
        }
        {
            var w=New();var a=w.SpawnOnLand(0,new BirthPlan{Roots=7});var b=w.SpawnOnLand(0,new BirthPlan{Roots=3});
            a.Links[b.Id]=new(){Like=100,Trust=100};b.Links[a.Id]=new(){Like=100,Trust=100};
            a.PreviouslyMet(b);a.End=w.Tick+2*Year;a.Until=b.Until=Year;
            a.Bag.Pills=2;b.Bag.Pills=1;
            w.ConsiderPassingPills(a);
            check(Acting(w,a,b,Gesture.Pills)&&a.Bag.Pills==0&&b.Bag.Pills==3,
                "真实临终赠丹后才出现交接");
        }
        {
            var w=New();var a=w.SpawnOnLand(0,new BirthPlan{Type=14,Goal=2,NatureIds=[HeartId("慷慨")]});
            var b=w.SpawnOnLand(0,new BirthPlan{Type=8,Goal=2,NatureIds=[HeartId("质朴")]});
            a.Links[b.Id]=new(){Like=72,Trust=35};b.Links[a.Id]=new(){Like=72,Trust=35};
            a.PreviouslyMet(b);a.Bag.AddPaper(Design.Ward,0,3,20);w.RefreshOffers(a);
            check(w.FinishGiftVisit(a,b)&&Acting(w,a,b,Gesture.Gift)&&!w.FinishGiftVisit(a,b),
                "当面赠礼只结算一次");
        }
        {
            var w=New();var a=w.SpawnOnLand(0,new BirthPlan{Roots=3});var b=w.SpawnOnLand(0,new BirthPlan{Roots=3});
            w.StockTestPills(a,9);b.Stones=5000;
            check(w.SeekGoods(b,Exchange.Pill)&&Acting(w,a,b,Gesture.Trade)&&a.Shop.Sales==1&&b.Shop.Bought==1,
                "仅真实本地成交才由卖家向买家递货");
        }
        foreach(bool local in new[]{false,true}){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand(local?0:1);
            var d=new Dispute{Target=b.Id,Cause=Offense.Absence};a.Ties=new(){Cases=[d]};
            w.ResolveDispute(a,d,Reconcile);
            check(d.State==Response.Forgiven&&Acting(w,a,b,Gesture.Reconcile)==local,
                local?"当面言和双方回应":"异地放下旧怨不隔空行礼");
        }
        foreach(bool local in new[]{false,true}){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand(local?0:1);
            var d=new Dispute{Target=b.Id,Cause=Offense.Absence};a.Ties=new(){Cases=[d]};
            w.ResolveDispute(a,d,Revenge);
            check(Acting(w,a,b,Gesture.Confront)==local&&
                b.History.Exists(h=>h.Tick==w.Tick&&h.Type==Deed.Redress&&h.Other==a.Id)==local,
                local?"当面追问和对方生平同时发生":"未见到本人不做质问动作");
        }
        foreach(bool stay in new[]{false,true}){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            var spar=w.Challenge(a,b,DuelMotive.Spar)??throw new Exception("未能开局切磋");
            if(stay){
                check(w.StayDuel(spar)!=null&&!w.TryMoment(a,out _)&&!w.TryMoment(b,out _),
                    "天道止戈不冒充正常切磋收场");
                continue;
            }
            bool early=false;
            while(a.Encounter!=null&&w.Tick<200){
                early|=w.TryMoment(a,out _)||w.TryMoment(b,out _);
                w.Advance(1);
            }
            check(!early&&a.Encounter==null&&b.Encounter==null&&Acting(w,a,b,Gesture.Spar)&&
                w.Duels[^1].Tick==a.Moment.Start&&a.Moment.Start==w.Tick,"切磋收招完成当刻双方才行礼");
            int duration=a.Moment.Duration;
            w.Advance(duration-1);bool final=Acting(w,a,b,Gesture.Spar);w.Advance(1);
            check(final&&a.Moment==default&&b.Moment==default,"收招礼同时结束");
        }
        foreach(bool last in new[]{false,true}){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            w.Apprentice(a,b,true);a.Until=b.Until=Year;w.Advance(32);
            w.Reunite(a,b,last,true);
            check(last?Acting(w,a,b,Gesture.Farewell):Acting(w,b,a,Gesture.Reunion),
                last?"诀别由师父嘱托":"普通归来由弟子拜见");
        }
        {
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();var maker=w.SpawnOnLand();
            w.SeedHistoricalArt(maker);w.Die(maker,"测试");w.Config["take"]=w.Config["jointInsight"]=0;
            w.Examine(a,b,w.Laws[0],Terms.Together);
            check(Acting(w,a,b,Gesture.Explore)&&w.Laws[0].Holders==0,"同探未得古法时不表演赠卷");
        }
        {
            const int size=96,c=48*size+48;
            var land=Enumerable.Repeat((byte)1,size*size).ToArray();
            var map=Region.Generate(315,0,size,size,pixels:land);
            var w=new World(418,0,rules,new(rules.Default){["disciples"]=0},[map]);
            var chief=w.SpawnAt(0,c);w.Promote(chief,true);chief.Stones=1000;
            if(!w.FoundSect(chief))throw new Exception("引荐测试未能开宗");
            var host=w.SpawnAt(0,c+7);var guest=w.SpawnAt(0,c+7);host.PreviouslyMet(guest);
            check(w.Admit(w.Leads(chief)!,host)&&w.FinishSectVisit(host,guest)&&
                Acting(w,host,guest,Gesture.Introduce),"引荐成功落籍才向新人示意");
            var water=new World(418,0,rules,new(rules.Default){["swordRange"]=20},[map]);
            var victim=water.SpawnAt(0,c);var pilot=water.SpawnAt(0,c+5);
            water.GiveSword(pilot);pilot.Until=Year;
            var lake=(byte[])land.Clone();
            foreach(var (l,r) in TerrainBrush.Rows(water.Maps[0],c,3))Array.Fill(lake,(byte)0,l,r-l+1);
            water.Reshape(0,lake);victim.Water!.Health=5000;
            // Keep the next ordinary decision beyond landfall in this fixture.
            victim.Until=Year;
            victim.Water.Help=[new(pilot.Id,water.Tick+1,pilot.Site)];water.Advance(1);
            var landing=victim.Rescue!.Land;
            water.Advance(landing-water.Tick-1);bool premature=water.TryMoment(victim,out _);
            water.Advance(1);
            check(!premature&&victim.Water==null&&Acting(water,pilot,victim,Gesture.Rescue),
                "真实同乘抵岸后才致意，不抢空中救援");
        }
    }
}
