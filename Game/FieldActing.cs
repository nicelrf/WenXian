using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // All offsets are visual. The mine mouth, exchange site and bank remain
    // the authoritative simulation coordinates for routes and ownership.
    readonly Dictionary<int,FairCounter> sellers=[];
    readonly Dictionary<int,Mine> sentries=[];
    readonly HashSet<int> busySites=[];
    readonly Dictionary<int,RescueFlight> rescueFlights=[];
    int fieldRevision;
    void GatherField(){
        sellers.Clear();sentries.Clear();rescueFlights.Clear();busySites.Clear();
        GatherFormation();
        PlaceFairs();
        if(!world.Wild)return;
        foreach(var mine in world.Mines.Values)if(world.Area[mine.Site]==current)
            foreach(int id in mine.Guards)sentries[id]=mine;
    }
    int SceneryStamp(Region m){
        if(!m.Wild)return 0;
        var hash=new HashCode();
        if(world.Realm is {} r){hash.Add(r.Number);hash.Add(r.Site);hash.Add(r.Tier);hash.Add(r.Armory);}
        foreach(var c in world.Campaigns){hash.Add(c.Id);hash.Add(c.Site);}
        foreach(var c in world.Caves.Values){hash.Add(c.Site);hash.Add(c.Level);hash.Add(c.Empty);}
        hash.Add(world.LostBooks.Count);hash.Add(world.Estates.Count);
        foreach(int site in busySites)hash.Add(site);
        foreach(var at in counterSites)hash.Add(at);
        hash.Add(m.Steps.Count);hash.Add(m.Bridges.Count);hash.Add(m.SuppressedTrees.Count);
        hash.Add(m.ForestRevision);
        hash.Add(m.MarketRevision);hash.Add(m.Revision);
        return hash.ToHashCode();
    }
    bool FacesLeft(Mine mine){
        if(mine.Mouth<0)return false;
        return world.Sites[mine.Mouth].X<world.Sites[mine.Site].X;
    }
    // Quantized directions remain for compass labels and fallback headings.
    static readonly V[] FieldAxis=[new(0,-1),new(.707107f,-.707107f),new(1,0),new(.707107f,.707107f),
        new(0,1),new(-.707107f,.707107f),new(-1,0),new(-.707107f,-.707107f)];
    Actor? Swimmer(Actor a)=>a.Water!=null?a:a.Guardian!=0&&world.Get(a.Guardian) is {Water:not null} guardian?guardian:null;
    Facing IntoHill(Mine vein){
        var mouth=world.Sites[vein.Mouth];var peak=world.Sites[vein.Site];
        return Motion.Direction(peak.X-mouth.X,peak.Y-mouth.Y);
    }
    int ConversationPartner(Actor a){
        if(a.Party is not {Stage:OutingStage.Pause} o)return a.Playmate!=0?a.Playmate:a.Focus;
        int i=Speaker(o,FieldTime-a.Since);
        return o.Members[i]==a.Id?o.Members[(i+1)%o.Members.Count]:o.Members[i];
    }
    Facing FieldHeading(Actor a,FieldCycle cycle,V v,Facing travel){
        Facing Toward(V pt)=>Motion.Direction(pt.X-v.X,pt.Y-v.Y,travel);
        switch(cycle){
            case FieldCycle.Mine:return IntoHill(world.Mines[a.InMine]);
            case FieldCycle.Wait when world.Mines.TryGetValue(a.QueueMine,out var task)&&task.Mouth>=0:
                return IntoHill(task);
            case FieldCycle.Watch when sentries.TryGetValue(a.Id,out var guard)&&guard.Mouth>=0:
                return (Facing)(((int)IntoHill(guard)+4)%8);
            case FieldCycle.Swim:
                var m=world.Maps[current];
                var swimmer=Swimmer(a)!;
                int step=World.SwimStep(m,world.Cell(swimmer.Site),swimmer.Water!.Shore);
                if((uint)step<m.Cells.Length)return Toward(CellScreen(m,step));
                break;
            case FieldCycle.Offer when sellers.TryGetValue(a.Id,out var stall):return stall.North?Facing.North:Facing.South;
            case FieldCycle.Offer:case FieldCycle.Salute:
                int id=ConversationPartner(a);
                if(!sellers.ContainsKey(a.Id)&&id>0&&world.Get(id) is {Moving:false} companion&&companion.Site==a.Site)
                    return Toward(socialFeet.GetValueOrDefault(id,Screen(companion.X,companion.Y)));
                break;
        }
        return travel;
    }
    float StrikeBearing(Actor worker,Mine vein){
        if(mineViewYaw is {} inspected)return inspected;
        var mouth=world.Sites[vein.Mouth];var peak=world.Sites[vein.Site];
        float main=Bearing(peak.X-mouth.X,peak.Y-mouth.Y,worker.Facing);
        // Workers face a facet of the seam, inside the peak. The angle stays
        // fixed throughout the stroke and is stable across saves and follows.
        return main+(((Mix(worker.Id,vein.Site)&65535)/65535f)-.5f)*.67f;
    }
    float FieldYaw(Actor a,FieldCycle cycle,V v,Facing fallback){
        float Hill(Mine m){
            var p=world.Sites[m.Mouth];var q=world.Sites[m.Site];
            return Bearing(q.X-p.X,q.Y-p.Y,fallback);
        }
        if(cycle==FieldCycle.Mine)return StrikeBearing(a,world.Mines[a.InMine]);
        if(cycle==FieldCycle.Wait&&world.Mines.TryGetValue(a.QueueMine,out var wait)&&wait.Mouth>=0)return Hill(wait);
        if(cycle==FieldCycle.Wait&&a.Party is {} party){
            // Turn to greet a companion on the last few steps of the approach.
            V nearest=V.Zero;float reach=144*zoom,best=reach*reach;
            foreach(int id in party.Members){
                if(!socialFeet.TryGetValue(id,out var foot)||world.Get(id) is not {Moving:true})continue;
                var offset=foot-v;
                float d=offset.X*offset.X+4*offset.Y*offset.Y;
                if(d<best){nearest=offset;best=d;}
            }
            if(nearest!=V.Zero)return Bearing(nearest.X,nearest.Y,fallback);
        }
        if(cycle==FieldCycle.Watch&&sentries.TryGetValue(a.Id,out var guard)&&guard.Mouth>=0)return Hill(guard)+Mathf.Pi;
        if(cycle==FieldCycle.Swim){
            var m=world.Maps[current];var swimmer=Swimmer(a)!;
            int next=World.SwimStep(m,world.Cell(swimmer.Site),swimmer.Water!.Shore);
            if((uint)next<m.Cells.Length){
                V delta=CellScreen(m,next)-v;
                return Bearing(delta.X,delta.Y,fallback);
            }
        }
        if(cycle is FieldCycle.Salute or FieldCycle.Offer){
            if(sellers.TryGetValue(a.Id,out var stall)){
                float turn=(.16f+.04f*(Mix(a.Id,a.Site)%10))*stall.Side;
                return stall.North?turn:Mathf.Pi-turn;
            }
            int id=ConversationPartner(a);
            if(id>0&&world.Get(id) is {Moving:false} friend&&friend.Site==a.Site){
                var pos=world.MotionAt(friend,Math.Min(carry,1));
                var delta=socialFeet.GetValueOrDefault(friend.Id,Screen(pos.X,pos.Y))-v;
                return Bearing(delta.X,delta.Y,fallback);
            }
        }
        return RouteYaw(a,fallback);
    }
    double FieldTime=>world.Tick+Math.Min(carry,1);
    V FieldFoot(Actor a,V v){
        if(a.MeetWaiting&&meetCast.TryGetValue(a.Id,out var attendee)&&attendee.Motion is {} step)
            return Screen(step.X,step.Y);
        if(formation.TryGetValue(a.Id,out var spot))return spot.Foot;
        if(Swings(a)){
            var ore=world.Mines[a.InMine];
            float yaw=StrikeBearing(a,ore);
            var axis=new V(Mathf.Sin(yaw),-Mathf.Cos(yaw));
            // Keep the worker beneath the peak, behind its depth plane. The
            // entrance is for arrivals and the queue, never for an active shift.
            return CellScreen(world.Maps[current],world.Cell(ore.Site))+new V(-axis.X*8,-7-axis.Y*2)*zoom;
        }
        if(sellers.TryGetValue(a.Id,out var stall))return Screen(stall.X,stall.Y);
        if(Swimmer(a) is {Rescue:null,Water:{Shore:>=0} swim} swimmer){
            var m=world.Maps[current];int c=world.Cell(swimmer.Site);
            int next=World.SwimStep(m,c,swim.Shore);
            if((uint)next<m.Cells.Length)
                return v.Lerp(CellScreen(m,next),Math.Clamp((float)((swim.Swam%World.TickRate+(swim.Stamina>0?Math.Min(carry,1):0))/World.TickRate),0,1));
        }
        return v;
    }
    FieldCycle? Activity(Actor a){
        if(!world.Wild&&a.Act is not (Work.Talk or Work.Teach or Work.Learn)&&!a.Corresponding)return null;
        if(a.Rescuing!=0)return FieldCycle.Rescue;
        if(Swimmer(a) is {Water:{} w} swimmer)
            return w.Stamina<=0||w.Shore<0||swimmer.Rescue is {} f&&FieldTime>=f.Reach?FieldCycle.Distress:FieldCycle.Swim;
        if(Swings(a))return FieldCycle.Mine;
        if(a.Encounter!=null)return null;
        if(!a.Child){
            if(a.Act==Work.Construct&&!a.Moving&&world.MemberOf(a)?.SiteWork?.Builder==a.Id)return FieldCycle.Construct;
            if(a.BuildingUntil>world.Tick)return FieldCycle.Build;
            if(a.QueueMine>=0)return FieldCycle.Wait;
            if(a.Cargo.Count>0&&(!a.Moving||a.Mode is not (Way.Boat or Way.Sword)))return FieldCycle.Carry;
            if(!a.Moving&&a.TalkWith==0&&sentries.ContainsKey(a.Id))return FieldCycle.Watch;
        }
        if(a.Moving||a.Guardian>0&&world.Get(a.Guardian) is {Moving:true}||a.Playmate!=0&&World.WalkingToPlay(FieldTime))return null;
        if(a.Party is {} o)return o.Stage switch{
            OutingStage.Letters=>FieldCycle.Write,
            OutingStage.Pause when o.Activity!=RambleAct.Cultivate=>FieldCycle.Offer,
            OutingStage.Pause=>FieldCycle.Breathe,
            _=>FieldCycle.Wait
        };
        if(!a.Child&&!sellers.ContainsKey(a.Id)){
            if(a.Act==Work.Learn||a.Corresponding&&a.Invitation?.Study=="温习功法")return FieldCycle.Study;
            if(a.Corresponding&&a.Invitation is {} letter)return letter.Study=="整理见闻"?FieldCycle.Write:FieldCycle.Breathe;
            if(a.Act is Work.Talk or Work.Teach or Work.Plea or Work.Reconcile&&FieldTime-a.Since<12)return FieldCycle.Salute;
            if(world.AtBench(a)){
                if(a.Shop.SkillOf(a.Shop.Job).Study!=null)return FieldCycle.Study;
                return a.Shop.Job==Vocation.Forge?FieldCycle.Build:FieldCycle.Write;
            }
        }
        if(sellers.ContainsKey(a.Id)||a.Act is Work.Talk or Work.Teach or Work.Share or Work.Plea||
            a.Pastime==Pastime.Chat)return FieldCycle.Offer;
        if(Sitting(a)||a.Refining||a.Act==Work.Heal)return FieldCycle.Breathe;
        return null;
    }
    bool FieldActor(Actor a,V v,float size,Facing side){
        bool interacting=socialParts.TryGetValue(a.Id,out var exchange)&&Swimmer(a)==null;
        if((interacting?FieldCycle.Offer:Activity(a)) is not {} cycle)return false;
        int stage=RescueAge(a);
        if(stage<2&&cycle>=FieldCycle.Build&&cycle!=FieldCycle.Study)return false;
        double t=FieldTime;
        double time=(t-a.Since)/World.TickRate;
        if(cycle==FieldCycle.Construct){
            DrawBuilder(a,v,size,stage,Math.Max(0,time),world.MemberOf(a)!.SiteWork!.Stage);
            rendered.Add((v,a.Id,false));return true;
        }
        double fps=cycle switch{
            FieldCycle.Mine=>stage==3?20:24,FieldCycle.Build=>8,FieldCycle.Carry=>stage==3?6.4:8,
            FieldCycle.Wait=>2,FieldCycle.Salute=>6.67,FieldCycle.Study=>3.4,FieldCycle.Write=>6,
            FieldCycle.Watch=>2.4,FieldCycle.Offer=>4.5,FieldCycle.Breathe=>2.8,FieldCycle.Distress=>5,_=>7
        };
        double sample=Math.Max(0,time)*fps+(cycle is FieldCycle.Build or FieldCycle.Mine or FieldCycle.Salute?0:a.Id%8);
        bool together=cycle==FieldCycle.Breathe&&a.Party?.Stage==OutingStage.Pause;
        if(together)sample=Math.Max(0,time)*fps+(a.Id%5)*.12;
        if(!interacting)side=FieldHeading(a,cycle,v,side);
        bool seated=interacting&&a.Party is {Stage:OutingStage.Pause} rest&&RestingTogether(rest.Activity);
        float yaw;
        if(seated||together||interacting&&a.Party is {Stage:OutingStage.Pause,Activity:RambleAct.Guard}&&exchange.Lead){
            yaw=SeatHeading(a,v);
            // Keep the last facing for departure. The seated root itself never
            // consumes the animated turning state of a walking character.
            turns[a.Id]=(yaw,t,sceneFrame);
            if(seated&&(agents.Count>=400||zoom<.48f)&&!sellers.ContainsKey(a.Id)){
                // No visible hand props at this scale. Keep the real seated
                // keyframes, bypass the tool, contact and second camera pass.
                DrawLand(world.OutfitOf(a),stage,v,size,yaw,exchange.Pose,a.Devil,null,Grouped(a));
                rendered.Add((v,a.Id,false));return true;
            }
            if(seated)exchange=LookAcross(a,v,yaw,exchange);
            if(command=="ramble-film")CheckFixedSeat(a,v,yaw,exchange.Pose);
        }else yaw=FaceActor(a,interacting?Bearing(exchange.Facing.X,exchange.Facing.Y,side):FieldYaw(a,cycle,v,side));
        var view3=FlightStage.Camera(yaw);
        var forward=new V(Mathf.Sin(yaw),-Mathf.Cos(yaw));
        var pose=cycle==FieldCycle.Carry&&a.Moving?StepPose(a,stage,true):
            AirPose.Field(cycle,cycle==FieldCycle.Carry?2:sample);
        if(cycle==FieldCycle.Study&&stage<2)pose=ReadPose(t+a.Id);
        if(interacting)pose=exchange.Pose;
        var look=world.OutfitOf(a);
        bool group=Grouped(a)&&cycle is not (FieldCycle.Mine or FieldCycle.Build or FieldCycle.Carry or FieldCycle.Study or FieldCycle.Write);
        V tip=cycle is FieldCycle.Mine or FieldCycle.Build or FieldCycle.Write?
            Sky.Point(Sky.Model(look,stage),pose,view3):default;
        bool toward=forward.Y>0;
        V point=v+tip*size;
        PixelArt.Sprite? foreground=null;
        V propAt=default;
        void ToolRest(PixelArt.Sprite prop,V at){
            if(toward){foreground=prop;propAt=at;}
            else batch.Draw(prop,at,size,Colors.White);
        }
        if(a.Devil)batch.Draw(art.Glow,v-new V(0,14*size),size,new Color("b61b23a8"));
        switch(cycle){
            case FieldCycle.Mine:{
                var mine=world.Mines[a.InMine];
                ToolRest(art.Shelves[mine.Grade],point+new V(0,4.3f)*size);
                break;
            }
            case FieldCycle.Build:{
                if(a.BuildingUntil>world.Tick){
                    float progress=(float)Math.Clamp((FieldTime-a.Since)/Math.Max(1,a.BuildingUntil-a.Since),0,1);
                    V offset=new V(forward.X>=0?-13:13,-5)*size;
                    batch.Draw(art.ShoreRocks[1],v+offset,size*(.7f+.5f*progress),Colors.White);
                    if(progress>.55f)batch.Draw(art.CliffDoor,v+offset,size*.62f,Colors.White);
                    ToolRest(art.Timber,point+new V(0,9.5f)*size);
                }else ToolRest(art.Anvil,point+new V(0,11.6f)*size);
                break;
            }
            case FieldCycle.Write:
                ToolRest(art.Desk,point+new V(0,15.3f)*size);
                break;
            case FieldCycle.Breathe:
                if(zoom>.68f||together){
                    float rise=(float)(sample%8)/8;
                    float breath=MathF.Sin(rise*Mathf.Tau);
                    batch.Draw(art.Glow,v-new V(0,12)*size,size*(.58f+.11f*breath),
                        together?new Color(.57f,.99f,.86f,.34f+.12f*breath):new Color("6ddcc232"));
                }
                break;
        }
        bool behind=false;
        float counterSize=size;
        if(cycle==FieldCycle.Offer&&sellers.TryGetValue(a.Id,out var stall)){
            behind=stall.North;
            int code=a.Asks is {Count:>0}?a.Asks[0].Product/32:-1;
            int kind=code<0?a.Id%3:code==Exchange.Pill?0:code>Exchange.Pill||code>=Formula.All.Length&&code<Exchange.Sword?1:2;
            foreground=stall.Mirrored?art.Stalls[kind].Mirrored():art.Stalls[kind];
            counterSize=size*stall.Size;
            propAt=v+new V(4*stall.Side,behind?-11:11)*size;
            if(behind)batch.Draw(foreground.Value,propAt,counterSize,Colors.White);
        }
        void Impact(){
            if(cycle is not (FieldCycle.Mine or FieldCycle.Build))return;
            bool mine=cycle==FieldCycle.Mine;
            double after=mine?sample%32-21:sample%8-6;
            if(after>=0&&after<(mine?9:2))
                Chips(point,mine?size:size*.7f,mine?after:after*3,forward,mine?world.Mines[a.InMine].Grade:0,(int)(sample/(mine?32:8)));
        }
        if(a.Id==selected&&cycle is FieldCycle.Mine or FieldCycle.Build or FieldCycle.Write)
            focusContact=point;
        if(forward.Y<0)Impact();
        if(behind)MarkProp(new(foreground!.Value,propAt,counterSize,0,Market:a.Site));
        if(interacting&&a.Party?.Stage==OutingStage.Pause)RambleGround(a,v,size);
        // The far hand passes behind the head when viewed from the back.
        bool farHand=seated&&forward.Y<-.38f&&a.Party!.Activity is
            RambleAct.Tea or RambleAct.Wine or RambleAct.Picnic or RambleAct.Shade or RambleAct.Poetry or RambleAct.Arts;
        if(farHand)SocialContact(a,exchange,v,size,view3,look,stage,group);
        DrawLand(look,stage,v,size,yaw,pose,a.Devil,interacting&&!seated?a.Wearing(BodySlot.Weapon):null,group);
        if(interacting&&!farHand)SocialContact(a,exchange,v,size,view3,look,stage,group);
        if(!behind&&foreground is {} prop)batch.Draw(prop,propAt,counterSize,Colors.White);
        if(forward.Y>=0)Impact();
        if(sellers.ContainsKey(a.Id)&&cycle==FieldCycle.Offer){
            if(!behind)MarkProp(new(foreground!.Value,propAt,counterSize,0,Market:a.Site));
            KeepVisible(v-new V(0,8)*size);
            KeepVisible(v-new V(0,22)*size);
        }
        if(cycle is FieldCycle.Swim or FieldCycle.Distress)
            WaterContact(v,size,stage,sample,forward,cycle==FieldCycle.Swim);
        rendered.Add((v,a.Id,false));
        return true;
    }
    // The shader clips the skinned mesh at the water plane. Short, broken crests
    // sit in front of that seam. The hand stroke drives a separate small wake.
    void WaterContact(V foot,float size,int stage,double sample,V heading,bool swimming,float strength=1){
        if(zoom<.52f||strength<=0)return;
        batch.Flush();
        float unit=size*(stage switch{0=>.66f,1=>.84f,_=>1});
        float t=(float)(sample%8)*Mathf.Tau/8;
        float wave=MathF.Sin(t);
        void Crest(float x,float y,float length,float bend,float thickness,Color colour){
            var mid=foot+new V(x,y)*unit;
            V left=mid+new V(-length,-bend)*unit,right=mid+new V(length,-bend*.61f)*unit;
            var high=mid-new V(0,thickness*unit);
            DrawColoredPolygon([left,high,right,mid],new Color(colour,colour.A*strength));
        }
        Crest(-.4f,.9f,6.6f,.74f,1.05f,new Color("164c63a3"));
        Crest(.6f,.96f,4.7f+.68f*wave,.54f,.53f,new Color("92dedbb5"));
        if(zoom<1.14f)return;
        for(int i=0;i<2;i++){
            int sign=i*2-1;
            float ripple=(float)((sample/4+i*.57)%1);
            float spray=.5f+.5f*MathF.Sin(t+sign*1.57f);
            float trail=swimming?4.2f*ripple:0;
            float x=sign*(5+3*ripple)-heading.X*trail;
            float y=.45f+1.16f*ripple-heading.Y*.53f*trail;
            Crest(x,y,1.44f+spray*1.3f,.45f,.54f,new Color(.79f,.96f,.92f,.7f*(1-ripple)));
            Crest(x+sign*.82f,y-1.49f,1.19f,.14f,.32f,new Color(.74f,.95f,.95f,.57f*spray));
            if(spray>.61f){
                var drop=foot+new V(x+sign*1.9f,-.25f-2.3f*(1-ripple)*ripple*4)*unit;
                DrawCircle(drop,.34f*unit,new Color(.75f,.95f,.91f,spray*strength*.84f));
            }
        }
    }
    void Chips(V at,float size,double frame,V forward,int grade,int swing){
        if(zoom<.42f)return;
        float t=(float)frame/9;
        for(int k=0;k<4;k++){
            var pos=at+new V((k-1.6f)*5,-6-k)*size*t;
            batch.Draw(art.Glow,pos,size*(.08f+.21f*t),new Color(.99f,.86f,.63f,.37f*(1-t)));
        }
        batch.Flush();
        for(int i=0;i<10;i++){
            uint h=Mix(i,swing+17);
            float x=((int)(h%37)-18-3*forward.X)*t;
            float y=(39*t-21-(h>>11)%22-4*forward.Y)*t;
            if(y>4)continue;
            V a=at+new V(x,y)*size;
            float r=(.4f+(h>>8)%5*.15f)*size*(1-.47f*t);
            Color cl=i%4==0?minerals[grade]:i%3==0?new("ffe2a0"):new("9f8c6d");
            V d=new V(r,0).Rotated(i+7*t);
            batch.SolidQuad(a-d,a+d.Orthogonal(),a+d*1.68f,a-d.Orthogonal()*.7f,cl);
        }
        batch.Flush();
        if(t<.16f)DrawCircle(at,(1.6f-t*5)*size,new Color("fff6b0"));
    }
}
