using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using P=Godot.Vector3;
using static WenXian.Game.FlightStage;

namespace WenXian.Game;
public partial class Main {
    readonly record struct Seats(V Mount,float Size,Facing Facing,float Yaw,float RiderYaw,
        P Helm,P Seat,AirPose PilotPose,AirPose RiderPose,float Cut,bool Reaching){
        public V Pilot=>Mount+Project(Helm)*Size;
        public V Rider=>Mount+Project(Seat)*Size;
    }
    static float EaseSeat(double t){
        float u=(float)Math.Clamp(t,0,1);return u*u*(3-2*u);
    }
    int RescueAge(Actor p)=>MapWardrobe.Stage(p.Age(world.Tick),p.AppearanceShare(world.Tick)>=.70);
    float FlightPhase(Actor pilot)=>(float)((FieldTime*.84+pilot.Id*3)%8);
    FlightModels.Figure AirBody(Actor p)=>Sky.Model(world.OutfitOf(p),RescueAge(p));
    // A route uses the map diamond's 2:1 projection. Undo it once before
    // rotating the 3D assembly. No compass quantization in the renderer.
    static float Bearing(double dx,double dy,Facing fallback)=>Math.Abs(dx)+Math.Abs(dy)<1e-6?
        (int)fallback*Mathf.Pi/4:(float)Math.Atan2(dx,-2*dy);
    static float HullScale(Way way,int riders)=>way==Way.Escape||riders==0?1:riders==1?(way==Way.Sword?1.27f:1):1.6f;
    static P FootMount(Way way,int riders,int seat){
        if(riders==0)return P.Zero;
        if(riders==1)return way==Way.Sword?new(0,seat==0?-9:4.5f,0):
            seat==0?new(3.5f,-7,0):new(-3.5f,9,0);
        float t=(float)seat/riders;
        return new(0,way==Way.Sword?-16+21*t:-17+34*t,0);
    }
    static AirPose Sail(Way way,float phase,bool rider=false)=>AirPose.Cycle(
        way==Way.Sword?0:way==Way.Boat?8:rider?88:64,phase);
    void PutFlier(Actor person,Basis view,P foot,AirPose pose,bool gear=true,float cut=-100){
        var look=world.OutfitOf(person);
        Sky.Person(Sky.Model(look,RescueAge(person)),look.Dye,person.Devil,
            gear?person.Wearing(BodySlot.Weapon):null,view,foot,pose,cut);
    }
    float FlightHeight(Actor pilot,Motion path,float size){
        float seat=0;
        if(pilot.Mode is Way.Sword or Way.Boat&&pilot.Leg is {Flight:>0} leg&&pilot.Wards is not {Count:>0}){
            var pass=leg.Passage(pilot);
            seat=DeckHeight*DeckContact(pass);
            // Set the blade down at the edge of the airborne segment when the
            // next sample uses grounded footwork.
            if(pilot.Mode==Way.Sword&&pass.Touchdown==pass.End){
                double settle=Math.Min(2,(pass.Touchdown-pass.LiftOff)*.45);
                if(settle>0)seat*=EaseSeat((pass.Touchdown-FieldTime)/settle);
            }
        }
        // Meet DrawArrival at its first pose instead of dropping to the ground
        // and bouncing back up for the final settling animation.
        if(pilot.Mode==Way.Flight&&world.Passage(pilot)?.Route is {} route&&world.Tick>=route.EnterAt)
            seat=ArrivalHeight;
        return ((22-seat+.72f*MathF.Sin((float)(FieldTime*.56+pilot.Id)))*path.Lift+seat)*size;
    }
    void DrawJourney(Actor pilot,Actor? only,float size,V foot){
        var path=world.DisplayMotion(pilot,Math.Min(carry,1));
        if(only==null&&pilot.Encounter is {Chase.Airborne:true} chase&&
           pilot.Pilot is {} trail&&trail.Moved==world.Tick&&zoom>.55f){
            var back=new V((float)(trail.PrevX-trail.X),(float)(trail.PrevY-trail.Y)).Normalized();
            var color=chase.Winner==pilot.Id?new Color("ffd79a"):new Color("bbfff1");
            var root=foot+V.Up*size*7;
            for(int band=-1;band<=1;band++){
                var start=root+back*size*4+back.Orthogonal()*size*(band*3);
                float length=size*(band==0?32:22+band*3)*path.Lift;
                for(int j=0;j<6;j++){
                    float power=(6-j)/6f;
                    DrawLine(start+back*(j*length/6),start+back*((j+1)*length/6),
                        new Color(color,power*.62f),size*power*1.35f,true);
                }
            }
        }
        if(only==null&&DrawLandingStep(pilot,foot,size,path.Facing,true))return;
        var view3d=FlightStage.Camera(FaceActor(pilot,RouteYaw(pilot,path.Facing)));
        var way=pilot.Mode==Way.Flight?Way.Escape:pilot.Mode;
        float phase=FlightPhase(pilot);
        var center=only==null?foot:Screen(path.X,path.Y)-new V(0,FlightHeight(pilot,path,size));
        int passengers=pilot.Wards?.Count??0;
        if(way==Way.Sword&&passengers==0&&pilot.Leg is {Flight:>0} leg){
            var route=leg.Passage(pilot);
            double span=route.Touchdown-route.LiftOff;
            // Whole breathing cycles between the two identical sole poses.
            phase=(float)(8*Math.Max(1,Math.Round(span*.105))*Math.Clamp((FieldTime-route.LiftOff)/span,0,1));
        }
        float scale=HullScale(way,passengers);
        float settle=0;
        if(pilot.Leg is {Flight:>0} landing&&way is Way.Boat or Way.Escape){
            var pass=landing.Passage(pilot);
            double blend=Math.Min(4,(pass.Touchdown-pass.LiftOff)*.45);
            settle=EaseSeat(1+(FieldTime-pass.Touchdown)/Math.Max(.001,blend));
        }
        var pilotPose=Sail(way,phase).Toward(0,settle);
        if(only==null&&passengers==0&&Grouped(pilot)&&size<=2&&pilot.Water==null&&pilot.Playmate==0){
            var robe=world.OutfitOf(pilot);
            var body=Sky.Model(robe,RescueAge(pilot),agents.Count>=1200?1:2);
            Sky.FlyInGroup(batch,body,robe.Dye,pilot.Devil,pilot.Wearing(BodySlot.Weapon),
                way,pilot.Id%3,center,size,view3d,pilotPose);
            rendered.Add((center,pilot.Id,false));return;
        }
        Sky.Begin(center,size);
        float release=0;
        if(passengers>0&&pilot.Leg is {Flight:>0} tandem){
            var pass=tandem.Passage(pilot);
            double window=Math.Max(2.8,pass.End-pass.Touchdown);
            release=1-EaseSeat((pass.End-FieldTime)/window);
        }
        if(way==Way.Sword&&passengers>0&&pilot.Leg is {Flight:>0} pair){
            var route=pair.Passage(pilot);
            SharedSword(pilot.Id%3,view3d,scale,view3d*FootMount(way,passengers,0)*scale,
                route.Start,route.End,Math.Min(3,(route.End-route.Start)*.25));
        }else Sky.Vessel(way,pilot.Id%3,view3d,scale*Math.Max(.001f,1-release));
        for(int seat=0;seat<=passengers;seat++){ // board order is independent of camera direction
            var p=seat==0?pilot:pilot.Wards![seat-1];
            if(Distant(p)||only!=null&&p!=only||p.Water!=null||p.Playmate!=0)continue;
            var pose=seat==0?pilotPose:Sail(way,phase,true);
            var offset=way!=Way.Escape?FootMount(way,passengers,seat)*scale:seat==0?P.Zero:
                seat==1?Sky.Palm(AirBody(pilot),pilotPose)-Sky.Palm(AirBody(p),pose):
                new P((seat%2==0?-1:1)*14,9*(seat/2),0);
            var anchor=view3d*offset;
            if(release>0){
                var target=world.MotionAt(p,Math.Min(carry,1));
                var end=(Screen(target.X,target.Y)-Screen(path.X,path.Y))/size;
                anchor=anchor.Lerp(new P(end.X,-end.Y,0),release);
                pose=pose.Toward(0,release);
            }
            PutFlier(p,view3d,anchor,pose);
            var point=center+Project(anchor)*size;
            if(p.Id==selected||p.Star)flightMarks[p.Id]=point;
            rendered.Add((point,p.Id,false));
        }
        Sky.Submit(batch);
    }
    static float Alongside(float yaw){
        // Bias a head-on approach to keep the victim in view. The bias varies
        // continuously, including at the old compass boundaries.
        float direct=EaseSeat((Math.Abs(MathF.Cos(yaw))-.73f)/.27f);
        return Mathf.Pi*(.5f-.25f*direct);
    }
    static float Turn(RescueFlight trip,double time,float outward){
        double run=Math.Min(4,Math.Max(.5,trip.Travel-1));
        double stop=trip.Reach-Math.Min(1,trip.Travel*.5);
        float side=trip.Mode==Way.Escape?0:Alongside(outward);
        return outward+side*EaseSeat(1+(time-stop)/run)+(Mathf.Pi-side)*EaseSeat((time-trip.Aboard)/run);
    }
    Seats RescueSeats(RescueFlight f){
        double time=FieldTime;
        var a=world.Get(f.Helper)!;var p=world.Get(f.Passenger)!;
        var flight=world.MotionAt(a,time-world.Tick);
        // Use the swimmer's actual pickup point throughout the return leg,
        // even after their logical motion joins the pilot.
        var person=world.MotionAt(p,Math.Min(time,f.Reach)-world.Tick);
        float size=PersonSize;
        bool returning=time>=f.Aboard,vehicle=f.Mode!=Way.Escape;
        float outward=Bearing(person.X-a.X,person.Y-a.Y,a.Facing);
        float yaw=Turn(f,time,outward);
        if(returning&&f.Store is {} door){
            // The pickup point need not lie on a line between the pilot and the store.
            float course=Bearing(door.X-person.X,door.Y-person.Y,flight.Facing);
            float pickup=outward+(vehicle?Alongside(outward):0);
            yaw=Mathf.LerpAngle(pickup,course,EaseSeat((time-f.Aboard)/Math.Min(4,door.Ticks)));
        }
        var view3d=FlightStage.Camera(yaw);
        float phase=FlightPhase(a);
        float board=EaseSeat((time-f.Grip-3.5)/3.5);
        float meet=EaseSeat(f.Out(time));
        var ground=Screen(flight.X,flight.Y);
        float remaining=(float)(returning?f.Back(time):1-f.Out(time));
        if(remaining>0&&remaining<.3f){
            var shore=returning&&f.Store is {} dest?Screen(dest.X,dest.Y):Screen(a.X,a.Y);
            var above=shore+(ground-shore)/(1-remaining);
            float t=remaining/.3f;
            ground=above.Lerp(shore,remaining*t*(2-t));
        }
        float rise=EaseSeat(f.Out(time)*3.8)*(1-EaseSeat((f.Out(time)-.48)/.52));
        float home=EaseSeat(f.Back(time)*3.1)*(1-EaseSeat((f.Back(time)-.67)/.33));
        float hover=(float)Math.Sin(FieldTime*.52+a.Id)*.68f;
        float height=3.6f*meet*(1-EaseSeat((f.Back(time)-.68)/.32))+
            5.3f*board*(1-EaseSeat(f.Back(time)*2.8))+(19+hover)*(rise+home);
        var mount=ground-new V(0,height)*size;
        var pilotPose=Sail(f.Mode,phase);var riderPose=Sail(f.Mode,phase,true);
        P pilot,landing;
        if(vehicle){
            float scale=HullScale(f.Mode,1);
            var sideOn=FlightStage.Camera(outward+Alongside(outward));
            var helm=FootMount(f.Mode,1,0)*scale;
            mount-=Project(sideOn*(new P(16,0,0)+helm))*(size*meet*(1-EaseSeat(f.Back(time))));
            pilot=view3d*helm;
            landing=view3d*(FootMount(f.Mode,1,1)*scale);
        }else{
            var hands=view3d*(Sky.Palm(AirBody(a),pilotPose)-Sky.Palm(AirBody(p),riderPose));
            pilot=view3d*new P(0,17,0)*(meet*(1-board))-hands*(.5f*board);
            landing=pilot+hands;
        }
        var wet=(Screen(person.X,person.Y)-mount)/size;
        float riderYaw=yaw;
        var rider=returning?landing:new P(wet.X,-wet.Y,0);
        float cut=0;
        bool reach=time>=f.Reach-1&&!returning;
        if(reach){
            float frame=Math.Clamp((float)(time<f.Grip?time-f.Reach+1:5+(time-f.Grip)*11/7),0,15);
            int age=RescueAge(p);
            float hold=vehicle?frame:Math.Min(frame,13);
            float partner=frame<5||frame>13?hold:5+(hold-5)*(age==0?.5f:age==1?.75f:1);
            float release=EaseSeat((time-f.Grip-4)/2.65);
            var catchPose=AirPose.Reach(vehicle?16:32,hold);
            var caughtPose=AirPose.Reach(48,partner);
            var toward=yaw+(vehicle?Mathf.Pi*.5f:Mathf.Pi);
            var palm=pilot+view3d*Sky.Palm(AirBody(a),catchPose);
            var atHand=palm-FlightStage.Camera(toward)*Sky.Palm(AirBody(p),caughtPose);
            float waterline=f.Store!=null?0:age switch{0=>12.2f,1=>17.8f,_=>22.1f};
            var start=new P(wet.X,-wet.Y-waterline,atHand.Z);
            if(time<f.Grip)rider=start.Lerp(atHand,EaseSeat((time-f.Reach+1)/5));
            else{
                float arc=MathF.Sin(Mathf.Pi*release);
                // Swing around the helper's shoulder before taking the
                // trailing hand. Keep the passenger out of the torso.
                rider=atHand.Lerp(landing,release)+new P(0,arc*(vehicle?8:3),0);
                if(!vehicle)rider+=view3d*new P(11*arc,0,0);
            }
            riderYaw=Mathf.Lerp(toward,yaw,release);
            pilotPose=catchPose.Toward(pilotPose.First,EaseSeat((time-f.Aboard+1.5)/1.5));
            riderPose=caughtPose.Toward(riderPose.First,EaseSeat((time-f.Aboard+1.75)/1.75));
            if(f.Store==null)cut=Math.Max(0,-rider.Y-wet.Y);
        }
        if(returning){
            float landingBlend=1-EaseSeat((f.Land-time)/Math.Min(5.5,(f.Land-f.Aboard)*.6));
            if(landingBlend>0){
                float dx=(flight.Facing is Facing.East or Facing.NorthEast or Facing.SouthEast?-9:9)*zoom/size;
                pilot=pilot.Lerp(new P(-dx,0,0),landingBlend);
                rider=rider.Lerp(new P(dx,0,0),landingBlend);
                pilotPose=pilotPose.Toward(0,landingBlend);
                riderPose=riderPose.Toward(0,landingBlend);
            }
        }
        return new(mount,size,flight.Facing,yaw,riderYaw,pilot,rider,pilotPose,riderPose,cut,reach);
    }
    void DrawRescue(RescueFlight f,float size){
        var helper=world.Get(f.Helper)!;var victim=world.Get(f.Passenger)!;
        var s=RescueSeats(f);var view3d=FlightStage.Camera(s.Yaw);
        var rear=(Facing)(((int)s.Facing+4)%8);
        if(!s.Reaching){
            var path=world.MotionAt(helper,FieldTime-world.Tick);
            batch.Draw(art.Shade,Screen(path.X,path.Y),size*(f.Mode==Way.Boat?.64f:.41f),
                new Color(.035f,.17f,.21f,.27f*path.Lift));
        }
        bool hidden=victim.Trapped&&FieldTime<f.Grip;
        bool waiting=FieldTime<f.Reach-1;
        if(waiting&&!hidden)FieldActor(victim,s.Rider,size,rear);
        Sky.Begin(s.Mount,size);
        if(f.Mode==Way.Sword)SharedSword(helper.Id%3,view3d,HullScale(f.Mode,1),s.Helm,
            f.Start,f.Land,Math.Min(2.8,f.Travel*.42));
        else if(f.Mode==Way.Boat)Sky.Vessel(f.Mode,helper.Id%3,view3d,HullScale(f.Mode,1)*
            Math.Max(.001f,EaseSeat((f.Land-FieldTime)/Math.Min(5.5,(f.Land-f.Aboard)*.6))));
        PutFlier(helper,view3d,s.Helm,s.PilotPose,!s.Reaching);
        rendered.Add((s.Pilot,helper.Id,false));
        if(!waiting&&!hidden){
            PutFlier(victim,FlightStage.Camera(s.RiderYaw),s.Seat,s.RiderPose,!s.Reaching,s.Cut>0?s.Cut:-100);
            rendered.Add((s.Rider,victim.Id,false));
        }
        if(FieldTime>=f.Grip&&victim.Wards is {} wards){
            for(int i=0;i<wards.Count;i++){
                var ward=wards[i];
                if(Distant(ward))continue;
                float side=(i%2==0?-1:1)*(8+i/2*5);
                var seat=s.Seat+view3d*new P(side,1.5f,-3);
                PutFlier(ward,view3d,seat,Sail(f.Mode,FlightPhase(helper),true),false,s.Cut>0?s.Cut:-100);
                var foot=s.Mount+Project(seat)*size;
                if(ward.Id==selected||ward.Star)flightMarks[ward.Id]=foot;
                rendered.Add((foot,ward.Id,false));
            }
        }
        Sky.Submit(batch);
        if(!hidden&&!waiting&&s.Cut>0&&!victim.Trapped)
            WaterContact(s.Rider-new V(0,s.Cut*size),size,RescueAge(victim),FieldTime-f.Reach+1,
                FieldAxis[(int)rear],false,Math.Min(1,s.Cut*.23f));
    }
}
