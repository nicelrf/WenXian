using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    static void CheckLifeExperiences(Rules rules,Action<bool,string> check,string output){
        // All types receive identical, isolated input. No claim about how often these acts occur naturally.
        var matrix=new World(418,0,rules);
        using var log=new StreamWriter(Path.Combine(output,"十六型四十二心性.csv"),false,new System.Text.UTF8Encoding(true));
        log.WriteLine("人格,原心性,新心性,经历类别,每次触动,所需,次数");
        var fields=Enum.GetValues<Experience>();
        for(int type=0;type<Types.Length;type++){
            var p=matrix.SpawnOnLand(0,new BirthPlan{Type=type,NatureIds=[1]});
            var origin=p.Origin;var axes=p.Values.ToArray();var state=matrix.State;
            for(int id=0;id<Natures.Length;id++){
                int from=Enumerable.Range(0,Natures.Length).First(x=>conflicts[id,x]);
                foreach(var field in fields){
                    p.Impressions=null;p.NatureIds=[from];
                    int need=matrix.HeartNeed(p,id),gain=matrix.Feeling(p,field),count=(need+gain-1)/gain;
                    string target=Natures[id].Name;
                    int n=0;
                    while(!HasNature(p,target)&&n<5)
                        matrix.Shape(p,field,target,"独立验证第"+(++n)+"次");
                    if(n!=count||n is <2 or >3||p.NatureKeys.Length!=1||
                        p.History[^1].Change is not {From:{} lost,To:{} got,Trace:{} t}||lost!=from||got!=id||
                        t.Total!=n*gain||t.Need!=need||t.Events!=n||!t.Valid(0,matrix.Tick))
                        throw new Exception(Types[type]+field+target);
                    log.WriteLine($"{Types[type]},{Natures[from].Name},{target},{field},{gain},{need},{n}");
                }
            }
            check(p.Type==type&&p.Origin==origin&&p.Values.SequenceEqual(axes)&&matrix.State==state,
                Types[type]+" 42 directions × 5 channels, stable identity, no draw");
        }
        var w=new World(384,0,rules,new(rules.Default){["heartResolve"]=0,["heartFeeling"]=0,["heartThreshold"]=100});
        var a=w.SpawnOnLand(0,new BirthPlan{NatureIds=[15,4,18]});
        w.Shape(a,Experience.Discovery,"执着","坚持到破境",2);
        w.Tick=Year;w.Shape(a,Experience.Discovery,"执着","再度冲关");
        w.Tick=17*Year;
        check(w.PendingHearts(a).Single().Total==300,"ordinary memory inclusive through its own year sixteen");
        w.Tick++;string fingerprint=Storage.Hash(w);
        check(w.PendingHearts(a).Single() is {Total:200,Events:1,FirstCause:"坚持到破境"}&&Storage.Hash(w)==fingerprint,
            "expired later event does not discard an earlier major event, view is read-only");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        foreach(var sim in new[]{w,copy}){
            sim.Tick=40*Year;sim.Shape(sim.Get(a.Id)!,Experience.Discovery,"执着","又一次坚持到破境",2);
        }
        check(HasNature(a,"执着")&&a.History.Last(f=>f.Tick==w.Tick&&f.Type==Deed.Tempered).Change?.Trace is {Events:2,Total:400,Need:400}&&
            Storage.Hash(copy)==Storage.Hash(w),"major memory inclusive at forty years, no expired cause on reload");
        w.Shape(a,Experience.Contest,"刚烈","遇袭断交",2);w.Tick+=40*Year+1;
        check(!w.PendingHearts(a).Any(),"no promotion on passive expiry");
        w.Config["heartThreshold"]=60;
        check(w.HeartBase(a)==141,"even the lowest setting requires two ordinary events");
        var b=w.SpawnOnLand(0,new BirthPlan{NatureIds=[18]});
        w.NewHousehold(b,a,false);
        check(w.PendingHearts(b).All(x=>x.Total==100)&&b.NatureKeys.Length==1,"ordinary proposal cannot change a heart alone");
        w.FactOf(b,Deed.Aid,"获救",a.Id,tag:FactTag.Saved);b.Impressions=null;
        w.NewHousehold(b,a,false);
        check(b.NatureKeys.Length==2||b.Impressions!.Any(m=>m.Kind==18&&m.Since==w.Tick),
            "shared rescue history recognized at marriage");
        var c=w.SpawnOnLand(0,new BirthPlan{NatureIds=[14,18,28]});
        c.Stones=0;w.AnnualPurse(c);w.AnnualPurse(c);
        check(c.Impressions==null,"two lean years are insufficient");
        w.AnnualPurse(c);int points=w.PendingHearts(c).Single().Total;
        w.Config["heartPoverty"]=4;w.AnnualPurse(c);
        check(points==200&&w.PendingHearts(c).Single().Total==points&&c.LeanYears==-1,"a single episode only once, including after rule edit");
        c.Stones=1;w.AnnualPurse(c);check(c.LeanYears==0,"financial recovery allows a new episode");
        c.Impressions=null;c.Stones=199;w.Windfall(c,99,"卖出丹药",b.Id);
        c.Stones=200;w.Windfall(c,100,"卖出丹药",b.Id);
        check(c.Impressions==null,"small earnings or income equal to current savings are ordinary");
        c.Stones=199;w.Windfall(c,100,"卖出丹药",b.Id);
        check(c.Impressions!=null,"a genuine windfall is recorded");
    }
}
