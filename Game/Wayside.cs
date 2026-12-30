using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

internal enum Courtesy { Stranger, Respect, Companion, Kin, Master, Sect, Friend, Childhood, Owes, Comfort, Cold, Guardian, Browse }

public partial class Main {
    readonly record struct Passer(Actor Person,V Foot,V Ground,V Position,Facing Facing,bool Vendor);
    readonly record struct Greeting(int Other,int Score,Courtesy Kind,bool Leads,double Phase);
    readonly List<Passer> wayside=[];

    bool AtLeisure(Actor a){
        if(a.Act!=Work.Rest||a.Moving||a.BusyField||a.Refining||a.Devil||a.Encounter!=null||
           a.Cargo.Count>0||a.Plan!=null||a.Party!=null||a.Alert!=null||a.Mind.Interrupted||
           a.TalkWith!=0||a.End<=world.Tick||a.Until<=world.Tick||a.Unloading!=null||a.TaskMine>=0||a.RescueBank>=0||
           WatchingInside(a)||formation.ContainsKey(a.Id)||marchers.ContainsKey(a.Id)||sentries.ContainsKey(a.Id)||
           socialParts.ContainsKey(a.Id)||world.AtBench(a))return false;
        // The traffic solver also reserves stationary feet. Only an actual
        // step aside should interrupt a greeting.
        if(a.Step is {} step&&world.WalkingNow(a)&&(step.X!=step.NextX||step.Y!=step.NextY))return false;
        return !a.Child||a.Guardian!=0&&a.Playmate==0&&a.Pastime is Pastime.None or Pastime.Read;
    }

    // An unresolved slight can cool a greeting even before it is serious
    // enough to break off a visit. A master's grievance is not one's own.
    static bool WaryOf(Actor a,int other){
        if(a.Ties?.Cases is {} cases)foreach(var d in cases)
            if(d.Target==other&&d.Master==0&&(d.Active||d.State==Response.Severed))return true;
        return false;
    }
    double Outgoing(Actor a)=>world.BehaviorNature(a).Score(Work.Talk)+
        (Lore.Types[a.Type][0]=='E'?8:-8)+(a.Goal==2?9:0);
    (Courtesy Kind,bool Lead) GreetingRole(Actor a,Actor b,uint roll){
        if(WaryOf(a,b.Id))return (Courtesy.Cold,true);
        if(WaryOf(b,a.Id))return (Courtesy.Cold,false);
        bool mates=a.Family?.Mate==b.Id&&b.Family?.Mate==a.Id;
        bool junior=a.Family?.Father==b.Id||a.Family?.Mother==b.Id;
        bool parent=b.Family?.Father==a.Id||b.Family?.Mother==a.Id;
        bool school=a.Teacher!=0&&a.Teacher==b.Teacher||world.MemberOf(a) is {} s&&world.MemberOf(b)==s;
        bool friend=a.Friend==b.Id||b.Friend==a.Id||Math.Min(a.Affinity(b.Id),b.Affinity(a.Id))>=40;
        bool close=mates||junior||parent||friend||a.Teacher==b.Id||b.Teacher==a.Id||school;
        bool hurting(Actor p)=>p.GriefUntil>world.Tick||p.Mood<=-35;
        if(hurting(a)!=hurting(b)){
            bool helper=hurting(b);
            if(close||world.BehaviorNature(helper?a:b).Mercy>=75)return (Courtesy.Comfort,helper);
        }
        bool first=Outgoing(a)-Outgoing(b)>((int)(roll%61)-30);
        if(junior||parent)return (Courtesy.Kin,junior);
        if(mates)return (Courtesy.Companion,first);
        if(a.Teacher==b.Id||b.Teacher==a.Id)return (Courtesy.Master,a.Teacher==b.Id);
        if(World.Owed(a,b.Id)!=null)return (Courtesy.Owes,true);
        if(World.Owed(b,a.Id)!=null)return (Courtesy.Owes,false);
        if(a.Links.GetValueOrDefault(b.Id)?.ChildhoodMeetings>=World.FriendsAfter&&
           b.Links.GetValueOrDefault(a.Id)?.ChildhoodMeetings>=World.FriendsAfter)return (Courtesy.Childhood,first);
        if(friend)return (Courtesy.Friend,first);
        bool knownRank=(!a.Hidden||b.Pierced.GetValueOrDefault(a.Id))&&(!b.Hidden||a.Pierced.GetValueOrDefault(b.Id));
        if(school)return (Courtesy.Sect,a.Rank==b.Rank||!knownRank?first:a.Rank<b.Rank);
        if(a.Rank!=b.Rank&&knownRank)return (Courtesy.Respect,a.Rank<b.Rank);
        // Give a newcomer a chance to be welcomed by somebody already here.
        bool visitor(Actor p)=>p.Origin==Origin.Visitor&&world.Tick-p.Start<World.Year;
        return (Courtesy.Stranger,visitor(a)!=visitor(b)?visitor(b):first);
    }

    // Both WalkingTraffic.ByCounter and MarketScene.Browse place a shopper
    // at the same shoulder offsets, using different random streams.
    // A direct segment may hit the table itself. Check around that end only.
    bool AtCounter(Passer host,Passer guest){
        if(host.Person.Site!=guest.Person.Site||guest.Vendor||guest.Person.Child)return false;
        var stall=sellers[host.Person.Id];var v=guest.Ground;
        if(Math.Abs(v.X-stall.X) is <23.99f or >30.01f||
           (v.Y-stall.Middle)*(stall.North?1:-1) is <42.99f or >48.01f||
           guest.Facing!=Motion.Direction(stall.X-MathF.Round(v.X),stall.Y-MathF.Round(v.Y)))return false;
        if(!world.Maps[current].LandSegment(stall.X,stall.Y,v.X,v.Y))return false;
        return world.GroundClear(current,stall.X,stall.Y,v.X,v.Y)||
            stall.Ground.Entry(stall.X,stall.Y,v.X,v.Y)<=1&&
            OpenExchange(host.Ground,new(v.X,stall.Y))&&OpenExchange(new(v.X,stall.Y),v);
    }
    bool OpenExchange(V a,V b)=>world.Maps[current].LandSegment(a.X,a.Y,b.X,b.Y)&&
        world.GroundClear(current,a.X,a.Y,b.X,b.Y);

    // One shared interval per encounter, with independent onset and duration.
    // Matching stays fixed through the rests between gestures. A late viewer
    // or a returning camera therefore sees the very same part of the exchange.
    Greeting ConsiderGreeting(Passer left,Passer right,float distance){
        var a=left.Person;var b=right.Person;
        bool family=a.Child||b.Child,market=left.Vendor||right.Vendor;
        if(family&&(market||a.Child&&b.Child||(a.Child?a.Guardian!=b.Id:b.Guardian!=a.Id)))return default;
        static long FreeFrom(Actor p)=>Math.Max(Math.Max(p.Since,p.Start),p.Moment.Start+p.Moment.Duration);
        long start=Math.Max(FreeFrom(a),FreeFrom(b));
        if(family)start=Math.Max(start,world.Tick-world.Tick%World.Month);
        if(market&&a.Site==b.Site)foreach(var fair in world.Fairs)
            if(fair.Site==a.Site&&fair.Open){start=Math.Max(start,fair.Opens);break;}
        if(world.Tick<start)return default;
        long cycle=(world.Tick-start)/(2*World.Month);
        long begin=start+cycle*(2*World.Month);
        if(FieldTime-begin>=45)return default;
        // Adjacent people can see one another even through concealment.
        // Never roll for discovery from a draw pass.
        if(!family&&(a.Hidden&&!b.Pierced.GetValueOrDefault(a.Id)||b.Hidden&&!a.Pierced.GetValueOrDefault(b.Id))&&
            !world.Within(a,b,1))return default;
        if(market){
            if(!AtCounter(left.Vendor?left:right,left.Vendor?right:left)||WaryOf(a,b.Id)||WaryOf(b,a.Id))return default;
        }else{
            // A displaced bystander cannot greet somebody across a wall or
            // on the other side of a crowded square merely due to screen spacing.
            var delta=left.Position-right.Position;
            if(delta.X*delta.X+4*delta.Y*delta.Y>76*76||!OpenExchange(left.Position,right.Position))return default;
            if((left.Ground.DistanceSquaredTo(left.Position)>.0001f||right.Ground.DistanceSquaredTo(right.Position)>.0001f)&&
               !OpenExchange(left.Ground,right.Ground))return default;
        }
        uint roll=World.IdentityRoll(world.Seed^unchecked((int)begin),a.Id,b.Id);
        var (kind,leads)=family?(Courtesy.Guardian,!a.Child):market?(Courtesy.Browse,left.Vendor):GreetingRole(a,b,roll);
        bool brief=kind is Courtesy.Stranger or Courtesy.Respect;
        if(brief&&(cycle!=0||a.Mind.Bias[(int)Work.Talk]==2||b.Mind.Bias[(int)Work.Talk]==2))return default;
        double chance=brief?Math.Clamp(17+.4*(Outgoing(a)+Outgoing(b)),16,92):cycle==0?94:50;
        if((roll>>8)%100>=chance)return default;
        int span=(brief?14:18)+(int)((roll>>16)%6);
        long onset=begin+6+(roll>>24)%17;
        if(onset+span>Math.Min(a.Until,b.Until))return default;
        int priority=kind switch {
            Courtesy.Guardian or Courtesy.Browse=>4,
            Courtesy.Stranger or Courtesy.Respect=>1,
            Courtesy.Sect=>2,_=>3
        };
        return new(0,priority*10000-(int)MathF.Round(distance),kind,leads,(FieldTime-onset)/span);
    }

    void GatherWayside(){
        wayside.Clear();
        if(zoom<.55f||agents.Count is <2 or >=400||terrainBrush!=null)return;
        foreach(var (foot,a,facing,air) in agents){
            if(air||!AtLeisure(a))continue;
            var ground=(foot-new V(720,450))/zoom+camera;
            var pos=world.MotionAt(a,Math.Min(1,carry));
            wayside.Add(new(a,foot,ground,new((float)pos.X,(float)pos.Y),facing,sellers.ContainsKey(a.Id)));
        }
        if(wayside.Count<2)return;
        // A sweep over actual feet keeps the search local. Choose mutually:
        // a third person cannot hijack a parent's attention or answer twice.
        wayside.Sort(static (a,b)=>a.Ground.X!=b.Ground.X?a.Ground.X.CompareTo(b.Ground.X):a.Person.Id.CompareTo(b.Person.Id));
        Span<Greeting> best=stackalloc Greeting[wayside.Count];best.Clear();
        for(int i=0;i<wayside.Count;i++)for(int j=i+1;j<wayside.Count;j++){
            var a=wayside[i];var b=wayside[j];var d=b.Ground-a.Ground;
            if(d.X>72)break;
            float dist=d.X*d.X+4*d.Y*d.Y;
            // A recessed stall can put its shopper 30 across and 36 down.
            if(dist>(a.Vendor||b.Vendor?78.01f*78.01f:72*72)||dist<14*14)continue;
            // Canonical identity order is independent of viewing direction.
            bool forward=a.Person.Id<b.Person.Id;
            var proposal=forward?ConsiderGreeting(a,b,dist):ConsiderGreeting(b,a,dist);
            if(proposal.Score>best[i].Score)best[i]=proposal with{Other=j,Leads=proposal.Leads==forward};
            if(proposal.Score>best[j].Score)best[j]=proposal with{Other=i,Leads=proposal.Leads!=forward};
        }
        for(int i=0;i<wayside.Count;i++){
            var pick=best[i];
            if(!pick.Leads||pick.Phase is <0 or >=1||best[pick.Other].Other!=i||best[pick.Other].Score==0)continue;
            var a=wayside[i];var b=wayside[pick.Other];
            MeetAt(a.Person,a.Foot,b.Person,b.Foot,pick.Kind,pick.Phase);
        }
    }
}
