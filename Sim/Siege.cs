namespace WenXian.Sim;

public enum AssaultPlan { Rush, Enclose, Submit }
public enum GuardPlan { Intercept, Hold }
public sealed partial class Campaign {
    public AssaultPlan Assault;
    public GuardPlan Guard;
    public int InitialDamage,HallLoss,StoreLoss,Rescues,Relieved;
    public long Recovery;
}
public sealed partial class World {
    void PlanSiege(Campaign c,Sect a,Sect b){
        c.WingLimit=I("courtsWings");
        if(c.HallTarget<0)return;
        double power=SectPower(a),defense=SectPower(b);
        c.InitialDamage=b.Buildings.Find(x=>x.Kind==Hall.Main)?.WarDamage??0;
        c.Guard=defense<power*.75||c.InitialDamage>35?GuardPlan.Hold:GuardPlan.Intercept;
        c.Assault=power>defense*1.3&&Get(a.Leader) is {} p&&PlunderRate(p)<60&&
            b.Charter==null&&!ClientsOf(b).Any()?AssaultPlan.Submit:
            power<=defense*.85?AssaultPlan.Enclose:AssaultPlan.Rush;
    }
    static bool ValidSiege(Campaign c)=>Enum.IsDefined(c.Guard)&&Enum.IsDefined(c.Assault)&&
        c.InitialDamage is >=0 and <=100&&c.HallLoss>=0&&c.HallLoss<=100-c.InitialDamage&&
        c.StoreLoss is >=0 and <=100&&c.Rescues>=0&&c.Relieved>=0&&c.Recovery==0&&
        (c.HallTarget>=0||c.InitialDamage+c.HallLoss+c.StoreLoss==0&&c.Assault!=AssaultPlan.Submit);
    public static string AttackOrder(AssaultPlan p)=>p switch{
        AssaultPlan.Enclose=>"分路合围",AssaultPlan.Submit=>"围山招降",_=>"直取据点"
    };
    public static string DefenseOrder(GuardPlan p)=>p==GuardPlan.Hold?"收兵固守":"出门迎击";
    public bool DirectSiege(Campaign c,AssaultPlan attack,GuardPlan defense){
        if(!Campaigns.Contains(c)||Tick>=c.End||!Enum.IsDefined(attack)||!Enum.IsDefined(defense)||
            attack==AssaultPlan.Submit&&c.HallTarget<0)return false;
        c.Assault=attack;c.Guard=defense;return true;
    }
    public int HoldRequired(Campaign c){
        int full=I("warHold");
        return full-full*c.InitialDamage/300;
    }
    void DamageWorks(Campaign c,Sect defender){
        // Damage is tied to the greatest uninterrupted occupation. Repeated
        // one-tick incursions cannot farm damage, loot or surrender.
        int cap=I("courtsDamage");
        int pressure=Math.Min(cap,cap*c.Hold/HoldRequired(c));
        int hall=c.Assault==AssaultPlan.Submit?pressure/2:pressure;
        int store=c.Assault==AssaultPlan.Submit?0:Math.Max(0,pressure-cap/2);
        void Strike(Hall kind,int amount,ref int charged){
            if(amount<=charged||defender.Buildings.Find(x=>x.Kind==kind) is not {} b)return;
            int loss=Math.Min(100-b.WarDamage,amount-charged);
            if(loss<=0)return;
            charged+=loss;b.WarDamage+=loss;
        }
        Strike(Hall.Main,hall,ref c.HallLoss);Strike(Hall.Store,store,ref c.StoreLoss);
    }
    internal void RestoreBuildings(Sect s){
        if(WarOf(s)!=null||Get(s.Leader)==null||!s.Buildings.Any(b=>b.WarDamage>0))return;
        int quota=I("courtsRepair");
        int free=Math.Clamp(s.Roster.Count/4,1,quota);
        long cost=0;
        foreach(var b in s.Buildings.Where(b=>b.WarDamage>0).OrderBy(b=>b.Kind)){
            int points=(int)Math.Min(Math.Min(quota,b.WarDamage),free+(s.Has(Hall.Store)?Math.Max(0,Surplus(s)-cost):0));
            if(points<=0)break;
            int labor=Math.Min(free,points);
            free-=labor;cost+=points-labor;quota-=points;b.WarDamage-=points;
            if(b.WarDamage==0)CourtEvent(s,s.Name+"修复"+b.Title+"的战损",s.Leader);
        }
        if(cost>0){s.Stones-=cost;PostVault(s,-cost,"战后修缮");}
    }
    public bool OrderSurrender(Campaign c){
        if(CourtById(c.Attacker) is not {} a||CourtById(c.Defender) is not {} b||CharterBlock(b,a,c)!="")return false;
        CloseWar(c,"守方奉天命请降，双方罢兵，未掠公库");
        return Seal(b,a,"兵临大殿奉命请降",true);
    }
    string ResolveBreach(Campaign c,Sect winner,Sect loser){
        if(!c.Breached||c.HallTarget!=loser.Site||c.Mine>=0)return "";
        if(c.Assault==AssaultPlan.Submit&&CharterBlock(loser,winner,c)==""&&
            !IsPossessed(Get(winner.Leader)!)&&!IsPossessed(Get(loser.Leader)!)&&WantsShelter(loser,winner,true)){
            var local=Opposition(loser,winner,Policy.Peace);var remote=Opposition(winner,loser,Policy.Accept);
            Seal(loser,winner,"山门失守请降",true);
            Overruled(local);Overruled(remote);
            return "，守方献降订约，保全公库";
        }
        return CaptureWarehouse(c,winner,loser);
    }
    string SiegeResult(Campaign c){
        string note="";
        if(c.Wings.Count>0)note+="。协攻："+string.Join("、",c.Wings.Select(k=>Dynasties[k.Key].Name+k.Value.Fighters.Count+"人"));
        if(c.HallLoss>0||c.StoreLoss>0)note+=$"。大殿受损{c.HallLoss}点，库房受损{c.StoreLoss}点";
        if(c.Relieved>0)note+=$"。守军解围{c.Relieved}次";
        if(c.Rescues>0)note+=$"。掩护撤离{c.Rescues}次";
        if(c.Recovery>0)note+=$"。庇护宗拨修缮款{c.Recovery}灵石";
        return note;
    }
}
