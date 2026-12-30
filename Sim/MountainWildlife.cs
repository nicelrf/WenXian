using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class Region {
    const int FoothillRadius=8;
    internal const int MountainChaseMargin=8;
    readonly Dictionary<int,bool> mountainChaseCells=[];

    internal bool NearMountainPeak(int cell,int radius=FoothillRadius){
        int x=cell%Width,y=cell/Width;
        for(int row=Math.Max(0,y-radius);row<Height&&row<=y+radius;row++){
            int dy=row-y,dx=(int)Math.Sqrt(radius*radius-dy*dy);
            int left=Math.Max(0,x-dx),right=Math.Min(Width-1,x+dx);
            if(Cells.AsSpan(row*Width+left,right-left+1).Contains((byte)Ground.Peak))return true;
        }
        return false;
    }
    internal bool MountainChaseGround(int cell){
        if(!OpenGround(cell))return false;
        if(mountainChaseCells.TryGetValue(cell,out bool allowed))return allowed;
        allowed=NearMountainPeak(cell)||NearMountainPeak(cell,FoothillRadius+MountainChaseMargin)&&NearFoothill(cell);
        if(mountainChaseCells.Count>=16384)mountainChaseCells.Clear();
        return mountainChaseCells[cell]=allowed;
    }
    bool NearFoothill(int cell){
        int x=cell%Width,y=cell/Width;
        for(int row=Math.Max(0,y-MountainChaseMargin);row<Height&&row<=y+MountainChaseMargin;row++){
            int dy=row-y,dx=(int)Math.Sqrt(MountainChaseMargin*MountainChaseMargin-dy*dy);
            int right=Math.Min(Width-1,x+dx);
            for(int col=Math.Max(0,x-dx);col<=right;col++){
                int near=row*Width+col;
                if(OpenGround(near)&&NearMountainPeak(near))return true;
            }
        }
        return false;
    }
}

public sealed class MountainWildlife {
    public long[] Brood=[];
    public long NextChief;
    public int Serial;
    public uint Random;
    public List<WildBeast> Beasts=[];
    public SortedDictionary<int,WildFighter> Fighters=[];
    internal int Roll(int max)=>WildCountry.Draw(ref Random,max);
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MountainQuarry;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long NextHunt,HuntUntil;
}

public sealed partial class World {
    internal const int MountainIdStart=1<<29;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public MountainWildlife? MountainLife;
    [JsonIgnore] public IReadOnlyDictionary<int,WildFighter> WildCombat=>WildFighters??emptyWildFighters;
    static readonly SortedDictionary<int,WildFighter> emptyWildFighters=[];
    // Fighter updates and shared strikes run in identity order. A removed
    // fighter must not leave an insertion slot that changes order on reload.
    SortedDictionary<int,WildFighter>? WildFighters=>Mountains?.Fighters??MountainLife?.Fighters;
    WildBeast? mountainChief;
    public IEnumerable<WildBeast> BeastsOn(int map){
        if(Mountains is {} native)
            foreach(var b in native.Beasts)if(b.Map==map)yield return b;
        if(MountainLife is {} life)
            foreach(var b in life.Beasts)if(b.Map==map)yield return b;
    }
    public WildBeast? BeastById(int id)=>id>=MountainIdStart?
        MountainLife?.Beasts.Find(b=>b.Id==id):Mountains?.Beasts.Find(b=>b.Id==id);
    List<WildBeast>? BeastRoster(WildBeast b)=>b.Mountain?MountainLife?.Beasts:Mountains?.Beasts;
    int BeastRoll(WildBeast b,int max)=>b.Mountain?MountainLife!.Roll(max):Mountains!.Roll(max);

    void PrepareMountainLife(){
        if(!Wild||MountainLife!=null)return;
        var life=MountainLife=new(){
            Random=(unchecked((uint)Seed*2654435761u)^0x9d784397u)|1u,
            Brood=new long[Maps.Length],NextChief=(Tick/(100*Year)+1)*100*Year
        };
        for(int i=0;i<Maps.Length;i++)life.Brood[i]=Tick+Month*(1+life.Roll(I("mountainBroodMonths")));
    }

    const int HabitatSize=16;
    readonly Dictionary<int,(Region Terrain,int[] Peaks,int[] Foothills)> mountainBlocks=[];
    int[] MountainBlocks(int map,bool peaks=true){
        var m=Maps[map];
        if(mountainBlocks.TryGetValue(map,out var cached)&&cached.Terrain==m)return peaks?cached.Peaks:cached.Foothills;
        List<int> ridges=[],land=[];
        for(int y=0;y<m.Height;y+=HabitatSize)
        for(int x=0;x<m.Width;x+=HabitatSize){
            bool ridge=false,open=false;
            for(int j=y;j<Math.Min(y+HabitatSize,m.Height)&&!(ridge&&open);j++){
                var row=m.Cells.AsSpan(j*m.Width+x,Math.Min(m.Width-x,HabitatSize));
                ridge|=row.Contains((byte)3);open|=row.ContainsAny((byte)1,(byte)2);
            }
            if(ridge)ridges.Add(y*m.Width+x);
            if(open)land.Add(y*m.Width+x);
        }
        var peakBlocks=ridges.ToHashSet();
        land.RemoveAll(block=>{
            int x=block%m.Width,y=block/m.Width;
            for(int j=Math.Max(0,y-HabitatSize);j<m.Height&&j<=y+HabitatSize;j+=HabitatSize)
            for(int i=Math.Max(0,x-HabitatSize);i<m.Width&&i<=x+HabitatSize;i+=HabitatSize)
                if(peakBlocks.Contains(j*m.Width+i))return false;
            return true;
        });
        mountainBlocks[map]=(m,ridges.ToArray(),land.ToArray());
        return peaks?mountainBlocks[map].Peaks:mountainBlocks[map].Foothills;
    }
    internal bool MountainGround(int map,int cell){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell))return false;
        if(IsGreatWild(map)&&!AwayFromBossCourts(m,cell))return false;
        var p=m.Point(cell);
        return GroundClear(map,p.X,p.Y,p.X,p.Y);
    }
    bool MountainChiefSpawn(int map,int block,out WildBeast b,int approach=-1){
        var life=MountainLife!;var m=Maps[map];
        int x0=block%m.Width,y0=block/m.Width,w=Math.Min(HabitatSize,m.Width-x0),h=Math.Min(HabitatSize,m.Height-y0);
        int start=life.Roll(w*h),kind=new[]{1,4,6}[life.Roll(3)];
        b=new WildBeast{Mountain=true,Map=map,Kind=kind,Size=3*(61+life.Roll(10))};
        for(int i=0;i<w*h;i++){
            int at=(start+i)%(w*h),cx=x0+at%w,cy=y0+at/w,peak=cy*m.Width+cx;
            if(m.Cells[peak]!=3)continue;
            int direction=life.Roll(4);
            for(int d=0;d<4;d++){
                int cell=peak,side=(direction+d)&3;
                for(int step=1;step<=8;step++){
                    cell=m.Adjacent(cell,side);
                    if(cell<0||m.Cells[cell]==0)break;
                    if(step<3||!MountainGround(map,cell)||!MountainBeastGround(map,kind,3,cell)||AtMineMouth(map,cell)||
                       approach>=0&&(!m.Connected(approach,cell)||m.DistanceSquared(approach,cell)>100*100))continue;
                    if(life.Beasts.Any(other=>other.Map==map&&other.Dead<0&&
                       m.DistanceSquared(cell,other.Cell)<36))continue;
                    b.MountainHome=b.Cell=b.From=cell;
                    if(!MountainBossTerrain(b,cell,cell)||!BossVisitors(b,cell,cell))continue;
                    var company=MountainChiefCompany(map,cell);
                    if(approach>=0&&company.Foundation<3)continue;
                    b.ChiefRank=company.Core>=3||People.Count==0?2:1;
                    b.Id=checked(MountainIdStart+(++life.Serial));
                    b.Grade=3;
                    b.Born=b.Stepped=Tick;b.NextStep=Tick+4+life.Roll(10);
                    b.End=Tick+Year*(7+life.Roll(6));
                    b.Title="百年小首领";b.Dir=life.Roll(8);
                    life.Beasts.Add(b);
                    mountainChief=b;
                    return true;
                }
            }
        }
        return false;
    }
    void MountainBroods(){
        var life=MountainLife!;
        for(int map=0;map<Maps.Length;map++){
            if(life.Brood[map]>Tick)continue;
            life.Brood[map]=Tick+Month*(1+life.Roll(I("mountainBroodMonths")));
            var blocks=MountainBlocks(map,peaks:false);
            if(blocks.Length==0)continue;
            int limit=Math.Clamp(10+blocks.Length/3,12,36);
            int count=life.Beasts.Count(b=>b.Map==map&&!b.Boss);
            int brood=Math.Min(1+life.Roll(I("mountainBroodSize")),limit-count);
            if(brood<=0)continue;
            int approach=-1,block=-1;
            if(People.Count!=0&&life.Roll(4)!=0){
                int first=life.Roll(People.Count);
                for(int i=0;i<People.Count;i++){
                    var p=People[(first+i)%People.Count];
                    if(p.Child||p.CrossingId!=0||OnMap(p)!=map)continue;
                    int cell=Cell(p.Site);
                    if(!Maps[map].Land(cell))continue;
                    block=NearbyHabitatBlock(map,cell,blocks);
                    if(block>=0)approach=cell;
                    break;
                }
            }
            if(block<0)block=blocks[life.Roll(blocks.Length)];
            for(int i=0;i<brood;i++){
                if(SpawnAtHabitat(map,block,approach))continue;
                block=blocks[life.Roll(blocks.Length)];approach=-1;
                if(!SpawnAtHabitat(map,block,-1))break;
            }
        }
    }
    int NearbyMountainBlock(int map,int cell,int[] blocks,int range){
        var m=Maps[map];int start=MountainLife!.Roll(blocks.Length);
        for(int i=0;i<blocks.Length;i++){
            int block=blocks[(start+i)%blocks.Length];
            if(m.DistanceSquared(block,cell)<=range*range)return block;
        }
        return -1;
    }
    (int Foundation,int Core) MountainChiefCompany(int map,int cell){
        var m=Maps[map];int foundation=0,core=0;
        foreach(var p in People){
            if(p.Rank==0||p.End<=Tick||p.CrossingId!=0||OnMap(p)!=map)continue;
            int at=Cell(p.Site);
            if(m.DistanceSquared(at,cell)>105*105||!m.Connected(at,cell))continue;
            foundation++;
            if(p.Rank>=2)core++;
        }
        return (foundation,core);
    }
    void MountainChief(){
        var life=MountainLife!;
        if(Tick<life.NextChief)return;
        life.NextChief+=100*Year;
        if(life.Roll(100)>=I("mountainChiefChance")||life.Beasts.Any(b=>b.Boss))return;
        // Try a reachable group of slopes near real practitioners first.
        var possible=People.Where(p=>p.Rank>=1&&p.End>Tick&&p.CrossingId==0&&OnMap(p)>=0).ToArray();
        if(possible.Length>0){
            int start=life.Roll(possible.Length);
            for(int i=0;i<Math.Min(36,possible.Length);i++){
                var p=possible[(i+start)%possible.Length];
                int map=OnMap(p),cell=Cell(p.Site);
                var blocks=MountainBlocks(map);
                if(blocks.Length==0)continue;
                int block=NearbyMountainBlock(map,cell,blocks,86);
                if(block<0||!MountainChiefSpawn(map,block,out var chief,cell))continue;
                AnnounceMountainChief(chief);return;
            }
        }
        var maps=Enumerable.Range(0,Maps.Length).Where(map=>MountainBlocks(map).Length!=0).ToArray();
        if(maps.Length==0)return;
        int first=life.Roll(maps.Length);
        for(int i=0;i<maps.Length;i++){
            int map=maps[(first+i)%maps.Length];
            var blocks=MountainBlocks(map);int start=life.Roll(blocks.Length);
            for(int j=0;j<Math.Min(12,blocks.Length);j++){
                if(!MountainChiefSpawn(map,blocks[(start+j)%blocks.Length],out var chief))continue;
                AnnounceMountainChief(chief);return;
            }
        }
    }
    void AnnounceMountainChief(WildBeast chief){
        int site=Locate(chief.Map,chief.Cell);
        RememberEvent(site,$"{chief.Name}现身于{Place(site)}，附近修士可前往讨伐","山野",category:"百年小首领");
    }
    void MountainTick(){
        if(MountainLife is not {} life)return;
        if(Tick%Month==0){MountainBroods();MountainChief();}
        for(int i=life.Beasts.Count-1;i>=0;i--){
            var b=life.Beasts[i];
            if(b.Dead>=0){
                if(Tick-b.Dead>=14){
                    life.Beasts.RemoveAt(i);
                    if(b==mountainChief)mountainChief=null;
                }
                continue;
            }
            if(b.End<=Tick&&b.Target==0){
                b.Dead=Tick;b.Hp=0;b.Contribution=null;
                continue;
            }
            AdvanceBeast(b);
        }
    }
    bool CanHunt(Actor p)=>Free(p)&&!p.InRealm&&p.Plan==null&&p.Party==null&&p.HerbTrip==null&&
        p.Alert==null&&p.Cargo.Count==0&&p.TaskMine<0&&p.Wards is not {Count:>0}&&
        !p.Mind.Guided&&!p.Mind.Interrupted&&!InCampaign(p)&&p.End>Tick+Month;
    bool MountainChoice(Actor p){
        if(MountainLife is not {} life||p.MountainQuarry==0&&(life.Beasts.Count==0||p.NextHunt>Tick)||!CanHunt(p))return false;
        int map=OnMap(p),cell=ActualCell(p);
        if(cell<0)return false;
        var m=Maps[map];
        var wound=WildFighters?.GetValueOrDefault(p.Id);
        if(p.MountainQuarry!=0){
            var quarry=BeastById(p.MountainQuarry);
            if(quarry is {Dead:<0}&&quarry.Map==map&&wound is {Loss:>=.35}&&MountainWithdraw(p,quarry,wound))return true;
            if(p.HuntUntil>Tick&&quarry is {Dead:<0}&&quarry.Map==map&&wound?.Loss is not >=.35){
                if(WaitingForHunters(p,quarry,cell)||SpaceFromBeast(p,quarry))return true;
                if(StrikeBeast(p,quarry)==""||
                   wound is {NextAttack:var ready}&&ready>Tick&&m.DistanceSquared(cell,quarry.Cell)<=36){
                    Set(p,Rest,8,"围猎"+quarry.Name+"，伺机出手");return true;
                }
                if(ApproachQuarry(p,quarry,cell))return true;
            }
            p.MountainQuarry=0;p.HuntUntil=0;
        }
        // A mountain visit has its own route, quarry and return deadline.
        if(IsGreatWild(map)&&Mountains!.Visits.ContainsKey(p.Id))return false;
        if(p.NextHunt>Tick||wound?.Loss is >=.22||p.Fatigue>.72||
           !IsGreatWild(map)&&MemberOf(p) is {} sect&&RequiredDuty(sect,p))return false;
        uint roll=IdentityRoll(Seed,p.Id,unchecked((int)Tick)^0x32569e);
        p.NextHunt=Tick+Month*(5+roll%18);
        var temper=BehaviorNature(p);
        int interest=28+(p.Shop.Job==Vocation.None?0:26)+(p.Aim==Aspiration.Duel?12:0)+(int)((temper.Courage+temper.Drive+temper.Curiosity-temper.Prudence)*.13);
        var chief=mountainChief;
        bool readyChief=chief is {Dead:<0}&&chief.Map==map&&HuntStrength(p,chief)&&
            m.DistanceSquared(cell,chief.Cell)<=105*105&&m.Connected(cell,chief.Cell)&&
            IdentityRoll(Seed,p.Id,chief.Id)%100<Math.Min(96,interest+30);
        if(readyChief&&BeginMountainHunt(p,chief!,cell))return true;
        if((roll>>12)%100>=interest||PrioritizesDose(p)&&RefiningBlock(p)=="")return false;
        WildBeast? chosen=null;int best=int.MaxValue;
        foreach(var b in life.Beasts){
            if(b.Map!=map||b.Dead>=0||b.Boss)continue;
            int distance=m.DistanceSquared(cell,b.Cell);
            if(distance>55*55||!HuntStrength(p,b))continue;
            int score=distance;
            var (primary,extra)=beastSupplies[b.Kind-8];
            if(WantsHuntSupply(p,primary))score-=420;
            if(extra>=0&&WantsHuntSupply(p,extra))score-=110;
            if(score>=best)continue;
            if(!m.Connected(cell,b.Cell)&&!LocalFlight(p))continue;
            chosen=b;best=score;
        }
        return chosen!=null&&BeginMountainHunt(p,chosen,cell);
    }
    static int HuntSupplyTarget(int kind)=>kind==4?1:kind%2==0?5:3;
    static bool WantsHuntSupply(Actor p,int kind)=>NeedsSupply(p,kind);
    bool WaitingForHunters(Actor p,WildBeast b,int cell){
        long until=b.Born+Month*6;
        if(!b.Boss||b.Hp<1||until<=Tick)return false;
        double reach=RangedHunter(p)?BeastAttack(p,b).Reach:0;
        if(Maps[b.Map].DistanceSquared(cell,b.Cell)>Math.Max(20,reach*reach)||
           !Maps[b.Map].ClearPatch(cell,b.Cell)||!WildLine(b,p))return false;
        Set(p,Rest,Math.Min(until-Tick,15),"已近"+b.Name+"，等候同道合围");
        return true;
    }
    bool BeginMountainHunt(Actor p,WildBeast chosen,int cell){
        if(!WaitingForHunters(p,chosen,cell)&&!SpaceFromBeast(p,chosen)){
            if(StrikeBeast(p,chosen)=="")Set(p,Rest,8,"围猎"+chosen.Name+"，伺机出手");
            else if(!ApproachQuarry(p,chosen,cell))return false;
        }
        p.MountainQuarry=chosen.Id;
        p.HuntUntil=Math.Min(chosen.End+Month,Math.Max(Tick,p.Until)+(chosen.Boss?Year:Month*3));
        FactOf(p,Deed.Expedition,"循山中兽迹，前往围猎"+chosen.Name,personal:true);
        return true;
    }
    bool HuntStrength(Actor p,WildBeast b){
        if(b.Boss)return p.Rank>=(b.ChiefRank==0?2:b.ChiefRank);
        var form=Scouts[b.Kind-8];
        return p.Rank>form.Rank||p.Rank==form.Rank&&Stage(p)>=form.Stage-(BehaviorNature(p).Courage>=70?1:0);
    }
    bool ApproachQuarry(Actor p,WildBeast b,int from){
        if(RangedHunter(p)){
            int spot=FiringCell(p,b,from);
            if(spot>=0)return Go(p,Locate(b.Map,spot),"从远处围猎"+b.Name);
            return false;
        }
        var m=Maps[b.Map];int best=-1;double score=double.MaxValue;
        var foe=m.Point(b.Cell);
        int ring=b.Boss?3:1;
        for(int dy=-ring;dy<=ring;dy++)for(int dx=-ring;dx<=ring;dx++){
            int x=b.Cell%m.Width+dx,y=b.Cell/m.Width+dy;
            if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=ring||dx*dx+dy*dy>(b.Boss?13:2)||
               (uint)x>=m.Width||(uint)y>=m.Height)continue;
            int cell=y*m.Width+x;
            if(cell==from||!MountainGround(b.Map,cell)||!m.ClearPatch(cell,b.Cell))continue;
            var at=m.Point(cell);
            if(!Sight(b.Map,at.X,at.Y,foe.X,foe.Y))continue;
            int distance=m.DistanceSquared(from,cell);
            if(distance>=score)continue;
            best=cell;score=distance;
        }
        return best>=0&&Go(p,Locate(b.Map,best),"循兽迹围猎"+b.Name);
    }
    bool MountainWithdraw(Actor p,WildBeast b,WildFighter f){
        if(f.FleeAgain>Tick||f.Loss<.35)return false;
        var m=Maps[b.Map];int from=ActualCell(p),best=-1,far=m.DistanceSquared(from,b.Cell);
        for(int side=0;side<8;side++){
            int cell=from;
            for(int i=0;i<13;i++){
                cell=m.Step(cell,side);
                if(!m.Land(cell))break;
                int d=m.DistanceSquared(cell,b.Cell);
                if(d<=far||!MountainGround(b.Map,cell))continue;
                best=cell;far=d;
            }
        }
        f.FleeAgain=Tick+Month;p.NextHunt=Tick+Year;
        p.MountainQuarry=0;p.HuntUntil=0;
        if(best<0||!Go(p,Locate(b.Map,best),"负伤避开"+b.Name,BeastEscape(p)))return false;
        FactOf(p,Deed.Expedition,"为避"+b.Name+"，负伤撤向山外",personal:true);
        return true;
    }

    // Production stock uses the same fields consumed by 百工 and donated to a sect.
    static readonly (int Primary,int Secondary)[] beastSupplies=[
        (1,-1),(0,-1),(3,-1),(2,3),(1,0),(3,4),(1,-1),(0,-1),(2,3),(2,-1)
    ];
    static int NativeSpecialty(int kind)=>kind switch{1=>1,4=>0,6=>3,_=>throw new ArgumentOutOfRangeException(nameof(kind))};
    public static string BeastSupplies(WildBeast b)=>b.Boss
        ?b.Mountain?b.Kind switch{1=>"兽皮、玄铁、灵石",4=>"玄铁、兽皮、灵石",_=>"符纸、灵墨、灵石"}
            :SupplyNames[NativeSpecialty(b.Kind)]+"、皮骨、精血"
        :SupplyNames[beastSupplies[b.Kind-8].Primary];
    string ReceiveSupplies(Satchel bag,ReadOnlySpan<int> counts,int stone,ref int purse,string source){
        const long capacity=1L<<50;
        List<string> received=[];
        for(int i=0;i<counts.Length;i++){
            ref long stock=ref Supply(bag,i);
            int add=(int)Math.Min(counts[i],capacity-stock);
            if(add==0)continue;
            stock+=add;AuditSupply(i,add,source);
            received.Add(SupplyNames[i]+add+(i==4?"支":"份"));
        }
        int coins=Math.Min(stone,int.MaxValue-purse);
        if(coins>0){purse+=coins;received.Add("灵石"+coins+"枚");}
        return received.Count==0?"行囊已满":string.Join("、",received);
    }
    // One draw for the main yield. Scribes use several sheets per dose of ink.
    static int BeastPrimaryYield(int kind,int grade,int variation)=>kind switch{
        9 or 15=>5+grade+variation,              // 齿铁、背篓
        10 or 13=>2+grade+variation/2,           // 墨囊、灯烟
        11 or 16 or 17=>7+grade+variation,       // 韧皮、荷脉、鸢翼
        14=>7+grade+variation,                   // 赭掌魈厚皮
        _=>2+grade+variation/2                  // 豺、螳的薄皮，草原常见
    };
    string MinorSpoils(Actor p,WildBeast b){
        Span<int> goods=stackalloc int[5];goods.Clear();
        int stone=0;
        if(b.Boss){
            // A native guardian adds a small specialty to its medicinal drops.
            goods[NativeSpecialty(b.Kind)]=4+b.Grade;
        }else{
            var (primary,extra)=beastSupplies[b.Kind-8];
            goods[primary]=BeastPrimaryYield(b.Kind,b.Grade,BeastRoll(b,5));
            if(extra>=0&&BeastRoll(b,100)<(extra==4?4:30))goods[extra]=extra==4?1:1+BeastRoll(b,2);
            stone=BeastRoll(b,100)<I("mountainStoneChance")?2+BeastRoll(b,5)+b.Grade:0;
        }
        return AwardBeastGoods(p,goods,stone,b.Mountain?"山野猎获":"山界猎获");
    }
    string AwardBeastGoods(Actor finder,ReadOnlySpan<int> goods,int coins,string source){
        if(!MountainParty(finder)){
            string loot=ReceiveSupplies(finder.Bag,goods,coins,ref finder.Stones,source);
            RefreshOffers(finder);
            return loot;
        }
        // Keep the per-unit rotation across all items. Log each person's
        // combined share once so a single harvest cannot flood their history.
        Dictionary<Actor,int[]> received=[];
        for(int i=0;i<goods.Length;i++)for(int n=0;n<goods[i];n++){
            var p=MountainLootRecipient(finder);
            ref long stock=ref Supply(p.Bag,i);
            if(stock>=1L<<50)continue;
            stock++;
            if(!received.TryGetValue(p,out var share))received[p]=share=new int[5];
            share[i]++;
        }
        for(int i=0;i<coins;i++){
            var p=MountainLootRecipient(finder);
            if(p.Stones<int.MaxValue)p.Stones++;
        }
        foreach(var (recipient,share) in received){
            List<string> lines=[];
            for(int i=0;i<share.Length;i++)if(share[i]>0){
                AuditSupply(i,share[i],source);
                lines.Add(SupplyNames[i]+share[i]+(i==4?"支":"份"));
            }
            FactOf(recipient,Deed.Loot,"分得同行收获·"+string.Join("、",lines),finder.Id,personal:true);
            RefreshOffers(recipient);
        }
        return "战利品按队伍顺序分配";
    }
    void ChiefSpoils(WildBeast b,string killer){
        var winners=b.Contribution!.OrderByDescending(kv=>kv.Value).ThenBy(kv=>kv.Key).Take(3).ToArray();
        if(winners.Length==0)return;
        int site=Locate(b.Map,b.Cell);
        // Redistribute the previous budget of 63–103 units, keeping the four
        // draws, total and subsequent coin roll independent of the specialty.
        int budget=63+BeastRoll(b,12)+BeastRoll(b,10)+BeastRoll(b,12)+BeastRoll(b,10);
        int[] total=new int[5];
        int smaller=budget/(b.Kind==6?4:3);
        total[b.Kind==6?2:NativeSpecialty(b.Kind)]=budget-smaller;
        total[b.Kind switch{1=>0,4=>1,_=>3}]=smaller;
        int coins=72+BeastRoll(b,49);
        int[] weights=winners.Length switch{3=>[65,25,10],2=>[72,28],_=>[100]};
        List<string> shares=[];
        Span<int> goods=stackalloc int[5];
        for(int i=0;i<winners.Length;i++){
            int Portion(int n){
                if(i!=0)return n*weights[i]/100;
                int share=n;
                for(int j=1;j<weights.Length;j++)share-=n*weights[j]/100;
                return share;
            }
            for(int j=0;j<total.Length;j++)goods[j]=Portion(total[j]);
            int id=winners[i].Key;
            string rank=$"伤害第{i+1}名";
            if(Get(id) is {} p){
                string loot=AwardBeastGoods(p,goods,Portion(coins),"百年首领");
                shares.Add(rank+p.Name+"得"+loot);
                FactOf(p,Deed.Loot,$"围猎百年小首领{b.Name}，{rank}，得{loot}",personal:true);
            }else if(Past.TryGetValue(id,out var fallen)){
                if(!Estates.TryGetValue(fallen.Site,out var drops))Estates[fallen.Site]=drops=[];
                int at=drops.FindIndex(e=>e.Owner==id);
                var estate=at>=0?drops[at]:new Estate(id,fallen.Site,0,new Satchel());
                int stones=estate.Stones;
                string loot=ReceiveSupplies(estate.Bag,goods,Portion(coins),ref stones,"百年首领");
                estate=estate with{Stones=stones};
                if(at>=0)drops[at]=estate;else drops.Add(estate);
                shares.Add(rank+fallen.Name+"的遗物获"+loot);
            }
        }
        string finish=$"{Place(site)}的百年小首领{b.Name}被{killer}击杀。"+string.Join("。",shares)+"。";
        RememberEvent(site,finish,"山野",winners[0].Key,second:winners.Length>1?winners[1].Key:0,category:"小首领奖励");
        b.Contribution=null;
    }
    void LeaveMountainLife(Actor actor){
        RetireHunter(actor);
        if(MountainLife is not {} life)return;
        foreach(var b in life.Beasts)if(b.Target==actor.Id)DropTarget(b);
    }
    void MountainTerrainChanged(int map){
        mountainBlocks.Remove(map);
        if(MountainLife is not {} life)return;
        var m=Maps[map];
        for(int i=life.Beasts.Count-1;i>=0;i--){
            var b=life.Beasts[i];
            if(b.Map!=map)continue;
            if(!m.OpenGround(b.MountainHome)||!m.NearMountainPeak(b.MountainHome)||!m.Land(b.Cell)||!m.Land(b.From)||
               !BeastTerritory(b,b.Cell)||!BeastTerritory(b,b.From)||
               b.Boss&&!MountainBossTerrain(b,b.From,b.Cell)){
                if(b==mountainChief)mountainChief=null;
                life.Beasts.RemoveAt(i);continue;
            }
            if(b.Cast is {} cast&&(!m.Land(cast.Origin)||!m.Land(cast.Focus)||!BeastTerritory(b,cast.Focus))||
               b.Strike>0&&(!m.Land(b.Aim)||!BeastTerritory(b,b.Aim))){
                DropTarget(b);b.Cast=null;
            }
            if(b.Scout is {} scout&&!m.Land(scout.Focus))scout.Focus=-1;
        }
    }
    internal void ValidateMountainLife(){
        PrepareMountainLife();
        if(MountainLife is not {} life)return;
        if(!Wild||life.Random==0||life.Brood==null||life.Brood.Length!=Maps.Length||
           life.Brood.Any(t=>t<=Tick||t>Tick+24*Month)||life.NextChief!=(Tick/(100*Year)+1)*100*Year||
           life.Serial is <0 or >=MountainIdStart||life.Beasts==null||life.Beasts.Count>36*Maps.Length+1||
           life.Fighters==null||Mountains!=null&&life.Fighters.Count!=0)
            throw new InvalidDataException("山野妖兽时序异常");
        HashSet<int> ids=[];
        foreach(var b in life.Beasts){
            if(b==null||!b.Mountain||b.Id<=MountainIdStart||b.Id>MountainIdStart+life.Serial||!ids.Add(b.Id)||
               (uint)b.Map>=Maps.Length||!WildKinds.ContainsKey(b.Kind)||b.Dir is <0 or >7||b.Title==null||
               b.Grade is <0 or >3||b.Born<0||b.Born>Tick||b.End<=b.Born||b.RoamUntil!=0||
               b.NextStep<0||b.NextAttack<0||b.Stepped<0||b.Stepped>Tick||b.Hit>Tick||b.Dead>Tick||
               !double.IsFinite(b.Hp)||b.Hp is <0 or >1||(b.Hp==0)!=(b.Dead>=0)||
               b.Target!=0&&Get(b.Target)==null||b.Stride is <0 or >80||b.RouteLeft is <0 or >11||
               !double.IsFinite(b.GaitPhase)||b.GaitPhase is <0 or >=1||
               b.GroundWalk&&(b.Boss||TravelCycle(b.Kind)<=0)||b.BogDelay is <0 or >36)
                throw new InvalidDataException("山野妖兽个体异常");
            var m=Maps[b.Map];
            if(!m.OpenGround(b.MountainHome)||!m.Land(b.Cell)||!m.Land(b.From)||
               (b.Strike==0?b.Aim!=-1:b.Strike<=Tick||b.Charge>Tick||b.Target==0||!m.Land(b.Aim))||
               !ValidBossCast(b,m))
                throw new InvalidDataException("山野妖兽地形或招式异常");
            if(b.Boss){
                if(mountainChief!=null||b.Size%3!=0||b.Bulk is <61 or >70||b.Scout!=null||
                   b.ChiefRank is <0 or >2||b.Contribution?.Any(kv=>!KnownId(kv.Key)||!double.IsFinite(kv.Value)||kv.Value<=0)==true||
                   b.Dead>=0&&b.Contribution!=null)
                    throw new InvalidDataException("百年小首领或伤害记录异常");
                mountainChief=b;
            }else if(b.Bulk is <85 or >115||b.ChiefRank!=0||b.Contribution!=null||b.Scout is not {Team:-1,Seat:0,Swings:>=0} s||
               s.Impact>Tick||s.Focus!=-1&&!m.Land(s.Focus))
                throw new InvalidDataException("山野小怪记录异常");
        }
        if(People.Any(p=>p.NextHunt<0||p.HuntUntil<0||(p.MountainQuarry==0)!=(p.HuntUntil==0)||
           p.MountainQuarry!=0&&(p.MountainQuarry<=MountainIdStart||p.MountainQuarry>MountainIdStart+life.Serial)))
            throw new InvalidDataException("围猎行程异常");
        if(Mountains==null)ValidateWildFighters(life.Fighters,0);
        for(int i=life.Beasts.Count-1;i>=0;i--){
            var b=life.Beasts[i];
            if(IsGreatWild(b.Map))continue;
            if(!BeastPatrolGround(b,b.MountainHome)){
                if(b==mountainChief)mountainChief=null;
                life.Beasts.RemoveAt(i);
            }else if(!BeastTerritory(b,b.From)||!BeastTerritory(b,b.Cell)){
                MoveWildMap(b,b.Map,b.MountainHome);
            }else if(b.Strike>0&&!BeastTerritory(b,b.Aim)){
                DropTarget(b);b.Cast=null;
            }
        }
    }
}
