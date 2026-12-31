using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class PopulationTests {
    public static void Run(Rules rules,Action<bool,string> check){
        int seed=Enumerable.Range(1,1000).First(s=>Female(s,1)!=Female(s,2));
        Region[] maps=[Region.Generate(seed,0,96,96),Region.Generate(seed,1,96,96)];
        var config=new Dictionary<string,double>(rules.Default){
            ["population"]=2,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["risk"]=0,["insight"]=0,
            ["mindPCourt"]=4,["mindPRaise"]=4,["consent"]=100,["consentChild"]=100,["adopt"]=0
        };
        var family=new World(seed,0,rules,config,maps,unlimitedPopulation:true);
        var home=family.Maps[0];
        int land=home.FindLand(home.Cells.Length/2);
        var a=family.SpawnAt(0,land);
        var b=family.SpawnAt(0,land);
        a.Links[b.Id]=new(){Like=90,Trust=80};b.Links[a.Id]=new(){Like=80,Trust=70};
        a.PreviouslyMet(b);a.Beloved=b.Id;b.Beloved=a.Id;
        a.Until=1;b.Until=Year*50;
        a.ReconsiderRoad=true;
        var capped=Storage.Decode(Storage.Encode(family),rules);
        capped.UnlimitedPopulation=false;
        capped.Advance(1);family.Advance(1);
        check(capped.Families.Count==0&&capped.FamilyFactor()==0&&a.Family?.Mate==b.Id&&family.FamilyFactor()==1,
            $"world cap blocks family growth by default and the switch permits courtship ({a.Why})");
        a.Act=b.Act=Rest;
        a.ReconsiderRoad=true;
        a.Until=family.NextChild(a.Family!);b.Until=Year*50;
        family.Advance(a.Until-family.Tick);
        check(family.People.Count==3&&family.People.Count(p=>p.Child)==1,"child born above the world cap");

        var migrants=new World(seed,1,rules,new(config){["visitors"]=4,["visitorLine"]=4},maps);
        void WaitForNewYear(){
            foreach(var p in migrants.People)p.Until=migrants.Tick+Year*2;
            migrants.Advance(Year);
        }
        WaitForNewYear();
        check(migrants.People.Count==2&&migrants.Visitors==1,"default cap applies across maps and limits arrivals");
        migrants.UnlimitedPopulation=true;
        WaitForNewYear();
        check(migrants.People.Count==4&&migrants.Visitors==3,"removing the cap permits arrivals up to their migration target");
        WaitForNewYear();
        check(migrants.People.Count==4&&migrants.Visitors==3,
            $"migration target still applies above the former cap ({migrants.People.Count} residents, {migrants.Visitors} arrivals)");
        migrants.UnlimitedPopulation=false;
        var restored=Storage.Decode(Storage.Encode(migrants),rules);
        check(!restored.UnlimitedPopulation&&restored.PopulationFull&&restored.People.Count==4,
            "restoring the cap keeps all existing residents after saving");
        try{
            restored.SpawnAt(1,maps[1].FindLand(0));
            check(false,"world cap should block further placement across maps");
        }catch(InvalidOperationException){
            check(restored.People.Count==4,"restored world cap blocks placement on another map");
        }
    }
}
