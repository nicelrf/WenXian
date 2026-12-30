using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    Crossing? borderCover;
    Crossing? FollowedBorderTrip(){
        if(view!=Page.Game||!live||following==0||following!=world.PossessedId||compassOpen||placing)return null;
        if(world.Get(following) is not {CrossingId:>0} p)return null;
        return world.Passage(p) is {BorderPilot:not null} trip?trip:null;
    }
    // Called after both synchronous and background advances, before any map
    // draw. A held direction must not turn into a camera pan between worlds.
    void FollowBorderFlight(){
        if(world.BorderCameraTrip is not {} trip)return;
        world.BorderCameraTrip=null;
        if(view!=Page.Game||world.Get(world.PossessedId) is not {} p||p.Id!=trip.Person)return;
        ClearHeldDirections();controlPicker=0;
        if(trip.End<0){
            // Scrolling while holding a flight key can have detached the camera.
            if(current==world.Area[trip.From]&&p.CrossingId==trip.Id){
                following=p.Id;toastLife=0;
            }
            return;
        }
        if(following!=p.Id||world.OnMap(p)!=world.Area[trip.To])return;
        // A mid-flight save can be the first scene shown after a fresh load.
        // In that case there is no rendered terrain yet to trigger a map change.
        if(shownWorld!=world){
            shownWorld=world;shownMap=world.Area[trip.From];shownCamera=camera;shownZoom=zoom;
        }
        Track(p);
        if(shownMap!=current)borderCover=trip;
    }
    bool BorderTravelInput(InputEvent ev){
        if(ev is InputEventMouseMotion)return true;
        if(ev is InputEventMouseButton mouse){
            if(mouse.Pressed&&mouse.ButtonIndex==MouseButton.Right){following=0;QueueRedraw();}
            return true;
        }
        if(ev is not InputEventKey {Pressed:true,Echo:false} k)return false;
        if(k.Keycode==Key.Escape){following=0;QueueRedraw();return true;}
        return k.Keycode is Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right or Key.Space;
    }
    void DrawBorderTravel(Crossing trip,bool loading){
        floor.Visible=false;wing?.Reset();figureMask?.Clear();hintLayer.Visible=false;
        hits.Clear();terrainHitCount=0;inspectOnRelease=panning=false;
        int a=world.Area[trip.From],b=world.Area[trip.To];
        var heading=world.HeadingBetween(a,b);
        var (dx,dy,name)=Compass.At((int)heading+1);
        string opposite=Compass.At(((int)heading+4)%8+1).Label;
        float t=(float)Math.Clamp((world.Tick+Math.Min(1,carry)-trip.Start)/(trip.Due-trip.Start),0,1);
        if(loading)t=1;
        // The background and mist drift against the traveller's heading.
        float sweep=loading?Math.Min(1,(Time.GetTicksMsec()-transitionDrawnAt)/650f):0;
        V direction=new V(dx,dy).Normalized();
        V drift=direction*(48*t-24+14*sweep);
        DrawCover(drift);
        FillDisplay(new Color(page,.82f));
        // The eight spokes use the same compass slots as the atlas.
        V center=new(720,320);
        Color faint=new(jade,.42f);
        DrawCircle(center,109,paperInset,true,-1,true);
        DrawArc(center,109,0,Mathf.Tau,128,faint,1.3f,true);
        DrawArc(center,98,0,Mathf.Tau,128,new Color(jade,.28f),1,true);
        for(int i=0;i<64;i++){
            V spoke=V.FromAngle(Mathf.Tau*i/64);
            DrawLine(center+spoke*(i%8==0?91:102),center+spoke*108,i%8==0?jade:faint,1,true);
        }
        DrawTextureRectRegion(art.Atlas,new Rect2(center-new V(42,36),new V(84,72)),art.CompassRose.Region);
        float angle=direction.Angle(),arc=angle-(1-t)*Mathf.Tau;
        DrawArc(center,114,arc-1.25f,arc,44,jade,2,true);
        V tip=center+V.FromAngle(arc)*114;
        DrawCircle(tip,10,new Color(jade,.2f));Rhombus(tip.X,tip.Y,5,jade);
        V label=center+direction*141;
        T(label.X,label.Y+8,name,23,jade,72,1,true);
        SealText(720,547,world.Maps[b].Name,60,ink,960,1);
        T(720,595,$"自{world.Maps[a].Name}向{name}飞越   ·   从{opposite}方入界",22,mute,1000,1,true);
        Fill(518,638,404,2,new Color(mute,.32f));
        Fill(518,638,t*404,2,jade);
        Rhombus(518+t*404,639,4,jade);
        string state=loading?"正在铺展山河":speed==0?"已暂停   ·   按 0 继续":$"遁空   {trip.Distance*t:0} / {trip.Distance} 里";
        T(720,683,state,19,jade,820,1);
        if(!loading){
            T(720,834,"0  暂停或继续       Esc  查看地图       F  退出附身",16,mute,780,1);
            if(toastLife>0)ToastStrip();
        }
    }
}
