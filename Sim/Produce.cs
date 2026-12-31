using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum ProduceKind { Iron, Sand, Trail, Reed, Bark, Pine, Moss, Grass, PoorIron, PoorHide, PoorPaper, PoorInk, Brush, Timber }

public readonly record struct ProduceSpot(int Map,int Cell,ProduceKind Kind,long Ripe,int Months,int Yield,
    string Habitat,int Distance2,long Seen=0){
    public int Supply=>World.ProduceTypes[(int)Kind].Supply;
    public string Action=>World.ProduceTypes[(int)Kind].Action;
    public bool Ready(long now)=>Ripe<=now;
}

// Collect a few habitat flags while the existing land connectivity pass visits
// each run. No extra per-cell grid, no world scan on a material shortage.
internal struct LandHabitat {
    internal bool Rock,Water,Wood,Grass;
    internal double Richest;
    internal void Scan(Region m,int row,int left,int right){
        var cells=m.Cells;
        int a=Math.Max(row,left-1),b=Math.Min(row+m.Width,right+1);
        if(!Rock||!Water){
            for(int line=a-m.Width;line<=a+m.Width;line+=m.Width){
                if((uint)line>=cells.Length)continue;
                var near=cells.AsSpan(line,b-a);
                Rock|=near.Contains((byte)Ground.Peak);
                Water|=near.Contains((byte)Ground.Sea);
            }
        }
        if(!Wood)Wood=cells.AsSpan(left,right-left).Contains((byte)Ground.Wood);
        if(!Grass)Grass=cells.AsSpan(left,right-left).Contains((byte)Ground.Grass);
        if(Richest<3)for(int z=m.Zone(left),end=m.Zone(right-1);z<=end;z++)
            Richest=Math.Max(Richest,m.AuraBase[z]);
    }
}
public sealed partial class Region {
    internal LandHabitat LocalHabitat(int cell)=>habitats[Island(cell)];
    // Island() can flood a previously undiscovered landmass. Only read
    // patches whose open cells have already been indexed by the owner.
    internal bool HabitatReady(int center,int radius){
        if(islands==null)return false;
        int x=center%Width,y=center/Width;
        int left=Math.Max(0,x-radius),right=Math.Min(Width-1,x+radius);
        for(int row=Math.Max(0,y-radius);row<=Math.Min(Height-1,y+radius);row++){
            int end=row*Width+right;
            for(int k=row*Width+left;k<=end;k++)
                if(islands[k]==0&&IsOpen(Cells[k]))return false;
        }
        return true;
    }
}

public sealed partial class World {
    internal static readonly (int Supply,string Name,string Action,int Yield,int Months)[] ProduceTypes=[
        (0,"含铁岩层","凿岩炼铁",4,18),(0,"黑砂滩","淘砂取铁",2,18),
        (1,"兽径","循迹取皮",2,6),(2,"青苇荡","割苇抄纸",6,6),(2,"楮树林","剥楮抄纸",4,9),
        (3,"松林","烧烟制墨",2,9),(3,"岩阴墨苔","刮苔研墨",1,9),(2,"长草坡","沤草造纸",2,9),
        (0,"含铁砂土","筛土炼铁",1,18),(1,"凡兽足迹","循迹小猎",1,6),
        (2,"草木纤维","捣浆抄纸",2,9),(3,"草木炭烟","收烟制墨",1,9),(4,"就地扎笔","选毫扎笔",1,0),
        (-1,"林木","伐木",TimberPerTree,0)
    ];
    const int ProduceBlock=3;
    public SortedDictionary<long,long> ProduceRegrowth=new();
    // A paint edit affects only the touched blocks and their immediate edges.
    // Use a map deadline for very large edits instead of millions of save keys.
    public SortedDictionary<long,long> ProduceEdits=new();
    static long ProduceKey(int map,Region m,int cell)=>PlotKey(map,cell%m.Width/ProduceBlock,cell/m.Width/ProduceBlock);
    void MarkHabitatChange(int map,Region old,Region m){
        var changes=new HashSet<long>();
        int width=m.Width;
        for(int i=0;i<m.Cells.Length;i++){
            if(m.Cells[i]==old.Cells[i])continue;
            int x=i%width,y=i/width;
            for(int by=Math.Max(0,y-1)/ProduceBlock;by<=Math.Min(y+1,m.Height-1)/ProduceBlock;by++)
            for(int bx=Math.Max(0,x-1)/ProduceBlock;bx<=Math.Min(x+1,width-1)/ProduceBlock;bx++)
                changes.Add(PlotKey(map,bx,by));
            if(changes.Count>8192){ProduceEdits[-map-1]=Tick+Month;return;}
        }
        foreach(long key in changes)ProduceEdits[key]=Tick+Month;
    }
    void PruneProduce(){
        // Keep the extra ripe month so a recently reset reed patch cannot
        // prematurely attract toads on the first annual cleanup.
        foreach(var d in new[]{ProduceRegrowth,ProduceEdits}){
            expiredPlots.Clear();
            foreach(var (key,date) in d)if(date+Month<=Tick)expiredPlots.Add(key);
            foreach(long k in expiredPlots)d.Remove(k);
        }
    }
    bool ValidProducePlots(){
        if(ProduceRegrowth==null||ProduceEdits==null)return false;
        foreach(var d in new[]{ProduceRegrowth,ProduceEdits})
            foreach(var (k,date) in d){
                if(date<1||date>Tick+Year*5)return false;
                if(k<0){if(d!=ProduceEdits||k< -Maps.Length)return false;continue;}
                int map=(int)(k>>32);
                if((uint)map>=Maps.Length||(k&65535)*ProduceBlock>=Maps[map].Width||
                    ((k>>16)&65535)*ProduceBlock>=Maps[map].Height)return false;
            }
        return true;
    }
    static ProduceKind? PlaceProduce(Region m,int cell,int r){
        bool wood=m.Cells[cell]==2,bank=false,rock=false;
        int trees=0;
        for(int d=0;d<8;d++){
            int next=m.Adjacent(cell,d);
            if(next<0)continue;
            switch(m.Cells[next]){
                case 0:bank=true;break;
                case 2:trees++;break;
                case 3:rock=true;break;
            }
        }
        if(rock&&r<48)return ProduceKind.Iron;
        if(bank)return r<32?ProduceKind.Sand:ProduceKind.Reed;
        if(rock&&r<77)return ProduceKind.Moss;
        bool edge=wood?trees<7:trees>0;
        if(edge&&r<32)return ProduceKind.Bark;
        if(edge&&r<62)return ProduceKind.Trail;
        if(wood&&trees>=2&&r<80)return ProduceKind.Pine;
        if(!wood&&r<24){
            var habitat=m.LocalHabitat(cell);
            return !habitat.Wood&&!habitat.Rock&&!habitat.Water?ProduceKind.PoorHide:ProduceKind.Trail;
        }
        if(!wood&&r<39)return ProduceKind.Grass;
        // No backup materials for an exhausted patch, a distant buyer, or
        // a local shortage. Only geographical absence on this landmass counts.
        var land=m.LocalHabitat(cell);
        if(!land.Rock&&!land.Water&&r>=80&&r<(land.Grass?90:87))return ProduceKind.PoorIron;
        if(!land.Rock&&!land.Wood&&r>=90)return ProduceKind.PoorInk;
        if(!land.Grass){
            if(r<94)return ProduceKind.PoorHide;
            return ProduceKind.PoorPaper;
        }
        return null;
    }
    ProduceSpot? ProduceAt(int map,int bx,int by,int origin,int maxDistance2=int.MaxValue,bool readyOnly=false){
        var m=Maps[map];
        uint roll=IdentityRoll(unchecked(m.Seed+Seed),by*2048+bx,192271+map);
        int x=bx*ProduceBlock+(int)(roll%ProduceBlock),y=by*ProduceBlock+(int)(roll/ProduceBlock%ProduceBlock);
        if(x>=m.Width||y>=m.Height)return null;
        int c=y*m.Width+x;
        int dist=m.DistanceSquared(c,origin);
        if(dist>maxDistance2||!m.OpenGround(c)||m.Steps.Contains(c)||m.Bridges.Contains(c)||m.OccupiedPlots.Contains(c)||AtMineMouth(map,c))return null;
        long key=PlotKey(map,bx,by);
        long ripe=ProduceRegrowth.GetValueOrDefault(key);
        if(ripe==0&&(roll&0x40000000)!=0)ripe=(1+(roll>>19)%4)*Month;
        if(ProduceEdits.Count!=0)ripe=Math.Max(ripe,Math.Max(ProduceEdits.GetValueOrDefault(key),ProduceEdits.GetValueOrDefault(-map-1)));
        if(readyOnly&&ripe>Tick)return null;
        if(PlaceProduce(m,c,(int)((roll>>8)%100)) is not {} kind)return null;
        var pos=m.Point(c);
        if(!GroundClear(map,pos.X,pos.Y,pos.X,pos.Y))return null;
        var type=ProduceTypes[(int)kind];
        int months=Math.Max(1,(type.Months*I("produceGrowth")+50)/100);
        return new(map,c,kind,ripe,months,type.Yield,type.Name,dist,Tick);
    }
    ProduceSpot? CurrentProduce(int map,int cell,int origin){
        var m=Maps[map];
        if(!m.OpenGround(cell))return null;
        var h=ProduceAt(map,cell%m.Width/ProduceBlock,cell/m.Width/ProduceBlock,origin);
        return h?.Cell==cell?h:null;
    }
    public void NearbyProduce(int map,int center,int radius,List<ProduceSpot> result,bool sorted=true,bool readyOnly=false){
        result.Clear();
        if((uint)map>=Maps.Length||!Maps[map].Wild)return;
        var m=Maps[map];if((uint)center>=m.Cells.Length)return;
        int x=center%m.Width,y=center/m.Width;
        radius=Math.Clamp(radius,0,80);
        for(int by=Math.Max(0,y-radius)/ProduceBlock;by<=Math.Min(m.Height-1,y+radius)/ProduceBlock;by++)
        for(int bx=Math.Max(0,x-radius)/ProduceBlock;bx<=Math.Min(m.Width-1,x+radius)/ProduceBlock;bx++)
            if(ProduceAt(map,bx,by,center,radius*radius,readyOnly) is {} h)result.Add(h);
        if(sorted)SortProduce(result);
    }
    static void SortProduce(List<ProduceSpot> spots)=>spots.Sort(static(a,b)=>
        a.Distance2==b.Distance2?a.Cell.CompareTo(b.Cell):a.Distance2.CompareTo(b.Distance2));
    public int ProduceRange(Actor p)=>Math.Min(32,Sense(p));
    public int ProduceTime(ProduceKind kind)=>Math.Max(1,(kind is >=ProduceKind.Grass and <ProduceKind.Brush?Month:Month/2)*I("produceDuration")/100);
}
