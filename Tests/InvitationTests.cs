using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.Work;

static class InvitationTests {
    public static void Run(Rules schema,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        MindFrame View(World w,Actor a){var f=new MindFrame();w.Observe(a,f);return f;}
        (World w,Actor a,Actor b) Pair(){
            var w=new World(714,0,schema,new(schema.Default){["risk"]=0,["insight"]=0},
                [Region.Generate(714,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);
            var a=w.SpawnOnLand();var b=w.SpawnOnLand(1);
            a.PreviouslyMet(b);b.Until=10000;a.Friend=b.Id;b.Friend=a.Id;
            w.Attune(a,Visit,1);w.Attune(b,Keep,1);return(w,a,b);
        }
        void At(World w,long at)=>w.Advance(at-w.Tick);
        var (w,a,b)=Pair();var quiet=Storage.Hash(w);
        for(int i=0;i<50;i++)View(w,a);
        check(quiet==Storage.Hash(w)&&a.Invitation==null,"observing Visit never posts a letter");
        int far=w.Locate(0,0);
        check(w.CanMessage(a,b.Site)&&!w.CanMessage(a,far),"炼气只能传讯给同陆近处好友");
        w.Promote(a,true);check(w.CanMessage(a,far),"foundation can reach the rest of the mainland");
        (w,a,b)=Pair();At(w,Month);
        check(a.Corresponding&&!a.Moving&&a.Invitation is {Depart:0,Received:false}&&a.Invitation.Site==a.Site&&b.Incoming==null&&
            a.Until>=2*Month&&a.Until<3*Month&&b.Until==10000,"waiting uses one local activity and leaves the host working");
        var clone=Round(w);var amount=a.Xp;var spirit=a.Spirit;
        At(w,a.Until);At(clone,w.Tick);
        check(a.Xp>amount&&a.Spirit==spirit&&spirit==0&&a.Mind.Practice[(int)Visit]==0&&a.Mind.Practice[(int)Meditate]==0,
            "study while waiting grants real cultivation without false completion");
        check(a.Act==Keep&&a.Invitation?.Meet==a.Until&&b.Incoming==a.Invitation&&a.Mind.Recent[0].Choice==Keep&&
            Storage.Hash(w)==Storage.Hash(clone),"reply activates agreed journey with exact deadline after reload");
        var advisor=View(w,b);
        check(advisor.Block(Visit)==Inhibit.Promised&&b.Incoming is {Received:true},"the accepted host cannot post a conflicting invitation");
        check(advisor.Block(Away)==Inhibit.Promised&&advisor.Available(Meditate)&&advisor.Signal(Array.FindIndex(Mind.Links,e=>e.From==Keep&&e.To==Away))<0,
            "host retains local choices while promise inhibits travel");
        clone=Round(w);At(w,a.Until);At(clone,w.Tick);
        check(a.Plan==null&&b.Plan==null&&a.Affinity(b.Id)>0&&a.Mind.Practice[(int)Visit]==1&&
            a.Mind.Practice[(int)Keep]==1&&b.Mind.Practice[(int)Keep]==1&&b.Mind.Ready[(int)Keep]>w.Tick&&
            Storage.Hash(w)==Storage.Hash(clone),"one bilateral meeting and cooldown with mid-trip reload");
        (w,a,b)=Pair();At(w,Month);b.Act=Meditate;b.Until=a.Until+Month;long end=b.Until;
        At(w,a.Until);
        check(a.Corresponding&&a.Invitation!.Depart==end&&b.Until==end&&b.Act==Meditate,"postpone without interrupting short practice");
        clone=Round(w);At(w,end);At(clone,end);
        check(a.Act==Keep&&!b.Moving&&Storage.Hash(w)==Storage.Hash(clone),"delayed departure is deterministic");
        check(w.Send(b,w.Locate(0,w.Cell(b.Site)+6),false)&&a.Invitation==null&&b.Incoming==null,"deliberate change of course cancels both reservations");
        check(a.Mind.Again[(int)Visit]>w.Tick,"a broken invitation immediately delays retry, even on a long journey");
        At(w,a.Until);
        check(a.Act!=Keep&&a.Mind.Practice[(int)Keep]==0&&a.Mind.Practice[(int)Visit]==0,
            "aborted meeting earns no reward");
        (w,a,b)=Pair();At(w,Month);b.Act=Meditate;b.Until=a.Until+2*Month;At(w,a.Until);
        var reserved=b.Incoming;
        var visitor=w.SpawnOnLand();visitor.PreviouslyMet(b);visitor.Friend=b.Id;
        w.Attune(visitor,Visit,1);visitor.Until=w.Tick+1;visitor.ReconsiderRoad=true;w.Advance(1);
        check(reserved is {Received:true}&&visitor.Invitation is {Received:false}&&visitor.Until<reserved.Depart,
            "另一名访客可以传讯，无法预知主人已应约");
        clone=Round(w);At(w,visitor.Until);At(clone,w.Tick);
        check(visitor.Plan==null&&visitor.Mind.Practice[(int)Visit]==0&&b.Incoming==reserved&&a.Invitation==reserved&&
            Storage.Hash(clone)==Storage.Hash(w),"回信时拒绝重复预约，保留先前约定并可存读续推");
        (w,a,b)=Pair();At(w,Month);b.Xp=w.Need(b);At(w,a.Until);
        check(a.Plan==null&&b.Plan==null&&a.Mind.Failure[(int)Visit]==(byte)Inhibit.Declined&&
            a.Act!=Visit&&a.Act!=Keep&&a.Voice!.Text.Contains("闭关"),"breakthrough prompts refusal and immediate replanning");
        (w,a,b)=Pair();At(w,Month);w.Die(b,"寿元已尽");At(w,w.Tick+1);
        check(a.Corresponding&&a.Invitation is {Received:false},"未到回信期限时远方访客不提前得知对方死讯");
        clone=Round(w);At(w,a.Until);At(clone,w.Tick);
        check(a.Plan==null&&!a.Corresponding&&a.VisitWho==0&&a.Mind.Practice[(int)Visit]==0&&
            Storage.Hash(clone)==Storage.Hash(w)&&Storage.Hash(Round(w))==Storage.Hash(w),"death withdraws open invitation without stale references");
        (w,a,b)=Pair();At(w,Month);a.Scar=a.DarkPath=a.Devil=true;a.Stress=100;a.Mind.Interrupted=true;a.Until=w.Tick+1;
        clone=Round(w);w.Advance(1);clone.Advance(1);
        check(a.Act==Calm&&a.Plan==null&&b.Plan==null&&Storage.Hash(w)==Storage.Hash(clone),"acute crisis preempts pending invitation across save");
        (w,a,b)=Pair();At(w,Month);At(w,a.Until);
        var old=a.Invitation!;a.Invitation=old with{Host=a.Id};
        try{Round(w);throw new Exception("accepted self invitation");}catch(InvalidDataException){check(true,"invalid self invitation rejected");}
        (w,a,b)=Pair();At(w,Month);At(w,a.Until);
        var patient=w.Spawn(b.Site);patient.Act=Heal;patient.Until=5000;patient.PreviouslyMet(b);b.Friend=patient.Id;b.Until=w.Tick+1;
        w.Advance(1);
        check(b.Act==Aid&&patient.Mind.Tended&&a.Plan==null&&b.Plan==null,"urgent aid overrides host commitment");
        var maps=new[]{Region.Generate(44,0,64,64),Region.Generate(44,1,64,64)};
        w=new World(44,0,schema,new(schema.Default){["risk"]=0,["insight"]=0},maps:maps,linkMaps:true);
        a=w.SpawnOnLand();b=w.Spawn(w.LandSpot(1));b.Until=5000;
        a.PreviouslyMet(b);a.Friend=b.Id;w.Attune(a,Visit,1);w.Attune(b,Keep,1);
        for(int r=0;r<=2;r++){
            check(!w.CanMessage(a,b.Site),"no inter-world messaging at rank "+r);
            w.Promote(a,true);w.Promote(b,true);
        }
        a.ReconsiderRoad=true;
        check(w.CanMessage(a,b.Site),"nascent soul can send across worlds");
        At(w,Month);
        check(a.Corresponding&&a.Until>=Month*3,"cross-world round trip takes an extra month");
        At(w,a.Until);clone=Round(w);At(w,a.Until);At(clone,w.Tick);
        check(a.Site==b.Site&&a.Plan==null&&a.Mind.Practice[(int)Keep]==1&&Storage.Hash(w)==Storage.Hash(clone),
            "cross-world meeting resumes exactly and credits both participants");
        for(int seed=1;seed<=80;seed++){
            var island=Region.Generate(seed,0,64,64);
            w=new World(418,0,schema,maps:[island]);a=w.SpawnAt(0,island.FindLand(0));w.Promote(a,true);
            int cell=Enumerable.Range(0,island.Cells.Length).FirstOrDefault(c=>island.OpenGround(c)&&!island.Connected(w.Cell(a.Site),c),-1);
            if(cell<0)continue;
            int separate=w.Locate(0,cell);
            check(!w.CanMessage(a,separate),"separate island out of reach before core formation");
            w.Promote(a,true);check(w.CanMessage(a,separate),"core formation can message across a separated island");return;
        }
        throw new Exception("island fixture missing");
    }
}
