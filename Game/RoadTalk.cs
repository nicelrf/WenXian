using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using R=WenXian.Game.RoadPose;

namespace WenXian.Game;

public partial class Main {
    readonly Dictionary<int,RoadMotion> roadParts=[];
    readonly HashSet<Outing> roadChecked=[];
    readonly record struct Walker(Actor Person,V Foot,V At,V Forward);
    readonly Walker[] roadWalkers=new Walker[8];
    readonly record struct NearbyPair(int First,int Second,int Score,uint Seed);
    readonly record struct RoadTopic(R Say,string Speech,R Hear,string Reply);

    bool OnEasyRoad(Actor p,V foot,out Walker walker){
        walker=default;
        if(!p.OwnJourney||p.Child||RescueAge(p)<2||p.Passenger||p.Mode!=Way.Field||p.AirStep>=0||
           p.Leg is not {Flight:0,Style:Gait.Stroll or Gait.Travel}||p.Devil||p.BusyField||
           p.Mind.Interrupted||p.Alert!=null||p.Encounter!=null||p.Cargo.Count!=0||
           p.End<=world.Tick||p.Until-FieldTime<=1.7||FieldTime-p.Since<=1.7||
           Distant(p)||socialParts.ContainsKey(p.Id)||formation.ContainsKey(p.Id)||
           marchers.ContainsKey(p.Id)||world.InCampaign(p)||!world.WalkingNow(p)||
           p.Step is not {Wait:false,ClearRoad:false,Stopped:0,KeepRight:false,Bias:0} step)return false;
        var m=world.Maps[current];
        var at=world.MotionAt(p,Math.Min(1,carry));
        int cell=m.CellAt(at.X,at.Y);
        if(!m.Land(cell)||m.Steps.Contains(cell))return false;
        // A narrow file has priority on a one-tile causeway. Also test the
        // shoulders for short trails where the lane solver has no entry.
        if(p.Route is {LaneStart:>0} path&&step.NextCell>=path.LaneStart&&step.NextCell<=path.LaneEnd+1||
           !m.Land(m.Adjacent(cell,0))&&!m.Land(m.Adjacent(cell,1))||
           !m.Land(m.Adjacent(cell,2))&&!m.Land(m.Adjacent(cell,3)))return false;
        var forward=new V((float)(step.NextX-step.X),(float)(2*(step.NextY-step.Y)));
        if(forward.LengthSquared()<.005f)return false;
        walker=new(p,foot,new((float)at.X,(float)at.Y),forward.Normalized());
        return true;
    }

    // Each party visits at most 28 local edges. Score in the party's stable
    // member order. There is no nearest-neighbour scan of the population.
    void GatherRoadTalk(){
        roadChecked.Clear();
        if(socialFeet.Count<2)return;
        foreach(var (id,_) in socialFeet){
            if(world.Get(id)?.Party is not {Stage:OutingStage.Walk,Members.Count:>=2 and <=8} party||
               party.Kind is OutingKind.Raid or OutingKind.Gift||!roadChecked.Add(party))continue;
            int n=0;
            foreach(int member in party.Members){
                if(!socialFeet.TryGetValue(member,out var foot)||world.Get(member) is not {} actor||
                   actor.Party!=party||actor.Target!=party.Target||!OnEasyRoad(actor,foot,out var walker))continue;
                roadWalkers[n++]=walker;
            }
            if(n>=2)RoadGroups(party,n);
            Array.Clear(roadWalkers,0,n);
        }
    }
    void RoadGroups(Outing party,int n){
        long clock=world.Tick+World.IdentityRoll(world.Seed,party.Leader,party.Target)%45;
        int round=unchecked((int)(clock/45));
        double elapsed=clock%45+Math.Min(carry,1);
        if(elapsed>=41)return;
        Span<NearbyPair> choices=stackalloc NearbyPair[28];
        int count=0;
        for(int i=0;i<n;i++)for(int j=i+1;j<n;j++){
            var a=roadWalkers[i];var b=roadWalkers[j];
            if(a.Forward.Dot(b.Forward)<.36f)continue;
            var d=a.At-b.At;
            float gap=d.X*d.X+4*d.Y*d.Y;
            if(gap>=96*96||gap<12*12)continue;
            var p=a.Person;var q=b.Person;
            if(WaryOf(p,q.Id)||WaryOf(q,p.Id)||!OpenExchange(a.At,b.At))continue;
            uint seed=World.IdentityRoll(p.Id,q.Id,unchecked(round*941+party.Target*331));
            int affinity=Math.Clamp(Math.Min(p.Affinity(q.Id),q.Affinity(p.Id)),0,100)/4;
            bool family=p.Teacher==q.Id||q.Teacher==p.Id||p.Family?.Mate==q.Id||
                p.Family?.Father==q.Id||p.Family?.Mother==q.Id||q.Family?.Father==p.Id||q.Family?.Mother==p.Id;
            int score=(int)(seed%53)+affinity+(family?24:0)+(gap<52*52?22:gap<72*72?12:0);
            choices[count++]=new(i,j,score,seed);
        }
        int used=0;
        while(count>0){
            int best=0;
            for(int k=1;k<count;k++)if(choices[k].Score>choices[best].Score)best=k;
            var pair=choices[best];
            choices[best]=choices[--count];
            int mask=(1<<pair.First)|(1<<pair.Second);
            if((used&mask)!=0)continue;
            used|=mask;
            var p=roadWalkers[pair.First];var q=roadWalkers[pair.Second];
            // A third person can listen if both sides are within earshot.
            // Do not take the last member of a second possible pair.
            int third=-1;
            if(n%2!=0&&System.Numerics.BitOperations.PopCount((uint)used)==n-1){
                int k=System.Numerics.BitOperations.TrailingZeroCount((uint)~used);
                var r=roadWalkers[k];
                if(Earshot(p,r)&&Earshot(q,r)){third=k;used|=1<<k;}
            }
            RoadConversation(party,p,q,third,pair.Seed,elapsed);
        }
    }
    bool Earshot(Walker a,Walker b){
        var d=a.At-b.At;
        return d.X*d.X+4*d.Y*d.Y<=84*84&&a.Forward.Dot(b.Forward)>=.36f&&
            !WaryOf(a.Person,b.Person.Id)&&!WaryOf(b.Person,a.Person.Id)&&OpenExchange(a.At,b.At);
    }
    static RoadTopic SceneryTopic(Outing outing)=>outing.Kind switch{
        OutingKind.Sect=>new(R.Ahead,"遥指山门",R.Nod,"听人引荐"),
        OutingKind.Market=>new(R.Explain,"谈起行情",R.Think,"盘算所需"),
        OutingKind.Treasure=>new(R.Caution,"低声商量",R.Nod,"谨记在心"),
        _=>outing.Activity switch{
            RambleAct.Chess or RambleAct.Arts or RambleAct.Spell=>new(R.Teach,"比划招式",R.Think,"揣摩其中变化"),
            RambleAct.Flowers or RambleAct.Paint or RambleAct.View=>new(R.Scenery,"指点沿途风光",R.Glance,"侧耳听景"),
            RambleAct.Skim or RambleAct.Splash or RambleAct.Fish=>new(R.Ahead,"遥指水岸",R.Laugh,"谈起水边趣事"),
            RambleAct.Wine or RambleAct.Tea or RambleAct.Picnic=>new(R.Explain,"商量歇脚处",R.Nod,"点头应和"),
            RambleAct.Chase or RambleAct.Race=>new(R.Wave,"招呼同伴跟上",R.Laugh,"笑着应声"),
            RambleAct.Poetry or RambleAct.Qin=>new(R.Promise,"吟诵旧句",R.Think,"琢磨下一句"),
            RambleAct.Sense=>new(R.Caution,"提醒留意四周",R.Glance,"侧耳听闻"),
            _=>new(R.Ahead,"指点前路",R.Nod,"点头回应")
        }
    };
    RoadTopic AlongTheWay(Outing party,Actor p,Actor q,uint sample){
        if(q.GriefUntil>world.Tick||q.Mood<=-35)return new(R.Promise,"轻声宽慰",R.Nod,"颔首致意");
        if(p.GriefUntil>world.Tick||p.Mood<=-35)return new(R.Glance,"低声倾诉",R.Promise,"出言相慰");
        if(sample%4==0)return SceneryTopic(party);
        if(p.Teacher==q.Id)return new(R.Think,"虚心请教",R.Teach,"随口点拨");
        if(q.Teacher==p.Id)return new(R.Teach,"讲解行功诀窍",R.Nod,"听取教诲");
        if(p.Family?.Mate==q.Id)return new(R.Glance,"侧首絮语",R.Laugh,"含笑相答");
        if(q.Family?.Mother==p.Id||q.Family?.Father==p.Id)return new(R.Caution,"叮嘱小心脚下",R.Nod,"应下叮嘱");
        if(world.BehaviorNature(p).Curiosity>65&&sample%2==0)return new(R.Think,"问起沿途见闻",R.Explain,"说起山中见闻");
        if(p.Affinity(q.Id)>=60&&q.Affinity(p.Id)>=60&&sample%2==1)
            return new(R.Laugh,"笑谈旧事",R.Explain,"接过话头");
        if(sample%3==1)return new(R.Scenery,"指点沿途山色",R.Glance,"侧首听讲");
        if(world.BehaviorNature(p).Social>=63)return new(R.Explain,"兴谈见闻",R.Laugh,"笑着接话");
        return new(R.Glance,"轻声问候",R.Nod,"点头应答");
    }
    void RoadConversation(Outing party,Walker a,Walker b,int extra,uint sample,double elapsed){
        double affinity=Math.Min(a.Person.Affinity(b.Person.Id),b.Person.Affinity(a.Person.Id));
        double first=Outgoing(a.Person),second=Outgoing(b.Person);
        if(first-second<(int)((sample>>7)%81)-40)(a,b)=(b,a);
        double span=Math.Clamp(20+(first+second)*.062+Math.Clamp(affinity,0,100)*.033,19,33);
        double phase=(elapsed-(sample>>13)%9)/span;
        if(phase<=0||phase>=1)return;
        var topic=AlongTheWay(party,a.Person,b.Person,sample>>16);
        bool answer=phase>.53;
        void Join(Walker p,Walker q,R motion,string text,double beat,bool speaker){
            V d=q.At-p.At;d.Y*=2;
            float along=d.Dot(p.Forward),side=d.Cross(p.Forward);
            float signed=side/Math.Max(1,d.Length());
            bool left=Math.Abs(signed)<.12f?p.Person.Id<q.Person.Id:side>0;
            if(along<0&&Math.Abs(signed)<.62f&&motion is R.Glance or R.Explain or R.Nod or R.Think){
                motion=R.Back;text=speaker?"回头搭话":"回首应声";
            }
            float wave=EaseSeat(beat/.35)*EaseSeat((1-beat)/.36);
            float edge=EaseSeat((96-d.Length())/15);
            float time=EaseSeat((Math.Min(FieldTime-p.Person.Since,p.Person.Until-FieldTime)-1.7)/2.6);
            float amount=wave*edge*time;
            if(motion==R.Nod)amount*=.86f+.14f*MathF.Sin((float)beat*Mathf.Tau*2);
            var stride=StepPose(p.Person,RescueAge(p.Person));
            if(stride.First is <StrideBank.Walk or >=StrideBank.Walk+48)return;
            roadParts[p.Person.Id]=new(motion,left,amount);
            socialParts[p.Person.Id]=new(q.Person.Id,q.Foot-p.Foot,stride,text,Phase:(float)phase,Lead:speaker);
        }
        // The listener is already looking at the speaker when the reply
        // begins. Brief neutral strides separate each person's two arcs.
        if(phase<.61)Join(a,b,topic.Say,topic.Speech,phase/.61,true);
        else Join(a,b,R.Glance,"侧首听回应",(phase-.61)/.39,false);
        if(phase<.44)Join(b,a,R.Glance,"听同伴说话",phase/.44,false);
        else Join(b,a,topic.Hear,topic.Reply,(phase-.44)/.56,true);
        // Keep the neutral part of one gesture while the other actor is
        // answering. Skip both if one has left the normal gait cycle.
        int x=a.Person.Id,y=b.Person.Id;
        if(!roadParts.TryGetValue(x,out var firstPose)||!roadParts.TryGetValue(y,out var replyPose)||
           Math.Max(firstPose.Amount,replyPose.Amount)<.01f){
            roadParts.Remove(x);socialParts.Remove(x);
            roadParts.Remove(y);socialParts.Remove(y);return;
        }
        if(extra>=0)Join(roadWalkers[extra],answer?b:a,answer?R.Nod:R.Glance,
            answer?"随声附和":"听两人交谈",answer?(phase-.53)/.47:phase/.53,false);
    }
    bool DrawRoadTalk(Actor p,V foot,float size,Facing facing){
        if(roadParts.Count==0||!roadParts.TryGetValue(p.Id,out var motion))return false;
        bool group=Grouped(p);
        var look=world.OutfitOf(p);
        var model=Sky.Model(look,RescueAge(p),group?agents.Count>=1200?1:2:0);
        var view=FlightStage.StepView(FaceActor(p,RouteYaw(p,facing)));
        var gear=p.Wearing(BodySlot.Weapon);
        var pose=socialParts[p.Id].Pose;
        if(group)Sky.InGroup(batch,model,look.Dye,false,gear,foot,size,view,pose,agents.Count,road:motion);
        else Sky.RoadWalker(batch,model,look.Dye,gear,foot,size,view,pose,motion);
        rendered.Add((foot,p.Id,false));return true;
    }
}
