using Godot;
using WenXian.Sim;
using System.Runtime.InteropServices;
using System.Text.Json;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // All dimensions are in unzoomed map pixels. The pavement is below the
    // depth-sorted props, never a pickable object or part of the saved world.
    sealed class GroundMesh {
        public readonly ImageTexture Texture;
        public readonly V Origin,Size;
        public readonly long ResidentBytes;
        public int LastBuild;
        readonly List<V> vertices=[],uv=[];
        readonly List<int> indices=[];
        readonly byte[]? cover;
        static readonly Color[] white=[Colors.White];
        public GroundMesh(string asset,V origin){
            using var src=PixelArt.ReadArt(asset);
            Texture=ImageTexture.CreateFromImage(src);
            Size=Texture.GetSize()*.5f;Origin=origin;
            if(asset.StartsWith("YunCourt",StringComparison.Ordinal)){
                // Keep one opacity sample per map unit, independent of the
                // camera and of the rectangular transparent texture gutter.
                int w=(int)Size.X,h=(int)Size.Y;
                byte[] rgba=src.GetData();
                cover=new byte[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int p=(y*2*w+x)*8+3;
                    if(rgba[p]+rgba[p+4]+rgba[p+w*8]+rgba[p+w*8+4]>=512)cover[y*w+x]=1;
                }
            }
            ResidentBytes=4L*src.GetWidth()*src.GetHeight()+(cover?.Length??0);
        }
        public bool Covers(V local,int width,int depth){
            if(cover==null)return false;
            int x=Mathf.RoundToInt(local.X-Origin.X),y=Mathf.RoundToInt(local.Y-Origin.Y);
            int w=(int)Size.X,l=Math.Max(0,x-width),r=Math.Min(w,x+width+1);
            if(r<=l)return false;
            for(int j=Math.Max(0,y-depth);j<=y+depth&&j<(int)Size.Y;j++)
                if(cover.AsSpan(j*w+l,r-l).Contains((byte)1))return true;
            return false;
        }
        public bool Visible=>indices.Count!=0;
        public void Clear(){vertices.Clear();uv.Clear();indices.Clear();}
        public void Quad(V p,V u,V v,V at,V du,V dv){
            int n=vertices.Count;
            vertices.Add(p);vertices.Add(p+u);vertices.Add(p+u+v);vertices.Add(p+v);
            uv.Add(at);uv.Add(at+du);uv.Add(at+du+dv);uv.Add(at+dv);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        public void Draw(Rid canvas){
            if(!Visible)return;
            RenderingServer.CanvasItemAddTriangleArray(canvas,CollectionsMarshal.AsSpan(indices),
                CollectionsMarshal.AsSpan(vertices),white,CollectionsMarshal.AsSpan(uv),
                default,default,Texture.GetRid(),indices.Count/3);
        }
    }
    const long CourtTextureBudget=32L*1024*1024;
    readonly Dictionary<string,GroundMesh> courtSheets=[];
    // Draw precedence follows first use, including after an evicted sheet returns.
    readonly List<string> courtSheetOrder=[];
    int pavingBuild;
    long courtTextureBytes;
    bool trimCourtTextures;
    Dictionary<string,int[]>? courtOffsets;
    GroundMesh? pathMesh;
    readonly HashSet<(int,int)> pavedEdges=[];
    readonly Dictionary<int,string> courtStages=[];
    // Reused for one compound at a time. Plants are placed only after its
    // complete footprint, including relocated thresholds, is known.
    readonly List<(GroundMesh Sheet,V Origin,float Angle,float Size)> courtFloors=[];
    readonly Dictionary<int,float> narrowSills=[];
    float SillSize(int cell)=>narrowSills.GetValueOrDefault(cell,1);
    // Leave the house, front steps and address at their native scale.
    // Only the decorative rim outside them needs less space in tight yards.
    void PlanSills(Region m,Sect s){
        narrowSills.Clear();
        if(!m.Wild)return;
        var houses=s.Buildings;
        var pads=new CourtPlinth[houses.Count];
        for(int j=0;j<houses.Count;j++){
            var a=houses[j];pads[j]=CourtPlinth.Wide(s.Appearance,a);
            for(int i=0;i<j;i++){
                var b=houses[i];
                if(pads[j].Clears(pads[i]))continue;
                if(a.Kind!=Hall.Main)narrowSills[a.Cell(m,s.Site)]=CourtPlinth.Trim(a);
                if(b.Kind!=Hall.Main)narrowSills[b.Cell(m,s.Site)]=CourtPlinth.Trim(b);
            }
        }
    }
    readonly List<V> courtSteps=[];
    readonly HashSet<int> floorCells=[];
    readonly HashSet<int> bankDecks=[];
    readonly HashSet<int> courtFronts=[];
    readonly HashSet<int> edgedTrees=[];
    readonly HashSet<int> courtWalk=[];
    readonly HashSet<int> streetDoors=[];
    bool OnPaving(V root,int width,int depth){
        foreach(var (sheet,origin,angle,size) in courtFloors){
            V local=OnGround(root-origin,-angle)/size;
            if(sheet.Covers(local,Mathf.CeilToInt(width/size),Mathf.CeilToInt(depth/size)))return true;
        }
        foreach(var p in courtSteps)
            if(Math.Abs(root.X-p.X)<=width+19&&Math.Abs(root.Y-p.Y)<=depth+10)return true;
        return false;
    }
    // A physical trunk stays at its simulation coordinate. Where later
    // construction reaches that coordinate, leave a stone-edged soil bed.
    void StoneRim(V at,float size){
        var bed=CourtSheet("Tree");
        float scale=size*zoom;
        bed.Quad(at+bed.Origin*scale,V.Right*bed.Size.X*scale,V.Down*bed.Size.Y*scale,V.Zero,V.Right,V.Down);
    }
    void TreeBeds(Region m){
        var trees=world.Trees(current);
        foreach(int cell in floorCells){
            if(!trees.TryGet(cell,out var tree)||!OnPaving(new V(tree.X,tree.Y),3,2))continue;
            if(edgedTrees.Add(cell))StoneRim(Screen(tree.X,tree.Y),1);
        }
    }
    // The approach to a pier is outside the compound's paving mask.
    // Its stones can meet the roots in a neighbouring diamond as well.
    void RoadBeds(Region m,V p){
        var trees=world.Trees(current);
        int cell=m.CellAt(p.X,p.Y);
        if(cell<0)return;
        for(int i=-1;i<8;i++){
            int k=i<0?cell:m.Adjacent(cell,i);
            if(!trees.TryGet(k,out var tree)||Math.Abs(tree.X-p.X)>21||Math.Abs(tree.Y-p.Y)>11)continue;
            if(edgedTrees.Add(k))StoneRim(Screen(tree.X,tree.Y),1);
        }
    }
    void ResetPaving(){
        pavingBuild++;
        trimCourtTextures=courtTextureBytes>CourtTextureBudget;
        pathMesh?.Clear();pavedEdges.Clear();courtStages.Clear();courtWalk.Clear();bankDecks.Clear();courtFronts.Clear();
        bridgeDecks.Clear();flagstones.Clear();streetRamps.Clear();
        edgedTrees.Clear();
        foreach(var mesh in courtSheets.Values)mesh.Clear();
    }
    void DrawPaving(){
        var canvas=GetCanvasItem();
        foreach(string key in courtSheetOrder)
            if(key[0]=='Q'&&courtSheets.TryGetValue(key,out var sheet))sheet.Draw(canvas);
        // The deck meets the TOP of the quay, below the stone cap.
        DrawBridgeDecks();
        pathMesh?.Draw(canvas);
        if(flagstones.Visible)flagstones.Draw(canvas,CourtSheet("Deck").Texture);
        if(courtSheets.TryGetValue("2p",out var landing))landing.Draw(canvas);
        foreach(string key in courtSheetOrder)
            if(char.IsDigit(key[0])&&key!="2p"&&courtSheets.TryGetValue(key,out var sheet))sheet.Draw(canvas);
        foreach(string key in courtSheetOrder)
            if(key[0]=='D'&&courtSheets.TryGetValue(key,out var sheet))sheet.Draw(canvas);
        if(courtSheets.TryGetValue("Tree",out var beds))beds.Draw(canvas);
        if(trimCourtTextures)TrimCourtTextures();
    }
    void TrimCourtTextures(){
        trimCourtTextures=false;
        if(courtTextureBytes<=CourtTextureBudget)return;
        // A wide view can need more than the cache budget. Keep everything used
        // by this build, including sheets used only as a ground coverage mask.
        var unused=courtSheets.Where(entry=>entry.Value.LastBuild!=pavingBuild&&!entry.Value.Visible)
            .OrderBy(entry=>entry.Value.LastBuild).ToArray();
        foreach(var (key,sheet) in unused){
            if(courtTextureBytes<=CourtTextureBudget)break;
            courtSheets.Remove(key);
            courtTextureBytes-=sheet.ResidentBytes;
            sheet.Texture.Dispose();
        }
    }
    void DisposePaving(){
        foreach(var sheet in courtSheets.Values)sheet.Texture.Dispose();
        courtSheets.Clear();pathMesh?.Texture.Dispose();pathMesh=null;
        courtSheetOrder.Clear();courtTextureBytes=0;trimCourtTextures=false;
    }
    GroundMesh CourtSheet(string key){
        if(!courtSheets.TryGetValue(key,out var sheet)){
            courtOffsets??=JsonSerializer.Deserialize<Dictionary<string,int[]>>(
                Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"YunCourt.json"))!;
            var origin=courtOffsets[key];
            courtSheets[key]=sheet=new("YunCourt"+key,new V(origin[0],origin[1]));
            if(!courtSheetOrder.Contains(key))courtSheetOrder.Add(key);
            courtTextureBytes+=sheet.ResidentBytes;
            trimCourtTextures=courtTextureBytes>CourtTextureBudget;
        }
        sheet.LastBuild=pavingBuild;
        return sheet;
    }
    static int CourtFinish(int style)=>style switch{0=>4,1=>3,_=>1};
    static V OnGround(V offset,float angle)=>angle==0?offset:Iso(Flat(offset).Rotated(angle));
    static V WallAxis(HouseBase wall){
        var edge=wall.Inside(1,0);
        return Flat(new V((float)(edge.X-wall.X),(float)(edge.Y-wall.Y))).Normalized();
    }
    // The site can be dry while a corner of the sill or the landing hangs
    // over water. The stone apron is clipped to land, the support below it
    // is a solid object. It neither claims water nor adds a walkable cell.
    void SupportBank(Region m,Sect s,Building b){
        var site=world.Sites[s.Site];
        var wall=new HouseBase(s.Appearance,b,site.X,site.Y);
        bool main=b.Kind==Hall.Main;
        V centre=new((float)wall.X,(float)wall.Y),across=WallAxis(wall);
        V down=new(-across.Y,across.X);
        bool Wet(int x,int y){
            V p=centre+Iso(across*x+down*y);
            int k=m.CellAt(p.X,p.Y);
            return k<0||m.Cells[k]==0;
        }
        int w=main?88:42,d=main?50:25;
        bool exposed=Wet(0,main?73:39);
        // Where the front court itself crosses the bank, use the short
        // waterside landing. Never slice the inlay or run a road into water.
        if(main&&m.Wild){
            int end=s.Has(Hall.Library)&&s.Has(Hall.Forge)&&s.Has(Hall.Alchemy)?232:168;
            for(int y=68;y<=end&&!exposed;y+=10)
                for(int x=-70;x<=70;x+=14)if(Wet(x,y)){exposed=true;break;}
        }
        for(int i=-2;i<=2&&!exposed;i++)
            exposed=Wet(i*w/2,-d)||Wet(i*w/2,d)||Wet(-w,i*d/2)||Wet(w,i*d/2);
        if(!exposed)return;
        int angle=Mathf.RoundToInt(Mathf.RadToDeg(across.Angle()));
        string key=(main?"QuayMain":"Quay")+Math.Abs(angle);
        int cell=b.Cell(m,s.Site);
        var at=Screen(centre.X,centre.Y);
        float size=SillSize(cell);
        QuayFace(m,CourtSheet(key),centre,across.Angle(),main,size);
        StoneCap(at,across.Angle(),size,main);
        bankDecks.Add(cell);
    }
    void StoneCap(V at,float turn,float size,bool main){
        // A continuous cap joins the wet retaining wall to the dry side.
        // Do not leave a diagonal change of tile pattern across the stairs.
        var cap=CourtSheet(main?"DeckMain":"Deck");
        cap.Quad(at+OnGround(cap.Origin,turn)*(zoom*size),OnGround(V.Right*cap.Size.X,turn)*(zoom*size),
            OnGround(V.Down*cap.Size.Y,turn)*(zoom*size),V.Zero,V.Right,V.Down);
    }
    // The wet boundary belongs to the TOP edge of a wall. Clipping its
    // vertical face with flat map diamonds cuts holes at shoreline corners.
    // Merge neighbouring columns into one strip per exposed section.
    void QuayFace(Region m,GroundMesh sheet,V centre,float angle,bool main,float size){
        V mid=centre+OnGround(new V(0,main?8.5f:3)*size,angle);
        var edge=new HouseBase(mid.X,mid.Y,(main?189:96)*size,(main?149:83)*size,-Mathf.RadToDeg(angle));
        bool mirror=angle<0;
        float w=sheet.Size.X,left=mirror?-sheet.Origin.X-w:sheet.Origin.X;
        int first=0;
        float height=0;
        for(int i=0;i<w+2;i+=2){
            float x=centre.X+(left+i+1)*size;
            float next=0;
            if(i<w&&edge.Front(x) is {} y){
                // Stop at the first bank in front of the wall. A second
                // pool farther down-screen cannot expose its footing again.
                for(int drop=2;drop<=14;drop+=2){
                    int k=m.CellAt(x,y+drop*size);
                    if(k>=0&&m.Cells[k]!=0)break;
                    next=drop==14?sheet.Size.Y:Mathf.Round((float)(y-centre.Y)/size+drop-sheet.Origin.Y);
                }
            }
            if(next==height)continue;
            if(height>0){
                float len=Math.Min(i,w)-first;
                V pos=Screen(centre.X,centre.Y)+new V(left+first,sheet.Origin.Y)*(zoom*size);
                sheet.Quad(pos,V.Right*(len*zoom*size),V.Down*(height*zoom*size),
                    new V(mirror?1-first/w:first/w,0),V.Right*(mirror?-len/w:len/w),V.Down*(height/sheet.Size.Y));
            }
            first=i; height=next;
        }
    }
    // Clip in the map's own diamond basis. Every sheet has a transparent
    // gutter and clamp-to-edge sampling, so a partial last diamond is safe.
    void SetStone(Region m,Sect s,string key,V foot,int anchor,float angle=0){
        var sheet=CourtSheet(key);
        V origin=sheet.Origin*zoom,size=sheet.Size*zoom;
        V pos=foot+origin;
        var (x,y)=m.Point(anchor);
        V top=Screen(x,y-16);
        V u=new V(32,16)*zoom,v=new V(-32,16)*zoom;
        V du=OnGround(u,-angle)/size,dv=OnGround(v,-angle)/size;
        int radius=(int)Math.Ceiling((sheet.Size.X+2*sheet.Size.Y)/64)+2;
        for(int j=Math.Max(0,anchor/m.Width-radius);j<=Math.Min(m.Height-1,anchor/m.Width+radius);j++)
        for(int i=Math.Max(0,anchor%m.Width-radius);i<=Math.Min(m.Width-1,anchor%m.Width+radius);i++){
            int k=i+j*m.Width;
            V pt=top+u*(i-anchor%m.Width)+v*(j-anchor/m.Width);
            if(angle==0&&(pt.X+u.X<pos.X||pt.X-u.X>pos.X+size.X||pt.Y+2*u.Y<pos.Y||pt.Y>pos.Y+size.Y))continue;
            if(!s.InYard(m,k)||m.Cells[k]==0||m.Bridges.Contains(k))continue;
            V tex=(OnGround(pt-foot,-angle)-origin)/size;
            if(angle!=0){
                V mid=tex+(du+dv)*.5f,half=(du.Abs()+dv.Abs())*.5f;
                if(mid.X+half.X<0||mid.X-half.X>1||mid.Y+half.Y<0||mid.Y-half.Y>1)continue;
            }
            sheet.Quad(pt,u,v,tex,du,dv);
            if(m.Wild&&key!="2p")floorCells.Add(k);
        }
    }

    static readonly (Hall kind,int number)[] plotOrder=[
        (Hall.Main,1),(Hall.Store,1),(Hall.Dorm,1),(Hall.Alchemy,1),(Hall.Forge,1),(Hall.Library,1),
        (Hall.Elder,1),(Hall.Dorm,2),(Hall.Elder,2),(Hall.Dorm,3),(Hall.Elder,3),
        (Hall.Dorm,4),(Hall.Elder,4),(Hall.Dorm,5),(Hall.Dorm,6)];
    void PaveCourt(Region m,Sect s,V center,bool garden,bool entrance){
        courtFloors.Clear();courtSteps.Clear();floorCells.Clear();streetDoors.Clear();
        var site=world.Sites[s.Site];
        int finish=CourtFinish(art.Courts[s.Appearance].Style),stage=0;
        List<Building> connected=[];
        foreach(var plot in plotOrder){
            if((stage==5&&!garden)||(stage==7&&!entrance))break;
            var b=s.Buildings.Find(b=>(b.Kind,b.Number)==plot);
            if(b==null||(b.X,b.Y)!=Sect.Plot(b.Kind,b.Number))break;
            connected.Add(b);stage++;
        }
        // A detached wing can cut into the longer forecourt even when the
        // buildings themselves are far apart. Keep the short landing then.
        bool terrace=m.Wild&&bankDecks.Contains(m.Center(s.Site));
        if(m.Wild&&!terrace&&stage>0&&stage<s.Buildings.Count){
            var main=connected[0];var front=CourtPlinth.Forecourt(s.Appearance,main,stage>=6);
            var basePad=CourtPlinth.InCourt(s.Appearance,main);
            foreach(var house in s.Buildings){
                if(connected.Contains(house))continue;
                var space=CourtPlinth.Wide(s.Appearance,house);
                if(!house.Shallow&&front.Clears(space,3)&&basePad.Clears(space,3))continue;
                var wall=new HouseBase(s.Appearance,main,site.X,site.Y);
                StoneCap(Screen(wall.X,wall.Y),WallAxis(wall).Angle(),1,true);
                bankDecks.Add(m.Center(s.Site));terrace=true;break;
            }
        }
        if(terrace){stage=0;connected.Clear();}
        if(stage>0){
            string key=$"{finish}{stage:x}";
            SetStone(m,s,key,center,m.Center(s.Site));
            courtFloors.Add((CourtSheet(key),new V(site.X,site.Y),0,1));
            courtStages[s.Site]=key;
            if(m.Wild&&stage==s.Buildings.Count&&stage>1&&s.Trail.Overlaps(m.Steps))MarkCourtWalk(m,s,connected);
        }
        if(m.Wild&&entrance&&stage<8){
            // A displaced side building stops the baked sequence before
            // the gate. Give the free-standing arch a sill and an approach.
            var sill=new V(0,185);
            int cell=m.CellAt(site.X,site.Y+179);
            string key=$"{finish}p";
            SetStone(m,s,key,center+sill*zoom,cell);
            courtFloors.Add((CourtSheet(key),new V(site.X,site.Y)+sill,0,1));
            var from=new V(site.X,site.Y+179);var to=new V(site.X,site.Y+9);
            if(OpenWalk(m,s,from,to))StoneCurve(m,s,from,from+new V(0,-62),to+new V(-34,78),to,cell);
            else PaveDetour(m,s,cell,m.Center(s.Site));
        }
        if(stage==s.Buildings.Count)return;
        if(m.Wild&&s.Trail.Overlaps(m.Bridges))PaveBankStreets(m,s);
        // Missing, relocated or additional houses get their own matching
        // thresholds. Use the nearest existing building, never an empty lot.
        V Door(Building b)=>new(site.X+b.Anchor.x,site.Y+b.Anchor.y+11);
        foreach(var b in s.Buildings){
            if(connected.Contains(b))continue;
            var (x,y)=b.Anchor;
            int cell=b.Cell(m,s.Site);
            string pad=b.Kind==Hall.Main?$"{finish}1":$"{finish}p";
            float size=SillSize(cell);
            V place=new(x,y);
            float angle=0;
            if(b.Kind!=Hall.Main){
                // The loose pad's centre is six units behind its pin.
                var wall=new HouseBase(s.Appearance,b,0,0);
                angle=WallAxis(wall).Angle();
                place=new V((float)wall.X,(float)wall.Y)+OnGround(new V(0,6),angle);
            }
            if(bankDecks.Contains(cell)||size<1){
                var wall=new HouseBase(s.Appearance,b,site.X,site.Y);
                if(!bankDecks.Contains(cell))
                    StoneCap(Screen(wall.X,wall.Y),angle,size,false);
                courtFloors.Add((CourtSheet(b.Kind==Hall.Main?"DeckMain":"Deck"),
                    new V((float)wall.X,(float)wall.Y),WallAxis(wall).Angle(),size));
                int r=b.Kind==Hall.Main?4:3;
                foreach(var (first,last) in TerrainBrush.Rows(m,cell,r))
                    for(int i=first;i<=last;i++)floorCells.Add(i);
            }else{
                SetStone(m,s,pad,center+place*zoom,cell,angle);
                courtFloors.Add((CourtSheet(pad),new V(site.X,site.Y)+place,angle,size));
            }
            var other=connected.MinBy(a=>PlotDistance(a,b));
            connected.Add(b);
            if(other==null||streetDoors.Contains(cell))continue;
            V start=Door(b),end=Door(other);
            if(OpenWalk(m,s,start,end)){
                V side=new V(Math.Sign(x)*-26,0);
                if(Math.Abs(x-other.Anchor.x)<45&&OpenWalk(m,s,start+side,end+side))
                    StoneCurve(m,s,start,start+side*2,end+side*2,end,cell);
                else StoneCurve(m,s,start,start.Lerp(end,.33f),start.Lerp(end,.67f),end,cell);
            }else PaveDetour(m,s,cell,other.Cell(m,s.Site));
        }
        if(m.Wild&&s.Trail.Overlaps(m.Steps))MarkCourtWalk(m,s,connected);
        static int PlotDistance(Building a,Building b)=>Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y);
    }
    // Only the dry branches between doors already joined by the baked
    // courtyard are redundant. Keep access to bridges and outlying plots.
    void MarkCourtWalk(Region m,Sect s,List<Building> connected){
        int start=m.Center(s.Site);
        if(!s.Trail.Contains(start)||!m.OpenGround(start))return;
        var parent=new Dictionary<int,int>{{start,-1}};
        var queue=new Queue<int>();queue.Enqueue(start);
        while(queue.TryDequeue(out int cell)){
            for(int d=0;d<4;d++){
                int k=m.Adjacent(cell,d);
                if(s.Trail.Contains(k)&&parent.TryAdd(k,cell))queue.Enqueue(k);
            }
        }
        foreach(var building in connected){
            int cell=building.Cell(m,s.Site);
            if(!parent.ContainsKey(cell))continue;
            for(int k=cell;k>=0;k=parent[k])if(!courtWalk.Add(k))break;
        }
        if(s.Trail.Overlaps(m.Bridges))PaveBanks(m,s,connected,parent);
    }
    // On each shore the shared landing needs a way to the first door.
    // Link outlying houses on dry ground, including the branch that
    // used to have its own bridge. Keep the existing main court intact.
    void PaveBanks(Region m,Sect s,List<Building> buildings,Dictionary<int,int> parent){
        var roots=new Dictionary<int,int>();
        var queue=new Queue<int>();
        foreach(int k in s.Trail)if(m.Bridges.Contains(k)&&!s.ApronStep(m,k)){
            int shore=BridgeShore(m,s,k,out _,out _);
            for(int d=0;d<4;d++){
                if((shore&(1<<d))==0)continue;
                int next=m.Adjacent(k,d);
                if(roots.TryAdd(next,-1))queue.Enqueue(next);
            }
        }
        while(queue.TryDequeue(out int c)){
            for(int d=0;d<4;d++){
                int next=m.Adjacent(c,d);
                if(s.Trail.Contains(next)&&m.Cells[next]!=0&&roots.TryAdd(next,c))queue.Enqueue(next);
            }
        }
        var first=new Dictionary<int,List<int>>();
        var far=new List<List<int>>();
        foreach(var b in buildings){
            int cell=b.Cell(m,s.Site);
            if(streetDoors.Contains(cell)||!roots.ContainsKey(cell)||!parent.ContainsKey(cell))continue;
            var leg=new List<int>();
            for(int j=cell;j>=0;j=roots[j])leg.Add(j);
            int shore=leg[^1];
            if(!first.TryGetValue(shore,out var old)||old.Count>leg.Count)first[shore]=leg;
            // The source side has the usual entrance network. On the other
            // side the route between doors cannot depend on a second bridge.
            if(!HasDryTrail(cell))far.Add(leg);
        }
        foreach(var leg in first.Values)
            if(!OnPaving(MapPoint(m,leg[^1]),7,4))PaveRoute(m,CollectionsMarshal.AsSpan(leg),s);
        foreach(var leg in far)PaveRoute(m,CollectionsMarshal.AsSpan(leg),s);

        bool HasDryTrail(int k){
            while(k>=0&&!m.Bridges.Contains(k))k=parent[k];
            return k<0;
        }
    }
    static bool OpenWalk(Region m,Sect s,V from,V to){
        int n=1+(int)(from.DistanceTo(to)/6);
        for(int i=0;i<=n;i++){
            V p=from.Lerp(to,(float)i/n);
            int k=m.CellAt(p.X,p.Y);
            if(!m.Land(k)||!s.InYard(m,k))return false;
        }
        return true;
    }
    void PaveDetour(Region m,Sect s,int from,int to){
        var parent=new Dictionary<int,int>{{from,-1}};
        var queue=new Queue<int>();queue.Enqueue(from);
        while(queue.TryDequeue(out int k)){
            if(k==to){
                var route=new List<int>();
                for(int i=to;i>=0;i=parent[i])route.Add(i);
                PaveRoute(m,CollectionsMarshal.AsSpan(route),s);
                return;
            }
            for(int d=0;d<8;d++){
                int next=m.Step(k,d);
                if(!m.Land(next)||!s.InYard(m,next)||!parent.TryAdd(next,k))continue;
                queue.Enqueue(next);
            }
        }
    }

    static V MapPoint(Region m,int cell){
        var (x,y)=m.Point(cell);return new V(x,y);
    }
    static V Flat(V p)=>new(p.X,p.Y*2);
    static V Iso(V p)=>new(p.X,p.Y*.5f);
    void PaveRoads(Region m){
        if(zoom<=.16f)return;
        foreach(var landing in landings)
            if(!CurveToPier(m,landing))PaveRoute(m,landing.Path,null);
    }
    bool CurveToPier(Region m,Landing dock){
        // Ease off the terrace, then arrive square to the boarding plank.
        // Keep the surveyed path wherever the curved approach lacks clearance.
        if(dock.Path.Length<4||dock.Path[^1]!=m.Center(dock.Site))return false;
        V start=MapPoint(m,dock.Path[^1]),end=dock.End;
        V delta=end-start;
        float reach=Flat(delta).Length();
        if(world.Sects.ContainsKey(dock.Site)&&delta.Y>34)
            start+=new V(Math.Sign(delta.X)*17,32);
        V first=start+new V((end.X-start.X)*.52f,(end.Y-start.Y)*.03f);
        V last=end-JettyPoint(dock.Mirror,dock.Down,reach*.37f,0);
        int samples=(int)Math.Ceiling(reach/6);
        for(int j=1;j<=samples;j++){
            float t=(float)j/samples;
            V pt=start.BezierInterpolate(first,last,end,t);
            V side=Iso(Flat(start.BezierDerivative(first,last,end,t)).Normalized().Orthogonal());
            for(int i=-1;i<=1;i++){
                V point=pt+side*(i*18);
                int k=m.CellAt(point.X,point.Y);
                if(!m.OpenGround(k)||m.Bridges.Contains(k)||m.OccupiedPlots.Contains(k)&&k!=dock.Path[^1])return false;
            }
        }
        StoneCurve(m,null,start,first,last,end,dock.Bank);
        return true;
    }
    void PaveRoute(Region m,ReadOnlySpan<int> cells,Sect? school){
        for(int j=1;j<cells.Length;j++){
            int a=cells[j-1],b=cells[j];
            V start=MapPoint(m,a),end=MapPoint(m,b);
            V point=Screen(start.X,start.Y);
            if(point.X<ViewLeft-112*zoom||point.X>ViewRight+112*zoom||point.Y<ViewTop-60*zoom||point.Y>ViewBottom+60*zoom)continue;
            if(!pavedEdges.Add((Math.Min(a,b),Math.Max(a,b))))continue;
            V diff=end-start,prev=j==1?start-diff:MapPoint(m,cells[j-2]);
            V next=j+1==cells.Length?end+diff:MapPoint(m,cells[j+1]);
            // Join two successive segments with a shared tangent. The mild
            // meander is in world space, stable when the viewport changes.
            V normal=Iso(Flat(diff).Normalized().Orthogonal());
            float bend=Mathf.Sin((start.X+end.X+start.Y+end.Y)*.012f)*4;
            StoneCurve(m,school,start,start+(end-prev)/6+normal*bend,end-(next-start)/6+normal*bend,end,a,.81f);
        }
    }
    void StoneCurve(Region m,Sect? school,V a,V b,V c,V d,int seed,float width=1){
        Span<float> arc=stackalloc float[17];
        arc[0]=0;
        V prev=a;
        for(int i=1;i<arc.Length;i++){
            V pt=a.BezierInterpolate(b,c,d,i/16f);
            arc[i]=arc[i-1]+Flat(pt-prev).Length();prev=pt;
        }
        int n=Math.Max(1,Mathf.RoundToInt(arc[16]/15.6f)),segment=1;
        float length=arc[16]/n;
        if(length<3)return;
        for(int j=0;j<n;j++){
            float distance=(j+.5f)*length;
            while(segment<16&&arc[segment]<distance)segment++;
            float t=(segment-1+(distance-arc[segment-1])/Math.Max(.01f,arc[segment]-arc[segment-1]))/16;
            V p=a.BezierInterpolate(b,c,d,t);
            V tangent=Flat(a.BezierDerivative(b,c,d,t));
            V forward=tangent.Normalized(),side=forward.Orthogonal();
            uint h=Mix(seed+j*37,m.Seed);
            p+=Iso(side)*(((int)(h%9)-4)*.5f);
            {
                bool Dry(V spot){
                    int k=m.CellAt(spot.X,spot.Y);
                    return m.Land(k)&&!m.Bridges.Contains(k)&&(school==null||school.InYard(m,k)||school.Trail.Contains(k));
                }
                if(!Dry(p)||!Dry(p+Iso(forward)*6)||!Dry(p-Iso(forward)*6))continue;
                if(!Dry(p+Iso(side)*15)||!Dry(p-Iso(side)*15))side*=.68f;
            }
            float angle=(((h>>16)&255)-127f)*.0012f;
            side=side.Rotated(angle)*width*(.89f+.21f*((h>>24)/255f));
            if(school!=null){
                courtSteps.Add(p);
                if(m.Wild){
                    int cell=m.CellAt(p.X,p.Y);
                    floorCells.Add(cell);
                    for(int i=0;i<8;i++)floorCells.Add(m.Adjacent(cell,i));
                }
            }else if(m.Wild&&zoom>=.32f)RoadBeds(m,p);
            MossStep(p,side,forward.Rotated(angle)*Math.Clamp(length/15.4f,.66f,1.24f),h);
        }
    }
    void MossStep(V point,V across,V along,uint h){
        var sheet=pathMesh??=new GroundMesh("YunMossSteps",V.Zero);
        V foot=Screen(point.X,point.Y);
        V u=Iso(across)*(64*zoom),v=Iso(along)*(64*zoom);
        int k=(int)((h>>7)%24);
        sheet.Quad(foot-(u+v)*.5f,u,v,new V(k%12/12f,k/12*.5f),new V(1/12f,0),new V(0,.5f));
    }
}


