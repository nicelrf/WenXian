using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed record SurveyedRidge(int Ridge,long Until);

public sealed class RidgeSurvey {
    public int Map,Revision;
    public int Ridge=-1,Last=-1,Previous=-1,Target=-1;
    public long Started;
    public List<int> Stops=[];
    public List<SurveyedRidge> Passed=[];
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public RidgeSurvey? RidgeSearch;
}

public sealed partial class Region {
    // Terrain only. Mine locations, ownership and richness never enter this index.
    internal readonly record struct Foothill(int Cell,int Ridge);
    internal sealed class RidgeEdges {
        internal const int Side=8;
        readonly Foothill[] edges;
        readonly int columns,rows,width,height;
        internal RidgeEdges(Region map){
            width=map.Width;height=map.Height;
            columns=(width+Side-1)/Side;rows=(height+Side-1)/Side;
            edges=new Foothill[columns*rows];
            Array.Fill(edges,new(-1,-1));
            int[] ranges=new int[edges.Length];
            int Sector(int c)=>(c/width/Side)*columns+c%width/Side;
            for(int c=0;c<map.Cells.Length;c++)
                if(map.Cells[c]==(byte)Ground.Peak)ranges[Sector(c)]=-1;
            // Group adjoining patches of high ground into ranges.
            Queue<int> pending=new();
            for(int i=0;i<ranges.Length;i++){
                if(ranges[i]!=-1)continue;
                ranges[i]=i+1;
                pending.Enqueue(i);
                while(pending.TryDequeue(out int node)){
                    int x=node%columns,y=node/columns;
                    for(int dy=-1;dy<=1;dy++)
                    for(int dx=-1;dx<=1;dx++){
                        int a=x+dx,b=y+dy;
                        if((uint)a>=columns||(uint)b>=rows||ranges[b*columns+a]!=-1)continue;
                        int j=b*columns+a;
                        ranges[j]=i+1;
                        pending.Enqueue(j);
                    }
                }
            }
            if(!ranges.Any(x=>x>0))return;
            var outside=new Foothills(map);
            for(int peak=0;peak<map.Cells.Length;peak++){
                if(map.Cells[peak]!=(byte)Ground.Peak)continue;
                int ridge=ranges[Sector(peak)]-1;
                for(int direction=0;direction<8;direction++){
                    int c=map.Adjacent(peak,direction);
                    if(!map.OpenGround(c))continue;
                    int x=c%width,y=c/width;
                    if(!(outside.Outside(c)||x>0&&outside.Outside(c-1)||
                         y>0&&outside.Outside(c-width)||x>0&&y>0&&outside.Outside(c-width-1)))continue;
                    int i=Sector(c);
                    if(edges[i].Cell<0||Offset(c)<Offset(edges[i].Cell))
                        edges[i]=new(c,ridge);
                }
            }
            int Offset(int c){
                int x=2*(c%width%Side)-(Side-1),y=2*(c/width%Side)-(Side-1);
                return x*x+y*y;
            }
        }
        internal IEnumerable<Foothill> Around(int cell,int radius){
            int x=cell%width,y=cell/width;
            int lastX=Math.Min(width-1,x+radius)/Side,lastY=Math.Min(height-1,y+radius)/Side;
            for(int j=Math.Max(0,y-radius)/Side;j<=lastY;j++)
            for(int i=Math.Max(0,x-radius)/Side;i<=lastX;i++){
                var edge=edges[j*columns+i];
                if(edge.Cell>=0)yield return edge;
            }
        }
    }

    (int Revision,RidgeEdges Edges)? ridgeEdges;
    (int Revision,Task<RidgeEdges> Work)? preparingRidges;
    // On a mass placement, thousands of first journeys can fall on the same
    // tick. Only the terrain is needed to build the skyline. Work on a private
    // snapshot and let the simulation owner publish it at first use.
    internal void PrepareRidges(){
        if(Cells.Length<500_000||ridgeEdges?.Revision==Revision||preparingRidges?.Revision==Revision)return;
        var terrain=new Region{Width=Width,Height=Height,Cells=(byte[])Cells.Clone()};
        preparingRidges=(Revision,Task.Run(()=>new RidgeEdges(terrain)));
    }
    internal RidgeEdges FoothillEdges(){
        if(ridgeEdges is {} cached&&cached.Revision==Revision)return cached.Edges;
        var edges=preparingRidges is {} pending&&pending.Revision==Revision
            ?pending.Work.GetAwaiter().GetResult():new RidgeEdges(this);
        preparingRidges=null;
        ridgeEdges=(Revision,edges);
        return edges;
    }
}

public sealed partial class World {
    const int RidgeLegs=8,PastRidges=4;
    const long RidgeLifetime=6*Year,RidgeRest=12*Year;
    static int RidgeView(Actor p)=>p.Rank switch{0=>56,1=>108,_=>144};

    void RetireRidge(RidgeSurvey survey){
        if(survey.Ridge>=0){
            if(survey.Passed.Count==PastRidges)survey.Passed.RemoveAt(0);
            survey.Passed.Add(new(survey.Ridge,Tick+RidgeRest));
        }
        survey.Ridge=survey.Last=survey.Previous=survey.Target=-1;
        survey.Stops.Clear();
        survey.Started=Tick;
    }

    bool SurveyStop(Actor p,int map,int here,int cell){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell)||m.Steps.Contains(cell)||
           !m.Connected(here,cell)||NearHumanGate(map,cell))return false;
        if(m.Addresses.TryGetValue(cell,out int site)&&AvoidRoad(p,site))return false;
        var at=m.Point(cell);
        return GroundClear(map,at.X,at.Y,at.X,at.Y)&&AllowsPrivateGround(p,map,at.X,at.Y);
    }

    int RidgeStart(Actor p,Region m,RidgeSurvey survey,int here,int view,out int ridge){
        int found=-1,which=-1,best=int.MaxValue;
        var edges=m.FoothillEdges();
        void Consider(Region.Foothill leg,bool oldNews){
            if(survey.Passed.Any(e=>e.Ridge==leg.Ridge&&e.Until>Tick))return;
            int d=m.DistanceSquared(here,leg.Cell);
            if(d<=1||d>(oldNews?view*view*4:view*view)||d>=best||
               !SurveyStop(p,survey.Map,here,leg.Cell))return;
            int radius=Math.Max(6,Math.Min(20,Sense(p)));
            if(p.Surveys?.Any(n=>NearbySurvey(survey.Map,here,n)&&m.DistanceSquared(leg.Cell,n.Cell)<radius*radius)==true)return;
            found=leg.Cell;which=leg.Ridge;best=d;
        }
        // A skyline can be recognized from farther away than an individual
        // mine. Long trips can also start from remembered land or a report.
        foreach(var edge in edges.Around(here,view))Consider(edge,false);
        if(found<0){
            foreach(var sight in p.Sights.Values){
                if(sight.Map!=survey.Map||m.DistanceSquared(here,sight.Cell)>(2*view+8)*(2*view+8))continue;
                foreach(var edge in edges.Around(sight.Cell,Region.RidgeEdges.Side))
                    if(m.DistanceSquared(sight.Cell,edge.Cell)<=64)Consider(edge,true);
            }
        }
        ridge=which;
        return found;
    }

    int ContinueRidge(Actor p,Region m,RidgeSurvey survey,int here){
        int last=survey.Last;
        int reach=p.Rank==0?18:40;
        int best=int.MinValue,found=-1;
        int dx=0,dy=0;
        if(survey.Previous>=0){
            dx=last%m.Width-survey.Previous%m.Width;
            dy=last/m.Width-survey.Previous/m.Width;
        }
        foreach(var edge in m.FoothillEdges().Around(last,reach)){
            if(edge.Ridge!=survey.Ridge)continue;
            int k=edge.Cell;
            int d=m.DistanceSquared(last,k);
            if(d<36||d>reach*reach||m.DistanceSquared(here,k)>RidgeView(p)*RidgeView(p))continue;
            int separation=p.Rank==0?7:15;
            if(survey.Stops.Any(s=>m.DistanceSquared(k,s)<separation*separation)||
               !SurveyStop(p,survey.Map,here,k))continue;
            int u=k%m.Width-last%m.Width,v=k/m.Width-last/m.Width;
            int score=Math.Min(d,reach*reach/2)*2-Math.Max(0,d-reach*reach/2)-
                m.DistanceSquared(here,k)/2+Math.Clamp(3*(dx*u+dy*v),-reach*reach,reach*reach);
            if(score>best){found=k;best=score;}
        }
        return found;
    }

    int ScoutBeyond(Actor p,Region m,int map,int here,int reach){
        // No known fresh foothill. Look for new terrain in one direction
        // for several years, leaving room to take a different route around water.
        if(m.LandSize(here)<=256)return -1;
        int direction=(int)(IdentityRoll(Seed,p.Id,(int)(Tick/(8*Year))+308807)%8);
        ReadOnlySpan<(int,int)> headings=[(1,0),(1,1),(0,1),(-1,1),(-1,0),(-1,-1),(0,-1),(1,-1)];
        var (east,north)=headings[direction];
        int best=int.MinValue,found=-1,x=here%m.Width,y=here/m.Width;
        uint salt=IdentityRoll(Seed,p.Id,(int)(Tick/Month)+918073);
        for(int i=0;i<40;i++){
            uint pick=IdentityRoll((int)salt,i,here);
            int dx=(int)(pick%(2*reach+1))-reach,dy=(int)((pick>>16)%(2*reach+1))-reach;
            int col=x+dx,row=y+dy,range=dx*dx+dy*dy;
            if(range<reach*reach/4||range>reach*reach||(uint)col>=m.Width||(uint)row>=m.Height)continue;
            int k=row*m.Width+col;
            int score=range/(reach+1)+(dx*east+dy*north)/2;
            if(!p.Sights.ContainsKey(((long)map<<32)+m.Zone(k)))score+=reach;
            if(score>best&&SurveyStop(p,map,here,k)){best=score;found=k;}
        }
        return found;
    }

    bool FollowFoothills(Actor p){
        int map=Area[p.Site],here=ActualCell(p);
        if(here<0)return false;
        var m=Maps[map];
        if(p.RidgeSearch is not {} survey||survey.Map!=map||survey.Revision!=m.Revision)
            p.RidgeSearch=survey=new RidgeSurvey{Map=map,Revision=m.Revision,Started=Tick};
        if(survey.Ridge>=0&&(survey.Stops.Count>=RidgeLegs||Tick-survey.Started>=RidgeLifetime))
            RetireRidge(survey);

        int view=RidgeView(p),target=-1;
        if(survey.Ridge>=0&&survey.Last<0&&survey.Target>=0){
            // The first leg was interrupted. Don't confuse a blocked road
            // with a failed survey or keep taking the same blocked approach.
            RetireRidge(survey);
        }
        if(survey.Ridge>=0){
            if(survey.Target>=0)survey.Stops.Add(survey.Target);
            if(survey.Stops.Count<RidgeLegs)target=ContinueRidge(p,m,survey,here);
            if(target<0)RetireRidge(survey);
        }
        if(target<0){
            target=RidgeStart(p,m,survey,here,view,out int ridge);
            if(target>=0){survey.Ridge=ridge;survey.Started=Tick;}
        }
        string need="为"+SavingsPurpose(p)+"筹资，";
        if(target>=0){
            survey.Target=target;
            string why=survey.Last<0?need+"前往已知山脉外围勘矿":need+"沿山脚勘察下一段";
            return ErrandTrip(p,Locate(map,target),FieldErrand.Prospect,why);
        }
        // Keep the usual short survey when no mountain is known. A long
        // search for a new range follows a real expedition.
        if(survey.Passed.Count==0){
            p.RidgeSearch=null;
            return false;
        }
        target=ScoutBeyond(p,m,map,here,view);
        return target>=0&&ErrandTrip(p,Locate(map,target),FieldErrand.Prospect,need+"前往未查过的地方寻访山势");
    }

    bool CompleteRidgeLeg(Actor p){
        if(p.RidgeSearch is not {Ridge:>=0,Target:>=0} survey||
           survey.Map!=Area[p.Site]||survey.Revision!=Maps[survey.Map].Revision||survey.Target!=Cell(p.Site))return false;
        survey.Previous=survey.Last;
        survey.Last=survey.Target;
        survey.Stops.Add(survey.Target);
        survey.Target=-1;
        return true;
    }

    void ValidateRidgeSurvey(Actor p){
        if(p.RidgeSearch is not {} survey)return;
        if((uint)survey.Map>=Maps.Length)throw new InvalidDataException("巡山地图异常");
        var m=Maps[survey.Map];
        int maxRidge=((m.Width+7)/8)*((m.Height+7)/8);
        bool ValidCell(int c)=>c==-1||(uint)c<m.Cells.Length;
        if(survey.Revision<0||survey.Revision>m.Revision||survey.Started<0||survey.Started>Tick||
           survey.Ridge< -1||survey.Ridge>=maxRidge||!ValidCell(survey.Last)||!ValidCell(survey.Previous)||!ValidCell(survey.Target)||
           survey.Stops==null||survey.Stops.Count>RidgeLegs||survey.Stops.Any(c=>c<0||!ValidCell(c))||
           survey.Passed==null||survey.Passed.Count>PastRidges||survey.Passed.Any(r=>r==null||r.Ridge<0||r.Ridge>=maxRidge||r.Until<0||r.Until>Tick+RidgeRest))
            throw new InvalidDataException("巡山勘矿记录异常");
    }
}
