using System.Runtime.CompilerServices;
namespace WenXian.Sim;

// X,Y are the seller's feet. The wooden counter stands one step in front,
// as in FieldActing. Its ground size never depends on camera zoom.
public readonly record struct FairCounter(int X,int Y,int Seller,bool North,int Drift=0,int Recess=0){
    // Bay marks frontage reserved for the path. X,Y are the actual feet.
    public const int Pitch=48,Lane=28;
    internal int Bay=>X-Drift;
    internal int Middle=>Y+(North?-1:1)*(56+Recess);
    internal bool Mirrored=>(World.IdentityRoll(X,Y,81)&1)!=0;
    internal int Side=>Mirrored?1:-1;
    internal float Size=>.83f+(World.IdentityRoll(X,Y,82)%15)*.01f;
    internal HouseBase Ground{
        get{
            const double person=1.16*.60;
            double scale=person*Size;
            return new(X+Side*4*person,Y+(North?-11:11)*person,37*scale,15*scale,Mirrored?10:-10);
        }
    }
}

public sealed partial class World {
    // A retreat is one solid outcrop. Its portal faces -Y, with the stone
    // steps and resting spot outside. The upper pavilion sits on the rock.
    internal static HouseBase CaveBase(int level,double x,double y){
        var (angle,pin,width)=level switch{
            1=>(-14,-13,70),2=>(15,-13,74),3=>(-18,-14,80),_=>(18,-15,84)
        };
        double a=angle*Math.PI/180,s=.91f+level*.075f;
        return new(x-5*s*Math.Sin(a),y+s*(pin-2.5*Math.Cos(a)),width*s,52*s,angle);
    }

    // Same land, clearances and displaced plots as Game/Compounds. Accept
    // a proposed building so a gate cannot materialise around a passer-by.
    internal bool HasGate(Sect s,Building? pending=null){
        bool Built(Hall kind)=>s.Has(kind)||pending?.Kind==kind;
        if(!Built(Hall.Library)||!Built(Hall.Alchemy)||!Built(Hall.Forge)||
           s.Count(Hall.Dorm)+(pending?.Kind==Hall.Dorm?1:0)<2)return false;
        var m=Maps[Area[s.Site]];var t=Sites[s.Site];
        bool Local(int x,int y)=>s.InYard(m,m.CellAt(t.X+x,t.Y+y));
        if(!Local(0,74)||!Local(-56,74)||!Local(56,74)||!Local(0,110)||
           !Local(0,179)||!Local(-38,179)||!Local(38,179))return false;
        static bool Obstructs(Building b){
            if(!(b.Kind==Hall.Dorm&&b.Number>6)&&(b.X,b.Y)==Sect.Plot(b.Kind,b.Number))return false;
            var (x,y)=b.Anchor;
            return Math.Abs(x)<115&&Math.Abs(y-74)<62||Math.Abs(x)<93&&Math.Abs(y-179)<56;
        }
        return !s.Buildings.Any(Obstructs)&&(pending==null||!Obstructs(pending));
    }
    internal IEnumerable<HouseBase> GateBases(Sect s,Building? pending=null){
        if(!HasGate(s,pending))yield break;
        var site=Sites[s.Site];
        double scale=s.Appearance/Sect.Tones==1?1.10f:1.07f;
        const double angle=-8*Math.PI/180;
        // Four separate 8 x 15 stone feet. The lintel does not block anyone.
        foreach(int x in new[]{-40,-22,22,40})
            yield return new(site.X+scale*x*Math.Cos(angle),site.Y+179+scale*(1-.5*x*Math.Sin(angle)),
                8*scale,15*scale,-8);
    }
    internal static IEnumerable<HouseBase> RealmBases(int tier,double x,double y){
        // Dynasty.png's two side plinths share the same layout for both
        // gates. Leave the steps, portal and all approaches to the cell open.
        double s=.91f+.09f*tier;
        for(int sign=-1;sign<=1;sign+=2)
            yield return new(x+sign*44*s,y-9*s,21*s,12*s,0);
    }
    internal IEnumerable<HouseBase> OtherStructures(int map){
        if(IsGreatWild(map))foreach(var den in Mountains!.Dens)if(LesserBoss(den.Kind))
            foreach(var wall in CourtWalls(Maps[map],den))yield return wall;
        var m=Maps[map];
        if(!m.Wild)yield break;
        foreach(var f in Funds)if(f.Assembly is {Open:true} a&&Area[a.Site]==map)yield return AssemblyBase(a.Site);
        if(MeetAt(map) is {Site:>=0} venue&&ValidSite(venue.Site)&&Area[venue.Site]==map)
            yield return MeetStele(m,Cell(venue.Site));
        foreach(var c in Caves.Values){
            if(Area[c.Site]!=map)continue;
            int cell=Cell(c.Site);
            if((uint)cell>=m.Cells.Length||m.Cells[cell]==0)continue;
            var (x,y)=m.Point(cell);
            yield return CaveBase(c.Level,x,y);
        }
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=map)continue;
            if(s.Buildings.Count==0&&!s.WildCourt){
                var home=Sites[s.Site];
                for(int x=-23;x<=23;x+=23)for(int y=-14;y<=14;y+=28)
                    yield return new(home.X+x*1.35,home.Y-y*.675,4.05,4.05,0);
            }
            foreach(var h in GateBases(s))yield return h;
        }
        if(Realm is {} r&&Area[r.Site]==map){
            var (x,y)=m.Point(Cell(r.Site));
            foreach(var h in RealmBases(r.Tier,x,y))yield return h;
        }
        foreach(var f in Fairs)if(f.Open&&Area[f.Site]==map&&FairSite(f.Site))
            foreach(var at in CountersFor(f))yield return at.Ground;
    }

    // A street tries up to 140 pitches, often several times per pitch.
    // Keep only the sparse obstacles on this map for this layout pass.
    readonly record struct MarketObstacle(int Site,int Col,int Row,bool Mine);
    sealed class MarketSurvey(int capacity) : List<MarketObstacle>(capacity){
        public readonly Dictionary<int,bool> Ground=[];
    }
    MarketSurvey MarketObstacles(int map){
        var ores=MapOres(map);
        var spots=new MarketSurvey(ores.Count+Caves.Count);
        int width=Maps[map].Width;
        foreach(var ore in ores)spots.Add(new(ore.Ore.Site,ore.X,ore.Y,true));
        foreach(int site in Caves.Keys)if(Area[site]==map){
            int cell=Cell(site);
            spots.Add(new(site,cell%width,cell/width,false));
        }
        return spots;
    }
    // The grid is projected at 2:1. Table centres sit off the rows of
    // walk nodes. Each column has two pitches and three through lanes.
    void TrimCounters(Fair fair,MarketSurvey? obstacles=null){
        if(fair.Counters is not {} list)return;
        if(list.RemoveAll(at=>!fair.Stalls.Contains(at.Seller)||obstacles!=null&&!CounterSpace(fair,at,obstacles))==0)return;
        MarketChanged(fair);
        fair.Stalls.IntersectWith(list.Select(at=>at.Seller));
    }
    void PlaceCounters(Fair fair){
        int prior=fair.Counters?.Count??0;
        fair.Counters=SelectCounters(fair);
        if(prior!=fair.Counters.Count){
            MarketChanged(fair);
            // Their address still identifies the shared order book. Perception,
            // the next departure and a saved game use the real counter feet.
            for(int i=prior;i<fair.Counters.Count;i++){
                var at=fair.Counters[i];
                if(Get(at.Seller) is {} vendor){vendor.X=at.X;vendor.Y=at.Y;}
            }
        }
        // No berth on a narrow bank? The trader keeps their personal orders
        // and can take the next vacancy. The roster counts actual tables.
        if(fair.Stalls.Count!=fair.Counters.Count)fair.Stalls.IntersectWith(fair.Counters.Select(at=>at.Seller));
    }
    internal List<FairCounter> CountersFor(Fair fair)=>fair.Counters??SelectCounters(fair);
    // A row grows in short, close groups with a larger gap between them.
    // The opposite row has its own start, gaps and setbacks. The address
    // and terrain seed fix the shape, independent of frame, owner and RNG.
    FairCounter? StreetPitch(Fair fair,int mid,int col,bool north,MarketSurvey obstacles){
        int map=Area[fair.Site],cell=Cell(fair.Site);
        var m=Maps[map];
        int side=north?1:-1;
        uint street=IdentityRoll(m.Seed,cell,370);
        uint row=IdentityRoll(m.Seed,cell,373+side);
        uint variety=IdentityRoll(m.Seed,cell,400+col+side*10);
        int bay=Sites[fair.Site].X+col*FairCounter.Pitch;
        int group=2+(int)((row>>(col<0?0:4))%2);
        int phase=(Math.Abs(col)+(int)(row>>8)%group)%group;
        int pull=group==2?6-phase*12:10-phase*10;
        if(col<0)pull=-pull;
        int drift=side*((street&1)==0?6:-6)+Math.Clamp(pull,-8,8)+(int)(variety%3)-1;
        int depth=(int)((variety>>8)%24);
        // Shorten the setback near a bank before giving up the lateral offset.
        // A displaced counter must not land on a walk node.
        for(int attempt=0;attempt<4;attempt++){
            int back=attempt switch{0=>depth,1=>depth/3,_=>0};
            int dx=attempt==3?0:drift;
            var at=new FairCounter(bay+dx,mid+side*(56+back),0,north,dx,back);
            if(!CounterSpace(fair,at,obstacles))continue;
            var h=at.Ground;int k=m.CellAt(h.X,h.Y);
            if(k<0)continue;
            var node=m.Point(k);
            if(h.Entry(node.X,node.Y,node.X,node.Y)>1)return at;
        }
        return null;
    }
    // StreetPitch emits up to two pitches per bay, in ascending bay order.
    // A gap greater than one pitch starts a different connected frontage.
    // Keep the first run on ties, including ties across different shifts.
    static int ScoreStreet(List<FairCounter> line,int origin,int shift,int best,List<FairCounter> free){
        for(int start=0,end;start<line.Count;start=end){
            int nearest=int.MaxValue,recessed=0;
            end=start;
            do{
                var pitch=line[end++];
                nearest=Math.Min(nearest,Math.Abs(pitch.Bay-origin));
                if(pitch.Recess>6)recessed++;
            }while(end<line.Count&&line[end].Bay-line[end-1].Bay<=FairCounter.Pitch);
            if(nearest>FairCounter.Pitch)continue;
            int score=20*Math.Min(10,end-start)-nearest/4-Math.Abs(shift)/4+2*recessed;
            if(score<=best)continue;
            best=score;
            free.Clear();
            for(int k=start;k<end;k++)free.Add(line[k]);
        }
        return best;
    }
    List<FairCounter> SelectCounters(Fair fair){
        var chosen=fair.Counters??new List<FairCounter>();
        if(chosen.Count>=fair.Stalls.Count)return chosen;
        var home=Sites[fair.Site];int map=Area[fair.Site];
        var obstacles=MarketObstacles(map);
        // Keep this street in the market clearing. On a bank shift the whole
        // street inland. Prefer the closest uninterrupted double frontage.
        var free=new List<FairCounter>(14);
        var line=new List<FairCounter>(14);
        int best=-1;
        ReadOnlySpan<int> shifts=[-8,8,-24,24,-40,40,-56,56,-72,72];
        foreach(int shift in shifts){
            int mid=home.Y+shift;
            if(chosen.Count>0&&chosen[0].Middle!=mid)continue;
            line.Clear();
            for(int col=-3;col<=3;col++)for(int row=0;row<2;row++){
                int bay=home.X+col*FairCounter.Pitch;
                if(chosen.Any(c=>c.Bay==bay&&c.North==(row!=0)))continue;
                if(StreetPitch(fair,mid,col,row!=0,obstacles) is {} pt)line.Add(pt);
            }
            if(chosen.Count>0){free=line;break;}
            // Score a connected run, never add both halves of a broken street.
            best=ScoreStreet(line,home.X,shift,best,free);
            // A later shift has to move further inland. Stop when even
            // fourteen unobstructed pitches could not improve the choice.
            if(best>=20*10+2*14-(Math.Abs(shift)+16)/4&&shift>0)break;
        }
        foreach(int id in fair.Stalls){
            if(chosen.Any(c=>c.Seller==id))continue;
            while(free.Count>0){
                int index=-1,score=int.MaxValue;
                for(int j=0;j<free.Count;j++){
                    var at=free[j];
                    bool alongside=chosen.Any(c=>c.North==at.North&&Math.Abs(c.Bay-at.Bay)==FairCounter.Pitch);
                    bool opposite=chosen.Any(c=>c.Bay==at.Bay&&c.North!=at.North);
                    if(chosen.Count>0&&!alongside&&!opposite)continue;
                    int cost=Math.Abs(at.X-home.X)-(opposite?6:0);
                    if(alongside&&chosen.Any(c=>c.North==at.North&&Math.Abs(c.X-at.X)<FairCounter.Pitch))cost-=12;
                    if(chosen.Count==1&&alongside)cost-=2*FairCounter.Pitch;
                    if(cost<score){score=cost;index=j;}
                }
                if(index<0)return chosen;
                var slot=free[index];free.RemoveAt(index);
                if(!PlotFree(map,slot.Ground))continue;
                chosen.Add(slot with {Seller=id});break;
            }
        }
        return chosen;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool PublicStrip(MarketSurvey survey,int map,int x,int y,int halfWidth,int halfDepth){
        var m=Maps[map];int centre=m.CellAt(x,y);
        if(centre<0)return false;
        // Inverse projection in 1/64 cell units. A touched diamond has
        // |du| + 2|dv| < halfWidth + 2*halfDepth + 32. Keep both map edges
        // in the test, including negative cells outside the public strip.
        int reach=halfWidth+2*halfDepth+31;
        int cx=x+2*y+32*(m.Width-1),cy=2*y-x+32*(m.Height-1);
        for(int row=(cy-reach+63)>>6;row<=(cy+reach)>>6;row++)
        for(int col=(cx-reach+63)>>6;col<=(cx+reach)>>6;col++){
            int u=32*(col-row)-16*(m.Width-m.Height),v=16*(col+row)-8*(m.Width+m.Height-2);
            if(Math.Max(0,Math.Abs(u-x)-halfWidth)+2*Math.Max(0,Math.Abs(v-y)-halfDepth)>=32)continue;
            if((uint)col>=m.Width||(uint)row>=m.Height)return false;
            int cell=col+row*m.Width;
            ref bool open=ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(survey.Ground,cell,out bool seen);
            if(!seen)open=FairGround(map,cell);
            if(!open)return false;
        }
        return true;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool CounterSpace(Fair fair,FairCounter pt,MarketSurvey obstacles){
        int map=Area[fair.Site];var m=Maps[map];
        foreach(var other in Fairs){
            if(other==fair||!other.Open||Area[other.Site]!=map||other.Counters==null)continue;
            foreach(var a in other.Counters)
                if(Math.Abs(a.Middle-pt.Middle)<160&&
                    Math.Min(a.X,a.Bay)-Math.Max(pt.X,pt.Bay)<FairCounter.Pitch&&
                    Math.Min(pt.X,pt.Bay)-Math.Max(a.X,a.Bay)<FairCounter.Pitch)return false;
        }
        int middle=m.CellAt(pt.X,pt.Y);
        if(middle<0||!m.Connected(Cell(fair.Site),middle)||!PublicStrip(obstacles,map,pt.X,pt.Y+(pt.North?-6:6),23,10)||
           !PublicStrip(obstacles,map,pt.Bay,pt.Middle,FairCounter.Pitch/2,FairCounter.Lane*3/2)||
           !PublicStrip(obstacles,map,pt.X,pt.Middle,FairCounter.Pitch/2,FairCounter.Lane*3/2)||
           !PublicStrip(obstacles,map,pt.X,(pt.Middle+pt.Y)/2,23,(Math.Abs(pt.Y-pt.Middle)+1)/2))return false;
        bool Near(int site,int radius,int above,int below){
            var home=Sites[site];
            return Math.Abs(pt.X-home.X)<radius&&Math.Max(pt.Y,pt.Middle+42)>home.Y-above&&
                   Math.Min(pt.Y,pt.Middle-42)<home.Y+below;
        }
        if(Realm is {} r&&Area[r.Site]==map&&Near(r.Site,83,56,42))return false;
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=map)continue;
            var t=Sites[s.Site];
            int x=pt.X-t.X,y=pt.Y-t.Y,low=Math.Min(y,pt.Middle-42-t.Y),high=Math.Max(y,pt.Middle+42-t.Y);
            if(Math.Abs(x)<92&&high>38&&low<220)return false;
            if(s.Buildings.Count==0&&Math.Abs(x)<120&&high> -60&&low<60)return false;
            foreach(var b in s.Footprints){
                var (u,v)=b.Anchor;
                bool main=b.Kind==Hall.Main;
                if(Math.Abs(x-u)<(main?136:77)&&high-v>-(main?156:100)&&low-v<64)return false;
            }
        }
        int col=middle%m.Width,row=middle/m.Width;
        foreach(var spot in obstacles){
            if(Math.Abs(col-spot.Col)>6||Math.Abs(row-spot.Row)>6)continue;
            if(spot.Mine?Near(spot.Site,110,164,64):Near(spot.Site,99,126,60))return false;
        }
        return true;
    }
}
