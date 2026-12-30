using WenXian.Sim;
using static WenXian.Sim.World;
static class RealmTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int size=64,c=32*size+32;
        byte[] grass=Enumerable.Repeat((byte)1,size*size).ToArray();
        var cfg=new Dictionary<string,double>(rules.Default){
            ["realmSize"]=2,["realmRisk"]=0,["realmStone"]=100,["visitors"]=0,["findWear"]=0,["risk"]=0
        };
        World Make(int seed=418)=>new(seed,0,rules,cfg,[Region.Generate(58,0,size,size,pixels:grass)]);
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,int steps,string label){
            var read=Read(w);
            check(Storage.Hash(w)==Storage.Hash(read),"realm save "+label);
            w.Advance(steps);read.Advance(steps);
            check(Storage.Hash(w)==Storage.Hash(read),"realm replay "+label);
        }
        bool Bad(World w){
            try{Read(w);return false;}catch(InvalidDataException){return true;}
        }
        Actor Person(World w,int rank=0,int cell=c,int roots=1){
            var p=w.SpawnAt(0,cell,new BirthPlan{Roots=roots});
            while(p.Rank<rank)w.Promote(p,true);
            p.Until=20*Month;
            return p;
        }
        void TestEstates(){
            // A pickup can leave a hole in the runtime's dictionary representation.
            // The next death must serialize identically with and without a reload.
            var w=Make();var a=Person(w);var b=Person(w,0,c+1);var extra=Person(w,0,c+2);
            var collector=Person(w);
            w.Die(a,"遗物顺序甲");w.Die(b,"遗物顺序乙");
            check(w.TakeEstate(collector,w.FindEstate(collector)!)&&w.Estates.Count==1,"collect only the first estate");
            var replay=Read(w);
            w.Die(extra,"遗物顺序丙");replay.Die(replay.Get(extra.Id)!,"遗物顺序丙");
            check(Storage.Hash(w)==Storage.Hash(replay),"stable estate order after pickup, reload and a new death");
        }
        TestEstates();
        if(!SecretRealmsEnabled){
            var field=Make();
            var keeper=Person(field);
            Person(field,0,c+7);
            string before=Storage.Hash(field);
            check(!field.OpenRealmNear(keeper,0,false)&&!field.OpenRealmAt(keeper.Site,0,true)&&
                !field.SeekRealm(keeper)&&Storage.Hash(field)==before,"both manual openings and travel disabled without side effects");
            field.Config["realmYears"]=1;
            Replay(field,2*Year,"two years at minimum interval");
            check(field.Realm==null&&field.RealmNumber==0&&field.LastNaturalRealm==-1&&
                field.Annals.All(e=>e.Kind!="秘境")&&field.People.All(p=>!p.InRealm),"no automatic gates, notices or trials");

            // A valid current-format save made while the feature was active.
            field=Make();keeper=Person(field);var traveller=Person(field,0,c+7);
            check(field.Send(traveller,keeper.Site,true)&&traveller.Moving,"set up an unfinished approach");
            keeper.Act=Work.Rest;keeper.InRealm=true;keeper.Until=3*Month;
            field.Realm=new SecretRealm{Number=++field.RealmNumber,Name="流云心塔",Guided=true,
                Site=keeper.Site,Limit=2,Months=6,Seen=[keeper.Id,traveller.Id],Considered=[keeper.Id,traveller.Id],
                Travellers=[traveller.Id],Trials={{keeper.Id,new Trial{Person=keeper.Id}}}};
            var loaded=Read(field);
            var back=loaded.Get(keeper.Id)!;
            check(loaded.Realm==null&&!back.InRealm&&!back.BusyField&&loaded.Local[back.Site].Contains(back)&&
                !loaded.Maps[0].OccupiedPlots.Contains(c)&&loaded.Get(traveller.Id)!.Moving&&
                back.Xp==keeper.Xp&&back.History.Count==keeper.History.Count&&loaded.RealmRecords.Single().Completed==0,
                "remove a saved gate, free its plot and visitors without rewards or a failed trial");
            Replay(loaded,Year,"after retiring a saved gate");
            check(loaded.Realm==null&&loaded.RealmNumber==1&&loaded.People.All(p=>!p.InRealm)&&
                loaded.RealmRecords.Count==1&&loaded.Annals.All(e=>e.Kind!="秘境"),"retired gates stay closed");
            return;
        }

        var w=Make();w.Advance(Year);
        check(w.Realm==null&&w.RealmNumber==0,"no natural gate in an uninhabited world");
        var low=Person(w);w.Advance(Month);
        check(w.Realm is {Tier:0,Guided:false} natural&&natural.Seen.Contains(low.Id),"first opening within perception");
        check(w.SeekRealm(low)&&low.Moving&&!low.InRealm&&w.Realm!.Trials.Count==0,"travel is real, no seat reserved");
        Replay(w,2*Month,"en route");
        check(w.Realm!.Trials.TryGetValue(low.Id,out var arrived)&&arrived.Entered>w.Realm.Formed&&low.InRealm,"arrive before entering");
        Replay(w,7*Month,"entry to close");
        check(w.Realm==null&&w.RealmRecords.Single().Completed==1,"gate closes on time");

        w=Make();var caller=Person(w,1);var friend=Person(w,0,c+19);
        caller.Links.Add(friend.Id,new(){Like=80});friend.Links.Add(caller.Id,new(){Like=80});
        w.OpenRealmAt(caller.Site,0,false);
        check(!w.Realm!.Seen.Contains(friend.Id)&&w.Realm.Letters.ContainsKey(friend.Id),"a distant friend must wait for the letter");
        Replay(w,Month,"realm letter in transit");
        check(w.Realm.Seen.Contains(friend.Id)&&!friend.InRealm&&friend.Site!=caller.Site,"receiving news never teleports the recipient");
        var hidden=Person(w,1);hidden.Hidden=true;caller.Hidden=true;
        w.Detect(caller,hidden);w.Detect(hidden,caller);w.Advance(1);
        check(caller.Pierced.ContainsKey(hidden.Id)&&hidden.Pierced.ContainsKey(caller.Id),"mutual concealed contact before admission");
        check(w.SeekRealm(hidden)&&!caller.Pierced.ContainsKey(hidden.Id)&&hidden.Pierced.Count==0,"portal breaks both lines of sight at a fixed coordinate");
        Replay(w,4*Month,"stationary observer and entry");

        w=Make();low=Person(w);var a=Person(w,2);var b=Person(w,3,c,15);var extra=Person(w,2);
        check(w.OpenRealmAt(a.Site,2,true)&&!w.OpenRealmAt(a.Site,0,true)&&!w.SeekRealm(low),"tier gate and no duplicate gate");
        check(w.SeekRealm(a)&&w.SeekRealm(b)&&!w.SeekRealm(extra)&&!w.SeekRealm(b)&&!World.OpenShop(a)&&!w.Send(a,w.Locate(0,c+1),false),"limited trial slots and busy state");
        cfg["realmRisk"]=100;cfg["realmStone"]=0;w.Apply(rules,cfg);
        w.Advance(Month+5);
        check(w.Realm!.Trials[a.Id].Passed==1&&w.Realm.Risk==0&&w.Realm.StoneRate==100,"rules fixed when gate opens");
        check(w.WithdrawTrial(b)&&!w.SeekRealm(b)&&!w.SeekRealm(extra),"voluntary exit consumes seat");
        Replay(w,2*Month-5,"two gates and treasure");
        long stone=a.Bag.SkyStones!.Single();
        check(!a.InRealm&&a.Bag.AttireItems!.Single().Source==WearSource.Realm&&stone==1&&b.Bag.SkyStones==null,"one item and one numbered gem on completion");
        check(w.GiveStone(a,b,stone)&&!w.GiveStone(a,extra,stone)&&!w.MendRoot(b,1)&&w.MendRoot(b,16)&&!w.MendRoot(b,16)&&b.Roots==31,"gift and mend consume exactly once");
        var bad=Read(w);
        bad.Get(a.Id)!.Bag.SkyStones!.Add(stone);
        check(Bad(bad),"reject spent stone in inventory");
        bad=Read(w);bad.Get(a.Id)!.InRealm=true;
        check(Bad(bad),"reject actor still inside a settled trial");
        Replay(w,Month,"after mending");

        w=Make();a=Person(w);
        check(w.OpenRealmAt(a.Site,0,false)&&w.SeekRealm(a),"enter heart tower");
        w.Advance(Month);
        check(w.Realm!.Trials[a.Id].Result==TrialResult.Hurt&&a.Act==Work.Heal&&!a.InRealm&&a.Xp==0,"failed trial enters actual healing");
        cfg["realmRisk"]=0;cfg["realmStone"]=100;
        w=Make();a=Person(w);b=Person(w);
        check(w.OpenRealmAt(a.Site,0,false)&&w.SeekRealm(a)&&w.SeekRealm(b),"tower allows multiple actors");
        w.Advance(Month);
        double gain=a.Xp;
        check(gain>0&&w.WithdrawTrial(a)&&a.Xp==gain,"keep earned cultivation after early exit");
        w.Die(b,"秘境测试");
        check(w.Realm!.Trials[b.Id].Result==TrialResult.Lost&&!b.InRealm,"death releases presence without paying");
        Replay(w,Month,"death inside");

        w=Make();a=Person(w,2);
        w.OpenRealmAt(a.Site,2,true);w.SeekRealm(a);w.Advance(3*Month);
        w.Die(a,"遗物实测");b=Person(w,3,c,15);
        var drop=w.FindEstate(b)!;
        check(w.TakeEstate(b,drop)&&!w.TakeEstate(b,drop)&&b.Bag.SkyStones!.Single()==1&&b.Bag.AttireItems!.Single().Id==1,"loot transfers unique reward and gem");
        b.Xp=w.Need(b);Replay(w,Month,"full nascent soul");
        check(b.Roots==31&&b.Bag.SkyStones!.Count==0,"autonomous mending at full experience");
        w=Make();a=Person(w,2);
        w.OpenRealmAt(a.Site,2,true);w.SeekRealm(a);w.Advance(3*Month);w.Die(a,"沉没实测");
        var flood=(byte[])grass.Clone();flood[c]=0;w.Reshape(0,flood);
        check(w.Realm==null&&w.SunkenWear.Single()==1&&w.SunkenStones.Single()==1&&w.Estates.Count==0,"submerged gate and retired property IDs");
        Replay(w,Month,"sunken rewards");
        w=Make();a=Person(w);w.OpenRealmAt(a.Site,0,true);w.SeekRealm(a);w.Reshape(0,flood);
        check(w.Realm==null&&!a.InRealm&&a.Water!=null&&a.Bag.AttireItems==null,"flood disrupts unclaimed trial before rescue");
        Replay(w,Month,"flooded trial");
    }
}
