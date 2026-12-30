using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using R=WenXian.Sim.RambleAct;

namespace WenXian.Game;

public partial class Main {
    // Map units, before projection and depth sorting. These positions belong
    // to this drawing pass. No traveller's route or world coordinates change.
    readonly Dictionary<Outing,V> gatheringSpots=[];
    readonly HashSet<Outing> triedSpots=[];
    static bool RestingTogether(R activity)=>activity is R.Talk or R.Tea or R.Wine or R.Chess or
        R.Qin or R.Poetry or R.Paint or R.Picnic or R.Fish or R.Shade or R.Stars or R.Arts;
    static bool SharesTable(R activity)=>activity is R.Tea or R.Wine or R.Picnic or R.Chess;
    static bool GatherAround(R activity)=>RestingTogether(activity)||activity is
        R.Cultivate or R.Flowers or R.View or R.Skim or R.Splash or R.Spell or R.Guard or R.Sense;
    static int GuestNumber(Outing o,int id)=>
        (o.Members.IndexOf(id)-o.Members.IndexOf(RambleHost(o))+o.Members.Count)%o.Members.Count;
    static V SpotOffset(R act,int i,int n){
        int sign=(i&1)==1?-1:1;
        if(act is R.Qin or R.Paint or R.Arts or R.Guard){
            // A shallow audience arc keeps both sides of the instrument open.
            if(n==2)return i==0?new(-10,-6):new(14,5);
            if(i==0)return new(0,n<6?-9:-12);
            if(i<=2)return new(sign*22,n<6?2:-6);
            if(n<=5)return n==4?new(0,15):new(sign*12,18);
            if(i<=4)return new(sign*(n==6?24:30),12);
            if(n==6||i==7)return new(0,n==6?16:20);
            return new(sign*(n==7?11:16),n==7?18:19);
        }
        if(act is R.Skim or R.Splash or R.Fish or R.View){
            if(n==2)return new(i==0?-10:10,0);
            // Offset the second row so it looks through the gaps in front.
            int front=n<=5?3:n<=7?4:5;
            if(i<front){
                int x=sign*((i+1)/2)*18+(front==4?9:0);
                return new(x,2-Math.Abs(x)*.18f);
            }
            int j=2*(i-front)-(n-front-1);
            return new(j*10+(n==4||n==6||n==8?-7:0),-22+Math.Abs(j));
        }
        float span=act switch{R.Chess=>16.9f,R.Tea or R.Wine=>17.8f,R.Picnic=>18.6f,R.Spell=>23,_=>15.6f};
        if(n<=3)return i==2?new(0,SharesTable(act)?-10.6f:-12):new(i==0?-span:span,n==2?0:3);
        // Follow the rim in speaking order. Keep both players within reach of
        // the board. Six or more guests share the near edge as well.
        int back=n is 4 or 6?2:3;
        if(act==R.Chess&&i>0&&i<=back+1)i=i==1?back+1:i-1;
        if(i==0||i==back+1){
            if(act!=R.Chess)span=Math.Max(span,n switch{4=>18,5=>20,6=>21,_=>23});
            return new(i==0?-span:span,n<=5?4:0);
        }
        if(i<=back){
            float x=(2*i-back-1)*(back==2?9.6f:8.75f);
            return new(x,n==4?-13.5f:n==5?(x==0?-18:-15):x==0?-21:-18.5f);
        }
        int near=n-2-back;
        float dx=(near-1-2*(i-2-back))*(near==2?10.5f:8.7f);
        return new(dx,dx==0?23:19.5f);
    }
    // Called only at the start of the stationary pass. Compact groups share
    // a footprint, yet each participant remains separately selectable.
    void PlaceGatherings(){
        if(zoom<.48f||agents.Count is 0 or >=400||world.Outings.Count==0)return;
        foreach(var (_,p,_,_) in agents){
            if(p.Party is not {Kind:OutingKind.Ramble,Stage:OutingStage.Pause,Members.Count:>=2 and <=8} o||
               !GatherAround(o.Activity)||!triedSpots.Add(o))continue;
            ReserveGathering(o);
        }
    }
    void ReserveGathering(Outing o){
        var map=world.Maps[current];
        int n=o.Members.Count,lead=o.Members.IndexOf(RambleHost(o));
        if(lead<0)return;
        Span<V> starts=stackalloc V[8],anchors=stackalloc V[8],offsets=stackalloc V[8];
        V center=V.Zero;
        for(int i=0;i<n;i++){
            int id=o.Members[(lead+i)%n];
            if(world.Get(id) is not {} p||p.Party!=o||p.Moving||p.Encounter!=null||p.BusyField||
               p.Water!=null||p.InMine>=0||p.Cargo.Count!=0||p.Rescue!=null||p.Rescuing!=0||
               world.OnMap(p)!=current||WatchingInside(p)||sellers.ContainsKey(id)||formation.ContainsKey(id))return;
            var pos=world.MotionAt(p,Math.Min(1,carry));
            if(pos.Airborne)return;
            starts[i]=new((float)pos.X,(float)pos.Y);
            center+=anchors[i]=new V((float)p.X,(float)p.Y);
            offsets[i]=SpotOffset(o.Activity,i,n);
        }
        center/=n;
        // The same small set of candidates is used when the camera returns.
        ReadOnlySpan<(int x,int y)> shifts=[(0,0),(0,-9),(0,9),(-13,0),(13,0),(-15,-12),(15,-12),(-15,12),(15,12),(0,-20),(0,20)];
        foreach(var (x,y) in shifts){
            var at=center+new V(x,y);
            if(!Vacant(at)||!map.Land(map.CellAt(at.X,at.Y))||ObstructsMarket(at,true))continue;
            bool open=true;
            for(int i=0;i<n;i++){
                V to=at+offsets[i];
                // Test the stop against its seat, not an incidental standing
                // slot that the traffic solver may assign on the opposite rim.
                var d=(anchors[i]-to)*new V(1,2);
                var approach=(starts[i]-at)*new V(1,2);
                var member=world.Get(o.Members[(lead+i)%n])!;
                if(d.LengthSquared()>92*92||approach.LengthSquared()>144*144||!Vacant(to)||ObstructsMarket(to,true)||
                    !world.AllowsLeisure(member,current,at.X,at.Y)||!world.AllowsLeisure(member,current,to.X,to.Y)||
                    !OpenExchange(at,to)||!OpenExchange(starts[i],to)){open=false;break;}
            }
            if(!open)continue;
            gatheringSpots[o]=at;
            occupiedFeet[FootBin(at)]=at;
            for(int i=0;i<n;i++){
                V to=at+offsets[i];occupiedFeet[FootBin(to)]=to;
            }
            return;
        }
    }
    // Keep the root tied to the place, even while the speaker changes. Use
    // the planned seat rather than an average of the people still on screen.
    float SeatHeading(Actor a,V here){
        var o=a.Party!;
        int i=GuestNumber(o,a.Id),n=o.Members.Count;
        V seat=SpotOffset(o.Activity,i,n);
        V axis=-seat;
        if(o.Activity is R.Qin or R.Paint or R.Arts or R.Guard){
            axis=i==0?new(.14f,1):SpotOffset(o.Activity,0,n)+V.Down*4-seat;
        }else if(o.Activity==R.Fish){
            axis=Outlook(o,here+V.Down)-here;
        }else if(o.Activity==R.Stars){
            axis=new(-seat.X*.75f,9);
        }else if(agents.Count<400&&zoom>=.48f&&!gatheringSpots.ContainsKey(o)){
            // On obstructed ground the actual gathering may be displaced.
            // Use the whole party's world centre, independent of the crop.
            V sum=V.Zero;
            foreach(int id in o.Members)if(world.Get(id) is {} p)sum+=new V((float)(p.X-a.X),(float)(p.Y-a.Y));
            if(sum.LengthSquared()>4*n*n)axis=sum;
        }
        return Bearing(axis.X,axis.Y,a.Facing);
    }
    static float Glance(V target,float yaw){
        if(target.LengthSquared()<.0001f)return 0;
        float delta=Mathf.AngleDifference(yaw,Bearing(target.X,target.Y,Facing.South));
        return Math.Clamp(delta,-1.05f,1.05f);
    }
    SocialPart LookAcross(Actor a,V here,float yaw,SocialPart part){
        var o=a.Party!;
        float t=ActingTime(o);
        if(t<=0||t>=1)return part;
        int n=o.Members.Count;
        float angle=Glance(part.Facing,yaw);
        // Reconstruct the sweep from the two adjacent turns. Pausing, a
        // camera cut or a skipped frame cannot advance a separate eye timer.
        if(o.Activity is R.Tea or R.Wine){
            angle*=.76f*EaseSeat((t-ToastBegin)/.075f)*EaseSeat((ToastEnd-t)/.075f);
        }else if(o.Activity is R.Talk or R.Shade or R.Poetry){
            float round=o.Activity==R.Talk?(t*World.Month-6)/(World.Month-6):t;
            if(round<=0||round>=1)return part;
            float beat=round*n;
            int now=(int)beat;
            int start=o.Activity is R.Talk or R.Shade?0:o.Members.IndexOf(RambleHost(o));
            int prev=o.Members[(start+now+n-1)%n];
            float before=0;
            if(now>0){
                int target=a.Id==prev?o.Members[(start+now)%n]:prev;
                before=Glance(RambleFoot(target,here)-here,yaw);
            }
            angle=Glance(RambleFoot(part.Other,here)-here,yaw);
            float delay=part.Other==prev?0:(a.Id%5)*.026f;
            angle=Mathf.Lerp(before,angle,EaseSeat((beat-now-delay)/.42))*EaseSeat((n-beat)/.46);
        }else if(o.Activity==R.Chess){
            if(a.Id==RambleHost(o)||a.Id==NextGuest(o,RambleHost(o)))return part;
            angle*=RestBeat(t*4);
        }else if(o.Activity==R.Fish){
            angle*=EaseSeat((t-.76f)/.1);
        }else if(o.Activity==R.Stars){
            angle*=.58f*EaseSeat((RamblePhase(o)-.5)/.08);
        }else if(o.Activity==R.Picnic){
            angle*=EaseSeat((t-.1f)/.14)*EaseSeat((.58f-t)/.15);
        }else if(part.Lead)return part;
        angle*=EaseSeat(Math.Min(t,1-t)/.085);
        return part with{Pose=part.Pose.LookSeated(angle)};
    }
    // The same clock drives hips, hands, contacts and the painted surface.
    static float SeatedTime(float t)=>Math.Clamp((t-.105f)/.79f,0,1);
    static float SeatBlend(float t)=>EaseSeat(Math.Min(t,1-t)/.105);
    float ActingTime(Outing o){
        float t=(float)RamblePhase(o);
        return RestingTogether(o.Activity)?SeatedTime(t):t;
    }
    SocialPart SitTogether(Outing o,SocialPart part){
        if(!RestingTogether(o.Activity)||!part.Pose.IsSocial)return part;
        float t=(float)RamblePhase(o);
        if(t<.105f||t>.895f)return part with{
            Pose=AirPose.Sit(SeatBlend(t)),Verb=t<.5f?"屈膝落座":"起身整衣",Phase=t<.5f?0:1};
        var pose=part.Pose.Seated();
        // Ease from the folded resting pose into a sustained performance.
        // Interrupted holds return to the lap before the knees unfold.
        if(o.Activity is R.Qin or R.Paint or R.Chess or R.Shade or R.Poetry){
            float u=SeatedTime(t);
            float lift=EaseSeat(Math.Min(u,1-u)/.065);
            if(lift<1)pose=new(AirPose.Sit(1).First,pose.Mix<.5f?pose.First:pose.Next,lift);
        }
        return part with{Pose=pose};
    }
}
