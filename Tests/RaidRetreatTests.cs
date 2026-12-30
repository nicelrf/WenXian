using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    static void CheckRaidRetreat(Func<int,int,World> sample,Rules rules,Action<bool,string> check){
        const int mid=32*64+32;
        World Clone(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static Actor Thief(World w)=>w.Get(1)!;
        static Actor Mark(World w)=>w.Get(5)!;
        static void Finish(World w){
            int left=800;
            while(w.ActiveDuels.Count>0&&--left>0)w.Advance(1);
            if(left==0)throw new Exception("撤离后仍未结算");
        }
        World Open(int seed,bool solo=false){
            var w=sample(seed,0);var mark=Mark(w);
            w.Config["raidKill"]=0;
            foreach(var p in w.People.Take(4))p.Site=mark.Site;
            if(solo){
                if(w.Fight(Thief(w),mark,DuelMotive.Wealth,false)==null)throw new Exception("未开战");
            }else w.BeginRaid(w.People.Take(4).ToList(),mark,w.CovetedPrize(Thief(w),mark)!);
            return w;
        }
        Actor AidAt(World w,int offset){
            var p=w.SpawnAt(0,mid+offset);
            p.Until=w.Tick+2*Year;p.Stones=100;
            p.Bag.AddPaper(Design.Fire,0,2,25);w.RefreshOffers(p);
            p.PreviouslyMet(Mark(w));w.Link(p,Mark(w)).Like=w.Link(Mark(w),p).Like=82;
            w.Attune(p,Aid,1);
            return p;
        }

        int[] spots=[1,2,3,-1,-2,-3,64,128,192,-64,-128,-192,65,63,-65,-63];
        // An unopposed withdrawal stops the other side's footwork and casts.
        foreach(bool thiefRuns in new[]{true,false}){
            var solo=Open(423,true);var f=Thief(solo).Encounter!.Live!;
            var leaving=thiefRuns?f.A:f.B;var opponent=thiefRuns?f.B:f.A;
            leaving.Withdrawing=true;
            var start=(opponent.X,opponent.Y,opponent.Casts);
            solo.Advance(4);
            check(leaving.Steps>0&&start==(opponent.X,opponent.Y,opponent.Casts),
                "单人劫财，"+(thiefRuns?"劫匪撤，宝主":"宝主撤，劫匪")+"不跟跑也不再起招");
        }
        var mixed=Open(423);
        var away=mixed.Get(2)!.Encounter!.Live!.A;
        away.Withdrawing=true;away.X=Mark(mixed).Encounter!.Live!.A.X-205;
        var owner=Mark(mixed);
        owner.Encounter!.Live!.A.Cast=new(){Start=mixed.Tick,Release=mixed.Tick+3,End=mixed.Tick+6,
            Kind=CastKind.Bolt,FromX=owner.X,FromY=owner.Y,X=owner.X,Y=owner.Y,AimX=away.X,AimY=away.Y,
            Radius=8,AimedAt=2,Blow=new("火球符","",0,false)};
        mixed.Advance(1);
        var departed=mixed.Get(2)!.Encounter!;
        check(departed.Unit!.Disengaged&&owner.Encounter!.Second!=2&&owner.Encounter.Live!.A.Cast?.AimedAt!=2,
            "一名劫匪撤走，宝主停下对他的蓄力并转向留下的劫匪");
        var reload=Clone(mixed);
        Finish(mixed);Finish(reload);
        check(departed.Unit.Out&&departed.Unit.Disengaged&&away.Casts==0&&Storage.Hash(mixed)==Storage.Hash(reload),
            "已经离场的劫匪不会重返交手，存读续推一致");

        var escort=Open(425);var aidRunner=AidAt(escort,1);
        escort.Advance(1);
        var rescue=aidRunner.Encounter!.Live!.A;
        rescue.Withdrawing=true;
        escort.Advance(1);
        check(escort.People.Take(4).All(p=>p.Encounter!.Second==Mark(escort).Id&&
            p.Encounter.Live!.A.Cast?.AimedAt!=aidRunner.Id),"援手撤走，劫匪只与留下的宝主交手");
        Mark(escort).Encounter!.Live!.A.Withdrawing=true;
        var idle=escort.People.Take(4).Select(p=>p.Encounter!.Live!.A).ToArray();
        var still=idle.Select(b=>(b.X,b.Y,b.Casts)).ToArray();
        escort.Advance(1);
        check(idle.Select(b=>(b.X,b.Y,b.Casts)).SequenceEqual(still),
            "宝主和援手同时撤退，四名劫匪都停下且不再起招");

        int quiet=0,fled=0,hit=0,stopped=0,full=0;
        bool split=false;
        for(int seed=423;seed<=427;seed++){
            foreach(bool aid in new[]{false,true}){
                var w=Open(seed);
                var views=w.People.Take(4).Select(p=>p.Encounter!).ToArray();
                w.Advance(4);
                if(aid)foreach(int offset in spots)AidAt(w,offset);
                var first=new Dictionary<int,double>();
                while(w.ActiveDuels.Count>0&&w.Tick<400){
                    w.Advance(1);
                    foreach(var d in views){
                        if(!d.Live!.A.Withdrawing||d.Unit!.Out)continue;
                        first.TryAdd(d.First,d.Unit.Loss);
                    }
                    if(!aid)continue;
                    if(first.Count>0&&views.Any(d=>!d.Live!.A.Withdrawing&&!d.Unit!.Out))split=true;
                }
                if(!aid){quiet+=first.Count;continue;}
                fled+=first.Count;
                full+=first.Values.Count(v=>v==0);
                hit+=views.Count(d=>first.TryGetValue(d.First,out var loss)&&d.Unit!.Loss>loss);
                stopped+=views.Count(d=>first.ContainsKey(d.First)&&d.Unit!.Fleeing);
                check(w.Tick<views[0].Live!.Deadline&&w.Raids==1&&w.RaidDefenders==16&&w.Duels.Single().Property==""&&
                    w.People.All(p=>p.Encounter==null&&p.Stones==100)&&Storage.Hash(w)==Storage.Hash(Clone(w)),
                    $"突援 {seed}，十六人均赶到，退走者不分赃，人员和财物一致");
            }
        }
        check(fled>quiet&&full>0&&split,$"五场各四人，无援时 {quiet} 人主动撤，十六人来援后 {fled} 人主动撤，其中 {full} 人尚未受伤，各自决定去留");
        check(hit>0&&stopped==0,$"全体劫匪撤走就收场，{hit} 人在途中仍受伤，{stopped} 人气血耗尽");

        // Reproduce an ongoing retreat with the very same bodies, clocks
        // and ammunition. Count new attacks, not shots already in the air.
        int responses=0,followUps=0;
        foreach(int seed in new[]{421,425,426,427,437,491}){
            var b=Open(seed);
            var mark=Mark(b);
            var runner=mark.Encounter!.Live!.A;
            for(int i=0;i<14&&!runner.Withdrawing;i++)b.Advance(1);
            if(!runner.Withdrawing||mark.Encounter?.Unit?.Out!=false)throw new Exception("宝主未能起逃 "+seed);
            int shots=runner.Casts;
            var allies=spots.Select(offset=>AidAt(b,offset)).ToArray();
            b.Advance(1);
            check(allies.Any(p=>p.Encounter?.Unit is {Red:false})&&runner.Withdrawing,
                $"宝主先逃，亲友在撤离途中开始到场，种子 {seed}");
            var copy=Clone(b);
            long deadline=mark.Encounter!.Live!.Deadline;
            for(int i=0;i<6&&runner.Withdrawing;i++)b.Advance(1);
            if(!runner.Withdrawing&&mark.Encounter is {Unit.Out:false,Live:{} fight}&&
                fight.A==runner&&fight.Deadline==deadline)responses++;
            Finish(b);
            if(runner.Casts>shots)followUps++;
            Finish(copy);
            check(b.Raids==1&&b.RaidDefenders==16&&b.Duels.Single().Property==""&&
                mark.History.Count(h=>h.Type==Deed.Duel&&h.Text.Contains("回身反击"))==1&&
                Storage.Hash(b)==Storage.Hash(copy)&&Storage.Hash(b)==Storage.Hash(Clone(b)),
                $"种子 {seed}，宝主回身后另出 {runner.Casts-shots} 招，撤离途中读档续推一致");
        }
        check(responses==6&&followUps>0&&followUps<6,$"六名宝主都回头，{followUps} 人有时间出招，其余人在对方撤走时收手");

        // A strong robber first drives the owner away in single combat.
        // The first rescuer is also overmatched. Later arrivals turn it.
        void Strengthen(World w,Actor p,int steps,Discipline path=Discipline.Body){
            w.PlanPath(p,path);
            for(int i=0;i<steps;i++)w.Promote(p,true);
            p.Bag.AddPaper(Design.Fire,steps,3,35);w.RefreshOffers(p);
        }
        var ambush=Open(423,true);
        ambush.Config["duelForce"]=1;
        Strengthen(ambush,Thief(ambush),1);
        var pair=Thief(ambush).Encounter!.Live!;
        pair.A.Ready=ambush.Tick+35;
        ambush.Advance(5);
        check(pair.B.Withdrawing&&Mark(ambush).Encounter!.Unit==null,"单人拦劫时宝主先逃");
        // Change one side's strength in a copy to isolate the one-on-one path.
        var single=Clone(ambush);
        var caster=Mark(single);
        var singleBody=caster.Encounter!.Live!.B;
        Strengthen(single,caster,2,Discipline.Spell);
        var spent=Clone(single);
        var empty=Mark(spent);
        empty.Spirit=0;empty.Bag.Papers.Clear();empty.Bag.Gear.Clear();spent.RefreshOffers(empty);
        var emptyBody=empty.Encounter!.Live!.B;
        int beforeCasts=singleBody.Casts;
        single.Advance(5);spent.Advance(5);
        check(!singleBody.Withdrawing&&singleBody.Ready>single.Tick&&singleBody.Casts==beforeCasts,
            "折返后仍需等原招式冷却");
        single.Advance(8);spent.Advance(8);
        check(!singleBody.Withdrawing&&singleBody.Casts>beforeCasts,"单人劫案仍在交手，战力逆转后宝主能折返出招");
        check(emptyBody.Withdrawing&&emptyBody.Casts==beforeCasts&&spent.PreviewStrike(empty).Power==0,
            "同一法修耗尽灵力且没有备用招式时继续撤退");

        var firstFriend=AidAt(ambush,1);
        firstFriend.Values[3]=firstFriend.Values[5]=100;firstFriend.Values[2]=0;
        ambush.Advance(6);
        var friendFight=firstFriend.Encounter!.Live!.A;
        check(pair.B==Mark(ambush).Encounter!.Live!.A&&pair.B.Withdrawing&&friendFight.Withdrawing,
            "援手不足，两人都在逃，单人转多人时不清空撤退状态");
        int oldCasts=friendFight.Casts;
        var later=AidAt(ambush,0);Strengthen(ambush,later,1,Discipline.Spell);
        for(int i=0;i<5&&later.Encounter==null;i++)ambush.Advance(1);
        check(later.Encounter?.Unit is {Red:false,Out:false},"第二位援手看到仍在进行的劫案");
        later.Encounter!.Live!.A.Ready=ambush.Tick+35;
        var beforeTurn=Clone(ambush);
        ambush.Advance(12);
        check(!pair.B.Withdrawing&&!friendFight.Withdrawing&&friendFight.Casts>oldCasts,
            "更强的援手到场，先前撤走的援手和宝主回身反击，援手实际出招");
        Finish(ambush);Finish(beforeTurn);
        check(ambush.Raids==1&&ambush.RaidDefenders==2&&ambush.RaidHelpers==0&&
            Storage.Hash(ambush)==Storage.Hash(beforeTurn)&&Storage.Hash(ambush)==Storage.Hash(Clone(ambush)),
            "两批增援、两人折返，按原来的单人劫案结算一次");

        // The strongest defender is hit by an already released area attack.
        // A retreating robber can rejoin without new allies appearing.
        var reversal=Open(423);
        var robber=reversal.Get(4)!;
        Strengthen(reversal,robber,1,Discipline.Spell);
        var guard=AidAt(reversal,3);
        Strengthen(reversal,guard,2);
        var otherGuard=AidAt(reversal,-1);Strengthen(reversal,otherGuard,1);
        Strengthen(reversal,Thief(reversal),1,Discipline.Spell);
        reversal.Config["evadeWill"]=0;
        foreach(var d in reversal.ActiveDuels)d.Live!.A.Ready=reversal.Tick+16;
        reversal.Advance(1);
        var guardBody=guard.Encounter!.Live!.A;
        guardBody.Ready=reversal.Tick+30;
        reversal.Advance(5);
        var robberBody=robber.Encounter!.Live!.A;
        check(robberBody.Withdrawing&&robber.Encounter.Unit!.Loss<1,"强援压阵，劫匪先撤");
        var source=reversal.Get(2)!.Encounter!.Live!.A;
        source.Cast=new(){Start=reversal.Tick-1,Release=reversal.Tick,End=reversal.Tick+1,Kind=CastKind.Ground,
            FromX=source.X,FromY=source.Y,X=source.X,Y=source.Y,AimX=guardBody.X,AimY=guardBody.Y,
            Radius=15,Power=1e12,AimedAt=guard.Id,Blow=new("焚天火雨","",0,false)};
        reversal.Advance(1);
        check(guard.Encounter!.Unit is {Out:true,Loss:1}&&robberBody.Withdrawing,
            "强援被在途招式击倒，劫匪仍在撤离途中");
        var midway=Clone(reversal);
        reversal.Advance(14);
        check(!robberBody.Withdrawing&&robberBody.Casts>0&&
            robber.History.Any(h=>h.Type==Deed.Duel&&h.Text.Contains("回身反击")),
            "劫匪看到强援倒下，回头继续夺宝");
        Finish(reversal);Finish(midway);
        check(reversal.Raids==1&&reversal.RaidHelpers==3&&reversal.RaidDefenders==2&&
            reversal.People.Sum(p=>p.Stones)==700&&Storage.Hash(reversal)==Storage.Hash(midway)&&
            Storage.Hash(reversal)==Storage.Hash(Clone(reversal)),
            "劫匪中途回头，原交锋续推一致，财物只结算一次");

        // Same person, strength, focus and wounds. Only their disposition changes.
        var trial=Open(423);
        var watcher=AidAt(trial,1);trial.Advance(1);
        Array.Fill(watcher.Values,50);
        bool Leaves(string heart){
            watcher.NatureIds=[HeartId(heart)];
            var body=new CombatBody();
            trial.ConsiderEscape(watcher.Encounter!,watcher,body,0,10,35,2,false,Mark(trial));
            return body.Withdrawing;
        }
        check(Leaves("忍让")&&!Leaves("忠义"),"同一援手处境不变，忍让时先走，忠义时继续掩护");
        bool Turns(string heart,double loss){
            watcher.NatureIds=[HeartId(heart)];
            var body=new CombatBody{Withdrawing=true};
            trial.ConsiderEscape(watcher.Encounter!,watcher,body,loss,10,10,1,false,Mark(trial));
            return !body.Withdrawing;
        }
        check(!Turns("忍让",0)&&Turns("忠义",0)&&!Turns("忠义",.9),
            "势均力敌时忍让者继续逃，忠义者回援，重伤时忠义者也会保命");
        var wavering=new CombatBody{Withdrawing=true};
        for(int i=0;i<20;i++)
            trial.ConsiderEscape(watcher.Encounter!,watcher,wavering,0,10,20+i%2,1,false,Mark(trial));
        check(wavering.Withdrawing,"微小波动不足以令撤退者折返");
        trial.ConsiderEscape(watcher.Encounter!,watcher,wavering,0,10,10,1,false,Mark(trial));
        bool returned=!wavering.Withdrawing;
        trial.ConsiderEscape(watcher.Encounter!,watcher,wavering,0,10,100,1,false,Mark(trial));
        check(returned&&wavering.Withdrawing,"折返后战况再次恶化，仍能再撤");

        var danger=Open(424);var raider=Thief(danger);
        var friend=AidAt(danger,1);
        danger.PlanPath(raider,Discipline.Body);danger.Promote(raider,true);danger.Promote(raider,true);
        raider.Bag.AddPaper(Design.Fire,2,3,35);danger.RefreshOffers(raider);
        danger.Config["duelForce"]=1;
        var ownerBody=Mark(danger).Encounter!.Live!.A;
        danger.Advance(1);var friendBody=friend.Encounter!.Live!.A;
        danger.Advance(10);
        check(friendBody.Withdrawing&&ownerBody.Withdrawing,"敌强我弱，宝主和赶来的援手各自选择撤离");
        var saved=Clone(danger);
        Finish(danger);Finish(saved);
        check(Storage.Hash(danger)==Storage.Hash(saved)&&Storage.Hash(danger)==Storage.Hash(Clone(danger)),
            "宝主和援手撤退途中存读、结算一致");

        foreach(bool aggressor in new[]{false,true}){
            var duel=Open(423,true);var a=Thief(duel);var b=Mark(duel);
            var strong=aggressor?b:a;
            duel.PlanPath(strong,Discipline.Body);duel.Promote(strong,true);duel.Promote(strong,true);
            strong.Bag.AddPaper(Design.Fire,2,3,35);duel.RefreshOffers(strong);
            duel.Config["duelForce"]=1;
            var both=a.Encounter!.Live!;
            // Leave a reaction window before the stronger actor's first hit.
            (aggressor?both.B:both.A).Ready=duel.Tick+16;
            duel.Advance(10);
            check((aggressor?both.A:both.B).Withdrawing&&!(aggressor?both.B:both.A).Withdrawing,
                $"单人拦劫时{(aggressor?"劫匪":"宝主")}先行逃跑，强者没有一同撤离（战力 {duel.RaidStrength(a):F1}/{duel.RaidStrength(b):F1}）");
            var copy=Clone(duel);
            Finish(duel);Finish(copy);
            check(duel.Duels.Single().Property==""&&Storage.Hash(duel)==Storage.Hash(copy)&&
                Storage.Hash(duel)==Storage.Hash(Clone(duel)),"单人撤离能存读和续推，脱身未交付财物");
        }
    }
}
