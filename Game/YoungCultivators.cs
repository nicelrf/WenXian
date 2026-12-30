using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

internal enum YoungPose { Stand, Left, Right, Sit, Sword, Boat, Wind, Toss, Kick, Listen, Speak, Read, Turn }

internal sealed partial class PixelArt {
    Sprite shuttle,words;
    public void DrawPlayProp(SpriteBatch batch,YoungPose pose,Facing view,V foot,float scale,float arc,bool dressed=false,float? yaw=null){
        int d=(int)view>4?-1:1;
        if(pose==YoungPose.Speak)batch.Draw(words,foot+new V(d*18,-37)*scale,scale,Colors.White);
        if(arc>=0&&pose is YoungPose.Toss or YoungPose.Kick)
        {
            if(dressed&&view==Facing.South&&pose==YoungPose.Toss)d=-1;
            var position=dressed ? (pose==YoungPose.Kick?new V(d*(20+2*arc),-13-17*arc):new V(d*(16+2*arc),-24-17*arc))
                                 : new V(d*(13+3*arc),-9-17*arc);
            if(yaw is {} bearing){
                // The shuttle never changes sockets in mid-air.
                float along=15+2*arc;
                var offset=FlightStage.Project(FlightStage.Camera(bearing)*new Vector3(4,-along,0));
                position=new(offset.X,offset.Y-11-28*arc);
            }
            batch.Draw(shuttle,foot+position*scale,scale,Colors.White);
        }
    }
    public void PassShuttle(SpriteBatch batch,V left,V right,float scale,float phase){
        var contact=new V(11,-8)*scale;
        var destination=new V(-11,-8)*scale;
        V point=(left+contact).Lerp(right+destination,phase);
        point.Y-=4*phase*(1-phase)*scale*25;
        batch.Draw(shuttle,point,scale,Colors.White);
    }
}
