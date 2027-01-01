using Godot;
using WenXian.Sim;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    static readonly Color[] minerals=[new("cf9862"),new("4cd9ba"),new("83baff"),new("df94f5")];
    bool Swings(Actor a)=>view==Page.Game&&following==a.Id&&selected==a.Id&&a.InMine>=0&&!a.Trapped&&!a.MineExitPending&&world.Mines.TryGetValue(a.InMine,out var v)&&
        v.Mouth>=0&&v.Remaining>0&&v.Workers.Contains(a.Id);
    readonly List<(PixelArt.Sprite sprite,V pos,Color tint)> passages=[];
    void MountainPass(Region m,Sect s){
        var court=art.Courts[s.Appearance];
        uint ink=court.Paint.Ink[11];
        Color stone=court.Style switch{
            0=>Color.Color8(194,204,204),1=>Color.Color8(239,255,254),_=>Color.Color8(140,145,157)
        };
        stone=stone.Lerp(Color.Color8((byte)(ink>>16),(byte)(ink>>8),(byte)ink),.19f);
        foreach(int cell in s.Trail){
            if(m.Cells[cell]==0&&!m.Bridges.Contains(cell))continue;
            clearedYards.Add(cell);
            if(zoom<.26f)continue;
            var pos=CellScreen(m,cell);
            if(!displayBounds.Grow(160*zoom).HasPoint(pos))continue;
            if(m.Bridges.Contains(cell)){
                AddBridgeDeck(m,s,cell);
                continue;
            }
            bool step=m.Steps.Contains(cell);
            bool xAxis=false,yAxis=false,approach=false;
            for(int d=0;d<4;d++){
                int to=m.Adjacent(cell,d);
                if(!s.Trail.Contains(to)||m.Cells[to]==0)continue;
                if(courtWalk.Contains(cell)&&courtWalk.Contains(to))continue;
                if(d<2)xAxis=true;else yAxis=true;
                bool next=m.Steps.Contains(to);
                if(next)approach=true;
                if(!step||to<cell&&next)continue;
                var anchor=d is 0 or 2?CellScreen(m,to):pos;
                passages.Add((d>=2?art.Stair.Mirrored():art.Stair,anchor,stone));
            }
            if(!courtWalk.Contains(cell)&&(step&&xAxis&&yAxis||!step&&approach))
                SetStone(m,s,"2p",pos,cell);
        }
    }
    void FieldProps(Region m){
        if(world.Mines.Count!=0)foreach(int cell in clearedYards)
            if(cell>=0&&m.Cells[cell]==3)courtFronts.Add(cell);
        if(World.SecretRealmsEnabled)DynastyProps(m);
        if(zoom>=.075f)foreach(var s in world.Sects.Values)if(world.Area[s.Site]==current&&s.Trail.Count>0)MountainPass(m,s);
        // Include the padded sprite window used by DrawRetreat, the longest
        // yard offset (nine projected rows), foliage overscan and road beds.
        // This only clips paint work. World occupancy is independent of it.
        var caveView=displayBounds.Merge(new Rect2(-540,-240,2520,1740)).Grow(512*zoom+300);
        foreach(var c in world.Caves.Values){
            if(world.Area[c.Site]!=current)continue;
            int cell=world.Cell(c.Site);if(m.Cells[cell]==0)continue;
            var at=CellScreen(m,cell);
            if(!caveView.HasPoint(at))continue;
            clearedYards.Add(cell);
            for(int d=0;d<8;d++)clearedYards.Add(m.Adjacent(cell,d));
            for(int depth=1;depth<5;depth++){
                int x=cell%m.Width+depth,y=cell/m.Width+depth;
                if(x<m.Width&&y<m.Height)clearedYards.Add(y*m.Width+x);
                if(x+1<m.Width&&y<m.Height)clearedYards.Add(y*m.Width+x+1);
                if(y+1<m.Height&&x<m.Width)clearedYards.Add((y+1)*m.Width+x);
            }
            DrawRetreat(m,c,at);
        }
        if(zoom>.35f){
            foreach(var (site,items) in world.Estates)if(world.Area[site]==current&&items.Any(d=>d.Owner==0))
                AddProp(art.Offerings,CellScreen(m,world.Cell(site)),zoom,.56f,true);
            foreach(int site in world.LostBooks.Keys)if(world.Area[site]==current)
                AddProp(art.Scrolls,CellScreen(m,world.Cell(site))+new V(-10,3)*zoom,zoom,.36f,true);
        }
        foreach(var at in counterSites)ClearForecourt(m,m.CellAt(at.X,at.Y),76,28,132);
        foreach(int site in busySites)if(world.Area[site]==current){
            int spot=world.Cell(site);
            clearedYards.Add(spot);
            for(int j=0;j<8;j++)clearedYards.Add(m.Adjacent(spot,j));
        }
        foreach(var v in world.Mines.Values){
            if(world.Area[v.Site]!=current)continue;
            int peak=world.Cell(v.Site);if(m.Cells[peak]!=3)continue;
            clearedYards.Add(peak);
            var pos=CellScreen(m,peak);
            int mouth=v.Mouth<0?-1:world.Cell(v.Mouth);

            if(pos.X< -120*zoom-80||pos.X>1520+120*zoom||
               pos.Y< -90*zoom-80||pos.Y>980+205*zoom)continue;
            if(zoom>=.075f)ClearForecourt(m,peak,68,18,86);
            if(zoom>=.075f&&mouth>=0){
                for(int dx=-2;dx<=5;dx++)for(int dy=-2;dy<=5;dy++){
                    if(Math.Abs(dx-dy)>2||dx+dy is < -1 or >8)continue;
                    int x=mouth%m.Width+dx,y=mouth/m.Width+dy;
                    if((uint)x<m.Width&&(uint)y<m.Height)clearedYards.Add(x+y*m.Width);
                }
            }
            uint h=Mix(peak,m.Seed);int k=(int)((h>>13)%12);
            int id=MineView(v,k);
            // Inside a developed yard the mine is a low exposed vein,
            // retaining its colour, interaction and simulation coordinates.
            var basin=m.Point(peak);
            bool low=courtFronts.Contains(peak)||OverMeetRidge(basin.X,basin.Y,art.Mines[id].Pivot.Y*1.1f);
            if(low&&zoom>=.32f)StoneRim(pos,1.24f);
            float size=low?.16f:.94f+.04f*(k/3);
            float scale=zoom*size;bool far=scale<.57f;
            var sprite=far?art.FarMines[id]:art.Mines[id];
            scenery.Add(new(sprite,pos,scale*(far?3:1),far?.57f:1.71f,Ore:v,PeakType:k,Cover:CoverKind.Rock));
            if(!low&&lifeVisible&&zoom>=.55f)ridges.Keep(pos-V.Down*(36*scale),h);
            if(mouth>=0&&zoom>=.23f&&m.OpenGround(mouth)){
                // The hollow is part of the rotated ridge. Keep its gravel
                // approach clear and plant the flags on either shoulder.
                var tread=FacesLeft(v)?art.Tailings:art.Tailings.Mirrored();
                scenery.Add(new(tread,CellScreen(m,mouth),low?zoom*.4f:zoom,0,Ore:v,Entrance:true));
                AddMineBanners(m,v,mouth,size,low);
            }
        }
    }
    int MineView(Mine mine,int type)=>type%3*8+(mine.Mouth<0?4:(8-(int)IntoHill(mine))%8);
    V Ledge(Prop p){
        int id=MineView(p.Ore!,p.PeakType);
        return p.Foot+art.MineCrystals[id]*(p.Sprite.Reduced==default?p.Scale/3:p.Scale);
    }
    void DrawRetreat(Region m,Cave c,V at){
        var court=art.Courts[c.Site%10+(c.Level>=3?10:0)];
        float size=zoom*(.91f+c.Level*.075f);
        void Part(PixelArt.Sprite s,int x,int y,float factor,float shadow=.5f,bool lamp=false){
            var home=world.Sites[c.Site];
            if((x!=0||y!=0)&&!m.Land(m.CellAt(home.X+x*size/zoom,home.Y+y*size/zoom)))return;
            var pos=at+new V(x,y)*size;
            if(pos.X< -540||pos.X>1980||pos.Y< -240||pos.Y>1500)return;
            scenery.Add(new(s,pos,factor*size,shadow,lamp,Retreat:c.Site));
        }
        int level=c.Level;
        var retreat=art.Retreats[level-1] with{Dye=c.Site%10+(level>=3?11:1)};
        Part(retreat,0,0,1,1.42f);
        if(zoom<.26f)return;
        Part(court.Garden[5],-18,5,.76f,.2f);
        // The two garden trees use the shared TreeLayout roots.
        if(level>=2)Part(court.Garden[3],20,9,.73f,.28f,!c.Empty);
        if(level>=3)Part(court.Garden[3],-20,10,.76f,.28f,!c.Empty);
        if(c.Empty)Part(art.Grass[3],5,7,1.12f,.12f);
        var door=world.Sites[c.Site];
        V start=new V(door.X,door.Y+5),end=start+new V(-5,7)*(level+1);
        StoneCurve(m,null,start,start.Lerp(end,.3f),start.Lerp(end,.7f),end,c.Site);
    }
    void OreDetail(Prop p,Color tint){
        var v=p.Ore!;
        if(p.Entrance||zoom<.54f)return;
        V top=Ledge(p);
        if(v.Remaining>0)batch.Draw(art.Glow,top,zoom*.61f,new Color(minerals[v.Grade],.43f*tint.A));
    }
    void AddMineBanners(Region m,Mine mine,int mouth,float size,bool low){
        if(mine.Flags.Count==0||zoom<.30f)return;
        var lip=world.Sites[mine.Mouth];var peak=world.Sites[mine.Site];
        V origin=new(peak.X,peak.Y);
        V approach=Flat(new V(lip.X,lip.Y)-origin);
        V outward=approach.Normalized();
        V across=new(-outward.Y,outward.X);
        // The quarried arch is in the rotated mountain frame. Its sill is
        // ~48 map units from the pivot, while the approach tile can be 45 or 64.
        bool profile=across.X==0;
        float reach=low?approach.Length():48*size;
        float shoulder=low?16:25*size;
        int near=across.Y!=0?Math.Sign(across.Y):-1;
        V Mount(int side,int row,bool narrow){
            // The dry approach cell is a diamond with a 32-unit half diagonal.
            // On axial approaches 53 - 19 leaves two units inside its edge.
            float depth=reach,width=shoulder;
            if(narrow){
                width=Math.Min(width,19);
                if(outward.X==0||profile)depth=Math.Max(depth,53);
            }
            // In profile the farther socket must project beyond the near one.
            if(profile)depth+=narrow?(side==near?0:6):(side==near?-2:5)*(low?.72f:size);
            return origin+Iso(outward*(depth+row*23)+across*(side*width));
        }
        bool Dry(V point){
            int cell=m.CellAt(point.X,point.Y);
            return m.OpenGround(cell)&&m.ClearPatch(mouth,cell);
        }
        // Reserve the pair even for the first claimant. This keeps both feet
        // aligned at a shore and the first pole fixed when a partner arrives.
        bool inset=!Dry(Mount(near,0,false))||!Dry(Mount(-near,0,false));
        for(int i=0;i<mine.Flags.Count;i++){
            int row=i/2,side=i%2==0?near:-near;
            bool left=profile?side==1:across.X*side<0;
            V point=Mount(side,row,row==0&&inset);
            if(row>0&&!Dry(point))point=Mount(side,row,true);
            if(!Dry(point))continue;
            scenery.Add(new(FlagFacing(left),Screen(point.X,point.Y),zoom*(low?.56f:.76f),.35f,
                Ore:mine,Entrance:true,FlagCourt:mine.Flags[i]));
        }
    }
    // The density overlay uses a fixed-size antialiased ellipse. Share its
    // geometry and batch visible marks instead of tessellating one arc per
    // inhabitant, including those beyond the edge of a close-up view.
    static readonly V[] traceRing=Enumerable.Range(0,37).Select(i=>{
        float angle=i*Mathf.Tau/36;
        return new V(Mathf.Cos(angle),Mathf.Sin(angle)*.5f);
    }).ToArray();
    static readonly Color traceTint=new("eb866561"),traceEdge=new(traceTint,0);
    void DrawTrace(V center){
        var a=traceRing[0];
        for(int i=1;i<traceRing.Length;i++){
            var b=traceRing[i];
            batch.SolidQuad(center+a*9,center+b*9,center+b*10,center+a*10,traceEdge,traceTint);
            batch.SolidQuad(center+a*10,center+b*10,center+b*12,center+a*12,traceTint);
            batch.SolidQuad(center+a*12,center+b*12,center+b*13,center+a*13,traceTint,traceEdge);
            a=b;
        }
    }
    // Ownership changes invalidate the outline, even a same-size exchange
    // or a relocation that replaces the entire deed in one tick. Camera
    // moves and league colours only change the transform and tint.
    sealed class TerritoryOutline {
        int width,height;
        Parcels? source;
        long revision;
        ArrayMesh? mesh;
        readonly List<V> points=[];
        readonly List<(V center,int start,int count)> blocks=[];
        public void Update(Region m,Parcels land){
            if(source==land&&revision==land.Revision&&width==m.Width&&height==m.Height)return;
            source=land;revision=land.Revision;width=m.Width;height=m.Height;
            mesh?.Dispose();mesh=null;points.Clear();blocks.Clear();
            // A short run of adjacent cells in one row has a tight bounding box.
            int row=-1,start=0,first=0;
            void Finish(){
                if(points.Count==start)return;
                var (x,y)=m.Point(first);
                blocks.Add((new V(x+240,y+120),start,points.Count-start));
                start=points.Count;
            }
            land.Boundary(m,(cell,sides)=>{
                if(cell/width!=row||cell-first>=16){
                    Finish();row=cell/width;first=cell;
                }
                var (x,y)=m.Point(cell);
                for(int side=0;side<4;side++){
                    if((sides&(1<<side))==0)continue;
                    points.Add(new V(x+(side is 0 or 3?-32:32),y));
                    points.Add(new V(x,y+(side is 0 or 2?-16:16)));
                }
            });
            Finish();
        }
        public ArrayMesh? Overview(){
            if(points.Count==0||mesh!=null)return mesh;
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=points.ToArray();
            mesh=new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines,arrays);
            return mesh;
        }
        public void Visible(V camera,float zoom,List<V> output){
            float halfW=722/zoom+272,halfH=452/zoom+136;
            var span=CollectionsMarshal.AsSpan(points);
            foreach(var block in blocks){
                if(Math.Abs(block.center.X-camera.X)>halfW||Math.Abs(block.center.Y-camera.Y)>halfH)continue;
                output.AddRange(span.Slice(block.start,block.count));
            }
        }
    }
    readonly ConditionalWeakTable<Sect,TerritoryOutline> outlines=new();
    readonly List<V> territoryLines=[];
    static readonly Color territoryGold=new("ffe196b0");
    // At map scale every regular court uses the same 2:1 diamond. Draw
    // the stroke and both translucent edges in one stream, preserving
    // per-court depth and tint. The axis intercepts of the offset lines
    // x +/- 2y = r are displaced by sqrt(5) per unit of normal distance.
    void CourtOutline(V center,float radius,Color tint){
        const float scale=2.236068f,width=1.35f;
        const float core=width*.25f*scale,edge=width*.5f*1.25f*scale;
        var fade=new Color(tint,0);
        void Band(float offset,float thickness,Color outer){
            V u=new(radius,0),v=new(0,radius*.5f);
            V x=new(offset,0),y=new(0,offset*.5f),dx=new(thickness,0),dy=new(0,thickness*.5f);
            V north=center-v-y,east=center+u+x,south=center+v+y,west=center-u-x;
            // Match the strip diagonal even when the inner edge of a
            // subpixel diamond crosses its centre.
            batch.SolidQuad(east,north,north-dy,east+dx,tint,outer);
            batch.SolidQuad(south,east,east+dx,south+dy,tint,outer);
            batch.SolidQuad(west,south,south+dy,west-dx,tint,outer);
            batch.SolidQuad(north,west,west-dx,north-dy,tint,outer);
        }
        Band(core,-2*core,tint);
        Band(core,edge,fade);
        Band(-core,-edge,fade);
    }
    void DrawTerritory(Region m,Sect s,bool grouped){
        var tint=showLeagues&&s.LeagueId!=0?LeagueColor(s.LeagueId):territoryGold;
        if(s.WildCourt&&s.SquareRadius>0){
            V center=CellScreen(m,world.Cell(s.Site));
            float half=(s.SquareRadius+.5f)*64*zoom;
            if(center.X+half<ViewLeft||center.X-half>ViewRight||center.Y+half/2<ViewTop||center.Y-half/2>ViewBottom)return;
            if(zoom<.26f&&!showLeagues)tint.A*=Math.Clamp(zoom*8,.24f,1f);
            if(grouped){CourtOutline(center,half,tint);return;}
            V u=new(half,0),v=new(0,half/2);
            DrawPolyline([center-v,center+u,center+v,center-u,center-v],tint,showLeagues?2.6f:1.35f,true);
            return;
        }
        if(grouped)batch.Flush();
        var outline=outlines.GetValue(s,static _=>new());
        outline.Update(m,s.Land);
        if(zoom<.26f){
            if(!showLeagues)tint.A*=Math.Clamp(zoom*8,.24f,1f);
            if(outline.Overview() is {} mesh)
                DrawMesh(mesh,null,new Transform2D(new V(zoom,0),new V(0,zoom),Screen(0,0)),tint);
            return;
        }
        territoryLines.Clear();
        outline.Visible(camera,zoom,territoryLines);
        if(territoryLines.Count==0)return;
        DrawSetTransform(Screen(0,0),0,new V(zoom,zoom));
        DrawMultiline(CollectionsMarshal.AsSpan(territoryLines),tint,(showLeagues?2.6f:1.6f)/zoom);
        DrawSetTransform(V.Zero);
    }
    readonly List<(V pos,double value)> qiLabels=[];
    void FieldIndicators(Region m){
        if(terrainBrush!=null)return;
        DrawMapHerbs(m);
        DrawMapProduce(m);
        if(showQi){
            int skip=Math.Max(1,(int)(.12f/zoom));
            batch.Begin(GetCanvasItem(),art.Atlas);
            qiLabels.Clear();
            for(int y=0;y<m.Height;y+=16*skip)for(int x=0;x<m.Width;x+=16*skip){
                int c=x+y*m.Width;var pos=CellScreen(m,c);
                float span=512*zoom*skip;
                if(pos.X<ViewLeft-span||pos.X>ViewRight+span||pos.Y>ViewBottom+16*zoom||pos.Y<ViewTop-span)continue;
                double q=m.Qi(c,world.Tick);
                var dx=new V(32,16)*(Math.Min(m.Width-x,16*skip)*zoom);var dy=new V(-32,16)*(Math.Min(m.Height-y,16*skip)*zoom);
                pos.Y-=16*zoom;
                batch.SolidQuad(pos,pos+dx,pos+dx+dy,pos+dy,q<1?new Color("803c4235"):new Color(.05f,.88f,.76f,(float)q*.045f));
                if(zoom>.21f)qiLabels.Add((pos+(dx+dy)/2,q));
            }
            batch.Flush();
            foreach(var (center,value) in qiLabels)T(center.X,center.Y,value.ToString("F2"),16,white,72,1);
        }
        foreach(var g in world.Gates)foreach(int k in new[]{g.A,g.B})if(world.Area[k]==current)
            GroundRing(CellScreen(m,world.Cell(k)),Math.Max(8,zoom*23),new Color("ffcae8"),2);
        bool grouped=zoom<.26f&&!showLeagues&&world.Sects.Count>=32;
        if(grouped)batch.Begin(GetCanvasItem(),art.Atlas);
        foreach(var s in world.Sects.Values)if(world.Area[s.Site]==current){
            DrawTerritory(m,s,grouped);
            if(s.Formation is not {Grade:>0})continue;
            if(grouped)batch.Flush();
            DrawArray(m,s);
        }
        if(grouped)batch.Flush();
        if(!density)return;
        batch.Begin(GetCanvasItem(),art.Atlas);
        foreach(var p in world.People){
            if(p.InRealm||p.InMine>=0||world.OnMap(p)!=current)continue;
            bool watching=WatchingInside(p)&&focusFoot.HasValue;
            var pos=watching?focusFoot!.Value:CellScreen(m,world.ActualCell(p));
            if(pos.X< -15||pos.X>1455||pos.Y< -10||pos.Y>910)continue;
            if(watching||world.IndoorAt(p)==null)DrawTrace(pos);
        }
        batch.Flush();
    }
    V MarketLabel(Fair fair){
        var row=world.CountersFor(fair);
        if(row.Count==0)return CellScreen(world.Maps[current],world.Cell(fair.Site))-new V(0,58*zoom);
        float x=(row.Min(c=>c.X)+row.Max(c=>c.X))*.5f;
        V above=Screen(x,row.Min(c=>c.Y))-new V(0,41*PersonSize+12);
        if(above.Y>=205)return above;
        return Screen(x,row.Max(c=>c.Y))+new V(0,20*PersonSize+21);
    }
    sealed class CaveTag {
        public required Action Select;
        public int Level;
        public string Owner="",Caption="";
    }
    readonly ConditionalWeakTable<Cave,CaveTag> caveTags=new();
    CaveTag LabelFor(Cave cave){
        var tag=caveTags.GetOrAdd(cave,static (c,ui)=>new CaveTag{Select=()=>ui.OpenField(1,c.Site)},this);
        string owner=cave.Empty?"无主":cave.Donated>=0?"宗产":world.Who(cave.Owner);
        if(tag.Level!=cave.Level||tag.Owner!=owner){
            tag.Owner=owner;tag.Level=cave.Level;
            tag.Caption=owner+" · "+cave.Level+"级洞府";
        }
        return tag;
    }
    // Label callbacks follow the identity of the displayed object. They never
    // keep a previous world alive after its last hit list is cleared.
    sealed class SectTag(Main ui,Sect sect){
        public readonly Action Compound=()=>ui.ShowCompound(sect);
        public readonly Action Construction=()=>ui.OpenSect(sect);
        public readonly Action League=()=>ui.OpenDynasty(sect.Id,3);
        public readonly Action Damage=()=>ui.OpenDynasty(sect.Id,5);
    }
    readonly ConditionalWeakTable<Sect,SectTag> sectTags=new();
    readonly ConditionalWeakTable<Fair,Action> fairTags=new();
    readonly ConditionalWeakTable<Mine,Action> mineTags=new();
    SectTag LabelFor(Sect sect)=>sectTags.GetOrAdd(sect,static (s,ui)=>new SectTag(ui,s),this);
    readonly Dictionary<string,float> fieldLabelWidths=[];
    void FieldLabels(Region m,List<Rect2> occupied){
        if(!labels&&!showResources&&!showLeagues)return;
        bool Overlaps(Rect2 box){
            foreach(var b in occupied)if(b.Intersects(box))return true;
            return false;
        }
        void Tag(int site,string label,float rise,Action action,Color color,V? anchor=null){
            var p=anchor??(CellScreen(m,world.Cell(site))-new V(0,Math.Max(14,rise*zoom)));
            if(p.X<ViewLeft||p.X>ViewRight||p.Y<110||p.Y>815)return;
            if(p.Y<227&&p.X<514)p.Y=227;
            else if(p.Y<191&&p.X<935)p.Y=192;
            if(!fieldLabelWidths.TryGetValue(label,out float w)){
                if(fieldLabelWidths.Count>=4096)fieldLabelWidths.Clear();
                fieldLabelWidths[label]=w=Measure(label,15)+15;
            }
            p.X=Math.Clamp(p.X,w/2+3,1437-w/2);
            var box=new Rect2(p.X-w/2,p.Y-17,w,25);
            for(int attempt=0;Overlaps(box);attempt++){
                if(attempt>=2||p.Y<218)return;
                p.Y-=29;box.Position-=new V(0,29);
            }
            occupied.Add(box);
            bool hot=Hit(p.X-w/2,p.Y-17,w,25,action);
            Fill(p.X-w/2,p.Y-17,w,25,hot?jade:new Color("122f38e8"));T(p.X,p.Y+2,label,15,color,w,1);
        }
        if(labels&&world.MeetAt(current) is {Site:>=0} venue){
            V label=CellScreen(m,world.Cell(venue.Site))-new V(0,170*zoom+15);
            if(label.Y>=(label.X<514?227:label.X<935?192:110))
                Tag(venue.Site,venue.Announced?"斗法大会 · 第"+venue.Number+"届":"斗法大会碑",0,OpenLocalMeet,gold,label);
        }
        if(World.SecretRealmsEnabled&&world.Realm is {} r&&world.Area[r.Site]==current)
            Tag(r.Site,RealmCaption(r),RealmRise(r),OpenRealm,RealmTint(r).Lightened(.5f));
        if(showLeagues)foreach(var s in world.Sects.Values){
            if(world.Area[s.Site]!=current)continue;
            if(world.LeagueOf(s) is {} league)Tag(s.Site,(s.Id==league.Head?"盟主 · ":"")+league.Name+"  "+s.Name,
                CourtLabelHeight(s)+12,LabelFor(s).League,LeagueColor(league.Id));
        }
        if(labels){
            if(zoom>=.85f)foreach(var s in world.Sects.Values){
                if(world.Area[s.Site]!=current)continue;
                foreach(var b in s.Buildings){
                    if(b.WarDamage==0)continue;
                    var t=world.Sites[s.Site];var (dx,dy)=b.Anchor;
                    var top=Screen(t.X+dx,t.Y+dy)-new V(0,art.Courts[s.Appearance].Halls[(int)b.Kind].Pivot.Y*HallScale(b.Kind)*zoom+4);
                    Tag(s.Site,(b.Kind==Hall.Main?"大殿":"库房")+"受损 "+b.WarDamage,0,LabelFor(s).Damage,new Color("ffa698"),top);
                }
            }
            if(zoom>=1.25f)foreach(var s in world.Sects.Values){
                if(world.Area[s.Site]!=current||s.SiteWork is not {} job)continue;
                var t=world.Sites[s.Site];var (dx,dy)=job.Plot.Anchor;
                var spr=art.Courts[s.Appearance].Site(job);
                var pos=Screen(t.X+dx,t.Y+dy)-new V(0,spr.Pivot.Y*HallScale(job.Plot.Kind)*zoom+23);
                Tag(s.Site,BuildStatus(s),0,LabelFor(s).Construction,new Color("f7d598"),pos);
            }
            foreach(var s in world.Sects.Values)if(world.Area[s.Site]==current&&(!showLeagues||s.LeagueId==0))
                Tag(s.Site,s.Name+(s.Declining?" · 衰败":""),CourtLabelHeight(s)+12,LabelFor(s).Compound,gold);
            foreach(var c in world.Caves.Values)if(world.Area[c.Site]==current){
                var tag=LabelFor(c);
                Tag(c.Site,tag.Caption,art.Retreats[c.Level-1].Pivot.Y*(.91f+c.Level*.075f)+11,tag.Select,white);
            }
            foreach(var f in world.Fairs)if(f.Open&&world.Area[f.Site]==current&&world.FairSite(f.Site))
                Tag(f.Site,"临时集市 · "+f.Stalls.Count+" 摊",0,
                    fairTags.GetOrAdd(f,static (fair,ui)=>()=>ui.OpenField(3,fair.Site),this),gold,MarketLabel(f));
        }
        if(showResources&&!MineIcons(m))foreach(var v in world.Mines.Values)if(world.Area[v.Site]==current)
            Tag(v.Site,v.Name,art.Mines[MineView(v,(int)((Mix(world.Cell(v.Site),m.Seed)>>13)%12))].Pivot.Y*1.06f+9,
                mineTags.GetOrAdd(v,static (mine,ui)=>()=>ui.OpenField(2,mine.Site),this),minerals[v.Grade].Lightened(.5f));
    }
}
