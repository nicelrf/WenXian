using Godot;
using WenXian.Sim;
using P=Godot.Vector3;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class FlightStage {
    // A MultiMesh groups equal meshes, not equal poses or headings. The
    // destination rectangles still enter the map in per-actor depth order.
    sealed class Instances {
        const int Stride=20;
        public readonly MultiMesh Mesh;
        public readonly MultiMeshInstance3D Node;
        public int Used,Last;
        int capacity,visible=-1;
        float[] buffer=Array.Empty<float>();
        public Instances(ArrayMesh shape,Material shader,SubViewport view){
            Mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                UseColors=true,UseCustomData=true,Mesh=shape,CustomAabb=new Aabb(new P(-3000,-3000,-100),new P(6000,6000,200))};
            Node=new MultiMeshInstance3D{Multimesh=Mesh,MaterialOverride=shader,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            view.AddChild(Node);
        }
        public void Add(Transform3D m,Vector4 key){
            int n=Stride*Used++;
            if(n==buffer.Length){
                // Uploads include unused capacity. Leave a modest margin
                // for changing crowds without doubling the submitted data.
                int slots=n/Stride;
                Array.Resize(ref buffer,(slots+Math.Max(4,slots/4))*Stride);
                // Keep the explicit white slot in Compatibility so the
                // packed instance colors and custom pose data stay intact.
                for(int i=n+12;i<buffer.Length;i+=Stride)buffer[i]=buffer[i+1]=buffer[i+2]=buffer[i+3]=1;
            }
            var x=m.Basis.X;var y=m.Basis.Y;var z=m.Basis.Z;
            buffer[n]=x.X;buffer[n+1]=y.X;buffer[n+2]=z.X;buffer[n+3]=m.Origin.X;
            buffer[n+4]=x.Y;buffer[n+5]=y.Y;buffer[n+6]=z.Y;buffer[n+7]=m.Origin.Y;
            buffer[n+8]=x.Z;buffer[n+9]=y.Z;buffer[n+10]=z.Z;buffer[n+11]=m.Origin.Z;
            buffer[n+16]=key.X;buffer[n+17]=key.Y;buffer[n+18]=key.Z;buffer[n+19]=key.W;
        }
        public void Hide(){
            if(visible!=0)Mesh.VisibleInstanceCount=visible=0;
        }
        public void Commit(){
            if(capacity!=buffer.Length/Stride){
                capacity=buffer.Length/Stride;
                Mesh.InstanceCount=capacity;
                visible=-1;
            }
            Mesh.Buffer=buffer;
            if(visible!=Used)Mesh.VisibleInstanceCount=visible=Used;
            Used=0;
        }
    }
    sealed class GroupPage {
        readonly int Width,Height,baseY;
        public readonly int Columns;
        public static int Grid(int density,int population=0)=>
            population is >0 and <=256?16:density<=6?64:density<=10?32:16;
        readonly Dictionary<(ArrayMesh,int),Instances> groups=[];
        readonly SubViewport view;
        readonly ViewportTexture picture;
        readonly Rid pictureRid;
        readonly int shift;
        readonly V cellUv,cellCenter,cellSize,cellOrigin;
        public readonly int Resolution,Pixels;
        public readonly bool Wide;
        public int Last;
        public GroupPage(Main owner,int resolution,bool wide=false,bool primer=false,int columns=0){
            Width=wide?144:56;Height=wide?112:72;baseY=wide?68:52;
            Resolution=resolution;Wide=wide;
            Columns=primer?1:columns>0?columns:wide?Math.Min(32,Grid(resolution)):Grid(resolution);
            Pixels=(Width*Columns*resolution/8)*(Height*Columns*resolution/8);
            // All page grids are powers of two, including the 1x1 warm-up.
            shift=System.Numerics.BitOperations.Log2((uint)Columns);
            cellUv=V.One/Columns;cellCenter=new V(Width/2,baseY);cellSize=new V(Width,Height);
            cellOrigin=cellCenter-cellSize*(Columns/2);
            view=new SubViewport{
                Size=new Vector2I(Width*Columns*resolution/8,Height*Columns*resolution/8),
                OwnWorld3D=true,TransparentBg=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
            };
            owner.AddChild(view);
            view.AddChild(new Camera3D{
                Projection=Camera3D.ProjectionType.Orthogonal,Size=Height*Columns,Position=new(0,0,160),
                Near=.1f,Far=320,Current=true
            });
            picture=view.GetTexture();
            pictureRid=picture.GetRid();
        }
        public long Rendered=>view.GetRenderInfo(Viewport.RenderInfoType.Visible,Viewport.RenderInfo.PrimitivesInFrame);
        public void Free(){picture.Dispose();view.QueueFree();}
        public MeshInstance3D Prime(ArrayMesh mesh,Transform3D at,Material shader){
            var node=new MeshInstance3D{Mesh=mesh,MaterialOverride=shader,Transform=at,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            view.AddChild(node);
            return node;
        }
        public P Cell(int cell,SpriteBatch batch,V foot,float size){
            var slot=new V(cell&(Columns-1),cell>>shift);
            var xy=slot*cellSize+cellOrigin;
            batch.GroundFigure(pictureRid,new Rect2(foot-cellCenter*size,cellSize*size),
                new Rect2(slot*cellUv,cellUv));
            return new(xy.X,-xy.Y,0);
        }
        public void Put(FlightModels meshes,ArrayMesh geometry,Transform3D transform,Vector4 key,ImageTexture? silk=null,
                        ArmedModels? arms=null,ArmedModels.Piece? steel=null,bool flight=false,bool social=false,int roadRig=-1,ImageTexture? seals=null){
            // One body mesh may use different palettes of bone matrices in a
            // mixed frame. Do not reuse a flight shader for a combatant.
            var id=(geometry,flight?1:arms!=null?2:social?3:roadRig>=0?4:seals!=null?5:0);
            // Compatibility MultiMesh stores custom data at half precision.
            // Global rows above 4096 lose up to three consecutive poses.
            // Each mesh has one rig, so its base belongs to the material.
            int offset=0;
            if(silk!=null&&arms==null&&!flight&&roadRig<0&&seals==null){
                int length=social?AirPose.SocialFrames:FlightModels.LandRig.Length;
                offset=(int)key.X/length*length;
                key.X-=offset;key.Y-=offset;
            }
            if(!groups.TryGetValue(id,out var group)){
                ShaderMaterial shader;
                if(steel!=null)shader=arms!.InstancedSteel();
                else if(silk==null)shader=meshes.Lacquer;
                else{
                    shader=arms!=null?arms.InstancedBody():flight||seals!=null?meshes.Material():
                        roadRig>=0?meshes.RoadMaterial(roadRig):meshes.LandMaterial(true,social);
                    if(seals!=null)shader.BindTexture(MapUniforms.Joints,seals);
                    if(offset!=0)shader.SetShaderParameter(MapUniforms.RigBase,(float)offset);
                    shader.BindTexture(MapUniforms.Silk,silk);
                    shader.SetShaderParameter(MapUniforms.Crowd,true);
                    shader.SetShaderParameter(MapUniforms.Water,-100f);
                }
                groups.Add(id,group=new Instances(geometry,shader,view));
            }
            group.Last=Last;group.Add(transform,key);
        }
        public void Commit(){
            foreach(var (mesh,group) in groups){
                if(group.Used>0)group.Commit();
                else if(Last-group.Last>45){group.Node.QueueFree();groups.Remove(mesh);}
                else group.Hide();
            }
            view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        }
    }
    readonly List<GroupPage> crowds=[],widePages=[];
    int wideCount;
    public long GroupPrimitives=>crowds.Sum(p=>p.Last==draw?p.Rendered:0L)+widePages.Sum(p=>p.Last==draw?p.Rendered:0L);
    void ResetGroups(){
        owner.ExpireWaitingPoses(draw);
        wideCount=0;
        TrimSparePages();
        Trim(crowds);Trim(widePages);
        void Trim(List<GroupPage> pages){
            while(pages.Count>0&&draw-pages[^1].Last>60){
                pages[^1].Free();pages.RemoveAt(pages.Count-1);
            }
        }
    }
    public void FinishGroups(){
        foreach(var group in crowds)if(group.Last==draw)group.Commit();
        foreach(var group in widePages)if(group.Last==draw)group.Commit();
    }
    // Keep ship, feet and carried weapons in the same depth cell. Wider
    // cells accommodate the full reach of an outstretched spear or bow.
    GroupPage Wide(SpriteBatch batch,V foot,float size,FlightModels.Figure body,out P center){
        int resolution=size<=.8f?4:size<=1.2f?6:10;
        const int cells=32*32;
        int idx=wideCount/cells;
        var group=GroupFor(widePages,idx,resolution,32,true);
        center=group.Cell(wideCount++%cells,batch,foot,size);
        CrowdCount++;Triangles+=body.Triangles;
        return group;
    }
    public void FlyInGroup(SpriteBatch batch,FlightModels.Figure body,int dye,bool devil,Wearable? gear,
                      Way way,int tint,V center,float size,Basis view,AirPose pose){
        var group=Wide(batch,center,size,body,out var pos);
        if(way!=Way.Escape)group.Put(meshes,meshes.Prop(way==Way.Boat?0:tint+1),new(view,pos),default);
        var transform=new Transform3D(view.Scaled(P.One*body.Unit),pos);
        int row=body.Rig*112;
        group.Put(meshes,body.Mesh,transform,new(row+pose.First,row+pose.Next,pose.Mix,devil?-1-dye:dye),
            body.Garment,flight:true);
        if(gear?.Info.Style==Armory.Gloves)WearGloves(gear,transform,body.Rig,pose,meshes.FlightHands,group);
        else if(gear!=null){
            var def=gear.Info;
            Attach(def,transform*meshes.Back(body,pose),group);
        }
    }
    public void InGroup(SpriteBatch batch,FlightModels.Figure model,int dye,bool devil,Wearable? gear,
                        V foot,float size,Basis view,AirPose pose,int population=0,Transform3D? blade=null,int tint=0,
                        RoadMotion road=default){
        int resolution=size<=.8f?5:population>1500?6:size<=1.2f?8:size<=2?10:20;
        GroupPage group;P origin;
        if(blade is {} sword){
            group=Wide(batch,foot,size,model,out origin);
            sword.Origin+=origin;
            group.Put(meshes,meshes.Prop(tint+1),sword,default);
        }else{
            int cols=GroupPage.Grid(resolution,population),cells=cols*cols;
            int idx=(CrowdCount-wideCount)/cells;
            group=GroupFor(crowds,idx,resolution,cols,false);
            origin=group.Cell((CrowdCount++-wideCount)%cells,batch,foot,size);
            Triangles+=model.Triangles;
        }
        var transform=new Transform3D(view.Scaled(P.One*model.Unit),origin+SeatOffset(model,view,pose));
        if(road.Amount>0){
            RoadBody(model,dye,gear,transform,pose,road,group);
            return;
        }
        group.Put(meshes,model.Mesh,transform,FlightModels.Key(model,pose,dye,devil),model.Garment,social:pose.IsSocial);
        int rig=model.Rig;
        if(gear?.Info.Style==Armory.Gloves)WearLandGloves(gear,transform,rig,pose,group);
        else if(gear!=null){
            var def=gear.Info;
            var spine=meshes.Ground.Socket(rig,pose,true);
            var mount=new Transform3D(spine.Basis.Scaled(P.One*meshes.Height(rig)),spine.Origin);
            Attach(def,transform*mount,group);
        }
    }
}
