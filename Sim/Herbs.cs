using static WenXian.Sim.Medicine;

namespace WenXian.Sim;

public sealed record HerbOrder(int Site,int Kind,bool Scout=false,int Court=0);
public readonly record struct HerbSpot(int Map,int Cell,int Kind,long Ripe,int Months,int Yield,string Habitat,int Distance2,int Find=-1){
    public bool Ready(long now)=>now>=Ripe;
    public int Specialty=>Find>=0?Find:Kind==WildLotus?Kind:-1;
}

public sealed partial class World {
    // The same small block is resolved on demand by the map, the mind and the
    // arrival check. Large worlds store only the harvested blocks, never a grid.
    const int HerbBlock=5;
    public SortedDictionary<long,long> Regrowth=new();
    static long PlotKey(int map,int x,int y)=>((long)map<<32)|((long)y<<16)|(uint)x;
    readonly List<long> expiredPlots=[];
    void PruneHerbs(){
        if(Regrowth.Count==0)return;
        expiredPlots.Clear();
        foreach(var pair in Regrowth)if(pair.Value<=Tick)expiredPlots.Add(pair.Key);
        foreach(long key in expiredPlots)Regrowth.Remove(key);
    }
    bool ValidPlots(){
        if(Regrowth==null||DrugSeq is <0 or >long.MaxValue-10000)return false;
        foreach(var (key,when) in Regrowth){
            int map=(int)(key>>32);
            if((uint)map>=Maps.Length||(key&65535)*HerbBlock>=Maps[map].Width||
               ((key>>16)&65535)*HerbBlock>=Maps[map].Height||when<1||when>Tick+Year*20)return false;
        }
        return true;
    }
    HerbSpot? HerbAt(int map,int bx,int by,int origin,bool wild,int maxDistance2=int.MaxValue,bool readyOnly=false){
        var m=Maps[map];
        uint roll=IdentityRoll(unchecked(m.Seed+Seed),by*1024+bx,4781+map);
        // Fixed pegs do not migrate into a neighbouring tile when land is flooded.
        int x=bx*HerbBlock+(int)(roll%HerbBlock),y=by*HerbBlock+(int)(roll/HerbBlock%HerbBlock);
        if((uint)x>=m.Width||(uint)y>=m.Height)return null;
        int cell=y*m.Width+x;
        int distance2=m.DistanceSquared(origin,cell);
        if(distance2>maxDistance2)return null;
        if(!m.OpenGround(cell)||m.Steps.Contains(cell)||m.Bridges.Contains(cell)||AtMineMouth(map,cell))return null;
        long ripe=Regrowth.GetValueOrDefault(PlotKey(map,bx,by));
        if(ripe==0&&(roll&0x40000000)!=0)ripe=(1+(roll>>20)%5)*Month;
        if(readyOnly&&ripe>Tick)return null;
        var point=m.Point(cell);
        if(!HouseClear(map,point.X,point.Y,point.X,point.Y))return null;
        bool bank=false,rock=false,wood=m.Cells[cell]==2;
        for(int d=0;d<8;d++){
            int k=m.Adjacent(cell,d);
            if(k<0)continue;
            if(m.Cells[k]==0)bank=true;
            if(m.Cells[k]==3)rock=true;
        }
        double qi=m.AuraBase[m.Zone(cell)];
        int r=(int)(roll>>10)%100;
        bool scarce=qi<3&&r>=80&&qi>=m.LocalHabitat(cell).Richest;
        int kind=wild&&r<(bank&&(wood||rock)?48:wood||rock?22:6)?WildLotus:
            rock&&r<70||(qi>=3||scarce)&&r>=90?Stone:
            bank&&r<70?Dew:wood&&r<60||(qi>=1||scarce)&&r>=80?Orchid:
            r%10<(wood?3:5)?Root:Dew;
        string habitat=kind==Stone&&rock?"山麓":kind==Dew&&bank?"水畔":wood?"林下":qi>=3?"灵壤":"草坡";
        int months=kind switch{Dew=>5,Root=>8,Orchid=>12,Stone=>18,_=>24};
        double vigor=m.Qi(cell,Tick);
        int find=wild&&kind!=WildLotus?MountainFind(m,cell,qi,wood,bank,rock):-1;
        if(find>=0)months=Math.Max(months,MountainMonths(find));
        months=Math.Clamp((int)Math.Round(months*I("medicineGrowth")/100d*(vigor>=5?.65:vigor<.5?1.5:1)),1,240);
        int count=kind==WildLotus?1:kind==Dew||vigor>=4||((roll>>15)&3)==0?2:1;
        return new HerbSpot(map,cell,kind,ripe,months,count,habitat,distance2,find);
    }
    public void NearbyHerbs(int map,int center,int radius,List<HerbSpot> result,bool sorted=true,bool readyOnly=false){
        result.Clear();
        if((uint)map>=Maps.Length||!Maps[map].Wild)return;
        var m=Maps[map];if((uint)center>=m.Cells.Length)return;
        int x=center%m.Width,y=center/m.Width;
        radius=Math.Clamp(radius,0,80);
        bool great=WildHerbs(map);
        for(int by=Math.Max(0,y-radius)/HerbBlock;by<=Math.Min(m.Height-1,y+radius)/HerbBlock;by++)
        for(int bx=Math.Max(0,x-radius)/HerbBlock;bx<=Math.Min(m.Width-1,x+radius)/HerbBlock;bx++)
            if(HerbAt(map,bx,by,center,great,radius*radius,readyOnly) is {} h)result.Add(h);
        if(sorted)result.Sort(static (a,b)=>a.Distance2==b.Distance2?a.Cell.CompareTo(b.Cell):a.Distance2.CompareTo(b.Distance2));
    }
    public int HerbRange(Actor p)=>Math.Min(32,Sense(p));
    HerbSpot? FindHerb(int map,int cell,int origin){
        var m=Maps[map];
        if(!m.OpenGround(cell))return null;
        var h=HerbAt(map,cell%m.Width/HerbBlock,cell/m.Width/HerbBlock,origin,WildHerbs(map));
        return h?.Cell==cell?h:null;
    }

    readonly List<HerbSpot> herbChoices=[];
    // A short detour for a visiting cultivator who already obtained beast
    // material. The host map still decides whether and when they must return.
    internal bool GatherWildHerb(Actor p){
        if(!Wild||!HasKit(p)||IsPossessed(p)||Tick<p.NextHerbs||!WildHerbs(Area[p.Site])||
            p.Bag.Doses(WildLotus)>0||C("medicineEffort")==0||MedicineBlock(p)!="")return false;
        p.NextHerbs=Tick+4*Month;
        if(p.Bag.Doses(Core)==0&&p.SavedRecipe!=7&&!Herbalist(p)&&!NeedsRestoring(p))return false;
        NearbyHerbs(Area[p.Site],ActualCell(p),8,herbChoices);
        foreach(var h in herbChoices)if(h.Kind==WildLotus&&h.Ready(Tick)&&GatherMedicine(p,h.Map,h.Cell)==""){
            if(!p.Moving)Set(p,Work.Rest,8,"采得玄霜莲，收好药材");
            return true;
        }
        return false;
    }
    public string GatherMedicine(Actor p){
        if(MedicineBlock(p) is {Length:>0} issue)return issue;
        NearbyHerbs(OnMap(p),ActualCell(p),HerbRange(p),herbChoices);
        foreach(var h in herbChoices)if(h.Ready(Tick)&&GatherMedicine(p,h.Map,h.Cell)=="")return "";
        return "附近没有可采且能到达的灵植";
    }
    public string GatherMedicine(Actor p,int map,int cell){
        if(MedicineBlock(p) is {Length:>0} issue)return issue;
        if(OnMap(p)!=map||map<0)return "须本人到此界";
        int here=ActualCell(p);
        if(here<0||FindHerb(map,cell,here) is not {} h)return "此处已无灵植";
        if(h.Distance2>HerbRange(p)*HerbRange(p))return "超出探药范围，请先靠近";
        if(!h.Ready(Tick))return "尚未成熟，须待"+Lore.Date(h.Ripe);
        return TravelToHerb(p,h,here);
    }
    string TravelToHerb(Actor p,HerbSpot h,int here,int court=0){
        if(here==h.Cell){
            Harvest(p,h,court);
            if(court>0)p.Until=Tick+1;
            return "";
        }
        int site=Locate(h.Map,h.Cell);
        if(!Maps[h.Map].Connected(here,h.Cell)&&!LocalFlight(p))return "山水阻隔，须先找到通路";
        string err=TravelLeg(p,site,Work.Wander,(court>0?"奉宗门差事，":"")+"前往"+h.Habitat+"采"+Medicine.Names[h.Kind]+
            (h.Find<0?"":"，兼取"+Medicine.Names[h.Find]),true,false);
        if(err.Length!=0)return err;
        p.HerbTrip=new(site,h.Kind,Court:court);p.Focus=site;
        RemoveLocal(p);
        if(IsPossessed(p))Control!.Order="采药";
        return "";
    }
    void Harvest(Actor p,HerbSpot h,int court=0){
        var m=Maps[h.Map];
        int source=p.SearchHerb is {} trail&&trail.Map==h.Map&&trail.Kind==h.Kind&&trail.Cell==h.Cell&&
            trail.Result is HerbResult.Following or HerbResult.Seen?trail.Source:0;
        bool shared=MountainParty(p);
        Regrowth[PlotKey(h.Map,h.Cell%m.Width/HerbBlock,h.Cell/m.Width/HerbBlock)]=Tick+h.Months*Month;
        RememberHerb(p,h with{Ripe=Tick+h.Months*Month});
        if(court>0){
            var goods=new List<Medicinal>(h.Yield+1);
            MakeDrug(goods,p.Id,h.Kind,h.Map,h.Cell,h.Yield,-1,"宗门采药");
            if(h.Find>=0)MakeDrug(goods,p.Id,h.Find,h.Map,h.Cell,1,-1,"宗门采药");
            RecordCourtHarvest(p,new(court,-1,0,goods.ToArray()));
            return;
        }
        if(p.SearchHerb is {Result:HerbResult.Seen} track&&track.Kind==h.Kind)
            p.SearchHerb=new(h.Map,h.Cell,h.Kind,Tick,0,HerbResult.Collected);
        if(h.Kind==WildLotus)ReceiveMountainFind(p,WildLotus,h.Cell,false);
        else if(shared){
            for(int i=0;i<h.Yield;i++){
                var recipient=MountainLootRecipient(p);
                MakeDrug(recipient,h.Kind,h.Map,h.Cell,1,maker:p.Id);
                FactOf(recipient,Deed.Loot,"分得同行收获·"+Medicine.Names[h.Kind]+"一份",p.Id,personal:true);
                RefreshOffers(recipient);
            }
        }else MakeDrug(p,h.Kind,h.Map,h.Cell,h.Yield);
        if(h.Find>=0)ReceiveMountainFind(p,h.Find,h.Cell,false);
        if(p.Shop.Project is {} d&&ForgeNeed(p,h.Kind)>0)TraceForge(p,d,"采集"+Medicine.Names[h.Kind]);
        string log=$"在{m.Name}{h.Habitat}采得{Medicine.Names[h.Kind]} × {h.Yield}"+
            (h.Find>=0?"，兼得"+Medicine.Names[h.Find]+"一份":"")+(shared?"，按队伍轮分":"");
        if(source>0&&(h.Kind==WildLotus||NeedsRestoring(p)||p.InjuryUntil>Tick))
            LifeEvent(p,Deed.Craft,$"循{Who(source)}所告药点，"+log,
                $"{Who(source)}给的线索果然靠得住，总算采到了{Medicine.Names[h.Kind]}。",source);
        else FactOf(p,Deed.Craft,log,personal:true);
        p.Shop.Note(Tick,log);
        RefreshOffers(p);
    }
    void PickOnArrival(Actor p,HerbOrder trip){
        p.HerbTrip=null;p.Focus=0;p.Act=Work.Rest;
        if(trip.Scout){FinishHerbSearch(p,trip);return;}
        int map=Area[p.Site],cell=Cell(trip.Site);
        string? gathered=null;
        bool reached=p.Site==trip.Site&&ActualCell(p)==cell;
        if(reached&&(trip.Court==0||GatheringCourt(p,trip.Court)!=null&&!OnPassage(p)&&
            p.Water==null&&!p.Mind.Interrupted&&WildThreat(p)==null)&&
            FindHerb(map,cell,cell) is {} h&&h.Kind==trip.Kind&&h.Ready(Tick)){
            Harvest(p,h,trip.Court);gathered=Medicine.Names[h.Kind]+(h.Find<0?"":"、"+Medicine.Names[h.Find]);
        }
        if(gathered==null){
            ObserveLocalHerbs(p);
            if(p.SearchHerb is {Result:HerbResult.Seen} track&&track.Kind==trip.Kind)
                p.SearchHerb=track with{At=Tick,Result=reached?HerbResult.Lost:HerbResult.Blocked};
        }
        string note=gathered!=null?"采得"+gathered+"，歇脚整理药材":
            reached?"抵达时已无可采的"+Medicine.Names[trip.Kind]:"未能走到"+Medicine.Names[trip.Kind]+"跟前，空手而归";
        if(gathered==null)p.Shop.Note(Tick,note);
        if(IsPossessed(p)){ControlIdle(p);p.Why=note;}
        else Set(p,Work.Rest,gathered!=null&&trip.Court>0?1:Month,note);
    }
}
