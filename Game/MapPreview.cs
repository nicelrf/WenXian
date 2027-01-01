using Godot;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Snapshot only the view data needed for free camera motion. Until the
    // timeline yields, no actor, map, collision index or UI action is queried.
    bool freeCamera,profileOnMap,previewMoved;
    float previewMinZoom,previewHalf;
    void CaptureMapView(){
        freeCamera=view==Page.Game&&!Arena&&!placing&&!stroking&&!GuidingDodge&&
            world.PossessedId==0&&!EditingStones&&terrainBrush==null;
        if(!freeCamera)return;
        var m=world.Maps[current];
        if(animateOverview&&!Inspecting){shownTick=world.Tick;shownPhase=phase;}
        profileOnMap=Inspecting;
        previewMinZoom=Fit(m)*.84f;
        previewHalf=(m.Width+m.Height)*16;
    }
    void ResetMapPreview(){
        freeCamera=false;
        if(!previewMoved)return;
        previewMoved=false;
        mapLayer.Transform=Transform2D.Identity;
        herbs.Transform(Transform2D.Identity);
        surface.SetShaderParameter(MapUniforms.Eye,shownCamera);
        surface.SetShaderParameter(MapUniforms.Scale,shownZoom);
    }
    void LimitCamera(float half){
        V bounds=new(half+240/zoom,half/2+100/zoom);
        camera=camera.Clamp(-bounds,bounds);
    }
    void ZoomMap(int sign,float minimum){
        following=0;
        var under=(pointer-LayoutCenter)/zoom;
        zoom=Math.Clamp(zoom*(sign>0?.78f:1.28205f),minimum,4f);
        camera+=under-(pointer-LayoutCenter)/zoom;
    }
    void PresentCamera(){
        LimitCamera(previewHalf);
        // Always transform from the last complete map, never accumulate
        // rounding errors by moving the preceding preview another step.
        float scale=zoom/shownZoom;
        var transform=new Transform2D(0,V.One*scale,0,LayoutCenter*(1-scale)+(shownCamera-camera)*zoom);
        mapLayer.Transform=transform;
        herbs.Transform(transform);
        surface.SetShaderParameter(MapUniforms.Eye,camera);
        surface.SetShaderParameter(MapUniforms.Scale,zoom);
        previewMoved=true;
    }
    bool CanPreview=>freeCamera&&view==Page.Game&&advanceJob!=null&&timelineInput.Count==0&&
        !MapBusy&&current==shownMap&&mapSubmitted;
    bool PreviewCameraInput(InputEvent ev){
        if(!CanPreview)return false;
        if(ev is InputEventKey {Keycode:Key.W or Key.A or Key.S or Key.D})return true;
        if(ev is InputEventMouseMotion motion&&panning){
            pointer=motion.Position-Position;
            if(inspectOnRelease&&(motion.ButtonMask&MouseButtonMask.Left)!=0&&
               pointer.DistanceSquaredTo(inspectPress)<=25)return true;
            inspectOnRelease=false;
            following=0;camera-=(pointer-prev)/zoom;prev=pointer;
            PresentCamera();return true;
        }
        if(ev is not InputEventMouseButton b)return false;
        V at=b.Position-Position;
        if(!b.Pressed){
            if(!panning||b.ButtonIndex is not (MouseButton.Middle or MouseButton.Left))return false;
            // A short click may select a person or building. It must wait for
            // the simulation owner, in the same queue as keyboard orders.
            if(inspectOnRelease&&b.ButtonIndex==MouseButton.Left&&at.DistanceSquaredTo(inspectPress)<=25)return false;
            pointer=at;inspectOnRelease=panning=false;
            if(at!=prev){following=0;camera-=(at-prev)/zoom;PresentCamera();}
            return true;
        }
        if(profileOnMap&&at.X is >=ProfileLeft and <ProfileRight)return false;
        if(b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp){
            inspectOnRelease=false;pointer=at;
            ZoomMap(b.ButtonIndex==MouseButton.WheelDown?1:-1,previewMinZoom);
            PresentCamera();return true;
        }
        if(b.ButtonIndex is not (MouseButton.Middle or MouseButton.Left)||at.Y is <=85 or >=820)return false;
        if(b.ButtonIndex==MouseButton.Left){
            if(b.ShiftPressed)return false;
            for(int i=hits.Count-1;i>=terrainHitCount;i--)if(hits[i].r.HasPoint(at))return false;
            inspectDouble=b.DoubleClick;inspectPress=at;
        }
        inspectOnRelease=b.ButtonIndex==MouseButton.Left;
        panning=true;prev=pointer=at;
        return true;
    }
    V CameraKeys(){
        if(capture.Length>0&&command is "two-way" or "crowd-3d" or "crowd-ramble" or "crowd-air" or "crowd-fight" or "ramble-10000" or "ramble-switch")return V.Zero;
        return new((Input.IsKeyPressed(Key.D)?1:0)-(Input.IsKeyPressed(Key.A)?1:0),
            (Input.IsKeyPressed(Key.S)?1:0)-(Input.IsKeyPressed(Key.W)?1:0));
    }
    void PreviewCameraKeys(double delta){
        if(!CanPreview)return;
        var movement=CameraKeys();
        if(movement==V.Zero)return;
        following=0;camera+=movement*(float)(delta*430/zoom);PresentCamera();
    }
}
