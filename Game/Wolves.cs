using Godot;
using V=Godot.Vector2;
using P=Godot.Vector3;
using WenXian.Sim;

namespace WenXian.Game;

internal sealed partial class FlightStage {
    // Ordinary companions use the smaller articulated mesh in ManualModels.
    internal int PackDraws {get;private set;}
    // Only fully opaque companions are submitted through GroundFigure.
    internal int PackSubmissions {get;private set;}
    internal void Companion(SpriteBatch batch,V foot,float scale,Facing direction,double cycle,bool moving,float alpha=1,float pounce=-1){
        var models=manuals??=new();
        float t=(float)(cycle-Math.Floor(cycle));
        bool biting=pounce>=0;
        float frame=(biting?Math.Clamp(pounce,0,1):t)*16;
        int key=Math.Min((int)frame,15);
        int offset=biting?34:0;
        // In BakeManuals the muzzle points along +X. Fit the tail and ears inside
        // the cell even when the animal looks directly away from the camera.
        Begin(foot,scale*.4f);
        var view=Camera((int)direction*Mathf.Pi/4)*new Basis(P.Back,-Mathf.Pi/2);
        var at=new Transform3D(view.Scaled(P.One*.74f),origin);
        Span<Transform3D> legs=stackalloc Transform3D[12];
        float sink=0;
        if(moving&&!biting){
            sink=3.2f+1.3f*MathF.Cos(2*Mathf.Tau*t);
            for(int limb=0;limb<4;limb++)Trot(legs.Slice(limb*3,3),limb,t,sink);
        }
        for(int k=0;k<models.Wolf.Length;k++){
            var part=models.Wolf[k];
            Transform3D pose;
            if(moving&&!biting&&k is >=4 and <16)pose=legs[k-4];
            else{
                pose=part.Action[offset+key].InterpolateWith(part.Action[offset+key+1],frame-key);
                pose.Origin.Z-=sink;
            }
            page.Place(part.Mesh,at*pose).MaterialOverride=models.Surface;
            Triangles+=part.Faces;
        }
        // Keep the keeper's stride interpolation and the fade at impact.
        var dims=page.Picture.GetSize();
        var uv=new Rect2(source.Position/dims,source.Size/dims);
        if(alpha>=1){
            batch.GroundFigure(page.Picture.GetRid(),destination,uv);
            PackSubmissions++;
        }
        else batch.TextureRegion(page.Picture.GetRid(),destination,uv,new Color(Colors.White,alpha));
        PackDraws++;
    }

    // Fore.L, Hind.L, Fore.R, Hind.R in the Blender export. Opposite diagonal
    // pairs support the body in turn. Solve both links to keep the paw level.
    static void Trot(Span<Transform3D> pose,int limb,float phase,float sink){
        bool rear=(limb&1)!=0;
        int side=limb<2?-1:1;
        float x=rear?-26+3*side:17-3*side;
        var hip=new P(x,side*8.2f,39);
        var knee=new P(x+(rear?6:-3),hip.Y,22);
        var ankle=new P(knee.X+(rear?-11:4),hip.Y,5);
        float t=(phase+(limb is 1 or 2?.5f:0))%1;
        float stride=t<.5f?1-4*t:-MathF.Cos(Mathf.Tau*(t-.5f));
        float lift=t<.5f?0:MathF.Sin(Mathf.Tau*(t-.5f));
        var top=hip-P.Back*sink;
        var end=ankle+new P(10*stride,0,9*lift*lift);
        var axis=end-top;
        float a=hip.DistanceTo(knee),b=knee.DistanceTo(ankle),d=axis.Length();
        float along=(a*a-b*b+d*d)/(2*d);
        var unit=axis/d;
        var mid=top+unit*along+unit.Cross(P.Up)*((rear?1:-1)*MathF.Sqrt(MathF.Max(0,a*a-along*along)));
        static Transform3D Link(P start,P dir,P anchor,P target){
            var turn=new Basis(new Quaternion(dir.Normalized(),target.Normalized()));
            return new(turn,anchor-turn*start);
        }
        pose[0]=Link(hip,knee-hip,top,mid-top);
        pose[1]=Link(knee,ankle-knee,mid,end-mid);
        pose[2]=new(Basis.Identity,end-ankle);
    }
}
