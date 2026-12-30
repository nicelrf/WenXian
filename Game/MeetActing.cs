using Godot;
using WenXian.Sim;
using S=WenXian.Game.SocialPose;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Rebuild from the current map, including off-camera partners. Cutting
    // between close-ups must not restart a greeting or change the speaker.
    readonly record struct MeetAttendee(int Peer,long Since,long Until,float Seat,MeetMotion? Motion=null,float Mat=1,MeetRite? Rite=null){
        public bool Visitor=>Until>0;
    }
    readonly Dictionary<int,MeetAttendee> meetCast=[];
    readonly Dictionary<int,int> meetPeers=[];
    readonly List<int> meetPassers=[];
    MeetRite? stageRite;
    int stageFirst,stageSecond;
    V stageOrigin,stageLeft,stageRight;
    long stageImpact;
    int stageStruck;
    bool TakingStage(int id)=>id!=0&&(id==stageFirst||id==stageSecond||
        meetCast.TryGetValue(id,out var peer)&&peer.Motion!=null);

    void GatherMeetCast(){
        meetCast.Clear();meetPeers.Clear();meetPassers.Clear();stageRite=null;
        if(world.MeetAt(current) is not {Announced:true,Site:>=0} m)return;
        var centre=world.Sites[m.Site];
        stageOrigin=stageLeft=stageRight=new V(centre.X,centre.Y);
        stageRite=MeetCeremony(m);
        var bout=m.Running;
        stageFirst=stageRite?.First??bout?.First??0;
        stageSecond=stageRite?.Second??bout?.Second??0;
        stageImpact=-1;stageStruck=0;
        if(bout!=null&&world.Get(stageFirst)?.Encounter?.Live is {} live){
            stageLeft=BattlefieldPoint(live.A);stageRight=BattlefieldPoint(live.B);
            // Hits and successful dodges are committed combat events. Reusing
            // their timestamps keeps the crowd still on pause and after load.
            void Cue(CombatBody body,int id){
                long hit=body.HitUntil-3,evade=body.DodgeUntil-4;
                if(hit>stageImpact&&hit>=bout.Started){stageImpact=hit;stageStruck=id;}
                if(evade>stageImpact&&evade>=bout.Started){stageImpact=evade;stageStruck=0;}
            }
            Cue(live.A,stageFirst);Cue(live.B,stageSecond);
        }
        double now=FieldTime;
        foreach(var e in m.Entries){
            if(e.Out||e.Arrived<0)continue;
            if(meetPeers.TryGetValue(e.Sect,out int mate)){
                if(meetCast.TryGetValue(mate,out var other))meetCast[mate]=other with{Peer=e.Person};
            }else meetPeers[e.Sect]=e.Person;
            if(world.Get(e.Person) is not {MeetWaiting:true,Moving:false,Encounter:null} p)continue;
            if(world.MeetProcession(p,Math.Min(carry,1),out var move)){
                var at=new V((float)move.X,(float)move.Y);
                if(p.Id==stageFirst)stageLeft=at;else if(p.Id==stageSecond)stageRight=at;
                float seat=move.Pose switch{
                    MeetPose.Rise=>(float)Math.Clamp(1-move.Progress/.70,0,1),
                    MeetPose.Sit=>(float)move.Progress,
                    _=>0
                };
                // The cushion supports both feet through the turn. Do not
                // sink into it on rising or float back up on sitting down.
                var pad=world.MeetDock(m.Site,p.Id);
                double x=move.X-pad.X,y=2*(move.Y-pad.Y);
                float mat=1-EaseSeat((Math.Sqrt(x*x+y*y)-8)/9);
                meetCast[p.Id]=new(mate,e.Arrived,0,seat,move,mat,world.MeetRiteFor(p));
            }else meetCast[p.Id]=new(mate,e.Arrived,0,(float)Math.Clamp((now-e.Arrived)/16,0,1));
        }
        // A schoolmate stands as the contestant rises and sits again after
        // their return. Both rank groups use the same pair of reserved places.
        foreach(var e in m.Entries){
            if(!meetCast.TryGetValue(e.Person,out var part)||part.Motion!=null||!TakingStage(part.Peer))continue;
            double lag=1+(e.Person%5)*.4;
            var peerRite=meetCast.GetValueOrDefault(part.Peer).Rite;
            float seated=peerRite?.Phase switch{
                "整衣"=>1-(float)Math.Clamp((now-peerRite.Since-lag)/Math.Max(.1,peerRite.Until-peerRite.Since-lag),0,1),
                "落座"=>(float)Math.Clamp((now-peerRite.Since-lag)/Math.Max(.1,peerRite.Until-peerRite.Since-lag),0,1),
                _=>0
            };
            meetCast[e.Person]=part with{Seat=seated};
        }
        foreach(var (id,visit) in world.MeetVisitors){
            if(!visit.Watching||visit.Site!=m.Site||world.Get(id) is not {Moving:false,Encounter:null} person)continue;
            int peer=0;
            // Pair only real neighbours, once each, in permanent ID order.
            for(int i=meetPassers.Count-1;i>=0;i--){
                var neighbour=world.Get(meetPassers[i])!;
                double x=person.X-neighbour.X,y=2*(person.Y-neighbour.Y);
                if(x*x+y*y>146*146)continue;
                peer=neighbour.Id;meetPassers.RemoveAt(i);
                meetCast[peer]=meetCast[peer] with{Peer=id};
                break;
            }
            if(peer==0)meetPassers.Add(id);
            meetCast[id]=new(peer,visit.Started,visit.Until,0,Mat:0);
        }
    }

    // Run keys 0..5 and 12..17 carry weight. Leave their stride length
    // intact and extend only the time airborne between consecutive plants.
    static AirPose MeetBound(Actor a,MeetMotion move,FlightModels.Figure model,out float rise){
        double normal=BodyScale*StrideBank.Span(model,Gait.Run)*.5;
        double support=normal*.47,span=normal*1.64;
        double steps=move.Walked/span;
        int count=(int)Math.Floor(steps);
        double distance=(steps-count)*span;
        double air=Math.Clamp((distance-support)/(span-support),0,1);
        double frame=(distance<support?distance/normal:.47+.53*air)*12;
        float weight=EaseSeat(Math.Min(move.Progress,1-move.Progress)/.10);
        rise=weight*(float)(4*air*(1-air))*4.3f;
        var stride=AirPose.Track(StrideBank.Walk+(int)Gait.Run*24,24,frame+((count+a.Id)&1)*12);
        return stride.Toward(0,1-weight);
    }
    void MeetFerry(Actor a,MeetMotion move,V foot,float scale,float yaw){
        float lift=(float)Math.Clamp(move.Lift,0,1);
        float open=EaseSeat(lift/.38);
        float bob=.54f*Mathf.Sin((float)(FieldTime*.56+a.Id));
        float height=DeckHeight*open+(18-DeckHeight+bob)*lift;
        var center=foot-V.Down*(height*scale);
        var view=FlightStage.Camera(yaw);
        // One depth buffer for both rails and the rider. The footpoint of
        // the actual trip remains on the map and still receives its shadow.
        Sky.Begin(center,scale);
        if(open>0)Sky.Vessel(Way.Boat,a.Id%3,view,.91f*open);
        PutFlier(a,view,Vector3.Zero,Sail(Way.Boat,FlightPhase(a)).Toward(0,1-open),false);
        Sky.Submit(batch);
        if(a.Id==selected||a.Star)flightMarks[a.Id]=center;
        rendered.Add((center,a.Id,false));
    }

    AirPose MeetStep(Actor a,MeetMotion move,MeetRite rite,FlightModels.Figure model){
        double u=move.Progress;
        bool won=rite.Winner==a.Id;
        switch(move.Pose){
            case MeetPose.Walk:{
                if(move.Stair!=0)return AirPose.MeetStairs(move.Stair,move.StairProgress);
                // The rig measures a complete two-step stride. Drive it from
                // travelled distance along the curved approach, including ramps.
                const Gait gait=Gait.Travel;
                double stride=BodyScale*StrideBank.Span(model,gait);
                if(rite.Phase=="收势"){
                    // Retreat without turning away. Reverse the planted
                    // foot's travel, then bring both soles to rest for the bow.
                    double reverse=.25+(a.Id&1)*.5-move.Walked/stride;
                    float weight=EaseSeat(move.Walked/1.3)*EaseSeat((1-u)/.22);
                    return AirPose.MeetStride(reverse,weight);
                }
                double phase=move.Walked/stride+(a.Id&1)*.5;
                return AirPose.MeetStride(phase,EaseSeat(Math.Min(u,1-u)/.062));
            }
            case MeetPose.Rise:
                return u<.70?AirPose.MeetFold(1-u/.70):AirPose.MeetSleeves((u-.70)/.30);
            case MeetPose.Sit:return AirPose.MeetFold(u);
            case MeetPose.Salute:
                if(!rite.Leaving)return Salutation(u);
                return won?Keys(u,(0,S.Rest),(.19,S.Salute),(.43,S.Bow),(.64,S.Bow),(.84,S.Salute),(1,S.Rest)):
                    Keys(u,(0,S.Rest),(.2,S.Salute),(.54,S.DeepBow),(.71,S.DeepBow),(.9,S.Salute),(1,S.Rest));
            default:
                if(rite.Phase=="收势")return AirPose.Social(won?S.Fist:S.Hurt,(1-EaseSeat(u))*.62f);
                if(rite.Phase=="候场"){
                    float breath=RestBeat((float)((FieldTime+a.Id*7)%30/30));
                    return AirPose.Social(world.BehaviorNature(a).Prudence>58?S.Listen:S.Fist,.34f+.35f*breath);
                }
                return AirPose.Social(S.Listen,.22f*EaseSeat(Math.Min(FieldTime-rite.Since,rite.Until-FieldTime)/3));
        }
    }

    static V MeetVector(Actor a,V at)=>at-new V((float)a.X,(float)a.Y);
    // Only a fraction of bystanders respond to any single exchange. Lag,
    // gesture and intensity derive from the person and the blow, not frame order.
    bool MeetReaction(Actor a,int mate,out AirPose pose){
        pose=default;
        if(stageImpact<0)return false;
        uint h=Mix(a.Id,(int)stageImpact);
        bool kin=mate!=0&&(mate==stageFirst||mate==stageSecond);
        double u=(FieldTime-stageImpact-.65-(h%29)*.1)/(10.5+((h>>9)%5));
        if(u<=0||u>=1)return false;
        var n=world.BehaviorNature(a);
        if((h>>16)%100>(kin?78:12+n.Social*.28+n.Curiosity*.19))return false;
        if(kin&&mate==stageStruck)pose=ActOut(u,S.Look,S.Fist,S.Think);
        else if(n.Social>=61||kin&&n.Courage>=52)pose=(h&64)!=0?Applaud(u):ActOut(u,S.ClapOpen,S.Cheer,S.ClapOpen);
        else pose=ActOut(u,S.Listen,S.Nod,S.Listen);
        return true;
    }
    // Two ends of a conversation share a clock. The listener faces the
    // speaker first, acknowledges once, then both turn back to the ring.
    bool MeetAside(Actor a,MeetAttendee part,V towards,out AirPose pose,out float turn){
        pose=default;turn=0;
        if(part.Peer==0||TakingStage(part.Peer)||!meetCast.TryGetValue(part.Peer,out var other)||
            world.Get(part.Peer) is not {} peer)return false;
        int low=Math.Min(a.Id,peer.Id);
        uint seed=Mix(low,Math.Max(a.Id,peer.Id));
        double period=part.Visitor?46:117;
        double beat=(FieldTime+seed%71)/period;
        double length=part.Visitor?19:stageFirst>0?14:30;
        double t=(beat-Math.Floor(beat))*period;
        if(t>=length||FieldTime<Math.Max(part.Since,other.Since)+7)return false;
        bool lead=(a.Id==low)==(((long)beat&1)==0);
        var speaker=lead?a:peer;
        if(world.BehaviorNature(speaker).Social<37&&(seed&1)==0)return false;
        double u=t/length;
        float yaw=Bearing(towards.X,towards.Y,a.Facing);
        var delta=new V((float)(peer.X-a.X),(float)(peer.Y-a.Y));
        turn=Glance(delta,yaw)*EaseSeat((u-(lead?0:.075))/.24)*EaseSeat((1-u)/.23);
        pose=lead?ActOut(u,S.Listen,world.BehaviorNature(speaker).Candor>57?S.Explain:S.Think,S.Listen):
            Answer(u,S.Listen,S.Nod,S.Listen);
        return true;
    }
    bool DrawMeetActor(Actor a,V foot,float scale){
        if(!meetCast.TryGetValue(a.Id,out var part))return false;
        var look=world.OutfitOf(a);
        bool group=Grouped(a);
        int age=RescueAge(a);
        var model=Sky.Model(look,age,group?agents.Count>=1200?1:2:0);
        var shown=foot-new V(0,part.Mat*3*zoom);
        float yaw;
        AirPose pose;
        float tea=-1;
        if(part.Motion is {} move&&part.Rite is {} rite){
            yaw=FaceActor(a,Bearing(move.FaceX,move.FaceY,a.Facing));
            if(move.Boat){
                MeetFerry(a,move,shown,scale,yaw);return true;
            }
            if(move is {Pose:MeetPose.Walk,LightStep:true,Stair:0}&&rite.Phase!="收势"){
                pose=MeetBound(a,move,model,out float rise);
                shown.Y-=rise*zoom;
            }else pose=MeetStep(a,move,rite,model);
        }else{
            bool kin=TakingStage(part.Peer);
            double now=FieldTime;
            var centre=MeetVector(a,stageOrigin);
            V focus=stageOrigin;
            var mate=meetCast.GetValueOrDefault(part.Peer);
            if(kin&&mate.Motion is {} walking)focus=new V((float)walking.X,(float)walking.Y);
            else if(kin)focus=part.Peer==stageFirst?stageLeft:stageRight;
            else if(stageFirst!=0){
                double sweep=(now+(a.Id%11)*1.3)/31;
                float weight=.2f+.6f*RestBeat((float)(sweep%1));
                focus=stageLeft.Lerp(stageRight,weight);
            }
            var towards=MeetVector(a,focus);
            if(towards.LengthSquared()<4)towards=centre;
            float baseYaw=Bearing(centre.X,centre.Y,a.Facing);
            float turn=Glance(towards,baseYaw);
            var nature=world.BehaviorNature(a);
            bool seat=part.Seat>=1;
            double period=39+a.Id%13;
            float f=(float)(((now+Mix(a.Id,29)%47)%period)/period);
            float tide=RestBeat(f);
            // One conversation, then each partner may drink in their own
            // interval. Neither reaches for a cup while answering the other.
            bool paired=part.Peer!=0;
            uint seed=paired?Mix(Math.Min(a.Id,part.Peer),Math.Max(a.Id,part.Peer)):Mix(a.Id,83);
            double beat=(now+seed%71)%117-(paired&&a.Id>part.Peer?75:36);
            double ovation=stageRite is {Phase:"还礼"} end?
                (now-end.Since-.35-(a.Id%7)*.43)/12:-1;
            if(!part.Visitor&&part.Seat is >0 and <1)pose=AirPose.MeetFold(part.Seat);
            else if(kin&&mate.Rite is {Leaving:true,Phase:not "收势"} back){
                double u=(now-back.Since)/Math.Max(1,back.Until-back.Since);
                if(back.Phase=="归席")u=1-(back.Until-now)/Math.Min(16,back.Until-back.Since);
                bool winner=back.Winner==part.Peer;
                pose=u<0?AirPose.Social(S.Listen,.55f):
                    winner&&back.Phase=="还礼"?Applaud(u):
                    ActOut(u,S.Look,winner?S.Beckon:S.Comfort,S.Nod);
            }else if(MeetReaction(a,part.Peer,out var reaction))pose=reaction;
            else if(kin)pose=AirPose.Social(nature.Courage>=55?S.Fist:S.Listen,.54f+.31f*tide);
            else if(ovation is >0 and <1&&Mix(a.Id,stageFirst)%100<17+nature.Social*.65){
                pose=nature.Social>60?Applaud(ovation):ActOut(ovation,S.Listen,S.Nod,S.Listen);
            }else if(seat&&stageFirst==0&&beat is >=0 and <31){
                tea=(float)(beat/31);
                pose=Keys(tea,(0,S.Rest),(.18,S.LiftCup),(.4,S.Sip),(.59,S.Sip),(.83,S.LiftCup),(1,S.Rest));
                turn*=.32f;
            }else if(MeetAside(a,part,centre,out var aside,out float glance)){
                pose=aside;turn=Mathf.Lerp(turn,glance,EaseSeat(Math.Abs(glance)*3));
            }else if(part.Visitor){
                double edge=Math.Min(now-part.Since,part.Until-now);
                S watch=nature.Prudence>55||nature.Social<40?S.FoldArms:nature.Curiosity>54?S.Think:S.Listen;
                pose=AirPose.Social(watch,EaseSeat(edge/4)*(.43f+.52f*tide));
                turn+=MathF.Sin(f*Mathf.Tau)*.105f;
            }else{
                pose=AirPose.Social(nature.Discipline>=56?S.Think:S.Listen,.21f+.46f*tide);
                turn+=MathF.Sin(f*Mathf.Tau)*.085f;
            }
            if(seat){
                yaw=baseYaw;turns[a.Id]=(yaw,FieldTime,sceneFrame);
                pose=pose.Seated().LookSeated(turn);
            }else yaw=FaceActor(a,baseYaw+turn);
        }
        bool cup=tea>=0&&zoom>=.48f;
        void Tea(){
            float alpha=EaseSeat(tea/.14)*EaseSeat((1-tea)/.15);
            float tilt=EaseSeat((tea-.18)/.22)*EaseSeat((.83-tea)/.24);
            float side=Mathf.Sin(yaw)<0?-1:1;
            var palm=Sky.SocialHand(model,pose,FlightStage.Camera(yaw));
            V edge=shown+(palm+new V(-side*.08f,.63f))*scale;
            batch.Prop(TourPiece.Cup,edge,scale*.85f,-side*.33f*tilt,opacity:alpha);
            if(zoom>=1.25f&&alpha>.95f&&tea<.4f)Steam(edge-new V(0,2.65f)*scale,scale,tea,3.5f);
        }
        bool behind=cup&&Mathf.Cos(yaw)>.38f;
        if(behind)Tea();
        if(part.Motion is {Pose:MeetPose.Walk}){
            // The gait strip lives with the social clips but needs the
            // walking projection, including its 2:1 ground foreshortening.
            var view=FlightStage.StepView(yaw);
            if(group)Sky.InGroup(batch,model,look.Dye,a.Devil,null,shown,scale,view,pose,agents.Count);
            else Sky.OnFoot(batch,model,look.Dye,a.Devil,null,shown,scale,view,pose);
        }else DrawLandModel(model,look.Dye,shown,scale,yaw,pose,a.Devil,null,group);
        if(cup&&!behind)Tea();
        rendered.Add((shown,a.Id,false));
        return true;
    }
}
