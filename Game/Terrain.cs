using Godot;
using WenXian.Sim;
using System.Runtime.InteropServices;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    int current,browse,gateFrom=-1;
    bool showQi,showResources,density;

    Region? fieldRegion;
    Texture2DArray? fieldTexture;
    int fieldRoads;
    readonly HashSet<int> roadCells=new();
    Region? textured;
    void ReleaseMapField(){
        // The two materials hold their own native references to the field.
        if(fieldTexture!=null){
            surface.SetShaderParameter(MapUniforms.Field,default);
            mapWardrobe?.Material.SetShaderParameter(MapUniforms.Field,default);
            fieldTexture.Dispose();fieldTexture=null;
        }
        fieldRegion=textured=null;
    }
    void ReleaseMapScenery(){
        figureMask?.Clear();
        ReleaseMapField();
        ReleaseWildScenery();ReleaseGateScenery();
        liveWilds?.ReleasePages();liveWilds=null;
        wing?.ReleaseScenePages();
        agents.Clear();rendered.Clear();scenery.Clear();treeLight.Clear();
        Array.Clear(orderedAgents);ResetPaving();
    }
    void DiscardTerrain(){
        shownWorld=null;ReleaseMapScenery();DisposePaving();
    }
    int visibleChunks,drawnGates=-1;
    readonly int[] counts=new int[6];int[] locals=new int[70];
    static float Fit(Region m)=>Math.Min(.6f,1230f/(32*(m.Width+m.Height)));
    void SwitchMap(int id){
        ClearHeldDirections();controlPicker=0;
        if(world.IsGreatWild(id))EndPlacement();else EndStroke();
        current=id;compassOpen=false;following=0;camera=V.Zero;zoom=Fit(world.Maps[id]);
    }
    void Locate(int site){
        current=world.Area[site];following=0;
        var town=world.Sites[site];zoom=1.1f;camera=new(town.X+(selected!=0?TrackOffset/zoom:0),town.Y-15);
    }
    static ImageTexture TextureOf(Region m){
        // The flat editor still selects whole cells. Draw a lit and shaded
        // corner only where the preview is large enough to show the extra samples.
        int detail=m.Width<=690&&m.Height<=396?2:1;
        // Sample the actual map at preview resolution. Six choices should
        // not allocate six full-size RGBA images in graphics memory.
        int width=Math.Min(1380,m.Width),height=Math.Min(792,m.Height);
        byte[] bytes=new byte[4*width*height*detail*detail];
        for(int py=0;py<height;py++)for(int px=0;px<width;px++){
            int x=(2*px+1)*m.Width/(2*width),y=(2*py+1)*m.Height/(2*height);
            int k=x+y*m.Width;
            uint value=unchecked((uint)(k*15485863+m.Seed));value=(value^(value>>13))*2654435761u;
            int speck=(int)(value%13)-6;
            bool Near(int r){
                return x>=r&&m.Land(k-r)||x+r<m.Width&&m.Land(k+r)||m.Land(k-r*m.Width)||m.Land(k+r*m.Width);
            }
            bool shore=m.Cells[k]!=0&&(x>0&&m.Cells[k-1]==0||y>0&&m.Cells[k-m.Width]==0||x<m.Width-1&&m.Cells[k+1]==0||y<m.Height-1&&m.Cells[k+m.Width]==0);
            int rgb=m.Cells[k] switch{
                0=>Near(1)?0xb8e0bf:Near(2)?0x76bba8:Near(4)?0x519c99:Near(7)?0x408688:0x347780,
                4=>0xa4a68e,3=>0x718775,2=>shore?0x96b173:0x548961,
                _=>shore?0xd9c28a:0x97ba78
            };
            for(int v=0;v<detail;v++)for(int u=0;u<detail;u++){
                int j=4*((py*detail+v)*width*detail+px*detail+u);
                int light=detail==1?0:(1-u-v)*(m.Cells[k] switch{4=>10,3=>22,2=>14,0=>5,_=>7});
                int delta=light+speck;
                bytes[j]=(byte)((rgb>>16)+delta);bytes[j+1]=(byte)(((rgb>>8)&255)+delta);
                bytes[j+2]=(byte)((rgb&255)+delta);bytes[j+3]=255;
            }
        }
        using var image=Image.CreateFromData(width*detail,height*detail,false,Image.Format.Rgba8,bytes);
        return ImageTexture.CreateFromImage(image);
    }
    enum CoverKind:byte { None,Tree,Rock }
    readonly record struct Prop(PixelArt.Sprite Sprite,V Foot,float Scale,float Shadow,bool Light=false,int Site=-1,Building? House=null,Mine? Ore=null,bool Entrance=false,int Retreat=-1,int PeakType=-1,int Market=-1,bool Gate=false,DynastyMark? Mark=null,bool FixedNature=false,int TrunkCell=-1,int MountainGate=-1,int FlagCourt=-1,CoverKind Cover=CoverKind.None,sbyte MeetProp=0,int AssemblySite=-1){
        public bool Canopy=>Cover!=CoverKind.None;
    }
    readonly List<Prop> scenery=new(8000);
    readonly List<(V Foot,int Source)> propKeys=[];
    void AddProp(PixelArt.Sprite sprite,V foot,float scale,float shadow,bool light=false,int site=-1,
        Building? house=null,bool fixedNature=false,int trunk=-1,CoverKind cover=CoverKind.None){
        V corner=foot-sprite.Pivot*scale;
        if(!displayBounds.Intersects(new Rect2(corner,sprite.Size*scale)))return;
        scenery.Add(new(sprite,foot,scale,shadow,light,site,house,FixedNature:fixedNature,TrunkCell:trunk,Cover:cover));
    }
    void SortScenery(){
        // A prop holds several references and a whole sprite. Only sort its foot
        // and source index, then move each prop at most once in its permutation.
        var props=CollectionsMarshal.AsSpan(scenery);
        CollectionsMarshal.SetCount(propKeys,props.Length);
        var keys=CollectionsMarshal.AsSpan(propKeys);
        for(int i=0;i<keys.Length;i++)keys[i]=(props[i].Foot,i);
        keys.Sort(static (a,b)=>{
            int y=a.Foot.Y.CompareTo(b.Foot.Y);
            return y!=0?y:a.Foot.X.CompareTo(b.Foot.X);
        });
        for(int i=0;i<keys.Length;i++){
            if(keys[i].Source==i)continue;
            var saved=props[i];
            int j=i;
            while(keys[j].Source!=i){
                int from=keys[j].Source;
                props[j]=props[from];keys[j].Source=j;
                j=from;
            }
            props[j]=saved;keys[j].Source=j;
        }
    }
    readonly List<(PixelArt.Sprite Sprite,V Pos,float Scale,bool Water)> treeLight=[];
    V sceneryCamera;
    Rect2 sceneryBounds;
    float sceneryZoom;
    static uint Mix(int cell,int seed){
        uint h=unchecked((uint)(cell*15485863+seed));
        h=(h^(h>>16))*0x7feb352du;
        h=(h^(h>>15))*0x846ca68bu;
        return h^(h>>16);
    }
    int surveyedBridges=-1,drawnMineFlags=-1;
    bool surveyedShore;
    int SurveyRoadCells(Region m){
        roadCells.Clear();
        return m.Revision;
    }
    void Terrain(Region m){
        bool wantLife=lifeEnabled&&terrainBrush==null&&!Arena&&agents.Count<1200&&zoom>=.28f;
        // Roads to piers affect the near forest, paving and shore sprites,
        // none of which are submitted on an overview. Survey on zoom-in.
        bool shore=zoom>=.075f;
        bool geography=surveyedBridges!=m.Bridges.Count||drawnRevision!=world.ConstructionRevision||textured!=m||brushDirty||shore&&!surveyedShore;
        int stamp=SceneryStamp(m);
        if(world.MeetAt(current) is {Site:>=0} meet){
            stamp=HashCode.Combine(stamp,meet.Site,meet.Announced);
            if(meet.Announced)foreach(var e in meet.Entries)if(!e.Out)stamp=HashCode.Combine(stamp,e.Person,e.Sect);
        }
        foreach(var sect in world.Sects.Values)if(sect.SiteWork is {} job&&world.Area[sect.Site]==current)
            stamp=HashCode.Combine(stamp,sect.Site,job.Stage);
        bool rebuild=geography||stamp!=fieldRevision||camera!=sceneryCamera||sceneryBounds!=displayBounds||zoom!=sceneryZoom||drawnGates!=world.Gates.Count||
            drawnMineFlags!=world.MineFlagRevision||lifeVisible!=wantLife;
        floor.Visible=true;
        visibleChunks=1; // One quad for the visible ground, regardless of world dimensions.
        {
            EnsureWardrobe();
            if(geography){
                bool mountain=world.IsGreatWild(current)&&terrainBrush==null&&!Arena;
                surface.SetShaderParameter("great_wild",mountain);
                mapWardrobe!.Material.SetShaderParameter("great_wild",mountain);
                int footprint=SurveyRoadCells(m);
                clearedYards.Clear();
                surveyedBridges=m.Bridges.Count;surveyedShore=shore;
                if(shore)LocateLandings(m);else landings.Clear();
                // Access paths and bridges do not change the terrain texture.
                foreach(var pier in landings)foreach(int k in pier.Path)roadCells.Add(k);
                if(terrainBrush!=null&&fieldRegion==world.Maps[current])fieldRegion=m;
                if(fieldRegion!=m||fieldRoads!=footprint){
                    ReleaseMapField();
                    using var image=PrepareField(CaptureField(m));
                    fieldTexture=UploadField(image);fieldRegion=m;
                }
                else if(brushDirty)UpdateFieldPages(m,pendingPages);
                if(brushDirty){editedPages.UnionWith(pendingPages);pendingPages.Clear();}
                fieldRoads=footprint;
                brushDirty=false;rebuild=true;
                using Variant field=fieldTexture!;
                var dim=new V(m.Width+2*FieldPadding,m.Height+2*FieldPadding);
                surface.SetShaderParameter(MapUniforms.Field,field);
                mapWardrobe!.Material.SetShaderParameter(MapUniforms.Field,field);
                surface.SetShaderParameter("field_dim",dim);
                mapWardrobe.Material.SetShaderParameter("field_dim",dim);

            }
            if(rebuild){
                surface.SetShaderParameter(MapUniforms.Eye,camera);
                surface.SetShaderParameter(MapUniforms.Scale,zoom);
                mapWardrobe!.Material.SetShaderParameter(MapUniforms.Eye,camera);
                mapWardrobe.Material.SetShaderParameter(MapUniforms.Scale,zoom);
            }
        }
        if(!rebuild)return;
        BeginLifeSites(m,wantLife);
        fieldRevision=stamp;
        clearedYards.Clear();

        visibleSprings=0;
        scenery.Clear();treeLight.Clear();textured=m;sceneryCamera=camera;sceneryZoom=zoom;
        sceneryBounds=displayBounds;
        drawnRevision=world.ConstructionRevision;drawnGates=world.Gates.Count;
        drawnMineFlags=world.MineFlagRevision;
        ResetPaving();gardenBase.Clear();passages.Clear();
        meetClearing=null;
        if(world.MeetAt(current) is {Site:>=0} meetSite){
            var stage=world.Sites[meetSite.Site];
            meetClearing=new V(stage.X,stage.Y);
            meetSpan=meetSite.Announced?meetSite.OuterRadius+55:202;
            if(world.Maps[current].MeetReserve is {} ground)clearedYards.UnionWith(ground);
        }
        foreach(var f in world.Funds)if(f.Assembly is {Open:true} a&&world.Area[a.Site]==current){
            int cell=world.Cell(a.Site);
            for(int dx=-3;dx<=3;dx++)for(int dy=-3;dy<=3;dy++){
                int x=cell%m.Width+dx,y=cell/m.Width+dy;
                if((uint)x<m.Width&&(uint)y<m.Height&&Math.Abs(dx-dy)<=3&&dx+dy is >=-4 and <=2)
                    clearedYards.Add(y*m.Width+x);
            }
        }
        PaveRoads(m);
        foreach(var s in world.Sects.Values)if(world.Area[s.Site]==current)Compound(m,s);
        FieldProps(m);
        GatherGateFeet();
        DrawLandings(m);
        if(zoom>=.075f)Foliage(m);
        AddMountainGateProps();
        AddMeetProps();
        AddFoundingProps();
        SortScenery();
    }
    void GroundRing(V v,float radius,Color color,float width)=>GroundRing(DrawingCanvas,v,radius,color,width);
    static void GroundRing(CanvasItem canvas,V v,float radius,Color color,float width){
        canvas.DrawSetTransform(v,0,new V(1,.5f));
        canvas.DrawArc(V.Zero,radius,0,Mathf.Tau,36,color,width,true);
        canvas.DrawSetTransformMatrix(Transform2D.Identity);
    }
    void Indicators(Region m)=>FieldIndicators(m);
    void Plant(int k,V p,float size,int trunk=-1){
        if(lifeVisible&&zoom>=.55f)LifePlant(k,p,size);
        bool peak=k>=art.Trees.Length,far=size<.57f;
        int index=peak?k-art.Trees.Length:k;
        var sprite=peak?far?art.FarPeaks[index]:art.Peaks[index]:far?art.FarTrees[index]:art.Trees[index];
        if(!peak&&!far&&zoom>.69f&&textured is {} m&&p.Y<ViewBottom+sprite.Pivot.Y*size*.36f&&p.Y+sprite.Pivot.Y*size>ViewTop){
            var point=camera+(p-screenMiddle)/zoom;
            int cell=m.CellAt(point.X,point.Y);
            if(cell>=0)treeLight.Add((art.TreeFrame(sprite),p,size,WaterAhead(m,cell)));
        }
        float shadow=peak?far?.47f:1.48f:far?.2f:k>=6?.73f:.59f;
        AddProp(sprite,p,far?size*3:size,shadow,fixedNature:trunk>=0||world.Wild&&peak,trunk:trunk,cover:peak?CoverKind.Rock:CoverKind.Tree);
    }
    // Limit reflection draws to trees close to water in front of the trunk.
    static bool WaterAhead(Region m,int cell){
        int x=cell%m.Width,y=cell/m.Width;
        for(int j=-1;j<=3;j++)for(int i=-1;i<=3;i++){
            if(i+j<0||Math.Abs(i-j)>2)continue;
            if(x+i<0||x+i>=m.Width||y+j<0||y+j>=m.Height||m.Cells[cell+j*m.Width+i]==0)return true;
        }
        return false;
    }
    // Each grove draws from a small family of separately modelled trees.
    // A second, finer sample breaks up straight boundaries between stands.
    static readonly int[][] Groves=TreeLayout.Groves;
    static int TreeAt(int x,int y,int seed,uint h,bool shore)=>TreeLayout.Species(x,y,seed,h,shore);
    bool OverRoad(Region m,int x,int y,float height){
        for(int dy=16;dy<=height;dy+=16){
            int dx=dy%32;
            if(roadCells.Contains(m.CellAt(x-2*dx,y-dy))||dx!=0&&roadCells.Contains(m.CellAt(x+2*dx,y-dy)))return true;
        }
        return false;
    }
    // Low stones and sedges sit on dry ground, slightly back from each
    // exposed edge. Keep their roots clear of paths, foundations and bridges.
    void BankPlants(Region m,int cell,int tile){
        if(zoom<.58f||tile==3||clearedYards.Contains(cell)||roadCells.Contains(cell)||
            m.OccupiedPlots.Contains(cell)||m.Steps.Contains(cell))return;
        var center=CellScreen(m,cell);
        if(center.X<ViewLeft-95*zoom||center.X>ViewRight+95*zoom||center.Y<ViewTop-22*zoom||center.Y>ViewBottom+30*zoom)return;
        bool edge=false;
        for(int side=0;side<4;side++){
            int other=m.Adjacent(cell,side);
            if(other<0||m.Cells[other]!=0||m.Bridges.Contains(other))continue;
            edge=true;
            uint h=Mix(cell,m.Seed+4711*(side+1));
            if(h%7>=4||SpringAt(m,cell))continue;
            var toward=CellScreen(m,other)-center;
            var along=new V(-2*toward.Y,.5f*toward.X);
            var at=center+toward*(.168f+.009f*((h>>8)%13))+along*((int)(h>>16&31)-15)*.009f;
            int n=(int)((h>>23)%8);
            var size=.61f+.058f*((h>>4)%9);
            // A point or narrow spit has little soil at the corners. Stay
            // closer to the centre there and don't plant an outer clump.
            int flank=m.Adjacent(cell,side^2),otherFlank=m.Adjacent(cell,side^3);
            bool narrow=!m.Land(flank)||!m.Land(otherFlank);
            if(narrow){at=at.Lerp(center,.34f);size*=.8f;}
            gardenBase.Add((art.Margins[n],at,size));
            if(!narrow&&h%5==1)
                gardenBase.Add((art.Margins[(n+3)%8],at+along*.19f-toward*.07f,.53f+.055f*((h>>20)%7)));
        }
        if(tile==2&&!edge){
            uint h=Mix(cell,m.Seed+57);
            if(h%4==0)gardenBase.Add((art.Grass[(h>>7)%18],center+new V((int)(h>>14&15)-8,(int)(h>>22&7)-4)*zoom,.68f+.05f*((h>>11)%9)));
        }
    }
    const float CascadeScale=1.23f;
    const int CascadeOffset=13;
    bool VisibleCascadeAt(Region m,int cell){
        if(!SpringAt(m,cell))return false;
        var pt=m.Point(cell);
        return !OverMountainGate(pt.X,pt.Y+CascadeOffset,art.Cascade.Pivot.Y*CascadeScale)&&
               !OverMeetRidge(pt.X,pt.Y+CascadeOffset,art.Cascade.Pivot.Y*CascadeScale);
    }
    void Foliage(Region m){
        // Traverse projected rows (x+y), clipping columns (x-y) to the view.
        // The same cell keeps its root and scale as the camera zooms.
        int padding=126;
        var trees=world.Trees(current);
        float halfHeight=displayBounds.Size.Y*.5f;
        int first=Math.Max(0,(int)((camera.Y-halfHeight/zoom)/16+(m.Width+m.Height-2)*.5f)-3);
        int last=Math.Min(m.Width+m.Height-2,(int)((camera.Y+halfHeight/zoom+240)/16+(m.Width+m.Height-2)*.5f)+2);
        float center=camera.X/32+(m.Width-m.Height)*.5f,half=(displayBounds.Size.X*.5f/zoom+padding)/32;
        for(int row=first;row<=last;row++){
            int left=Math.Max(Math.Max(0,row-m.Height+1),(int)((row+center-half)*.5f));
            int right=Math.Min(Math.Min(m.Width-1,row),(int)Math.Ceiling((row+center+half)*.5f));
            for(int x=left;x<=right;x++){
                int cell=x+(row-x)*m.Width,tile=m.Cells[cell];
                if(tile==0){
                    if(lifeVisible&&zoom>=.78f)LifeBank(m,cell,x);
                    continue;
                }
                if(zoom>=.58f)BankPlants(m,cell,tile);
                // Physical trees are sampled before visual detail or LOD
                // filters. No zoom level may invent or erase a colliding trunk.
                if(trees!=null&&trees.TryGet(cell,out var tree)){
                    var foot=Screen(tree.X,tree.Y);
                    Plant(tree.Species,foot,zoom*GateTreeScale(tree),cell);
                    if(!tree.Garden&&zoom>.46f){
                        uint seed=Mix(cell,m.Seed);
                        if(seed%3==0)gardenBase.Add((art.Grass[(seed>>18)%18],foot+new V(-4,2)*zoom,1));
                    }
                    continue;
                }
                // At this scale all visible woodland has already been emitted
                // by TreeLayout. Only rock faces still need the shoreline tests.
                if(trees!=null&&zoom<.41f&&tile!=3)continue;
                if(clearedYards.Contains(cell)||tile==(byte)Ground.Valley)continue;
                uint h=Mix(cell,m.Seed);
                if(roadCells.Contains(cell)||tile==1&&zoom<.41f)continue;
                if(lifeVisible&&m.Wild&&zoom>=.82f&&auraSites.Accept(h))auraSites.Keep(CellScreen(m,cell),h,cell);
                if(zoom<.25f&&(h>>16)%3!=1||zoom<.13f&&(h>>23)%3!=1)continue;
                int rowWidth=m.Width;
                int water=x>0&&m.Cells[cell-1]==0?cell-1:x<rowWidth-1&&m.Cells[cell+1]==0?cell+1:
                    cell>=rowWidth&&m.Cells[cell-rowWidth]==0?cell-rowWidth:
                    cell+rowWidth<m.Cells.Length&&m.Cells[cell+rowWidth]==0?cell+rowWidth:-1;
                bool shore=water>=0;
                var pt=m.Point(cell);
                var v=Screen(pt.X+(int)(h>>7&15)-7,pt.Y+(int)(h>>16&7)-3);
                bool spring=zoom>=.46f&&shore&&VisibleCascadeAt(m,cell);
                if(!spring&&tile==1&&h%17!=0){
                    if(!shore&&h%5!=0)continue;
                    if(shore&&h%8==0){
                        // This is walkable shore, so the stones belong to
                        // the ground dressing, like gravel and the bank lip.
                        gardenBase.Add((art.ShoreRocks[(h>>10)%8],v.Lerp(CellScreen(m,water),.26f),.26f+.025f*(h%5)));
                    }
                    else if(shore&&h%4!=1){
                        int n=(int)((h>>13)%6);
                        if(n is 1 or 4){
                            v=v.Lerp(CellScreen(m,water),.74f);
                            gardenBase.Add((art.Banks[n],v,.78f+.07f*(h%6)));
                        }else AddProp(art.Banks[n],v,zoom*(.8f+.055f*(h%6)),.21f);
                    }else if(v.X>=ViewLeft-80&&v.X<ViewRight+80&&v.Y>=ViewTop-50&&v.Y<ViewBottom+50){
                        int tuft=(int)((h>>12)%18);
                        gardenBase.Add((art.Grass[tuft],v,.86f+.08f*(h%7)));
                        if(lifeVisible&&tuft is 3 or 4 or 7 or 9 or 12 or 16)flowers.Keep(v,h);
                    }
                    continue;
                }
                if(!spring&&(tile==3&&h%7>1||tile==2&&h%100>=(shore?40:56))){
                    if(zoom<.25f||x>0&&m.Cells[cell-1]==tile||x<rowWidth-1&&m.Cells[cell+1]==tile||
                       cell>=rowWidth&&m.Cells[cell-rowWidth]==tile||cell+rowWidth<m.Cells.Length&&m.Cells[cell+rowWidth]==tile)continue;
                }
                if(spring){
                    bool next=false;
                    for(int dx=1;dx<=2&&x>=dx&&cell+dx*(rowWidth-1)<m.Cells.Length;dx++){
                        int neighbor=cell+dx*(rowWidth-1);
                        if(VisibleCascadeAt(m,neighbor)){next=true;break;}
                    }
                    if(!next){
                        int before=scenery.Count;
                        AddProp(art.Cascade,Screen(pt.X,pt.Y+CascadeOffset),zoom*CascadeScale,1,cover:CoverKind.Rock);
                        if(scenery.Count>before){
                            visibleSprings++;
                            if(lifeVisible)fallsSites.Keep(scenery[^1].Foot,h);
                        }
                        continue;
                    }
                }
                if(spring&&tile==1)continue;
                if(tile==3){
                    // Less regular ridge spacing. Avoid stacking a full peak
                    // on top of the last rock face on a narrow strip of land.
                    if(x>=1&&cell+rowWidth-1<m.Cells.Length&&m.Cells[cell+rowWidth-1]==3&&
                       Mix(cell+rowWidth-1,m.Seed)%7<=1&&(h&3)!=0)continue;
                    int k=(int)((h>>13)%art.Peaks.Length);
                    float height=.92f+.057f*((h>>3)%7);
                    // Preserve road visibility. Use a low rock outcrop where a
                    // foreground ridge would mask the footpath on the far bank.
                    float top=art.Peaks[k].Pivot.Y*height;
                    if(roadCells.Count>0&&OverRoad(m,pt.X,pt.Y,top)||OverMountainGate(pt.X,pt.Y,top)||OverMeetRidge(pt.X,pt.Y,top)){
                        if(zoom>=.32f)AddProp(art.ShoreRocks[k%8],v,zoom*1.36f,.54f);
                    }else Plant(art.Trees.Length+k,v,zoom*height);
                }else if(trees==null){
                    int k=TreeAt(x,row-x,m.Seed,h,shore);
                    float size=zoom*(.84f+.063f*((h>>4)%7));
                    if(roadCells.Count>0&&OverRoad(m,pt.X,pt.Y,art.Trees[k].Pivot.Y*size/zoom)){
                        if(zoom>.46f)gardenBase.Add((art.Grass[(h>>18)%18],v,1));
                        continue;
                    }
                    Plant(k,v,size);
                    if(zoom>.46f&&h%3==0)gardenBase.Add((art.Grass[(h>>18)%18],v+new V(-4,2)*zoom,1));
                }
            }
        }
    }
}
