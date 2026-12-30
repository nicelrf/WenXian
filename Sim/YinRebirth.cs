namespace WenXian.Sim;

public sealed partial class World {
    // Settle after walking the population. A disciple can precede or follow the master.
    public int Rebirths;
    readonly List<Actor> attempts=[];
    HashSet<int>? rebirthClaims;
    void YinDeadline(Actor master,SecretLibrary library){
        if(Get(library.Mark) is not {} pupil||pupil.Teacher!=master.Id||pupil.End<=Tick){
            library.Mark=0;
            if(master.Pupils.Count==0)return;
            Actor? best=null;
            foreach(int id in master.Pupils)if(Get(id) is {} q&&q.Teacher==master.Id&&q.End>Tick&&!q.Child&&
                (best==null||q.RootCount<best.RootCount||q.RootCount==best.RootCount&&q.End>best.End))best=q;
            if(best==null)return;
            library.Mark=best.Id;
            FactOf(master,Deed.Vow,$"暗运《极阴诀》，在弟子{best.Name}的识海埋下阴印",best.Id,personal:true);
            master.Voice=new(Tick,$"{best.Name}的灵根正合我意。余寿七年之日，便是我换身之时。",ThoughtKind.TurningPoint);
        }
        if(master.End-Tick<=7*Year)attempts.Add(master);
    }
    void ResolveYin(){
        if(attempts.Count==0)return;
        foreach(var a in attempts){
            if(Get(a.Id)!=a||Get(a.Manuals!.Mark) is not {} b||b.Teacher!=a.Id||b.End<=Tick)continue;
            if(Chance(20)){
                Die(a,"施《极阴诀》夺舍失败，身死道消");
                (b.Manuals??=new()).BackfireAt=Tick;
                FactOf(b,Deed.Grief,"神识剧痛，方知师父"+a.Name+"欲以《极阴诀》夺舍，所幸阴印反噬，师父身死道消",a.Id,personal:true);
                b.Voice=new(Tick,"原来师父留在我识海里的，竟是夺舍的阴印……",ThoughtKind.TurningPoint);
            }else Reincarnate(a,b);
        }
        attempts.Clear();
    }
    void Reincarnate(Actor master,Actor host){
        // Both prior identities remain valid for historical ownership and kinship.
        // The new person inherits no invitations, marriages, grudges, offices or contracts.
        Rebirths++;
        int site=host.Site;
        var visit=Mountains?.Visits.GetValueOrDefault(host.Id);
        var library=master.Manuals!;
        var soul=new Actor{
            Id=++Seq,Name=host.Name,BirthDress=host.BirthDress,FaceKept=host.FaceKept,
            Robes=host.Robes,WornRobe=host.WornRobe,RobeDye=host.RobeDye,
            Origin=host.Origin,ExtraLife=host.ExtraLife,Birthplace=host.Birthplace,Roots=host.Roots,DivineRoots=true,
            Born=host.Born,NaturalEnd=host.NaturalEnd,Rank=host.Rank,Xp=host.Xp,Start=master.Start,
            Site=site,Home=visit?.Origin??site,Settled=!Wild,NextYear=Tick+Year,Until=Tick+Month,Since=Tick,
            Type=master.Type,Values=[..master.Values],NatureIds=master.NatureIds,
            Goal=master.Goal,Intent=master.Intent,GoalChangedAt=master.GoalChangedAt,GoalExperiences=master.GoalExperiences,Impressions=master.Impressions,Mood=master.Mood,
            Stress=master.Stress,DarkPath=master.DarkPath,Devil=master.Devil,Scar=master.Scar,Demon=master.Demon,
            Star=master.Star||host.Star,Auto=host.Auto,ManualArts=master.ManualArts,
            History=[..master.History],LifeMarks=[..master.LifeMarks],LifePeers=master.LifePeers,
            Path=host.Rank==0?Discipline.None:master.Path==Discipline.None?host.Path:master.Path,
            PlannedPath=host.Rank==0?master.Path==Discipline.None?master.PlannedPath:master.Path:Discipline.None,
            Manuals=new(){Known=library.Known,Main=library.Main,Former=master.Id,
                Body=host.BodyIdentity,RebornAt=Tick},
            Why="夺舍转生，调息安定识海"
        };
        soul.Mind.Practice=[..master.Mind.Practice];soul.Mind.Bias=[..master.Mind.Bias];
        soul.Mind.Prepare();
        soul.Shop.Next=Tick+Month;
        if(soul.Path==Discipline.Spirit){
            soul.Wolves=master.Wolves??host.Wolves??[];
            soul.WolfSerial=Math.Max(2,master.WolfSerial>0?master.WolfSerial:host.WolfSerial);
            soul.NextWolf=Tick+Month;
        }
        ChosenSex[soul.Id]=Woman(host.Id);
        foreach(int id in master.Arts.Concat(master.SealedArts??[])){
            var law=Laws[id];
            int gen=GenerationOf(law,master.Id);
            law.Lineage.Add(new(Succession.Soul,soul.Id,soul.Name,master.Id,master.Name,Tick,site,
                gen>0?gen+1:0){GeoEdition=GeoEdits.Count});
            law.Holders++;
            if(Qualified(soul,law))soul.Arts.Add(id);else(soul.SealedArts??=[]).Add(id);
        }
        // Hold both estates through the normal death cleanup, before heirs can claim them.
        rebirthClaims=[master.Id,host.Id];
        try{
            Die(master,"施《极阴诀》，旧身消散，夺舍弟子"+host.Name);
            Die(host,"被师父"+master.Name+"夺舍，原神消散");
        }finally{rebirthClaims=null;}
        (soul.X,soul.Y)=host.Moving||host.BusyField?Spot(site):(host.X,host.Y);
        soul.FromX=soul.ToX=soul.X;soul.FromY=soul.ToY=soul.Y;
        Index.Add(soul.Id,soul);People.Add(soul);Local[site].Add(soul);windows[soul.Id%Month].Add(soul);
        if(visit!=null)Mountains!.Visits[soul.Id]=visit;
        if(Wild){if(Local[site].Count==1)occupied.Add(site);ObserveField(soul);}
        foreach(var prior in new[]{host,master}){
            var drop=Estates.GetValueOrDefault(prior.Site)?.Find(d=>d.Owner==prior.Id);
            if(drop!=null&&!Collect(soul,drop,false,soul:true))
                FactOf(soul,Deed.Inherit,"储物袋已满，"+prior.Name+"的遗物留在原处",prior.Id,personal:true);
        }
        if(soul.End<=Tick)soul.End=host.End;
        soul.Spirit=Math.Min(host.Spirit,Stats(soul).Spirit);
        FactOf(soul,Deed.Start,$"以《极阴诀》夺舍转生，前身{master.Name}，今借弟子{host.Name}之身重返人间，前缘尽断",master.Id,personal:true,also:host.Id);
        soul.Voice=new(Tick,"旧身已化作尘土。往后，我便以"+host.Name+"之名再问长生。",ThoughtKind.TurningPoint);
        RefreshOffers(soul);
    }
}
