using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    readonly record struct Landing(int Site,int Bank,V End,V Boat,bool Mirror,bool Down,int[] Path);
    readonly List<Landing> landings=[];
    readonly List<int> landingSites=[];
    Landing?[] berthChoices=[];
    int visibleSprings;
    // Coordinates on the Blender workbench. Positive along points out from
    // shore. Negative across is the side with the opening and boarding plank.
    static V JettyPoint(bool mirror,bool down,float along,float across){
        float s=down?-1:1;
        return new V((mirror?-1:1)*(along-s*across)*.70710678f,-(s*along+across)*.35355339f);
    }
    static bool OpenBerth(Region m,V bank,bool mirror,bool down){
        int At(float along,float across){
            var pt=bank+JettyPoint(mirror,down,along,across);
            return m.CellAt(pt.X,pt.Y);
        }
        bool Water(float along,float across){
            var k=At(along,across);return k>=0&&m.Cells[k]==0&&!m.Bridges.Contains(k);
        }
        if(!m.OpenGround(At(-40,0)))return false;
        // Check both edges, the actual hull, and a clear exit one cell
        // beyond the bow. A line of shallow water along a bank won't pass.
        for(int side=-1;side<=1;side++){
            if(!m.OpenGround(At(-12,side*17))||!m.OpenGround(At(10,side*15)))return false;
            for(int j=30;j<=106;j+=19)if(!Water(j,side*15))return false;
            for(int j=0;j<=8;j++){
                float x=(j-4)*11.5f;
                if(!Water(93+x,-33+side*(Math.Abs(x)>39?3:13)))return false;
            }
            if(!Water(90,side*45)||!Water(135,side*45)||!Water(173,-33+side*14))return false;
        }
        return true;
    }
    // Use the same walkable neighbours as map navigation. This is a visual
    // approach, never a shortcut through water or an edit to a saved route.
    void LocateLandings(Region m){
        landings.Clear();landingSites.Clear();
        foreach(var s in world.Sects.Values)
            if(world.Area[s.Site]==current&&s.Has(Hall.Main)&&!s.Declining)landingSites.Add(s.Site);
        // Terrain, roads and yards are frozen until the map thread commits
        // the results. Each worker writes only its own first choice. Earlier
        // ports can only remove candidates, so only a conflict needs a retry.
        int count=landingSites.Count;
        bool split=count>=16&&World.WorkParallelism>1;
        if(split){
            if(berthChoices.Length<count)berthChoices=new Landing?[count];
            World.SimulationBlocks(count,i=>berthChoices[i]=Survey(landingSites[i],false));
        }
        for(int i=0;i<count;i++){
            var choice=split?berthChoices[i]:Survey(landingSites[i],true);
            if(split&&choice is {} first&&Taken(first.End,first.Boat))choice=Survey(first.Site,true);
            if(choice is {} port)landings.Add(port);
        }
        bool Taken(V bank,V boat){
            foreach(var p in landings)
                if(p.End.DistanceSquaredTo(bank)<215*215||p.Boat.DistanceSquaredTo(boat)<240*240)return true;
            return false;
        }
        Landing? Survey(int site,bool checkEarlier){
            int center=m.Center(site);
            if(!m.Land(center))return null;
            const int limit=13,side=2*limit+1;
            int x=center%m.Width,y=center/m.Width;
            // A berth needs water immediately beyond a reachable bank.
            int left=Math.Max(0,x-limit-1),right=Math.Min(m.Width,x+limit+2);
            int bottom=Math.Min(m.Height,y+limit+2),row=Math.Max(0,y-limit-1);
            while(row<bottom&&!m.Cells.AsSpan(row*m.Width+left,right-left).Contains((byte)0))row++;
            if(row==bottom)return null;
            var (cx,cy)=m.Point(center);
            var origin=new V(cx,cy);
            int best=int.MaxValue;
            Landing? closest=null;
            // Eight-way steps stay within the 27 x 27 square. Zero means
            // unseen. Store predecessor + 1 so cell zero is a legal parent.
            int Local(int k)=>(k/m.Width-y+limit)*side+k%m.Width-x+limit;
            Span<int> from=stackalloc int[side*side];
            Span<(int Cell,int Steps)> work=stackalloc (int,int)[side*side];
            from.Clear();from[Local(center)]=-1;
            work[0]=(center,0);
            int end=1;
            for(int i=0;i<end;i++){
                var (k,steps)=work[i];
                if(steps<limit){
                    for(int d=0;d<8;d++){
                        int next=m.Step(k,d);
                        if(!m.OpenGround(next)||from[Local(next)]!=0||SpringAt(m,next))continue;
                        if(m.OccupiedPlots.Contains(next))continue;
                        from[Local(next)]=k+1;work[end++]=(next,steps+1);
                    }
                }
                if(steps<2||!m.OpenGround(k))continue;
                var (px,py)=m.Point(k);
                V bank=new(px,py);
                if(bank.DistanceSquaredTo(origin)<76*76)continue;
                for(int d=0;d<4;d++){
                    int front=m.Adjacent(k,d);
                    if(front<0||m.Cells[front]!=0)continue;
                    bool down=d==1||d==3,mirror=d==0||d==3;
                    if(!OpenBerth(m,bank,mirror,down))continue;
                    V boat=bank+JettyPoint(mirror,down,93,-33);
                    if(Clash(bank,boat,k))continue;
                    if(checkEarlier&&Taken(bank,boat))continue;
                    // Prefer a short walk from the front of a hall and an
                    // existing road, with rocky foreground out of the way.
                    int score=steps*12+(int)bank.DistanceTo(origin)/10;
                    if(py<cy)score+=30;
                    if(Math.Abs(px-cx)<108&&py<cy+28&&py>cy-145)score+=70;
                    if(roadCells.Contains(k))score-=15;
                    if(from[Local(k)]-1==m.Adjacent(k,d^1))score-=6;
                    if(score>=best)continue;
                    closest=new(site,k,bank,boat,mirror,down,[]);best=score;
                }
            }
            if(closest is not {} winner)return null;
            Span<int> path=stackalloc int[limit+1];
            int length=0;
            for(int n=winner.Bank;n>=0;n=from[Local(n)]-1){
                path[length++]=n;
                if(roadCells.Contains(n)||n==center)break;
            }
            return winner with{Path=path[..length].ToArray()};
        }
        bool Clash(V bank,V boat,int k){
            int bx=k%m.Width,by=k/m.Width;
            for(int y=Math.Max(0,by-6);y<=Math.Min(m.Height-1,by+6);y++)
            for(int x=Math.Max(0,bx-6);x<=Math.Min(m.Width-1,bx+6);x++){
                int cell=y*m.Width+x;
                bool fall=SpringAt(m,cell);
                if(!fall&&!m.OccupiedPlots.Contains(cell))continue;
                var (u,v)=m.Point(cell);
                int wide=fall?84:89;
                if(Math.Abs(u-bank.X)<wide&&v-bank.Y is >-34 and <95||
                   Math.Abs(u-boat.X)<wide+18&&v-boat.Y is >-38 and <122)return true;
            }
            return false;
        }
    }
    void DrawLandings(Region m){
        if(zoom<.215f)return;
        foreach(var pier in landings){
            var a=pier.End;var b=pier.Boat;
            var bank=Screen(a.X,a.Y);
            if(bank.X<ViewLeft-180*zoom||bank.X>ViewRight+180*zoom||bank.Y<ViewTop-110*zoom||bank.Y>ViewBottom+110*zoom)continue;
            int l=pier.Bank%m.Width,r=pier.Bank/m.Width;
            for(int x=Math.Max(0,l-5);x<=Math.Min(m.Width-1,l+7);x++)
            for(int y=Math.Max(0,r-5);y<=Math.Min(m.Height-1,r+7);y++){
                int c=x+y*m.Width;
                if(!m.OpenGround(c)||SpringAt(m,c))continue;
                var (px,py)=m.Point(c);
                if(Math.Abs(px-a.X)<61&&py-a.Y is >-19 and <72||
                   Math.Abs(px-b.X)<72&&py-b.Y is >-19 and <76)clearedYards.Add(c);
            }
            var deck=pier.Down?art.JettyDown:art.Jetty;
            var boat=pier.Down?art.CanopyDown:art.CanopyBoat;
            if(pier.Mirror){deck=deck.Mirrored();boat=boat.Mirrored();}
            // Local depth at the boarding plank. Both directions keep the
            // near hull ahead of the far rail, with a small tied-boat bob.
            V mid=JettyPoint(pier.Mirror,pier.Down,93,0);
            AddProp(deck with{Pivot=deck.Pivot+mid},bank+mid*zoom,zoom,.53f);
            AddProp(boat,Screen(b.X,b.Y),zoom,.7f);
        }
    }

    // Procedural maps leave a walkable rim around ranges. Accept the first
    // seaward bank below the cliff, without modifying a cell or blocking a path.
    bool SpringAt(Region m,int k){
        int w=m.Width,x=k%w;
        if(x==0||x+1>=w||k+w>=m.Cells.Length||m.Cells[k]==0||roadCells.Contains(k))return false;
        // The lip, impact and left edge of the foam cover these three cells.
        if(m.Cells[k+w+1]!=0||m.Cells[k+w]!=0||m.Cells[k+1]!=0||
           m.Bridges.Contains(k+1)||m.Bridges.Contains(k+w)||m.Bridges.Contains(k+w+1))return false;
        if(m.Cells[k]==3)return true;
        if(k<w||m.Cells[k-1]!=3&&m.Cells[k-w]!=3&&m.Cells[k-w-1]!=3)return false;
        return !clearedYards.Contains(k);
    }
}
