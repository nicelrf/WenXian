using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
using System.Text.Json.Serialization;
namespace WenXian.Sim;

// Work values are save keys. Rest, first arrival and the second leg of a stroll are not choices.
public enum Inhibit : byte {
    Open, Cooling, Delayed, Muted, NoWeight, NoGround, Abroad, AtHome, NoFriend, Nearby,
    NoTrace, NoLaw, NoStudent, NoMaster, NoWound, NoPatient, NoStrain, NotReady, Peak,
    Roots, Road, TooLate, NoRoom, NoNeed, Refused, Gone, Failed,
    NoPartner, Busy, Claimed, TooFar, NoPromise, Promised, Awaiting, Declined, Broken, NoDisciple, NoAlly, NoDistress, NoPrize, NoDispute, Allocating, Distrust, WaitingTurn, Displaced, NoPair, AlreadyPaired, NotTogether, FamilyWait, Full, Young, Kinship, ShortLife, Solitary,
    Apart, Unreachable, Appointed, Bereaved
}
public readonly record struct Connection(Work From,Work To,bool Brake=false);
public sealed class Mind {
    public const int Size=(int)Malice+1;
    public static readonly Work[] Nodes=[Meditate,Talk,Away,Wander,Work.Return,Heal,Retreat,Seek,Teach,Learn,Calm,Visit,Explore,Stroll,Aid,Keep,Summon,Plea,Invite,Share,Hoard,Revenge,Reconcile,Court,Raise,Malice];
    internal static readonly int CommonNodes=Array.IndexOf(Nodes,Share);
    public static readonly Connection[] Links=[
        new(Meditate,Retreat),new(Retreat,Teach),new(Retreat,Seek),new(Teach,Seek),new(Seek,Teach),
        new(Learn,Teach),new(Learn,Meditate),new(Talk,Learn),new(Talk,Visit),new(Visit,Talk),
        new(Visit,Aid),new(Aid,Visit),new(Aid,Calm),new(Heal,Aid),new(Heal,Wander,true),
        new(Heal,Away,true),new(Heal,Calm),new(Calm,Meditate),new(Calm,Retreat),
        new(Stroll,Away),new(Away,Wander),new(Wander,Explore),new(Explore,Learn),
        new(Work.Return,Wander,true),new(Visit,Work.Return),new(Wander,Work.Return),
        new(Away,Visit),new(Talk,Seek),new(Stroll,Calm),
        new(Visit,Keep),new(Keep,Talk),new(Keep,Wander,true),new(Keep,Away,true),
        new(Teach,Summon),new(Summon,Keep),new(Heal,Plea),new(Plea,Aid),new(Explore,Invite),new(Invite,Explore),new(Invite,Keep),
        new(Invite,Share),new(Teach,Share),new(Hoard,Share,true),new(Explore,Hoard),new(Share,Hoard,true),
        new(Hoard,Revenge),new(Reconcile,Revenge,true),new(Calm,Reconcile),new(Share,Reconcile),new(Revenge,Reconcile,true),
        new(Talk,Court),new(Visit,Court),new(Court,Raise),new(Work.Return,Raise),new(Wander,Raise,true),
        new(Revenge,Malice),new(Calm,Malice,true)
    ];
    internal static readonly int CommonLinks=Array.FindIndex(Links,e=>e.To>=Share);
    public static bool IsNode(Work k)=>k>=Meditate&&k<=Explore||k is Stroll or Aid or Keep or Summon or Plea or Invite or Share or Hoard or Revenge or Reconcile or Court or Raise or Malice;
    public static Work NodeOf(Work k)=>k==Rejoin?Stroll:IsNode(k)?k:Rest;
    public static string PriorityKey(Work k)=>"mindP"+k;
    public static string CoolKey(Work k)=>"mindC"+k;
    public long[] Ready=new long[Size],Again=new long[Size];
    public byte[] Practice=new byte[Size],Bias=new byte[Size],Failure=new byte[Size];
    public bool Guided,Tended,Interrupted;
    public byte Sitting;
    public int Rescuer;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Appeal? Request;
    public Work Previous;
    public List<MindFrame> Recent=new(3);
    // Allocate on spawn/load, not on the tick when a whole travel wave chooses again.
    MindFrame? spare1,spare2,spare3;
    internal void Prepare(){
        if(Recent.Count<3)spare1??=new();
        if(Recent.Count<2)spare2??=new();
        if(Recent.Count<1)spare3??=new();
    }
    public MindFrame Begin(){
        var frame=Recent.Count==3?Recent[2]:spare1??new MindFrame();
        spare1=spare2;spare2=spare3;spare3=null;
        if(Recent.Count==3)Recent.RemoveAt(2);
        Recent.Insert(0,frame);return frame;
    }
    // Only a successful preview enters the history. Exchange its buffer with
    // the same spare/oldest entry Begin would have used, never a live record.
    internal MindFrame Accept(ref MindFrame preview){
        var chosen=preview;
        preview=Begin();
        Recent[0]=chosen;
        // A forced choice did not draw. Preserve the destination's original
        // draw marker and the scratch marker for the next unrolled preview.
        int draw=chosen.Draw;
        if(!chosen.Rolled)chosen.Draw=preview.Draw;
        preview.Draw=draw;
        // Adult Observe updates the action nodes only. Keep the non-choice
        // slots (including a previous childhood block) local to this person.
        for(int i=0;i<Size;i++){
            if(IsNode((Work)i))continue;
            chosen.Stops[i]=preview.Stops[i];
            chosen.Weight[i]=preview.Weight[i];
            chosen.Personality[i]=preview.Personality[i];
            chosen.Wait[i]=preview.Wait[i];
            chosen.Reluctance[i]=preview.Reluctance[i];
        }
        return chosen;
    }
    public bool Valid(long now)=>Ready?.Length==Size&&Again?.Length==Size&&Practice?.Length==Size&&
        Bias?.Length==Size&&Failure?.Length==Size&&Bias[(int)Heal]==0&&Bias.All(x=>x<=2)&&
        Sitting<=5&&Rescuer>=0&&Ready.All(t=>t>=0)&&Again.All(t=>t>=0)&&Failure.All(x=>x<=(byte)Inhibit.Bereaved)&&
        (Previous==Rest||IsNode(Previous))&&Recent is {Count:<=3}&&Recent.All(f=>f!=null&&f.Valid(now));
}

// The last three decisions keep their original inputs, including vetoes and the old rule values.
// UI previews use a separate frame, never the world's RNG or an actor's live record.
public sealed class MindFrame {
    public long Tick;
    public Work Choice;
    public int Rank,Goal,Demon,Harm,Stage=1;
    public bool Pill;
    public long Seclusion;
    public bool Guided;
    public Work Prior;
    public int Resolve,Trace,Heart,RankEffect;
    public int NatureWeight=-1;
    int[]? snapshot;
    NatureProfile? profile;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int[]? SavedNatures {
        get=>snapshot==null?null:(int[])snapshot.Clone();
        set{
            if(value!=null&&World.NatureError(value,false) is {Length:>0} error)throw new InvalidDataException(error);
            snapshot=value==null?null:(int[])value.Clone();
            profile=snapshot==null?null:NatureProfile.Combine(snapshot);
        }
    }
    internal void CaptureNatures(Actor a){snapshot=a.NatureSnapshot;profile=a.Temper;}
    public NatureProfile Profile(Actor a)=>profile??a.Temper;
    public byte[] Personality=new byte[Mind.Size];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Contextual;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Rolled;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public Terms DivisionTerms;
    public double NaturePoints(Work k,NatureProfile profile){
        if(DivisionTerms==Terms.Together&&k is Share or Hoard){
            double share=NatureProfile.Together(profile.Score(Share),profile.Score(Keep));
            return k==Share?share:100-share;
        }
        return profile.Score(k);
    }
    public double Preference(Work k,Actor a)=>World.Mix(Personality[(int)k],NaturePoints(k,Profile(a)),NatureWeight);
    // Positive and negative shifts of equal size give reciprocal multipliers.
    // Ethical choices are more sensitive than ordinary changes of routine.
    internal double HeartFactor(Work k,Actor a){
        if(Heart==0||!Contextual)return 1;
        double strength=k switch{
            Share or Hoard or Revenge or Reconcile or Aid or Keep or Malice=>2.85,
            Court or Raise or Teach or Seek or Plea or Summon or Invite=>1.90,
            _=>1.35
        };
        return Math.Exp((Preference(k,a)-50)*strength*(Heart/2250d));
    }
    public double HeartPercent(Work k,Actor a)=>100*(HeartFactor(k,a)-1);
    public double Probability(Work k){
        if(!Mind.IsNode(k)||!Available(k))return 0;
        int tier=Priority[(int)k];double total=0;
        foreach(var other in Mind.Nodes){
            if(!Available(other))continue;
            int priority=Priority[(int)other];
            if(priority>tier)return 0;
            if(priority==tier)total+=Weight[(int)other];
        }
        return total>0?Weight[(int)k]/total:0;
    }
    public string Reason="";
    public float[] Weight=new float[Mind.Size];
    public byte[] Priority=new byte[Mind.Size],Stops=new byte[Mind.Size],Practice=new byte[Mind.Size],
        Cooldown=new byte[Mind.Size],Bias=new byte[Mind.Size],Flow=new byte[Mind.Links.Length];
    public ushort[] Wait=new ushort[Mind.Size];
    public int Patient;
    [JsonIgnore] public int Friend,Ruin,Teacher,Student;
    public int Partner;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int CompanionId;
    [JsonIgnore] internal Dispute? Case;
    [JsonIgnore] internal bool MayDecline;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Stakes;
    [JsonIgnore] public int Disciple,Companion,Relic;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Appeal? Request;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Motive;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Invitation? Plan;
    [JsonIgnore] internal int Draw=-1;
    public byte Sitting;
    public byte[] Reluctance=new byte[Mind.Size];
    public Inhibit Block(Work k)=>(Inhibit)Stops[(int)k];
    public bool Available(Work k)=>Block(k)==Inhibit.Open&&Weight[(int)k]>0;
    public int Signal(int link)=>Flow[link]*(Mind.Links[link].Brake?-1:1);
    public bool Valid(long now)=>Tick>=0&&Tick<=now&&(Choice==Rest||Mind.IsNode(Choice))&&
        NatureWeight is >=-1 and <=100&&(!Contextual||NatureWeight>=0)&&Enum.IsDefined(DivisionTerms)&&
        Personality?.Length==Mind.Size&&Personality.All(x=>x<=100)&&
        Demon is >=0 and <=10&&Harm is >=0 and <=100&&Rank is >=0 and <=4&&Stage>=1&&Stage<=World.StageCount(Rank)&&Goal>=0&&Goal<Lore.Goals.Length&&Reason!=null&&(Prior==Rest||Mind.IsNode(Prior))&&
        Weight?.Length==Mind.Size&&Weight.All(x=>float.IsFinite(x)&&x>=0)&&
        Priority?.Length==Mind.Size&&Priority.All(x=>x<=5)&&Stops?.Length==Mind.Size&&Stops.All(x=>x<=(byte)Inhibit.Bereaved)&&
        Sitting<=5&&Reluctance?.Length==Mind.Size&&Reluctance.All(x=>x<=100)&&
        Practice?.Length==Mind.Size&&Wait?.Length==Mind.Size&&Cooldown?.Length==Mind.Size&&Bias?.Length==Mind.Size&&
        Flow?.Length==Mind.Links.Length&&Flow.All(x=>x<=60);
}
public sealed partial class World {
    readonly byte[] priorities=new byte[Mind.Size],coolMonths=new byte[Mind.Size];
    int tracePower,resolvePower,heartPower,rankPower;
    internal void ReadMindRules(){
        NatureWeight=I("natureWeight");
        foreach(var k in Mind.Nodes){
            priorities[(int)k]=(byte)(k==Heal?5:I(Mind.PriorityKey(k)));
            coolMonths[(int)k]=(byte)(k==Heal?0:I(Mind.CoolKey(k)));
        }
        tracePower=I("mindTrace");resolvePower=I("mindResolve");heartPower=I("mindHeart");rankPower=I("mindRank");
    }
    // 0 natural, 1 promote one tier, 2 silence. Self-preservation always wins.
    public bool Attune(Actor a,Work k,int mode){
        if(a.Child||k==Malice&&a.Demon==0||Get(a.Id)!=a||!Mind.IsNode(k)||k==Heal||mode is <0 or >2)return false;
        a.Mind.Bias[(int)k]=(byte)mode;return true;
    }
    static void Grow(Actor a,Work k){
        ref byte n=ref a.Mind.Practice[(int)k];
        if(n<255)n++;
    }
    void Reward(Actor a,Work k){
        if(!Mind.IsNode(k))return;
        int i=(int)k;
        a.Mind.Ready[i]=Tick+(k==Malice?DemonCooldown(a.Demon):coolMonths[i])*Month;
        a.Mind.Again[i]=0;a.Mind.Failure[i]=0;
        if(!a.Mind.Guided&&!IsPossessed(a)){
            Grow(a,k);a.Mind.Previous=k;
            a.Mind.Sitting=k==Meditate?(byte)Math.Min(5,a.Mind.Sitting+1):(byte)0;
        }
        a.Mind.Guided=false;
    }
    void Defer(Actor a,Work k,Inhibit reason,long until=0){
        if(!Mind.IsNode(k))return;
        a.Mind.Failure[(int)k]=(byte)reason;
        a.Mind.Again[(int)k]=until>Tick?until:Tick+I("mindDelay")*Month;
        a.Mind.Guided=false;
    }
    public long CoolUntil(Actor a,Work k)=>a.Mind.Ready[(int)k];
    public long RetryAfter(Actor a,Work k)=>Math.Max(a.Mind.Again[(int)k],k==Retreat?a.Retry:0);
    static readonly int[] MindAxis=[0,0,7,5,1,2,2,5,1,7,0,4,6,1,0,3,0,6,6,6,4,7,7,5,6,4,6,2,6];
    public static int Axis(Work k)=>MindAxis[(int)k];
    public static string Obstacle(Inhibit reason)=>reason switch{
        Inhibit.Solitary=>"心魔缠身，独来独往",
        Inhibit.Apart=>"心上人不在身边",Inhibit.Unreachable=>"相隔太远，传讯不及",
        Inhibit.Appointed=>"已约好再会，尚未相聚",Inhibit.Bereaved=>"道侣已逝",
        Inhibit.NoPair=>"未遇到合意的人",Inhibit.AlreadyPaired=>"已有道侣之约",Inhibit.NotTogether=>"道侣未能相聚",
        Inhibit.FamilyWait=>"育子间隔未满",Inhibit.Full=>"世界人口已满",Inhibit.Young=>"尚未成年",Inhibit.Kinship=>"亲缘不合",
        Inhibit.NoPrize=>"无可分机缘",Inhibit.NoDispute=>"暂无待决恩怨",Inhibit.Allocating=>"先议遗法归属",
        Inhibit.Distrust=>"旧怨未消",Inhibit.WaitingTurn=>"暂缓追索",Inhibit.Displaced=>"修行地被占",
        Inhibit.NoDisciple=>"暂无可召弟子",Inhibit.NoAlly=>"暂无合适同伴",Inhibit.NoDistress=>"无需传讯求援",
        Inhibit.NoPromise=>"尚无约定",Inhibit.Promised=>"已有约在身",Inhibit.Awaiting=>"静候回音",
        Inhibit.Declined=>"故友婉拒",Inhibit.Broken=>"约期有变",
        Inhibit.NoPartner=>"暂无同道可交谈",Inhibit.Busy=>"故友正忙",Inhibit.Claimed=>"已有同道相助",Inhibit.TooFar=>"赶不及救护",
        Inhibit.Cooling=>"冷却中",Inhibit.Delayed=>"等待重试",Inhibit.Muted=>"已由天道压制",Inhibit.NoWeight=>"意愿为零",
        Inhibit.NoGround=>"旧图无野外落脚点",Inhibit.Abroad=>"尚在行程中",Inhibit.AtHome=>"已在故乡",
        Inhibit.NoFriend=>"暂无可拜访的故友",Inhibit.Nearby=>"故友就在此地",Inhibit.NoTrace=>"暂无可探访的遗迹",
        Inhibit.NoLaw=>"尚无可传功法",Inhibit.NoStudent=>"未遇到合适的弟子",Inhibit.NoMaster=>"师父不在身边或无可学之法",
        Inhibit.NoWound=>"无需养伤",Inhibit.NoPatient=>"未闻师徒或故友负伤",Inhibit.NoStrain=>"心神尚稳",
        Inhibit.NotReady=>"修为尚未圆满",Inhibit.Peak=>"已至化神",Inhibit.Roots=>"五行尚缺",Inhibit.Road=>"未找到可行的路",
        Inhibit.ShortLife=>"余寿不足以出关",Inhibit.TooLate=>"余寿不足以远游",Inhibit.NoRoom=>"已无空位",Inhibit.NoNeed=>"尚无寻徒之需",
        Inhibit.Refused=>"未能结成师徒",Inhibit.Gone=>"目标已离开或不再需要",Inhibit.Failed=>"冲关失利",_=>"可参与决断"
    };
    static void Put(MindFrame f,Work k,double value,Inhibit stop=Inhibit.Open){
        f.Weight[(int)k]=(float)Math.Max(0,value);
        f.Stops[(int)k]=(byte)(stop==Inhibit.Open&&value<=0?Inhibit.NoWeight:stop);
    }
    static bool Free(Actor a)=>a.HostingAssembly==0&&!a.BusyField&&a.Encounter==null&&!a.Child&&!a.Moving&&!a.OnDuty&&a.Act is not (Heal or Retreat or Teach or Learn or Aid)&&!a.Devil;
    bool Willing(Actor a,Work k)=>a.Mind.Bias[(int)k]!=2&&a.Mind.Ready[(int)k]<=Tick&&a.Mind.Again[(int)k]<=Tick;
    bool Receptive(Actor a,Work k)=>!IsPossessed(a)&&!(Solitary(a)&&NeedsCompany(k))&&(Free(a)||k==Aid&&a.OnDuty&&!a.Devil)&&
        (k is not (Teach or Learn)||a.Plan==null)&&Willing(a,k);
    int CanPass(Actor teacher,Actor pupil){
        if(!InConversation(teacher,pupil)||Shuns(teacher,pupil.Id)||Shuns(pupil,teacher.Id)||pupil.Teacher!=teacher.Id)return -1;
        foreach(int id in teacher.Arts)if(CanStudy(pupil,Laws[id]))return id;
        return -1;
    }
    public void Observe(Actor a,MindFrame f)=>Observe(a,f,null);
    void Observe(Actor a,MindFrame f,Division? prize,Actor? inviter=null,Actor? visitor=null){
        f.Stakes=null;f.Case=null;f.MayDecline=false;f.CaptureNatures(a);
        var m=a.Mind;f.Tick=Tick;f.Goal=a.Goal;f.Rank=a.Rank;f.Stage=Stage(a);
        f.Motive=null;f.Request=a.Mind.Request??(a.Alert?.Delivered<=Tick?a.Alert:null);f.Plan=a.Plan;f.Prior=m.Previous;f.Resolve=resolvePower;f.Trace=tracePower;f.Heart=heartPower;f.RankEffect=rankPower;
        f.Choice=Mind.NodeOf(a.Act);f.Guided=m.Guided;f.Reason=a.Why;
        f.Patient=f.Friend=f.Student=f.Teacher=0;f.Ruin=-1;f.Sitting=m.Sitting;
        f.CompanionId=0;f.Demon=a.Demon;f.Harm=a.Demon>0?HarmChance(a):0;
        f.Pill=false;f.Seclusion=0;
        f.Contextual=true;f.Rolled=false;f.DivisionTerms=prize?.Terms??Terms.Unspecified;
        f.NatureWeight=NatureWeight;
        if(a.Child){
            Array.Clear(f.Personality);
            Array.Clear(f.Flow);Array.Clear(f.Weight);Array.Clear(f.Wait);Array.Clear(f.Reluctance);
            Array.Fill(f.Stops,(byte)Inhibit.Young);
            priorities.CopyTo(f.Priority,0);coolMonths.CopyTo(f.Cooldown,0);
            m.Practice.CopyTo(f.Practice,0);m.Bias.CopyTo(f.Bias,0);
            f.Partner=f.Companion=f.Disciple=0;f.Relic=-1;
            return;
        }
        f.Partner=Partner(a)?.Id??0;
        f.Disciple=f.Companion=0;f.Relic=-1;
        m.Practice.CopyTo(f.Practice,0);m.Bias.CopyTo(f.Bias,0);
        coolMonths.CopyTo(f.Cooldown,0);priorities.CopyTo(f.Priority,0);
        var (sit,talk,near,far,walk)=Inclinations(a);
        // Only a completed session can make a change of scene appealing.
        // Seclusion, paid work and urgent decisions keep their priorities.
        if(Wild&&m.Sitting>=2){
            double interest=BlendNature(Types[a.Type][0]=='E'?100:0,a.Temper.Social)/100;
            walk*=1+(m.Sitting-1)*(.25+interest);
        }
        var needs=CultivationNeeds(a);
        double pressure=(needs.Time+needs.Total)/200d;
        sit*=1+pressure+(Wild&&LodgingAt(a)!=null?.65:0);
        // A closed or out-of-range flight market gives purposeful practice
        // the same extra weight as a full year's cultivation pressure.
        if(a.CrossingGoal is {Price:<0})sit*=2;
        bool outside=a.Site!=a.Home,roaming=outside&&a.Journey!=0;
        var trip=outside||a.Journey!=0?Inhibit.Abroad:a.Left(Tick)<3?Inhibit.TooLate:Inhibit.Open;
        double experience=1+a.Rank*rankPower/100d;
        Put(f,Meditate,sit*(1+Bonus(a,0))*(DualPartner(a) is {} partner?partner.Act==Meditate?8:3:1));
        Put(f,Talk,talk,f.Partner==0?Inhibit.NoPartner:Inhibit.Open);
        Put(f,Stroll,walk,CanStroll(a)?Inhibit.Open:Inhibit.Road);
        bool route=CanTravel(a);
        Put(f,Away,near,trip!=Inhibit.Open?trip:route?Inhibit.Open:Inhibit.Road);
        if(roaming&&a.Depth<6&&a.Left(Tick)>=3){
            far=C("long")*(a.Journey==2?30:4)*(a.Goal==1?2.3:1)*(1-Memory(a.InjuryUntil));
        }
        Put(f,Wander,far*experience,far<=0?trip:route?Inhibit.Open:Inhibit.Road);
        bool homeBound=a.Wards is {Count:>0}||a.Family?.SharedSite==a.Home||a.Left(Tick)<10||a.Goal==4||a.Teacher>0&&a.Links.GetValueOrDefault(a.Teacher)?.Talked?.Site==a.Home;
        Put(f,Work.Return,(homeBound?360:150),!outside?Inhibit.AtHome:
            Next(a,a.Home)<0?Inhibit.Road:Inhibit.Open);
        if(homeBound&&outside)f.Priority[(int)Work.Return]=Math.Max((byte)2,f.Priority[(int)Work.Return]);
        f.Pill=a.Refining||a.Rank==0&&(MissingPills(a)==0||a.Xp<Need(a)||a.Retry>Tick)&&
            CanAffordPills(a)&&RefiningBlock(a)=="";
        if(f.Pill&&PrioritizesDose(a))f.Priority[(int)Retreat]=4;
        bool ready=a.Rank<4&&(a.Xp>=Need(a)||f.Pill);
        if(a.Act==Retreat)f.Seclusion=a.Until-a.Since;
        else if(ready)f.Seclusion=f.Pill?RefiningTicks:RetreatTicks(a);
        f.Cooldown[(int)Malice]=(byte)DemonCooldown(a.Demon);
        Put(f,Malice,a.Demon*I("malicePower"),a.Demon==0?Inhibit.NoStrain:Inhibit.Open);
        Put(f,Retreat,125,a.Rank>=4?Inhibit.Peak:a.Rank==3&&a.Roots!=31?Inhibit.Roots:
            !ready?Inhibit.NotReady:a.Act!=Retreat&&a.End<=Tick+f.Seclusion?Inhibit.ShortLife:Inhibit.Open);
        bool strained=a.Devil||a.Stress>70||a.DarkPath&&a.Stress>C("releaseStress");
        if(!strained&&a.Demon>0)f.Priority[(int)Calm]=1;
        Put(f,Calm,(strained?50+a.Stress:20),strained||a.Demon>0?Inhibit.Open:Inhibit.NoStrain);
        Put(f,Heal,200,a.Act==Heal&&a.Until>Tick?Inhibit.Open:Inhibit.NoWound);
        var patient=Wounded(a,out var aidBlock);
        f.Patient=patient?.Id??0;
        Put(f,Aid,(patient?.Id==a.Teacher?170:105)*(1+a.Affinity(f.Patient)/100d),
            patient==null?aidBlock:Inhibit.Open);
        var wanted=visitor??PersonalVisit(a);
        var friend=wanted??(a.KnowsPerson(a.Friend)?Get(a.Friend):null);f.Friend=friend?.Id??0;
        // An invitation can still go out by message. Without one, judge the road only
        // from the last known meeting place, never the hidden location of a friend.
        bool NoVisitRoute(Actor person){
            int last=VisitSite(a,person);
            return last>=0&&last!=a.Site&&!CanMessage(a,last)&&Next(a,last)<0;
        }
        Put(f,Visit,(wanted==null?(near+far)*.75:near+far+45)*(1+a.Affinity(f.Friend)/100d),
            friend==null||!KnownGuest(a,friend)?Inhibit.NoFriend:Shuns(a,friend.Id)?Inhibit.Distrust:a.Plan!=null?Inhibit.Promised:
            InConversation(a,friend)?Inhibit.Nearby:NoVisitRoute(friend)?Inhibit.Road:trip!=Inhibit.Open&&(wanted==null||trip!=Inhibit.Abroad)?trip:Inhibit.Open);
        var letter=a.Invitation;
        Put(f,Keep,letter==null?0:200,letter==null?a.Incoming is {Depart:>0}?Inhibit.Promised:
            a.Incoming!=null?Inhibit.Awaiting:Inhibit.NoPromise:
            letter.Depart==0?Inhibit.Awaiting:letter.Depart>Tick?Inhibit.Promised:Inhibit.Open);
        bool inaccessible=false;
        for(int n=0;n<shrines.Count;n++){
            // Rotate the first clue per person and year without rolling the world RNG.
            int pos=(int)((a.Id+Tick/Year+n)%shrines.Count);
            var law=shrines[pos];
            if(!law.RuinOpen||!SensesRuin(a,law.Shrine)||law.Shrine==a.Site||!CanStudy(a,law))continue;
            if(Next(a,law.Shrine)<0){inaccessible=true;continue;}
            f.Ruin=law.Shrine;f.Relic=law.Id;break;
        }
        Put(f,Explore,(near+far)*.35*experience*(a.Aim==Aspiration.Study?1.8:1),f.Ruin<0?(inaccessible?Inhibit.Road:Inhibit.NoTrace):trip);
        bool unique=false;
        foreach(int id in a.Arts)if(AwaitingPupil(a,id)){unique=true;break;}
        if(a.Arts.Count>0)foreach(int id in a.Pupils){
            if(Get(id) is not {} pupil||!Receptive(pupil,Learn))continue;
            int law=CanPass(a,pupil);if(law<0)continue;
            f.Student=PreferredPupil(a,pupil,law);break;
        }
        if(Get(a.Teacher) is {} master&&Receptive(master,Teach)&&CanPass(master,a)>=0)f.Teacher=master.Id;
        double mentor=experience*(a.Goal==3?2:1)*(unique?2:1);
        bool urgent=unique&&a.Left(Tick)<=I("legacy");
        Put(f,Teach,60*mentor,a.Arts.Count==0?Inhibit.NoLaw:f.Student==0?Inhibit.NoStudent:Inhibit.Open);
        if(f.Student==0&&a.Ties?.Cases!=null)foreach(int id in a.Pupils){
            if(Get(id) is not {} pupil||pupil.Site!=a.Site||!Shuns(a,id))continue;
            f.Stops[(int)Teach]=(byte)Inhibit.Distrust;break;
        }
        Put(f,Learn,80*(a.Aim==Aspiration.Study?1.9:a.Goal==0?1.5:1),f.Teacher==0?Inhibit.NoMaster:Inhibit.Open);
        bool needsHeir=a.Knows(SecretArt.Yin)&&a.Pupils.Count==0&&a.Left(Tick)<=15;
        Put(f,Seek,(needsHeir?90:15)*mentor,a.Arts.Count==0?Inhibit.NoLaw:a.Pupils.Count>=PupilLimit?Inhibit.NoRoom:f.Student!=0?Inhibit.NoNeed:Inhibit.Open);
        if(urgent){f.Priority[(int)Teach]=4;f.Priority[(int)Seek]=Math.Max((byte)3,f.Priority[(int)Seek]);}
        if(needsHeir)f.Priority[(int)Seek]=Math.Max((byte)3,f.Priority[(int)Seek]);
        SocialChoices(a,f,patient,trip);
        if(inviter!=null)Put(f,Keep,160+Gratitude(a,inviter.Id)*4+a.Affinity(inviter.Id));
        Stakes(a,f,prize);
        FamilyChoices(a,f);
        if(AccompanyFamily(a)){
            f.Weight[(int)Away]*=.08f;f.Weight[(int)Wander]*=.08f;f.Weight[(int)Stroll]*=.2f;
            f.Weight[(int)Explore]*=.2f;f.Weight[(int)Visit]*=.2f;
            f.Weight[(int)Work.Return]*=.05f;f.Priority[(int)Work.Return]=1;
            f.Weight[(int)Talk]*=1.5f;
        }
        Span<int> axes=stackalloc int[8];
        DecisionAxes(a,axes);
        foreach(var k in Mind.Nodes)f.Personality[(int)k]=(byte)Method(k,axes[Axis(k)]);
        if(prize is {} decision)WeighDivisionStyle(a,decision,axes,f);
        Span<int> influence=stackalloc int[Mind.Size];influence.Clear();
        Span<int> magnitude=stackalloc int[Mind.Size];magnitude.Clear();
        // New links all lead to event-only nodes. Do not evaluate them on unrelated decisions.
        bool eventActive=a.Demon>0||prize!=null||f.Case!=null||f.CompanionId!=0;
        int edges=eventActive?Mind.Links.Length:Mind.CommonLinks;
        if(!eventActive)Array.Clear(f.Flow,edges,f.Flow.Length-edges);
        // One activation per node, shared across all of its outgoing connections.
        Span<byte> signal=stackalloc byte[Mind.Size];
        foreach(var k in Mind.Nodes.AsSpan(0,eventActive?Mind.Nodes.Length:Mind.CommonNodes)){
            int i=(int)k;
            int power=k switch{
                Keep=>f.Plan is {Depart:>0}?5:0,
                Summon or Invite=>f.Plan?.Purpose==k?5:0,
                Plea=>f.Request?.Helper==a.Id?5:0,
                Heal when a.InjuryUntil>Tick=>5,
                Talk when a.Friend>0=>5,
                Learn when a.Teacher!=0=>5,
                Wander when a.Goal==1=>5,
                Work.Return when a.Goal==4=>5,
                Meditate when a.Goal==0=>5,
                Teach when a.Goal==3=>5,
                Heal or Teach or Learn or Aid or Work.Return or Share or Hoard or Revenge or Reconcile or Malice=>Math.Min(5,(int)m.Practice[i]),
                _=>Math.Min(5,m.Practice[i]+(int)f.Preference(k,a)/36)
            };
            signal[i]=m.Bias[i]==2&&!(k==Calm&&a.Devil)?(byte)0:(byte)(power*tracePower/5);
        }
        for(int n=0;n<edges;n++){
            var edge=Mind.Links[n];
            if(edge.To==Malice&&a.Demon==0){f.Flow[n]=0;continue;}
            bool heard=edge.From==Heal&&edge.To==Aid&&(patient!=null||a.Act==Aid)||
                edge.From==Visit&&edge.To==Keep&&f.Plan?.Purpose==Visit;
            f.Flow[n]=heard&&m.Bias[(int)edge.From]!=2?(byte)tracePower:signal[(int)edge.From];
            magnitude[(int)edge.To]+=f.Flow[n];
        }
        // Share the budget across all incoming paths. The percentages on the panel
        // are the very same signed contributions used below.
        for(int n=0;n<edges;n++){
            var edge=Mind.Links[n];
            int sum=magnitude[(int)edge.To];
            if(sum>tracePower)f.Flow[n]=(byte)(f.Flow[n]*tracePower/sum);
            influence[(int)edge.To]+=f.Signal(n);
        }
        foreach(var k in Mind.Nodes){
            int i=(int)k;
            bool urgentCare=k==Heal||k==Calm&&a.Devil;
            if(urgentCare)f.Priority[i]=5;
            else if(m.Bias[i]==1)f.Priority[i]=(byte)Math.Min(4,f.Priority[i]+1);
            long rest=k==Retreat&&f.Pill?0:RetryAfter(a,k),until=Math.Max(rest,m.Ready[i]);
            f.Wait[i]=(ushort)Math.Clamp((until-Tick+Month-1)/Month,0,ushort.MaxValue);
            if(urgentCare)f.Wait[i]=0;
            if(!urgentCare){
                if(m.Bias[i]==2)f.Stops[i]=(byte)Inhibit.Muted;
                else if(until>Tick&&f.Block(k)!=Inhibit.AlreadyPaired)f.Stops[i]=(byte)(rest>=m.Ready[i]?Inhibit.Delayed:Inhibit.Cooling);
            }
            if(Solitary(a)&&NeedsCompany(k))f.Stops[i]=(byte)Inhibit.Solitary;
            if(f.Weight[i]==0){f.Reluctance[i]=0;continue;}
            double heart=f.HeartFactor(k,a);
            double practice=1+Math.Min(5,(int)m.Practice[i])*tracePower/500d;
            double reluctance=m.Failure[i]!=0&&m.Again[i]<=Tick?Memory(m.Again[i]+MemorySpan):0;
            if(k==Meditate&&m.Sitting>=2&&m.Bias[i]!=1)
                reluctance=(1-Math.Pow(1-C("memory")/100,m.Sitting-1))*(1-.5*pressure);
            f.Reluctance[i]=(byte)Math.Clamp(Math.Round(100*reluctance),0,95);
            f.Weight[i]*=(float)(heart*practice*(1+influence[i]/100d)*(m.Previous==k?1+resolvePower/100d:1)*(m.Bias[i]==1?1.5:1)*(1-f.Reluctance[i]/100d));
        }
        if(prize!=null){
            foreach(var k in Mind.Nodes)if(k is not (Share or Hoard))f.Stops[(int)k]=(byte)Inhibit.Allocating;
        }else if(f.Plan is {Depart:>0})HonorPromise(a,f);
        else if(patient!=null)WeighPlea(a,patient,f);
    }
}
