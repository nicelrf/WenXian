using static WenXian.Sim.Work;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Score each motive first. Neutral motives have no say in that particular choice.
public sealed record NatureProfile(string Name,string Description,
    double Giving=50,double Mercy=50,double Candor=50,double Trust=50,double Courage=50,double Drive=50,
    double Discipline=50,double Curiosity=50,double Social=50,double Family=50,double Prudence=50,double Loyalty=50,
    double Fairness=50,double Honesty=50,double Authority=50,double Independence=50,
    double StatusBias=0)
{
    double[]? actions;
    public double Score(Work k)=>actions!=null&&Mind.IsNode(k)?actions[(int)k]:Single(k);
    double Single(Work k)=>k switch{
        Meditate=>(2*Discipline+Prudence+100-Social)/4,
        Talk=>(2*Social+Candor)/3,
        Away=>(Social+Curiosity+Courage)/3,
        Wander=>(2*Curiosity+Courage+Independence+100-Family)/5,
        Work.Return=>Family,
        Heal=>Prudence,
        Retreat=>(2*Drive+Discipline+Courage)/4,
        Seek=>(2*Giving+Trust+Social+Authority)/5,
        Teach=>(2*Giving+Loyalty+Fairness)/4,
        Learn=>(2*Curiosity+Discipline+Trust)/4,
        Calm=>(2*Discipline+Prudence+100-Drive)/4,
        Visit=>(Social+2*Loyalty)/3,
        Explore=>(2*Curiosity+Courage+Drive)/4,
        Stroll=>(Curiosity+100-Discipline+100-Drive)/3,
        Aid=>(3*Giving+4*Mercy+Courage+2*Loyalty)/10,
        Keep=>(7*Honesty+2*Loyalty+Discipline)/10,
        Summon=>(Social+Loyalty+Giving+Authority)/4,
        Plea=>(Trust+Social+Prudence+200-2*Independence)/5,
        Invite=>(2*Trust+Social+Giving+100-Independence)/5,
        Share=>(3*Giving+Fairness+Trust+(Mercy+50)*.5)/6,
        Hoard=>100-Score(Share),
        Revenge=>(3*(100-Mercy)+Drive+Courage+100-Discipline)/6,
        Reconcile=>(3*Mercy+Trust+Discipline+100-Drive)/6,
        Court=>(Trust+Social+Family)/3,
        Raise=>(2*Family+Giving+Loyalty)/4,
        Malice=>(3*(100-Mercy)+100-Discipline)/4,
        _=>50
    };

    // Each additional like-minded motive fills part of the remaining room.
    // Opposing evidence is accumulated separately and cancels symmetrically.
    internal static double Together(double a,double b,double c=50){
        static double Space(double v)=>Math.Min(1,v*.02);
        return Math.Clamp(50+50*(Space(a)*Space(b)*Space(c)-Space(100-a)*Space(100-b)*Space(100-c)),0,100);
    }
    // At most 10,944 profiles. The same immutable profile serves everyone with
    // the same ordered keys. No strings, delegates or per-motive loops per tick.
    static readonly NatureProfile?[] combined=new NatureProfile?[43*43*43];
    internal static NatureProfile Combine(int[] ids){
        var a=World.Natures[ids[0]];
        if(ids.Length==1)return a;
        int key=(ids[0]*43+ids[1])*43+(ids.Length==3?ids[2]+1:0);
        if(System.Threading.Volatile.Read(ref combined[key]) is {} known)return known;
        var b=World.Natures[ids[1]];
        var c=ids.Length==3?World.Natures[ids[2]]:null;
        double Join(Func<NatureProfile,double> read)=>Together(read(a),read(b),c==null?50:read(c));
        var profile=new NatureProfile(a.Name+"、"+b.Name+(c==null?"":"、"+c.Name),"",
            Join(n=>n.Giving),Join(n=>n.Mercy),Join(n=>n.Candor),Join(n=>n.Trust),
            Join(n=>n.Courage),Join(n=>n.Drive),Join(n=>n.Discipline),Join(n=>n.Curiosity),
            Join(n=>n.Social),Join(n=>n.Family),Join(n=>n.Prudence),Join(n=>n.Loyalty),
            Join(n=>n.Fairness),Join(n=>n.Honesty),Join(n=>n.Authority),Join(n=>n.Independence),
            Math.Max(a.StatusBias,Math.Max(b.StatusBias,c?.StatusBias??0)));
        profile.actions=new double[Mind.Size];
        foreach(var k in Mind.Nodes)profile.actions[(int)k]=Together(a.Score(k),b.Score(k),c?.Score(k)??50);
        return System.Threading.Interlocked.CompareExchange(ref combined[key],profile,null)??profile;
    }
}

public sealed partial class Actor {
    int[] natureIds=[];
    // Persist only canonical keys. Never retain a reference to a placement form.
    [JsonIgnore] public NatureProfile Temper {get;private set;}=null!;
    [JsonIgnore] internal ReadOnlySpan<int> NatureKeys=>natureIds;
    // Immutable snapshot: NatureIds replaces the backing array on every change.
    [JsonIgnore] internal int[] NatureSnapshot=>natureIds;
    public int[] NatureIds {
        get=>(int[])natureIds.Clone();
        set{
            if(World.NatureError(value,false) is {Length:>0} error)throw new InvalidDataException(error);
            natureIds=(int[])value.Clone();
            Array.Sort(natureIds);
            Temper=NatureProfile.Combine(natureIds);
        }
    }
}

public sealed partial class World {
    public static readonly string[] NatureGroups=["利益取舍","善恶本心","待人处世","情义立场","恩怨态度","权力倾向","人生追求"];
    // The order is the save id. Six per row, no statistical dependence on MBTI.
    public static readonly NatureProfile[] Natures=[
        new("自私","分利先顾自己，救人前先算代价",Giving:0,Mercy:30,Drive:80,Prudence:80,Loyalty:20,Fairness:15),
        new("无私","愿为旁人耽搁修行，也愿分享所得",Giving:100,Mercy:80,Drive:30,Courage:75,Loyalty:85,Fairness:85),
        new("贪婪","得了机缘还想独占，见财更易动心",Giving:5,Drive:95,Prudence:75,Honesty:20,Fairness:10),
        new("知足","够用便好，少为争夺资财冒险",Giving:65,Drive:15,Prudence:35,Courage:25,Fairness:65),
        new("慷慨","愿分所得，也愿让门人取用公产",Giving:100,Prudence:10,Trust:80,Social:70,Fairness:75),
        new("吝啬","财物多留自用，对门人请领较苛刻",Giving:0,Prudence:100,Trust:30,Candor:30),

        new("善良","见伤愿救，遇怨愿给人留条退路",Mercy:100,Giving:80,Trust:70,Drive:30,Discipline:65),
        new("邪恶","少有怜悯，见有利可图便易害人",Mercy:0,Giving:15,Trust:20,Drive:85,Courage:75,Discipline:25,Fairness:15),
        new("仁慈","不愿见人受苦，敌人求饶也肯放过",Mercy:100,Giving:70,Discipline:80,Drive:15,Courage:40),
        new("残暴","结怨多想追究，敌人败逃也少留情",Mercy:0,Courage:95,Drive:90,Discipline:10,Authority:85),
        new("公正","传法少徇亲疏，分所得讲求公平",Fairness:100,Candor:90,Discipline:80,Giving:70,Honesty:90),
        new("偏私","传法先顾亲近的人，分润也有偏心",Fairness:0,Loyalty:85,Family:90,Giving:25,Candor:30),

        new("真诚","愿以实情相告，少为独得机缘说谎",Honesty:100,Candor:90,Trust:85,Giving:65,Social:70,Loyalty:70),
        new("深沉","行踪与打算少外露，凡事先思后行",Candor:5,Trust:25,Social:25,Prudence:95,Discipline:85),
        new("虚伪","表面亲近，私下更易隐瞒独得的好处",Honesty:0,Candor:20,Trust:30,Social:85,Giving:25,Prudence:80),
        new("坦荡","有话直说，所得与打算愿让人知道",Candor:100,Honesty:90,Trust:75,Social:80,Courage:75),
        new("圆滑","善于周旋，少把底细和盘托出",Candor:25,Social:95,Prudence:90,Trust:35,Discipline:75),
        new("质朴","待人实在，喜欢安居用功",Candor:85,Honesty:90,Family:80,Trust:90,Discipline:75,Curiosity:25),

        new("重情","常念亲友，久别想相见，遇难肯相助",Loyalty:100,Family:95,Social:75,Giving:70),
        new("薄情","少念旧日交情，师友相求也难动心",Loyalty:0,Giving:25,Family:10,Mercy:30,Social:30),
        new("忠义","受人之托肯担险，师门有难愿回援",Loyalty:100,Giving:80,Courage:90,Honesty:90,Discipline:85),
        new("势利","看重对方强弱，更愿亲近高境修士",Loyalty:10,Giving:20,Trust:30,Social:80,Drive:85,Fairness:10,Prudence:85,StatusBias:100),
        new("守信","纵有别的机缘，也愿先践旧约",Honesty:100,Loyalty:95,Discipline:95,Fairness:75),
        new("寡信","有利可图，答应过的事也会改口",Honesty:0,Loyalty:10,Discipline:10,Drive:80,Curiosity:80),

        new("宽厚","受了委屈也肯相让，更愿化解旧怨",Mercy:95,Trust:80,Discipline:80,Drive:10,Courage:30),
        new("狭隘","一点嫌隙也难释怀，有怨更想讨还",Mercy:5,Trust:10,Discipline:20,Drive:85,Fairness:25),
        new("刚烈","受辱敢当面追问，势弱也不易退让",Courage:100,Drive:90,Discipline:25,Independence:90,Candor:85),
        new("忍让","遇事先忍一时，少与强敌正面相争",Courage:15,Drive:20,Discipline:95,Prudence:80,Mercy:70),
        new("好斗","乐于切磋，遇有争端更愿动武",Courage:100,Drive:100,Social:75,Prudence:20,Mercy:20),
        new("平和","不喜比试争锋，遇事愿先谈和",Mercy:85,Drive:5,Courage:25,Discipline:90,Trust:75),

        new("霸道","喜执掌宗门，对外更愿以势压人",Authority:100,Independence:90,Drive:90,Courage:90,Mercy:25),
        new("谦和","少争权位，愿听人劝、向人请教",Authority:5,Drive:20,Social:80,Trust:80,Curiosity:80,Mercy:75),
        new("桀骜","不愿受人约束，更爱独行自决",Independence:100,Courage:90,Drive:85,Trust:15,Family:20,Discipline:25),
        new("顺从","愿听师门安排，更愿响应召集",Independence:10,Authority:10,Loyalty:85,Discipline:90,Trust:75),
        new("独立","遇事先靠自己，偏好独行与自建洞府",Independence:100,Social:20,Curiosity:80,Prudence:75,Family:25),
        new("依附","愿投身山门，遇事倾向求助与结伴",Independence:0,Trust:90,Social:80,Family:80,Courage:20),

        new("进取","肯下苦功，也愿远行寻法、开宗立业",Drive:100,Discipline:95,Curiosity:90,Courage:75,Authority:75),
        new("安逸","偏爱安居闲游，不急着冒险争先",Drive:5,Discipline:15,Courage:10,Family:95,Curiosity:20),
        new("好胜","喜与同境争先，常想早日冲关",Drive:100,Courage:85,Discipline:80,Mercy:30),
        new("淡泊","少为名利争执，更愿清静修行",Drive:0,Mercy:75,Social:30,Authority:5,Prudence:30,Giving:70),
        new("执着","认准的事不易放下，受挫也想再试",Discipline:100,Drive:90,Courage:80,Curiosity:25,Loyalty:85),
        new("洒脱","少为旧事所缚，乐于随兴远游",Mercy:90,Drive:20,Family:20,Curiosity:90,Prudence:20,Independence:85)
    ];
    // Exclude direct contradictions, including those crossing group boundaries.
    // A private person can be honest, and a malicious one can still love family.
    static readonly (string Left,string Right)[] oppositeNatures=[
        ("自私","无私"),("贪婪","知足"),("慷慨","吝啬"),
        ("善良","邪恶"),("仁慈","残暴"),("公正","偏私"),
        ("真诚","虚伪"),("深沉","坦荡"),("圆滑","质朴"),
        ("重情","薄情"),("忠义","势利"),("守信","寡信"),
        ("宽厚","狭隘"),("刚烈","忍让"),("好斗","平和"),
        ("霸道","谦和"),("桀骜","顺从"),("独立","依附"),
        ("进取","安逸"),("好胜","淡泊"),("执着","洒脱"),
        ("无私","贪婪"),("无私","吝啬"),("善良","残暴"),("邪恶","仁慈"),
        ("虚伪","坦荡"),("虚伪","质朴"),("忠义","寡信"),("忠义","薄情"),
        ("贪婪","淡泊"),("宽厚","残暴"),("刚烈","顺从"),("霸道","顺从"),
        ("桀骜","依附"),("好斗","忍让"),("势利","淡泊")
    ];
    static readonly bool[,] conflicts=BuildConflicts();
    static bool[,] BuildConflicts(){
        var lookup=Natures.Select((n,i)=>(n.Name,i)).ToDictionary(x=>x.Name,x=>x.i);
        var matrix=new bool[Natures.Length,Natures.Length];
        foreach(var (left,right) in oppositeNatures){
            int i=lookup[left],j=lookup[right];
            matrix[i,j]=matrix[j,i]=true;
        }
        return matrix;
    }
    public static int ConflictWith(ReadOnlySpan<int> chosen,int candidate){
        foreach(int i in chosen)if(conflicts[i,candidate])return i;
        return -1;
    }
    internal static string NatureError(int[]? ids,bool allowRandom){
        if(ids==null||ids.Length>3||!allowRandom&&ids.Length==0)return "每人须有一至三种心性";
        for(int i=0;i<ids.Length;i++){
            int id=ids[i];
            if((uint)id>=Natures.Length)return "心性不存在";
            var earlier=ids.AsSpan(0,i);
            if(earlier.Contains(id))return "心性不能重复";
            int other=ConflictWith(earlier,id);
            if(other>=0)return Natures[id].Name+"与"+Natures[other].Name+"不可兼有";
        }
        return "";
    }

    // Pick a size first, then one legal unordered combination in that size.
    // No retry cap or order bias, and no extra calls to the world random stream.
    static readonly (int A,int B,int C)[][] combinations=NatureChoices();
    static (int,int,int)[][] NatureChoices(){
        var pairs=new List<(int,int,int)>();var triples=new List<(int,int,int)>();
        for(int a=0;a<Natures.Length;a++)for(int b=a+1;b<Natures.Length;b++){
            if(conflicts[a,b])continue;
            pairs.Add((a,b,-1));
            for(int c=b+1;c<Natures.Length;c++)
                if(!conflicts[a,c]&&!conflicts[b,c])triples.Add((a,b,c));
        }
        return [pairs.ToArray(),triples.ToArray()];
    }
    internal static int[] DrawNatures(int seed,int id){
        uint size=1+IdentityRoll(seed,id,60318)%3;
        uint roll=IdentityRoll(seed,id,60319);
        if(size==1)return [(int)(roll%Natures.Length)];
        var pool=combinations[size-2];
        var (a,b,c)=pool[roll%pool.Length];
        return size==2?[a,b]:[a,b,c];
    }
    [JsonIgnore] public int NatureWeight {get;private set;}
    public double BlendNature(double mbti,double nature)=>Mix(mbti,nature,NatureWeight);

    // Rules that use a disposition directly still respect the off setting.
    // Keep the actual profile for character records and changes through experience.
    static readonly NatureProfile neutralNature=new("","");
    internal NatureProfile BehaviorNature(Actor p)=>NatureWeight==0?neutralNature:p.Temper;
    bool HasBehaviorNature(Actor p,string name)=>NatureWeight!=0&&HasNature(p,name);
    double RankPreference(Actor p,Actor peer)=>BlendNature(0,p.Temper.StatusBias*.01*Math.Clamp(peer.Rank-p.Rank,-2,2));
    internal static double Mix(double mbti,double nature,int percent)=>
        (mbti*(100-percent)+nature*percent)/100d;
    // One-off preferences have a stable threshold. Reconsidering or opening
    // the inspector cannot reroll them or advance the world's random stream.
    bool Leans(Actor p,int channel,bool byType,double byNature)=>
        IdentityRoll(Seed,p.Id,channel)%10000<BlendNature(byType?100:0,byNature)*100;
    double CrossingInterest(Actor p)=>PersonalChance(C("crossChance"),50+(p.Values[1]-50)*.2,
        (p.Temper.Curiosity+p.Temper.Courage+100-p.Temper.Family)/3);
    // A yes/no response uses the same odds as two opposing motives. The
    // caller supplies the circumstances as a prior, never a second blend.
    static double Odds(double basis,double logRatio){
        if(basis<=0||basis>=100)return Math.Clamp(basis,0,100);
        if(logRatio==0)return basis;
        return 100*basis/(basis+(100-basis)*Math.Exp(-logRatio));
    }
    public double PersonalChance(double baseline,double method,double nature)=>
        Odds(baseline,(BlendNature(Math.Clamp(method,0,100),Math.Clamp(nature,0,100))-50)*.114);
    public double PersonalChance(double baseline,Actor p,Work k)=>Odds(baseline,(Disposition(p,k)-50)*.114);
    internal static int Method(Work k,int axis){
        // A preference for making quick decisions does not imply selfishness.
        // Use a narrow style range for moral actions, a wider one for routines.
        double scale=k switch{
            Share or Hoard=>0,
            Keep or Aid or Revenge or Reconcile or Malice=>.10,
            Raise or Court or Teach or Seek or Summon or Plea or Invite=>.30,
            _=>.55
        };
        return (int)Math.Round(50+(axis-50)*scale);
    }
    public double Disposition(Actor p,Work k){
        int axis=Axis(k),value=p.Values[axis];
        if(p.Arts.Count!=0){
            Span<int> axes=stackalloc int[8];DecisionAxes(p,axes);
            value=axes[axis];
        }
        return BlendNature(Method(k,value),p.Temper.Score(k));
    }
}
