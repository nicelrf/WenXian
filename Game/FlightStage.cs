using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

// Each cell has one shared depth buffer for the hull, railing, pilots, gear
// and riders. A page is only redrawn if a visible flight uses it this frame.
internal sealed partial class FlightStage(Main owner) : IDisposable {
    const int W=160,H=128,Waterline=79;
    sealed class Page {
        public readonly int Cols,Grid;
        public readonly float Density;
        public readonly SubViewport View;
        public readonly ViewportTexture Picture;
        readonly List<MeshInstance3D> nodes=new();
        int used;
        public int LastFrame;
        public Page(Main owner,int cols,int grid){
            Cols=cols;Grid=grid;Density=8f/cols;
            View=new SubViewport{
                Size=new Vector2I(W*grid*8/cols,H*grid*8/cols),OwnWorld3D=true,TransparentBg=true,
                RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled,
                Msaa3D=cols<=4?Viewport.Msaa.Msaa2X:Viewport.Msaa.Disabled
            };
            // Resolve the 3D pages before the optional 2D silhouette pass.
            owner.AddChild(View);
            View.AddChild(new Camera3D{
                Projection=Camera3D.ProjectionType.Orthogonal,Size=H*grid,Position=new(0,0,160),
                Near=.1f,Far=320,Current=true
            });
            Picture=View.GetTexture();
        }
        public void Start(){
            for(int i=0;i<used;i++)nodes[i].Visible=false;
            used=0;View.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        }
        public MeshInstance3D Place(ArrayMesh mesh,Transform3D at){
            if(used==nodes.Count){
                var added=new MeshInstance3D{CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
                nodes.Add(added);View.AddChild(added);
            }
            var node=nodes[used++];
            node.Mesh=mesh;node.Transform=at;node.Visible=true;
            return node;
        }
        public void Free(){Picture.Dispose();View.QueueFree();}
    }
    readonly List<Page> pages=new();
    readonly FlightModels meshes=new();
    internal bool MayPrepare{get;private set;}
    internal bool PrepareOne(Attire look,int stage,int lod){
        if(meshes.HasBody(look,stage,lod))return false;
        meshes.Body(look,stage,lod);
        return true;
    }
    // Prepare the rig textures and the common adult outfits before the first
    // zoom or duel. A single offscreen cell also compiles the GPU instancing
    // variant before an 80th visible character first enters the frame.
    internal void PreloadMapActors(){
        _=meshes.Ground;
        var sample=meshes.Body(new Attire('S',1,0,'B'),2,2);
        warmPage=new GroupPage(owner,8,primer:true);
        var test=new Transform3D(Basis.Identity.Scaled(P.One*sample.Unit),new P(0,-16,0));
        warmPage.Put(meshes,sample.Mesh,test,FlightModels.Key(sample,AirPose.Gait(2,false,1,0),0,false),sample.Garment);
        warmPage.Put(meshes,sample.Mesh,test,FlightModels.Key(sample,AirPose.Social(SocialPose.Salute),0,false),
            sample.Garment,social:true);
        WarmRoadActors(sample,test);
        // A new month can put the first craftspeople on screen. The detail
        // shader is a different GPU variant from the instanced crowd. Use
        // the same throwaway cell for both, without opening a map page.
        var skin=meshes.LandMaterial(false);
        skin.BindTexture(MapUniforms.Silk,sample.Garment);
        skin.SetShaderParameter(MapUniforms.Pose,FlightModels.Key(sample,AirPose.Gait(2,false,1,0),0,false));
        warmPage.Prime(sample.Mesh,test,skin);
        var prop=meshes.Ground.Props[0];
        warmPage.Prime(prop,test,meshes.Lacquer);
        warmPage.Put(meshes,prop,test,Vector4.Zero);
        heldModels??=new ArmedModels();
        var arrow=heldModels.Arrow;
        var metal=warmPage.Prime(arrow.Mesh,test,meshes.Lacquer);
        heldModels.Equip(metal,arrow,0,0);
        warmPage.Put(meshes,arrow.Mesh,test,ArmedModels.ShapeKey(arrow,0,0),arms:heldModels,steel:arrow);
        warmPage.Commit();
        foreach(char body in "BDCP")
        for(int i=1;i<=4;i++){
            var look=new Attire('S',i,0,body);
            meshes.Body(look,2);
            meshes.Body(look,2,2);
        }
    }
    GroupPage? warmPage;
    int current=-1,cell,people,draw;
    Page page=null!;
    P origin;
    Rect2 source,destination;
    public void Reset(){
        PackDraws=PackSubmissions=Attachments=0;
        MayPrepare=meshes.LoadedThisFrame==0;
        if(warmPage!=null&&draw>=3){warmPage.Free();warmPage=null;}
        draw++;current=-1;cell=0;DetailCount=CrowdCount=0;Triangles=0;meshes.Trim();ResetGroups();
        while(pages.Count>0&&draw-pages[^1].LastFrame>120){
            pages[^1].Free();
            pages.RemoveAt(pages.Count-1);
        }
    }
    public void ReleaseScenePages(){
        foreach(var page in pages)page.Free();
        foreach(var page in spareDetail)page.Free();
        foreach(var page in crowds)page.Free();
        foreach(var page in widePages)page.Free();
        foreach(var page in spareGroups)page.Free();
        pages.Clear();spareDetail.Clear();crowds.Clear();widePages.Clear();spareGroups.Clear();
        parkedPixels=0;page=null!;current=-1;cell=wideCount=0;
        DetailCount=CrowdCount=0;Triangles=0;
    }
    public static Basis Camera(float yaw){
        float c=-MathF.Cos(yaw),s=-MathF.Sin(yaw);
        const float sin=.4f,cos=.91651514f;
        return new(new(c,-s*sin,s*cos),new(s,c*sin,-c*cos),new(0,cos,sin));
    }
    public static V Project(P p)=>new(p.X,-p.Y);
    public void Begin(V center,float size,bool inspect=false,int actorCount=0){
        if(current<0||cell==page.Grid*page.Grid||(size>5||inspect)&&current<2&&page.Cols>1){
            current++;cell=0;
            int cols=inspect||size>5&&current<3?1:current>=20?32:current>=14?16:
                size>=3.2f?2:size>=1.5f?4:8;
            // The same pixels per actor and depth samples fit in a smaller
            // target when only one or two people need the detail pass.
            int grid=actorCount switch{1=>1,2 or 3 or 4=>Math.Min(cols,2),_=>cols};
            page=DetailFor(current,cols,grid);page.LastFrame=draw;page.Start();
        }
        int x=cell%page.Grid*W,y=cell/page.Grid*H;
        origin=new P(x+W/2-W*page.Grid/2,H*page.Grid/2-y-Waterline,0);
        destination=new Rect2(center-new V(W/2,Waterline)*size,new V(W,H)*size);
        source=new Rect2(new V(x,y)*page.Density,new V(W,H)*page.Density);
        people=0;cell++;
    }
    public void Vessel(Way mode,int tint,Basis view,float scale,P anchor=default){
        if(mode==Way.Escape)return;
        var hull=meshes.Prop(mode==Way.Boat?0:tint+1);
        var node=page.Place(hull,new(view.Scaled(P.One*scale),origin+anchor));
        node.MaterialOverride=meshes.Lacquer;
    }
    public FlightModels.Figure Model(Attire look,int stage,int lod=0)=>meshes.Body(look,stage,lod);
    public P Palm(FlightModels.Figure body,AirPose pose)=>meshes.Palm(body,pose);
    void WearGloves(Wearable gear,Transform3D body,int rig,AirPose pose,FlightModels.Hands hands,GroupPage? group=null){
        if(rig<8)return;
        for(int side=0;side<2;side++){
            var at=body*hands.At(rig,pose,side);
            Attach(gear.Info,at,group);
        }
    }
    public void Person(FlightModels.Figure body,int dye,bool devil,Wearable? item,Basis view,P anchor,AirPose pose,float water=-100){
        var transform=new Transform3D(view.Scaled(P.One*body.Unit),origin+anchor);
        var node=page.Place(body.Mesh,transform);
        if(node.MaterialOverride is not ShaderMaterial mat||mat.Shader!=meshes.Skin){
            mat=meshes.Material();node.MaterialOverride=mat;
        }
        mat.BindTexture(MapUniforms.Joints,meshes.FlightJoints);
        mat.SetShaderParameter(MapUniforms.GroundPose,false);
        FlightModels.Dress(mat,body,pose,dye,devil,water);
        if(item?.Info.Style==Armory.Gloves)WearGloves(item,transform,body.Rig,pose,meshes.FlightHands);
        else if(item!=null){
            Attach(item.Info,transform*meshes.Back(body,pose));
        }
        people++;DetailCount++;Triangles+=body.Triangles;
    }
    public void Submit(SpriteBatch batch){
        batch.SubmitFlight(batch.Stride==V.Zero?people:people-1);
        if(batch.Stride==V.Zero)owner.DrawingCanvas.DrawTextureRectRegion(page.Picture,destination,source);
        else{
            var dims=page.Picture.GetSize();
            batch.GroundFigure(page.Picture.GetRid(),destination,new Rect2(source.Position/dims,source.Size/dims));
            batch.Flush();
        }
    }
    public void Dispose(){wolfKing?.Dispose();manuals?.Dispose();relics?.Dispose();stomp?.Joints.Dispose();spells?.Joints.Dispose();heldModels?.Dispose();meshes.Dispose();}
}

public partial class Main {
    FlightStage? wing;
    FlightStage Sky=>wing??=new FlightStage(this);
}
