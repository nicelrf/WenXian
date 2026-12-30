using System.Text.Json.Serialization;
using static WenXian.Sim.SecretArt;

namespace WenXian.Sim;

// Fixed manuscripts have no mortal author or lineage.
public enum SecretArt { None, Yin, Lovers, Waves, Swords, Marsh, WolfGod, Giant }
public sealed record SecretBook(SecretArt Art,string Name,int Years,string Requirement,string Detail,int Cooldown=0){
    public string GradeName=>"天阶秘籍";
    public string Key=>"secret."+(int)Art;
    public string Text=>GradeName+" · "+Requirement+" · "+(Art==Yin?"10～50 年":Art==Lovers?"先后各 15 年":Years+" 年")+" · "+Detail+
        (Cooldown==0?"":$"。持续 10 秒，冷却 {Cooldown} 秒");
}
public sealed class Course {
    public SecretArt Art;
    public long Started,Due;
    public int Mate;
}
public sealed class SecretLibrary {
    public int Known,Mark;
    public SecretArt Main;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Course>? Reading;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Dictionary<SecretArt,long>? Ready;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Manifestation? Aura;
    public int Former,Body;
    public long RebornAt,BackfireAt;
}
public sealed partial class Satchel {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public long[]? SecretCopies;
    public long CopiesOf(SecretArt art)=>SecretCopies?[(int)art-1]??0;
    internal void AddSecret(SecretArt art,long count){
        if(count==0)return;
        var copies=SecretCopies??=new long[(int)Giant];
        copies[(int)art-1]+=count;
        if(count<0&&Array.TrueForAll(copies,n=>n==0))SecretCopies=null;
    }
}
public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("manuals"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(Manuals))] public SecretLibrary? Manuals {get;set{field=value;Wake();}}
    public bool Knows(SecretArt art)=>Manuals!=null&&(Manuals.Known&(1<<(int)art))!=0;
    [JsonIgnore] public SecretArt MainSecret=>Path==Discipline.Body?Manuals?.Main??None:None;
    [JsonIgnore] public int LawOffset=>MainSecret==None?0:1;
    public Course? Reading(SecretArt book)=>Manuals?.Reading?.Find(c=>c.Art==book);
}
public sealed partial class World {
    public static readonly SecretBook[] Manuscripts=[
        new(Yin,"极阴诀",0,"心性越邪恶、负面，研习越快","余寿十年择灵根较少的弟子，余七年夺舍。失败两成，魂飞魄散"),
        new(Lovers,"颠鸾双修心诀",15,"须有道侣","双方学成后倾向一同打坐。双修时炼气 ×3，筑基 ×2，结丹 ×1.5"),
        new(Waves,"千浪诀",20,"结丹及以上 · 水灵根","仅水面遁术耗灵减半，速度 ×1.2"),
        new(Swords,"万剑一发",50,"体修 · 主修限剑","十八飞剑绕身，入阵后轮攻至多十八敌，每秒造成自身伤害的 120%",20),
        new(Marsh,"沼泽术",5,"法修 · 土灵根","朝向敌方，在其脚下布下矩形沼泽，敌人移速降低 75%",20),
        new(WolfGod,"狼神降",15,"灵修","唤两倍身形的狼神，嚎叫击退敌军，爪击造成 200% 伤害，普通灵狼暂隐",40),
        new(Giant,"巨灵神功",15,"体修 · 主修限拳","主修卸下武器。变身后身形与步幅增至五倍，攻防增至 200%，践踏落点周围所有敌人",30)
    ];
    public static SecretBook BookOf(SecretArt art)=>Manuscripts[(int)art-1];
    internal static bool SecretKey(string key,out SecretArt art){
        art=None;
        if(key.Length!=8||!key.StartsWith("secret.",StringComparison.Ordinal)||key[7] is <'1' or >'7')return false;
        art=(SecretArt)(key[7]-'0');return true;
    }
    public int StudyYears(Actor p,SecretArt art){
        if(art!=Yin)return BookOf(art).Years;
        var n=BehaviorNature(p);
        return 10+(int)Math.Round(.4*Math.Clamp(n.Mercy*.7+(n.Fairness+n.Giving+n.Honesty)*.1+
            (HasBehaviorNature(p,"邪恶")?-10:HasBehaviorNature(p,"善良")?12:0),0,100));
    }
    Actor? MateOfReader(Actor p)=>p.Family is {Mate:>0} f&&Get(f.Mate) is {Child:false} q&&q.Family?.Mate==p.Id?q:null;
    bool FitsBook(Actor p,SecretArt art)=>!p.Child&&art switch{
        Yin=>true,Lovers=>MateOfReader(p)!=null,Waves=>p.Rank>=2&&(p.Roots&4)!=0,
        Swords or Giant=>p.Path==Discipline.Body,Marsh=>p.Path==Discipline.Spell&&(p.Roots&16)!=0,
        WolfGod=>p.Path==Discipline.Spirit,_=>false
    };
    public string SecretBlock(Actor p,SecretArt art,bool instant=false){
        if(!HasKit(p))return "须由在世的成年修士研习";
        if((uint)((int)art-1)>=Manuscripts.Length)return "未找到这本秘籍";
        if(p.Knows(art))return "已习得";
        var course=p.Reading(art);
        if(course!=null&&!instant)return "正在研习";
        if(!FitsBook(p,art))return BookOf(art).Requirement;
        if(art==Lovers){
            var mate=MateOfReader(p)!;
            if(course!=null&&course.Mate!=mate.Id)return "原道侣已离开，须重新研习";
            if(mate.Reading(Lovers)!=null)return "待道侣学成后接卷";
        }
        // The second reader of a shared volume has a course but no copy in their bag.
        if(instant&&course==null&&p.Bag.CopiesOf(art)==0)return "尚未得卷";
        return "";
    }
    internal long OfferedManuals(Actor p,SecretArt art){
        long count=p.Bag.CopiesOf(art);
        bool keep=count>0&&!p.Knows(art)&&(p.Reading(art)!=null||FitsBook(p,art));
        return keep?count-1:count;
    }
    bool WantsManual(Actor p,SecretArt art)=>p.Bag.CopiesOf(art)==0&&SecretBlock(p,art)=="";
    bool TransferManual(Actor from,Actor to,SecretArt art){
        if(!WantsManual(to,art)||OfferedManuals(from,art)==0)return false;
        from.Bag.AddSecret(art,-1);
        to.Bag.AddSecret(art,1);
        return true;
    }
    void ReadHeldBooks(Actor p){
        if(p.Bag.SecretCopies==null||p.Child)return;
        foreach(var book in Manuscripts){
            if(p.Bag.CopiesOf(book.Art)>0&&!p.Knows(book.Art)&&SecretBlock(p,book.Art)=="")StartBook(p,book.Art);
        }
    }
    void StartBook(Actor p,SecretArt art,bool record=true){
        var library=p.Manuals??=new();
        int years=StudyYears(p,art);
        var mate=art==Lovers?MateOfReader(p):null;
        (library.Reading??=[]).Add(new(){Art=art,Started=Tick,Due=Tick+years*Year,Mate=mate?.Id??0});
        if(record)FactOf(p,Deed.Learn,$"开始研习《{BookOf(art).Name}》，预计历时{Lore.CN(years)}年",mate?.Id??0,personal:true);
    }
    public string InstantSecret(Actor p,SecretArt art){
        string block=SecretBlock(p,art,instant:true);
        if(block!="")return block;
        if(p.Reading(art) is {} course){
            var list=p.Manuals!.Reading!;
            list.Remove(course);
            if(list.Count==0)p.Manuals.Reading=null;
        }
        MasterSecret(p,art,art==Lovers?MateOfReader(p):null,"受天道点拨，即刻悟透");
        return "";
    }
    void MasterSecret(Actor p,SecretArt art,Actor? mate,string reason){
        (p.Manuals??=new()).Known|=1<<(int)art;
        string title="《"+BookOf(art).Name+"》";
        if(mate!=null&&DualPartner(p)==mate){
            RecordDualStudy(p,mate,reason+title+"，");
            RecordDualStudy(mate,p,"");
        }else LifeEvent(p,Deed.Learn,reason+title,mate!=null?$"{title}已经悟透。与{mate.Name}相聚时，可以一同参详。":
            $"{title}的法门已然悟透，须得谨慎施展。",mate?.Id??0);
        if(mate!=null&&!mate.Knows(art)&&mate.Reading(art)==null)StartBook(mate,art);
        if(!p.ManualArts&&art is Swords or Giant)AutoSecret(p);
        if(p.Bag.CopiesOf(art)>0)RefreshOffers(p);
    }
    void StudyBooks(Actor p,SecretLibrary library){
        if(library.Aura is {} aura&&Tick-aura.Start>=10*TickRate)library.Aura=null;
        if(library.Reading is {} list){
            for(int i=list.Count-1;i>=0;i--){
                var c=list[i];var art=c.Art;
                if(c.Due>Tick&&(c.Mate==0||p.Family?.Mate==c.Mate))continue;
                var mate=c.Mate>0?MateOfReader(p):null;
                list.RemoveAt(i);
                if(!FitsBook(p,art)||c.Mate>0&&mate?.Id!=c.Mate){
                    string title="《"+BookOf(art).Name+"》";
                    LifeEvent(p,Deed.Learn,"条件已失，中止研习"+title,
                        title+"只好先搁下。此前花去的功夫，尚未能学成。",c.Mate);continue;
                }
                MasterSecret(p,art,mate,"研习"+Lore.CN((int)((c.Due-c.Started)/Year))+"年，悟透");
            }
            if(list.Count==0)library.Reading=null;
        }
        if(p.Knows(Yin)&&p.End-Tick<=10*Year)YinDeadline(p,library);
    }
    public bool SelectSecret(Actor p,SecretArt art,bool manual=true){
        if(Get(p.Id)!=p||p.Manuals is not {} books||p.Encounter!=null||
            art!=None&&(art is not (Swords or Giant)||!p.Knows(art)||!FitsBook(p,art)))return false;
        var old=books.Main;books.Main=art;
        if(p.Wearing(BodySlot.Weapon) is {} weapon&&!Armory.Allows(p,weapon.Info)){
            if(ChangeBlock(p,BodySlot.Weapon,null)!=""){books.Main=old;return false;}
            ReplacePiece(p,BodySlot.Weapon,null);
        }
        if(p.Suspended is {} stopped){
            stopped.RemoveAll(id=>!p.Slotted(id));if(stopped.Count==0)p.Suspended=null;
        }
        p.ManualArts=manual;
        ClampArtSpirit(p);
        if(!p.ManualWear)ChooseWearables(p);
        RefreshOffers(p);return true;
    }
    void AutoSecret(Actor p){
        if(p.Path!=Discipline.Body||p.ManualArts||p.Encounter!=null)return;
        bool sword=p.Knows(Swords),giant=p.Knows(Giant);
        if(!sword&&!giant)return;
        var choice=sword&&(!giant||p.Wearing(BodySlot.Weapon)?.Info.Style==0)?Swords:Giant;
        if(p.MainSecret!=choice)SelectSecret(p,choice,false);
    }
    public Actor? DualPartner(Actor p){
        if(!p.Knows(Lovers)||MateOfReader(p) is not {} mate||!mate.Knows(Lovers)||
            mate.Site!=p.Site||mate.Moving||p.Moving||p.Encounter!=null||mate.Encounter!=null||p.BusyField||mate.BusyField)return null;
        return mate;
    }
    void RecordDualStudy(Actor p,Actor mate,string opening){
        if(PastOf(p).With(mate.Id).DualReady)return;
        string title="《"+BookOf(Lovers).Name+"》";
        FactOf(p,Deed.Learn,opening+$"与道侣{mate.Name}相聚，确认两人均已学成{title}",
            mate.Id,personal:true,tag:FactTag.DualReady);
        React(p,$"{mate.Name}也已悟透{title}，下次打坐便可一同参修。",ThoughtKind.TurningPoint);
    }
    public bool DualPractice(Actor p)=>p.Act==Work.Meditate&&DualPartner(p) is {Act:Work.Meditate} mate&&
        !AtBench(p)&&!AtBench(mate)&&SharedSeat(IndoorAt(p),IndoorAt(mate));
    static bool SharedSeat(Interior? a,Interior? b)=>a?.Site==b?.Site&&a?.Room==b?.Room;
    public double DualRate(Actor p)=>DualPractice(p)?p.Rank switch{0=>3,1=>2,2=>1.5,_=>1}:1;
    internal void ValidateBooks(Actor p){
        if(p.Manuals is not {} lib)return;
        if(p.Child||(lib.Known&~254)!=0||lib.Main!=None&&(lib.Main is not (Swords or Giant)||!p.Knows(lib.Main))||
           lib.Mark!=0&&(!p.Knows(Yin)||lib.Mark==p.Id||!KnownId(lib.Mark))||
           lib.BackfireAt<0||lib.BackfireAt>Tick||lib.RebornAt<0||lib.RebornAt>Tick||lib.Body!=0&&(!Past.ContainsKey(lib.Body)||!Past.ContainsKey(lib.Former))||
           lib.Reading is {} list&&(list.Count is <1 or >7||list.Any(c=>c==null||c.Art==None||!Enum.IsDefined(c.Art)||p.Knows(c.Art)||
               c.Started<0||c.Started>Tick||c.Due<=Tick||!ValidDuration(c)||(c.Art==Lovers?c.Mate==p.Id||!KnownId(c.Mate):c.Mate!=0))||
               list.Select(c=>c.Art).Distinct().Count()!=list.Count)||
           lib.Ready?.Any(x=>!Enum.IsDefined(x.Key)||x.Key< Swords||!p.Knows(x.Key)||x.Value<0||x.Value>Tick+BookOf(x.Key).Cooldown*TickRate)==true||
           lib.Aura is {} aura&&!ValidAura(p,aura))
            throw new InvalidDataException("秘籍研习、印记或神通记录异常");
        static bool ValidDuration(Course c){
            long span=c.Due-c.Started;
            return c.Art==Yin?span>=10*Year&&span<=50*Year&&span%Year==0:span==BookOf(c.Art).Years*Year;
        }
    }
}
