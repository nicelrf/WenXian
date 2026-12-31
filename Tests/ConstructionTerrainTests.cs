using WenXian.Sim;
using static WenXian.Sim.World;

// Fixed sites from the visual court surveys. Keep the full building and
// travel simulation active, including on the twelve imported narrow maps.
internal static class ConstructionTerrainTests {
    static readonly (int mapSeed,int worldSeed,int centre)[] sites=[
        (870013,900044,1095),(870110,901026,1497),(870205,902000,1083),
        (870305,903083,1497),(870400,904000,1491),(870514,905045,1081),
        (870615,906024,1511),(870708,907017,1273),(870809,908027,2035),
        (870900,909021,1891),(871001,910004,1861),(871118,911042,3383),
        (871213,912064,6479),(871310,913040,6065),(871407,914058,2061),
        (871502,915012,2243),(871601,916005,3781),(871700,917037,4935),
        (871817,918029,4345),(871908,919007,6459),(872009,920011,2827),
        (872100,921017,3221),(872201,922003,7023),(872317,923015,5549),
        (872414,924037,1139),(872509,925031,7617),(872606,926048,4569),
        (872703,927003,5883),(872801,928062,2661),(872900,929026,8049),
        (873010,930014,1265),(873113,931006,6123),(873204,932002,5747),
        (873305,933003,3039),(873400,934014,4161),(873501,935001,7795),
        (873614,936062,1077),(873709,937008,7805),(873808,938063,5313),
        (873903,939000,7827),(874000,940102,2989),(874119,941016,1301),
        (874212,942049,3401),(874313,943011,1099),(874404,944022,2857),
        (874505,945037,4193),(874600,946005,3795),(874701,947001,5743),
        (874813,948004,4656),(874913,949009,4656),(875007,950017,4656),
        (875102,951163,4656),(875200,952077,4656),(875301,953015,4656),
        (875417,954000,4656),(875508,955015,4656),(875609,956069,4656),
        (875700,957003,4656),(875801,958001,4656),(875900,959029,4656),
    ];
    static Region Land(int i,int seed){
        int profile=i/6,family=i%6;
        byte[]? pixels=null;
        if(profile>=8){
            pixels=new byte[96*96];
            for(int k=0;k<pixels.Length;k++){
                int a=k%96-48,b=k/96-48;
                for(int j=0;j<family%4;j++)(a,b)=(b,-a);
                bool land=profile==8?family switch{
                    0 or 1=>Math.Abs(a)<=2,
                    2 or 3=>Math.Abs(a-b)<=3,
                    _=>Math.Abs(a+b)<=3||Math.Abs(b)<=1
                }:family switch{
                    0 or 1=>a*a+b*b<=23,
                    2 or 3=>a is not (2 or 3),
                    _=>a*a+b*b<17||(a-6)*(a-6)+b*b<14||a< -6
                };
                pixels[k]=(byte)(!land?0:(k+seed)%9==0?2:1);
            }
        }
        return Region.Generate(seed,0,96,96,pixels:pixels,
            sea:profile is 0 or 1?30:-1,forest:profile==1?92:profile==0?5:-1,
            mountains:profile is 0 or 1?0:profile is 2 or 6?35:-1);
    }
    // Branch from the first real timber shipment. The only builder is also
    // the carrier when the flood removes the vault. No credit before arrival.
    static void RebuildVault(World w,Rules rules,Action<bool,string> check){
        var s=w.Sects.Values.Single();var p=w.Get(s.Leader)!;
        var stock=s.Buildings.Single(b=>b.Kind==Hall.Store);
        var m=w.Maps[0];var land=(byte[])m.Cells.Clone();
        land[stock.Cell(m,s.Site)]=0;
        w.Reshape(0,land);
        check(!s.Has(Hall.Store)&&p.GatherLoad is {Supply:-1,Count:TimberPerTree}&&s.Stones==0,
            "库房水毁，已砍伐的公货仍在唯一工人身上");
        long start=w.Tick;
        var twin=Storage.Decode(Storage.Encode(w),rules);
        bool rebuilt=false;
        while(w.Tick<start+12*Year&&p.GatherLoad!=null){
            w.Advance(1);
            if(!rebuilt&&s.SiteWork is {Plot.Kind:Hall.Store} job){
                check(job.Builder==p.Id&&job.Timber==0&&job.Materials==w.I("expandCost")&&
                    s.Stock.Timber==0&&p.Bag.Timber==0&&p.GatherLoad is {Count:TimberPerTree,Retry:>0},
                    "背货者可重建库房，未交付木料不抵材料款");
                rebuilt=true;
            }
        }
        twin.Advance(w.Tick-start);
        check(rebuilt&&s.Has(Hall.Store)&&p.GatherLoad==null&&s.Stock.Timber==TimberPerTree&&p.Bag.Timber==0,
            $"重建后实物仅交库一次，tick={w.Tick} {p.Why} {s.BuildWait} {p.GatherLoad}");
        check(Storage.Hash(twin)==Storage.Hash(w),"水毁时存读续推与背货重建结果一致");
    }
    public static void Run(Rules rules,Action<bool,string> check){
        bool flooded=false;
        for(int i=0;i<sites.Length;i++){
            var (seed,id,centre)=sites[i];
            var w=new World(id,0,rules,new(rules.Default){
                ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0
            },[Land(i,seed)]);
            var p=w.SpawnAt(0,centre);
            p.Stones=3000;p.Born=-36*Year;p.End=p.Born+100*Year;
            w.Promote(p,true);
            string title=$"T{i+1:00} map={seed} seed={id}";
            if(!w.FoundSect(p))throw new Exception(title+" founding failed");
            var s=w.Leads(p)!;s.Stones=200000;
            p.Until=25*Year;
            World? twin=null;
            int travel=0,materials=0;
            var jobs=new HashSet<Construction>();
            int[]? landing=null;
            while(w.Tick<22*Year&&s.Buildings.Count<6){
                var before=w.MotionAt(p);
                bool walking=p.Act==Work.Construct&&p.Moving;
                w.Advance(1);
                if(!flooded&&p.GatherLoad is {Supply:-1,Count:TimberPerTree}&&s.SiteWork==null){
                    RebuildVault(Storage.Decode(Storage.Encode(w),rules),rules,check);
                    flooded=true;
                }
                // The real worker builds access as houses are added.
                // Retain both unobstructed ends through subsequent expansion.
                if(i==26&&s.Buildings.Count>=5&&(s.SiteWork==null||s.SiteWork.Done==0)){
                    var m=w.Maps[0];
                    var ends=m.Bridges.Select(m.BridgeLanding).Where(k=>k>=0).ToHashSet();
                    if(landing==null&&ends.Count==2)landing=ends.Order().ToArray();
                    var (ox,oy)=m.Point(centre);
                    if(landing!=null&&(!ends.IsSupersetOf(landing)||landing.Any(k=>{
                        var (x,y)=m.Point(k);
                        return s.Footprints.Any(b=>CourtPlinth.Wide(s.Appearance,b).Clearance(x-ox,y-oy)<Sect.BridgePlan.FootRoom);
                    })))throw new Exception($"{title} blocked landing after {s.Buildings.Count} houses at {w.Tick}");
                }
                if(walking){
                    var after=w.MotionAt(p);travel++;
                    if(!w.GroundClear(0,before.X,before.Y,after.X,after.Y))
                        throw new Exception($"{title} collision ({before.X},{before.Y})->({after.X},{after.Y}), tick={w.Tick}");
                }
                if(s.SiteWork is {Builder:>0} job&&jobs.Add(job)){
                    if(p.Moving&&!w.ValidFootpath(w.Maps[0],p))throw new Exception($"{title} invalid departure {w.Tick}");
                    materials+=job.Materials+job.Timber*TimberValue;
                }
                if(w.Tick is 51 or 731 or 1712){
                    twin=Storage.Decode(Storage.Encode(w),rules);
                    if(Storage.Hash(twin)!=Storage.Hash(w))throw new Exception($"{title} restore {w.Tick}");
                    twin.Advance(21);
                }
                if(twin?.Tick==w.Tick&&Storage.Hash(twin)!=Storage.Hash(w))throw new Exception($"{title} continuation {w.Tick}");
            }
            if(i is 19 or 21 or 23){
                var m=w.Maps[0];
                var footing=m.Bridges.Where(k=>m.DistanceSquared(k,centre)==1).ToArray();
                if(footing.Any(k=>!s.ApronStep(m,k)||!m.Land(k)))
                    throw new Exception($"{title} open bridge at the main hall threshold");
            }
            check(s.Buildings.Count==6&&s.Count(Hall.Dorm)==1&&s.Count(Hall.Elder)==0&&
                s.SiteWork==null&&materials==300&&s.Stones==200000+s.Income-s.Expense&&
                !s.Accounts.Any(e=>e.Reason.Contains("工钱"))&&travel>0,
                $"{title} count={s.Buildings.Count} ticks={w.Tick} walking={travel} materials={materials} vault={s.Stones} net={s.Income-s.Expense} {s.BuildWait} {p.Act} {p.Why}");
        }
        check(flooded,"实际派工伐木并运送过一批木料");
    }
}
