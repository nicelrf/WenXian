namespace WenXian.Sim;

// Body stays fixed across all life stages. Series S and M use the everyday atlas.
public readonly record struct Attire(char Series,int Number,int Dye,char Body)
{
    public bool Fancy=>Series==Body;
    internal static Attire Daily(int code,char body)=>code<=4?new('S',code,0,body):new('M',1+(code-5)/11,(code-5)%11,body);
    // Preserve the resolved outfit before succession and inheritance change it.
    // 1..48 are everyday styles, then 100 gowns in five dyes each. Zero means no portrait recorded.
    internal const int ElderFlag=1<<10;
    internal ushort Remember(bool elder){
        int code=Fancy?49+(Number-1)*5+Dye:Series=='S'?Number:5+(Number-1)*11+Dye;
        return (ushort)(code|(elder?ElderFlag:0));
    }
    internal static bool ValidMemory(ushort key)=>key==0||(key&~ElderFlag) is >=1 and <=548;
    internal static Attire Recall(ushort key,char body){
        int code=key&~ElderFlag;
        return code<=48?Daily(code,body):new(body,1+(code-49)/5,(code-49)%5,body);
    }
    public static readonly string[] Silks=["原色","朱砂","碧潭","霁蓝","藤紫"];
    public static readonly string[] Tones=["原色","朱砂","柿橙","银杏","桃花","藤紫","春竹","碧潭","天青","藏蓝","霜墨"];
    static readonly string[] Plain=["原麻长衫","洗蓝短褂","栗褐短褙","烟灰冬袍"];
    static readonly string[] School=["叠岫","青芽","照野","方庭"];
    public string Title=>Series switch{
        'S'=>"散修服 · "+Plain[Number-1],
        'M'=>"校服 · "+School[Number-1]+" · "+Tones[Dye],
        _=>$"{Series}{Number:000} · {Silks[Dye]}"
    };
    // Keep the original portrait identity rolls. The second roll also selects the
    // adult body and serves as a preference, never as an entitlement.
    internal static (int Face,char Body,int Favourite,int Dye,int Hair,int Eyes,int Style) Identity(int seed,int id,bool female){
        uint state=unchecked((uint)seed*0x9e3779b9u+(uint)id);
        int Pick(int n){
            uint z=unchecked(state+=0x9e3779b9u);
            z=unchecked((z^(z>>16))*0x7feb352du);
            z=unchecked((z^(z>>15))*0x846ca68bu);
            return (int)((z^(z>>16))%(uint)n);
        }
        int face=Pick(5),roll=Pick(200);
        if(female&&face==0&&roll==6)roll=106;
        char body=(female?"BD":"CP")[roll/100];
        int dye=Pick(5);
        if(body=='P'&&roll%100==43&&dye is 2 or 3)dye=0;
        return (face,body,roll%100+1,dye,Pick(5),Pick(13),Pick(100)+1);
    }
}

public sealed partial class Actor {
    // 1..4 plain, 5..48 four school patterns with eleven tones each.
    [System.Text.Json.Serialization.JsonIgnore] public int BodyIdentity=>Manuals is {Body:>0} soul?soul.Body:Id;
    public int BirthDress;
    // 0 follows current affiliation, -1 always wears the original birth outfit.
    public int WornRobe,RobeDye;
    public List<int>? Robes;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,int>? RobeAsks;
    public bool OwnsRobe(int number)=>Robes?.Contains(number)==true;
}

public sealed partial class World {
    int PlainOf(Actor p)=>1+(int)(IdentityRoll(Seed,p.Id,8200)%4);
    int UniformOf(Sect s)=>5+(int)(IdentityRoll(Seed,s.Founder,8201)%44);
    internal (int Code,Actor Parent) ParentsDress(Actor carer,Actor other){
        if(MemberOf(carer) is {} s)return (UniformOf(s),carer);
        if(MemberOf(other) is {} t)return (UniformOf(t),other);
        return (carer.BirthDress is >=1 and <=4?carer.BirthDress:PlainOf(carer),carer);
    }
    public Attire OutfitOf(Actor p)=>OutfitOf(p,p.WornRobe,p.RobeDye);
    public Attire OutfitOf(Actor p,int number,int dye){
        char body=Attire.Identity(Seed,p.BodyIdentity,Woman(p.Id)).Body;
        if(number>0)return new(body,number,dye,body);
        int code=number==0&&MemberOf(p) is {} sect?UniformOf(sect):p.BirthDress;
        if(code==0)code=PlainOf(p);
        return Attire.Daily(code,body);
    }
    public bool CanFitRobe(Actor p,int number,int dye){
        if(number is <1 or >100||dye is <0 or >4)return false;
        var look=Attire.Identity(Seed,p.BodyIdentity,Woman(p.Id));
        // Previously rejected fits remain excluded, including during try-on.
        return !(look.Body=='P'&&number==44&&dye is 2 or 3||
                 look.Body=='B'&&look.Face==0&&number==7&&p.Age(Tick)<16);
    }
    public int RobePrice=>I("robePrice");
    public static string RobeKey(int number)=>$"robe.{number:000}";
    public static string RobeTitle(int number)=>$"霓裳 · {number:000}";
    public static int RobeNumber(string key)=>key.Length==8&&key.StartsWith("robe.",StringComparison.Ordinal)&&
        int.TryParse(key.AsSpan(5),out int n)&&n is >=1 and <=100?n:0;
    static void ReceiveRobe(Actor p,int number,int dye){
        (p.Robes??=[]).Add(number);
        p.WornRobe=number;p.RobeDye=dye;
    }
    public bool BuyRobe(Actor p,int number,int dye){
        if(!CanFitRobe(p,number,dye)||!BuyTreasure(p,RobeKey(number)))return false;
        p.RobeDye=dye;return true;
    }
    public bool GiveRobe(Actor p,int number,int dye){
        if(!CanFitRobe(p,number,dye)||!GiveTreasure(p,RobeKey(number)))return false;
        p.RobeDye=dye;return true;
    }
    public bool WearRobe(Actor p,int number,int dye=0){
        if(Get(p.Id)!=p)return false;
        if(number is 0 or -1?dye!=0:!p.OwnsRobe(number)||!CanFitRobe(p,number,dye))return false;
        WithdrawRobe(p,number);
        p.WornRobe=number;p.RobeDye=dye;
        return true;
    }
    public int RobePreference(Actor p){
        int share=I("robeShare");
        if(share==0)return 0;
        if(p.Rank>=2)share=Math.Max(share,I("robe"+p.Rank));
        if(MemberOf(p) is {} s){
            if(s.Leader==p.Id)share=Math.Max(share,I("robeChief"));
            if(s.Elders.Contains(p.Id))share=Math.Max(share,I("robeElder"));
        }
        return share;
    }
    public bool RobeGrant(Actor p,int number){
        if(MemberOf(p) is not {WildCourt:true} s||!HasKit(p)||!CanFitRobe(p,number,0)||p.OwnsRobe(number)||
           p.Encounter is {MeetPriority:>0}||InMeetRite(p))return false;
        var offer=OfferFor(Catalogue()[RobeKey(number)]);
        return offer.Available(1)&&p.Available<offer.Price&&AskCash(s,p,offer.Price-p.Available,"购置霓裳",true);
    }
    internal void ConsiderRobe(Actor p){
        if(p.Robes!=null||!Free(p)||p.Plan!=null||TravelReserve(p)>0||IdentityRoll(Seed,p.Id,8202)%100>=RobePreference(p))return;
        var look=Attire.Identity(Seed,p.BodyIdentity,Woman(p.Id));
        if(!CanFitRobe(p,look.Favourite,look.Dye))return;
        var terms=OfferFor(Catalogue()[RobeKey(look.Favourite)]);
        var local=BestRobe(p,look.Favourite,look.Body,terms.Available(1)?terms.Price:int.MaxValue);
        if(local==null&&!terms.Available(1))return;
        int price=local?.Price??terms.Price;
        bool officer=MemberOf(p) is {} s&&(p.Id==s.Leader||s.Elders.Contains(p.Id));
        int reserve=p.Available-AfterRepairReserve(p,p.Available);
        if(reserve>0&&p.Available-reserve<price)return;
        if(p.Available<price&&officer)RobeGrant(p,look.Favourite);
        if(p.Available<(officer||p.Rank>=2?1L:2L)*price)return;
        if(p.Rank==0&&PillOffer.Available(MissingPills(p))&&p.Available-reserve-price<PillBill(p))return;
        if(local is {} order)BuyRobeListing(p,order,look.Dye);
        else BuyRobe(p,look.Favourite,look.Dye);
    }
    internal bool ValidClothes(Actor p){
        if(p.BirthDress is <1 or >48)return false;
        if(p.Robes is {} owned&&(owned.Count is <1 or >100||owned.Distinct().Count()!=owned.Count||
            owned.Any(n=>!CanFitRobe(p,n,0))))return false;
        if(p.RobeAsks is {} asks&&(asks.Count==0||asks.Any(q=>q.Value<=0||!p.OwnsRobe(q.Key)||q.Key==p.WornRobe)))return false;
        return p.WornRobe is 0 or -1?p.RobeDye==0:p.OwnsRobe(p.WornRobe)&&CanFitRobe(p,p.WornRobe,p.RobeDye);
    }
}
