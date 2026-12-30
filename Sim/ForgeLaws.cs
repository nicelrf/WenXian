using System.Text.Json.Serialization;
using static WenXian.Sim.Design;
using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

// One immutable recipe per design. An item never changes its tier when the maker advances.
public sealed record ForgeLaw(int Rank,int Fee,int Ore,int Hide,int Roots,int Orchids,int Flowers,int Radius,int Targets,int Wind,int Reach){
    public static bool Is(Design d)=>d is >=WindNail and <=ThunderFlags;
    public int Estimate=>Fee+Ore+Hide+Roots*Price[Root]+Orchids*Price[Orchid]+Flowers*Price[Stone];
    public int Skill=>Rank*20;
    public static IEnumerable<Formula> Catalogue(){
        Formula Make(string name,RelicForm form,string effect,int power,int rank,int fee,int ore,int hide,int roots,int orchids,int flowers,
            int radius=0,int targets=1,int wind=0,int reach=0)=>
            new(name,wind==0?GearSlot.Defense:GearSlot.Attack,rank+1,effect,form,power,4,
                new(rank,fee,ore,hide,roots,orchids,flowers,radius,targets,wind,reach));
        yield return Make("听风钉",RelicForm.Pin,"疾射单体 120%",120,1,8,4,1,1,0,0,8,1,3,165);
        yield return Make("双鱼佩",RelicForm.Jade,"预计余血≤50% 或单击损血≥20% 时挡 135% 防御",135,1,12,4,2,1,1,0);
        yield return Make("飞砂囊",RelicForm.Stamp,"金砂迸射 85% · 至多三敌",85,1,18,4,3,1,1,1,18,3,5,150);
        yield return Make("惊鸿镜",RelicForm.Mirror,"镜光 135% · 敌蓄力时 185%",135,2,28,6,2,2,1,1,10,1,4,180);
        yield return Make("玄鳞甲",RelicForm.Shield,"来势达防御 120% 时挡 175%",175,2,36,6,4,2,2,1);
        yield return Make("惊潮鼓",RelicForm.Stamp,"周身 38 步潮震 110% · 至多四敌",110,2,48,8,5,2,2,2,38,4,2,38);
        yield return Make("判命笔",RelicForm.Shuttle,"朱批 150% · 敌余血≤35% 时 215%",150,3,72,8,4,3,2,3,9,1,4,175);
        yield return Make("蜕蝉玉",RelicForm.Charm,"预计余血≤35% 且欲撤时脱身，撤退中放宽至 65%",0,3,96,8,5,3,3,4);
        yield return Make("覆岳印",RelicForm.Stamp,"内圈 175% · 外圈 100% · 五敌",100,3,128,12,5,3,4,5,28,5,8,165);
        yield return Make("贯日金簪",RelicForm.Shuttle,"近射 165% · 百十步外 230%",165,4,180,14,6,4,5,6,9,1,6,195);
        yield return Make("太虚华盖",RelicForm.Dome,"两秒减伤四成 · 每击限防御 110%",110,4,240,16,8,4,6,8);
        yield return Make("八方雷旗",RelicForm.Stamp,"引雷 145% · 至多六敌",145,4,320,18,10,4,8,10,30,6,9,190);
    }
    public int Need(int kind,int replace=0)=>kind switch{
        Root=>Roots,Orchid=>Orchids-(replace==Core?4:replace==WildLotus?2:0),
        Stone=>Flowers-(replace==Core?5:replace==WildLotus?2:0),
        WildLotus or Core when replace==kind=>1,_=>0};
    public string Inputs(int alt=0){
        var text=$"玄铁{Ore} 兽皮{Hide}";
        foreach(var k in Herbs)if(Need(k,alt)>0)text+=" "+Names[k]+Need(k,alt);
        return text+" · 炉费"+Fee+"石";
    }
    public static readonly int[] Herbs=[Root,Orchid,Stone,WildLotus,Core];
}
public sealed class ForgeBook {
    public int Author,Copies;
    public long Insight,Written;
}
public sealed partial class Workshop {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Design? Project;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Design? ToCopy;
}
public sealed partial class World {
    public SortedDictionary<Design,ForgeBook> ForgeBooks=new();
    public long[] ForgeDates=new long[4];
    [JsonIgnore] public Action<Actor,Design,string>? ForgeEvent;
    void TraceForge(Actor p,Design d,string what)=>ForgeEvent?.Invoke(p,d,what);
    internal static ForgeLaw PatternOf(Design d)=>Formula.All[(int)d].Law!;
    int RelativeWorth(Actor p,Design d,int tier,int grade,bool? group=null){
        int value=ValueOf(d,tier,grade);
        if(!ForgeLaw.Is(d))return value;
        bool crowd=group??(p.Party!=null||p.Encounter?.Unit!=null||p.Act==Work.Summon);
        bool close=p.Path==Discipline.Body&&p.Wearing(BodySlot.Weapon)?.Info.Style!=Armory.Bow;
        return value+(d switch{
            Cicada when p.SevereWound||BehaviorNature(p).Prudence>=65=>1200,
            TideDrum when close=>180,TideDrum when !close=>-120,
            SandPouch or Summit or ThunderFlags=>crowd?320:-160,
            SunPin when !close=>170,_=>0});
    }
    Gear? BattleGear(Actor p,GearSlot slot,bool group){
        var best=p.Bag.Worn(slot);
        if(IsPossessed(p)||(p.Shop.Pinned&(1<<(int)slot))!=0)return best;
        int Score(Gear g)=>RelativeWorth(p,g.Kind,g.Tier,g.Quality,group);
        foreach(var g in p.Bag.Gear){
            if(g.Info.Slot!=slot||g.Equipped||!CanPower(p,g))continue;
            if(best==null||!CanPower(p,best)||Score(g)>Score(best))best=g;
        }
        return best;
    }
    void FitForBattle(Actor p,bool group){
        // Only choose at entry. Never rotate gear to bypass recovery mid-fight.
        if(p.Bag.Gear.Count==0||IsPossessed(p))return;
        void Fit(GearSlot slot){
            if(BattleGear(p,slot,group) is not {Equipped:false} item)return;
            if(p.Bag.Worn(slot) is {} old)old.Equipped=false;
            item.Equipped=true;
        }
        Fit(GearSlot.Attack);Fit(GearSlot.Defense);
    }
    public string ForgeBlock(Actor p,Design d){
        if(!ForgeLaw.Is(d))return "非高阶法器";
        var law=PatternOf(d);
        if(!p.Shop.Knows(d))return "须先取得并研读锻造法";
        if(p.Rank<law.Rank)return "须达到"+Lore.Ranks[law.Rank];
        if(p.Shop.Forge.Skill<law.Skill)return "需炼器熟练度 "+law.Skill;
        return "";
    }
    bool Extant(Design d){
        int i=(int)d;
        foreach(var a in People)if(a.Shop.Knows(d)||a.Bag.Drawings[i]>0)return true;
        foreach(var s in Sects.Values)if(s.Drawings[i]>0||s.Stock.Drawings[i]>0||s.InTransit.Any(e=>e.Bag.Drawings[i]>0))return true;
        return Estates.Values.Any(list=>list.Any(e=>e.Bag.Drawings[i]>0));
    }
    void ConsiderForgeInsight(){
        int years=I("forgeInsightYears");
        if(years==0)return;
        for(int rank=1;rank<=4;rank++){
            if(ForgeDates[rank-1]>0&&Tick-ForgeDates[rank-1]<(long)years*Year)continue;
            Design? choice=null;
            for(int i=0;i<3;i++){
                var d=WindNail+(rank-1)*3+i;
                if(!ForgeBooks.TryGetValue(d,out var book)||(book.Written==0?Get(book.Author)==null:!Extant(d))){choice=d;break;}
            }
            if(choice is not {} design){ForgeDates[rank-1]=Tick;continue;}
            Actor? founder=null;uint best=0;
            foreach(var p in People){
                if(p.Child||p.End<=Tick||p.Rank<rank||p.Shop.Job!=Vocation.Forge||p.Shop.Forge.Skill<rank*20||
                    IsPossessed(p)||p.Act==Work.Heal||ForgeBooks.Values.Any(b=>b.Author==p.Id&&b.Written==0))continue;
                uint score=(IdentityRoll(Seed,p.Id,unchecked((int)Tick+(int)design*311))>>1)+(p.Rank==rank?0x80000000u:0);
                if(founder==null||score>best){best=score;founder=p;}
            }
            if(founder==null)break;
            ForgeDates[rank-1]=Tick;
            ForgeBooks[design]=new(){Author=founder.Id,Insight=Tick};
            FactOf(founder,Deed.Craft,"参悟出"+Formula.All[(int)design].Name+"炼造之理，拟著《"+Formula.PlanNames[(int)design]+"》",major:true);
            TraceForge(founder,design,"领悟");
        }
    }
    public bool QueueForgeCopy(Actor p,Design d){
        if(!HasKit(p)||p.Shop.Job!=Vocation.Forge||!p.Shop.Knows(d)||!ForgeBooks.TryGetValue(d,out var b)||b.Written==0||b.Copies>=5)return false;
        p.Shop.ToCopy=d;return true;
    }
    bool ForgeStudy(Actor p){
        var j=p.Shop;
        if(j.Job!=Vocation.Forge)return false;
        foreach(var (d,b) in ForgeBooks){
            if(b.Author==p.Id&&b.Written==0&&PenBook(p,d,b,true))return true;
        }
        if(j.ToCopy is {} copy){
            if(ForgeBooks.TryGetValue(copy,out var book)&&book.Copies<5)return PenBook(p,copy,book,false);
            j.ToCopy=null;
        }
        for(int i=(int)WindNail;i<Formula.All.Length;i++){
            var d=(Design)i;
            if(p.Bag.Drawings[i]==0||j.Knows(d)||!ForgeBooks.TryGetValue(d,out var b)||b.Written==0)continue;
            MasterDesign(p,d);
            return true;
        }
        return false;
    }
    bool PenBook(Actor p,Design d,ForgeBook b,bool first){
        if(p.Bag.Sheets<1||p.Bag.Ink<1)return Restock(p,false,1,1);
        p.Shop.NeedMaterials=null;
        p.Bag.Sheets--;p.Bag.Ink--;p.Bag.Drawings[(int)d]++;
        AuditSupply(2,-1,"抄录");AuditSupply(3,-1,"抄录");
        if(first){
            b.Written=Tick;p.Shop.Known|=1UL<<(int)d;
        }else{b.Copies++;p.Shop.ToCopy=null;}
        string note=(first?"著成":"抄成")+"《"+Formula.PlanNames[(int)d]+"》";
        FactOf(p,Deed.Craft,note,major:first,personal:!first);
        p.Shop.Note(Tick,note);TraceForge(p,d,first?"著书":"抄书");
        return true;
    }
    internal void ValidateForgeBooks(){
        if(ForgeDates is not {Length:4}||ForgeDates.Any(t=>t<0||t>Tick)||ForgeBooks==null)throw new InvalidDataException("锻造法年代不符");
        foreach(var (d,b) in ForgeBooks)
            if(!ForgeLaw.Is(d)||b==null||b.Author<1||b.Author>Seq||b.Copies is <0 or >5||b.Insight<=0||b.Insight>Tick||
               b.Written>Tick||b.Written!=0&&b.Written<b.Insight)throw new InvalidDataException("锻造法传本异常");
        foreach(var p in People){
            if(p.Shop.Project is {} d&&ForgeBlock(p,d)!=""||p.Shop.ToCopy is {} c&&(!ForgeLaw.Is(c)||!p.Shop.Knows(c)))throw new InvalidDataException("锻造安排不符");
            for(int i=(int)WindNail;i<Formula.All.Length;i++)if((p.Bag.Drawings[i]>0||p.Shop.Knows((Design)i))&&
                (!ForgeBooks.TryGetValue((Design)i,out var book)||book.Written<=0))throw new InvalidDataException("锻造法来源不符");
        }
    }
}
