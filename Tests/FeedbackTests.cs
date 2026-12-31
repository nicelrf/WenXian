using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class FeedbackTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(714,0,rules,new(rules.Default){["risk"]=0,["insight"]=0},
            [Region.Generate(714,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray())]);
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        MindFrame Read(World w,Actor p){var f=new MindFrame();w.Observe(p,f);return f;}
        void Only(World w,Actor a,Work k){a.ReconsiderRoad=true;foreach(var j in Mind.Nodes)if(j!=Heal)w.Attune(a,j,j==k?0:2);}
        var w=New();var a=w.SpawnOnLand();Only(w,a,Talk);
        for(int i=0;i<5;i++){a.ReconsiderRoad=true;w.Advance(Month);}
        check(a.Act==Rest&&a.Mind.Practice[(int)Talk]==0&&Read(w,a).Block(Talk)==Inhibit.NoPartner,
            "solitary actor never invents a talk or earns experience");
        var b=w.SpawnOnLand();b.Until=5000;a.ReconsiderRoad=true;w.Advance(Month);
        check(a.Act==Talk&&a.Focus==b.Id,"conversation has a named local peer");
        check(w.Send(b,w.Locate(0,48*96+58),false),"partner leaves for a connected location");a.ReconsiderRoad=true;w.Advance(a.Until-w.Tick);
        check(a.Act==Rest&&a.Mind.Practice[(int)Talk]==0&&a.Mind.Again[(int)Talk]>w.Tick&&a.Mind.Ready[(int)Talk]==0,
            "departed peer cancels credit and triggers backoff");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand(1);a.Friend=b.Id;b.PreviouslyMet(a);b.Until=10000;Only(w,a,Visit);w.Advance(Month);
        check(a.Act==Visit&&a.Moving,"out-of-range or muted appointment keeps ordinary visits");
        var copy=Round(w);w.Advance(a.Until-w.Tick);copy.Advance(w.Tick-copy.Tick);
        check(a.Affinity(b.Id)>0&&b.Affinity(a.Id)>0&&a.Links[b.Id].Trust>0&&b.Links[a.Id].Trust>0&&
            a.Mind.Practice[(int)Visit]==1&&a.Voice!.Text.Contains(b.Name)&&b.Voice!.Text.Contains(a.Name)&&
            Storage.Hash(w)==Storage.Hash(copy),"visit changes both bonds, voices, practice and survives reload");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand(1);a.Friend=b.Id;b.PreviouslyMet(a);b.Until=10000;Only(w,a,Visit);w.Advance(Month);
        check(w.Send(b,w.Locate(0,48*96+72),false),"friend leaves the previous meeting place");w.Advance(a.Until-w.Tick);
        check(a.Mind.Practice[(int)Visit]==0&&a.Mind.Again[(int)Visit]>w.Tick&&a.Voice!.Text.Contains(b.Name)&&
            !a.Voice!.Text.Contains("前路不通")&&a.Voice!.Text!=a.Why+"。","missed visit identifies the friend and never reports a road failure");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand(1);a.Friend=b.Id;b.PreviouslyMet(a);b.Act=Heal;b.Until=2;
        check(Read(w,a).Block(Aid)==Inhibit.NoPatient,"ignore a wound that will heal before first arrival");
        b.Until=5000;var hash=Storage.Hash(w);
        check(!Read(w,a).Available(Aid)&&Storage.Hash(w)==hash,"remote wound is unknown until message delivery");
        w=New();a=w.SpawnOnLand();w.SeedHistoricalArt(a);Only(w,a,Seek);w.Advance(Month);
        check(a.Act==Seek&&a.Moving,"seek beyond current settlement");
        copy=Round(w);w.Advance(a.Until-w.Tick);
        check(a.Pupils.Count==0&&a.Mind.Practice[(int)Seek]==0&&a.Mind.Again[(int)Seek]>w.Tick&&
            a.Mind.Ready[(int)Seek]==0,"reaching an empty town is not a successful apprenticeship");
        w.Attune(a,Meditate,0);
        w.Advance(a.Mind.Again[(int)Seek]-w.Tick);
        check(Read(w,a).Reluctance[(int)Seek]>0,"recent failure reduces inclination after timer ends");
        a=copy.Get(a.Id)!;b=copy.Spawn(a.Target);b.Until=10000;b.Type=a.Type;
        copy.Apply(rules,new(copy.Config){["accept"]=100});
        copy.Advance(a.Until-copy.Tick);
        check(b.Teacher==a.Id&&a.Pupils.Contains(b.Id)&&a.Mind.Practice[(int)Seek]==1&&
            a.Mind.Ready[(int)Seek]>copy.Tick,"recruit after arrival earns exactly one successful search");
        w=New();a=w.SpawnOnLand();Only(w,a,Meditate);
        w.Advance(Month);
        for(int i=0;i<2;i++){a.ReconsiderRoad=true;w.Advance(w.I("rest")*Month);}
        var calm=Read(w,a);
        check(a.Act==Meditate&&calm.Reluctance[(int)Meditate]>0&&a.Mind.Sitting==2&&
            Round(w).Get(a.Id)!.Mind.Sitting==2,"repetition softens preference but preserves sole option and save");
        w.Attune(a,Meditate,1);
        check(Read(w,a).Reluctance[(int)Meditate]==0,"personal meditation boost respects intentional seclusion");
        var m=Region.Generate(44,0,64,64);
        w=new World(44,0,rules,maps:[m,Region.Generate(44,1,64,64)]);
        a=w.SpawnOnLand();a.Home=w.LandSpot(1);a.Journey=1;
        check(Read(w,a).Block(Work.Return)==Inhibit.Road&&!w.AddGate(0,a.Home),"return blocked without direct flight");
        w.Promote(a,true);w.Promote(a,true);
        check(Read(w,a).Available(Work.Return),"home path reopens immediately after core formation");
    }
}
