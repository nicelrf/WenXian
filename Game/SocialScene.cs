using Godot;
using WenXian.Sim;
using S=WenXian.Game.SocialPose;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // A conversation has a beginning and an end. Which side opens a topic
    // depends on the speakers, not the order in which the map draws them.
    ExchangePose Discussion(Actor a,Actor b,double t,bool young){
        bool warm=a.Family?.Mate==b.Id||a.Affinity(b.Id)>=55&&b.Affinity(a.Id)>=55;
        if(young)return new(
            Keys(t,(0,S.Rest),(.15,S.Wave),(.32,S.Point),(.46,S.Cheer),(.63,S.Listen),(.85,S.Nod),(1,S.Rest)),"讲山中见闻",
            Keys(t,(0,S.Rest),(.23,S.Look),(.39,S.Think),(.54,S.Explain),(.71,S.OpenArms),(.85,S.WaveBack),(1,S.Rest)),"听故事回话");
        if(t<.14){
            double u=t/.14;
            if(a.Teacher==b.Id)return new(Salutation(u,true),"问候师父",SaluteBack(u),"回应弟子");
            if(b.Teacher==a.Id)return new(SaluteBack(u),"回应弟子",Salutation(u,true),"问候师父");
            if(warm)return new(WaveTo(u),"招呼旧识",Answer(u,S.Look,S.Invite,S.Nod),"欣然应邀");
            return new(Salutation(u),"抱拳请教",SaluteBack(u),"还礼相迎");
        }
        if(t>=.86){
            double u=(t-.86)/.14;
            return new(ActOut(u,S.Pledge,S.Thank,S.Nod),"谢过指点",warm?WaveTo(u):SaluteBack(u),"作别道友");
        }
        double beat=(t-.14)*4/.72;
        int i=(int)beat;
        double f=beat-i;
        bool first=(world.BehaviorNature(a).Social>=world.BehaviorNature(b).Social)==(i%2==0);
        var p=first?a:b;var q=first?b:a;
        uint sample=World.IdentityRoll(a.Id,b.Id,unchecked((int)a.Since));
        // Let both voices develop an idea, ask for clarification and try it out.
        int topic=((int)(sample%4)+i)%4;
        bool direct=world.BehaviorNature(p).Candor>55;
        var listen=world.BehaviorNature(q).Curiosity>55?S.Think:S.Listen;
        ExchangePose pair=topic switch {
            0=>new(ActOut(f,S.Explain,direct?S.OpenArms:S.Point,S.Explain),"讲述见闻",
                   Answer(f,S.Listen,listen,S.Nod),"倾听见闻"),
            1=>new(ActOut(f,S.Think,direct?S.Point:S.Explain,S.Listen),"提出疑问",
                   Answer(f,S.FoldArms,S.Think,S.Explain),"思索作答"),
            2=>new(ActOut(f,S.Form,S.Teach,S.Form),"演示法诀",
                   Answer(f,S.Look,S.Mimic,S.Form),"依样掐诀"),
            _ when warm=>new(ActOut(f,S.Explain,S.Cheer,S.Pledge),"畅叙心得",Applaud(f),"抚掌称许"),
            _=>new(ActOut(f,S.Fist,S.Point,S.Explain),"比划招式",
                   Answer(f,S.Think,S.Fist,S.Nod),"揣摩招意")
        };
        return first?pair:new(pair.B,pair.Second,pair.A,pair.First);
    }
    static ExchangePose Lesson(double t){
        if(t<.12){
            double u=t/.12;
            return new(Answer(u,S.FoldArms,S.Invite,S.Nod),"示意上前",Salutation(u,true),"拜请授业");
        }
        if(t>=.87){
            double u=(t-.87)/.13;
            return new(ActOut(u,S.Teach,S.Comfort,S.Nod),"叮嘱要领",Answer(u,S.Listen,S.Thank,S.Bow),"致谢行礼");
        }
        double beat=(t-.12)*4/.75;
        double f=beat-(int)beat;
        return (int)beat switch{
            0=>new(ActOut(f,S.Teach,S.Point,S.Explain),"指点要领",Answer(f,S.Listen,S.Think,S.Nod),"凝神听讲"),
            1=>new(ActOut(f,S.Form,S.Teach,S.Form),"演示起式",Answer(f,S.Look,S.Mimic,S.Form),"跟练起式"),
            2=>new(Answer(f,S.FoldArms,S.Point,S.Teach),"纠正手势",ActOut(f,S.Form,S.Mimic,S.Think),"试演法诀"),
            _=>new(Answer(f,S.Look,S.Nod,S.ReturnSalute),"检视功课",ActOut(f,S.Form,S.Teach,S.Form),"独演一遍")
        };
    }
    static int Speaker(Outing o,double elapsed){
        // The shortest stop still gives every actual traveller the floor.
        double u=Math.Clamp((elapsed-6)/(World.Month-6),0,1);
        return Math.Min(o.Members.Count-1,(int)(u*o.Members.Count));
    }
    void Circle(Actor p,V here,Outing o){
        if(o.Activity!=RambleAct.Talk){
            if(o.Activity is RambleAct.Flowers or RambleAct.View or RambleAct.Stars&&
               p.Id==RambleHost(o)&&RambleCompanion(p,here,o))return;
            if(o.Activity!=RambleAct.Cultivate){
                RambleCircle(p,here,o);
                if(socialParts.TryGetValue(p.Id,out var part))socialParts[p.Id]=SitTogether(o,part);
            }
            return;
        }
        double t=ActingTime(o)*World.Month;
        int n=o.Members.Count,i=Speaker(o,t),speaker=o.Members[i];
        int other=p.Id==speaker?o.Members[(i+1)%n]:speaker;
        var foot=RambleFoot(other,here);
        AirPose pose;
        string act;
        if(t<6){
            pose=AirPose.Social(S.Salute,EaseSeat(t/3)*EaseSeat((6-t)/3));act="与同伴见礼";
        }else{
            double u=(t-6)*n/(World.Month-6)-i;
            float amount=EaseSeat(u/.32)*EaseSeat((1-u)/.36);
            if(p.Id==speaker){
                int style=(i+o.Leader)%4;
                pose=AirPose.Social(style switch{0=>S.Point,1=>S.OpenArms,2=>S.Teach,_=>S.Explain},amount);
                act=style switch{0=>"指点山路",1=>"讲沿途见闻",2=>"比划心得",_=>"讲述见闻"};
            }else{
                var reaction=((p.Id+i)%4) switch{0=>S.Think,1=>S.Nod,2=>S.Listen,_=>S.Look};
                pose=AirPose.Social(reaction,amount);act="听同伴讲述";
            }
        }
        socialParts[p.Id]=SitTogether(o,new(other,foot-here,pose,act));
    }
    void BeckonTraveller(Actor a,V here,Outing o){
        int target=0;V delta=V.Zero;float best=144*zoom*144*zoom;
        foreach(int id in o.Members){
            if(!socialFeet.TryGetValue(id,out var foot)||world.Get(id) is not {Moving:true} b||
               b.Target!=a.Site||b.AirStep>=0)continue;
            V d=foot-here;
            float r=d.X*d.X+4*d.Y*d.Y;
            if(r<best){target=id;delta=d;best=r;}
        }
        if(target==0)return;
        double phase=((FieldTime-a.Since+a.Id%11)%31)/31;
        var pose=Keys(phase,(0,S.Rest),(.12,S.Wave),(.25,S.Beckon),(.36,S.Wave),(.5,S.Beckon),(.65,S.Rest));
        socialParts[a.Id]=new(target,delta,pose,"招手等候");
    }
    bool NearEnough(Actor lead,V a,V b,float reach){
        var d=a-b;
        if(d.X*d.X+4*d.Y*d.Y>reach*reach*zoom*zoom)return false;
        V c=new(720,450);
        a=(a-c)/zoom+camera;b=(b-c)/zoom+camera;
        if(OpenExchange(a,b))return true;
        // A seller may extend a hand over their own counter. No other prop
        // is exempted from the line-of-sight check.
        return sellers.TryGetValue(lead.Id,out var stall)&&lead.Moment.Kind==Gesture.Trade&&
            Math.Abs(b.X-stall.X)<=31&&Math.Abs(b.Y-stall.Y)<=37&&
            world.Maps[current].LandSegment(a.X,a.Y,b.X,b.Y)&&stall.Ground.Entry(a.X,a.Y,b.X,b.Y)<=1&&
            OpenExchange(a,new(b.X,a.Y))&&OpenExchange(new(b.X,a.Y),b);
    }
    readonly HashSet<Outing> nearbyTeams=[];
    void GatherSocial(){
        if(agents.Count==0||zoom<ActivityZoom&&selected==0)return;
        bool full=zoom>=.55f&&agents.Count<400;
        nearbyTeams.Clear();
        // Do not index a thousand moving parties at map scale. A waiting
        // member still has to see the last few steps of the one arriving.
        if(!full)foreach(var (_,a,_,_) in agents){
            if(a.Party is not {Stage:OutingStage.Walk or OutingStage.Gather} team)continue;
            if(!a.Moving||a.Id==selected||a.Id==following||a.Star)nearbyTeams.Add(team);
        }
        foreach(var (v,a,_,_) in agents){
            if(!full&&a.Moving&&a.Party is {} walk&&!nearbyTeams.Contains(walk))continue;
            if(a.Playmate!=0||a.TalkWith!=0||a.Party is {Stage:not OutingStage.Letters}||
               a.Act is Work.Teach or Work.Learn||a.Moment.Kind!=Gesture.None&&world.Tick-a.Moment.Start<a.Moment.Duration)
                socialFeet[a.Id]=v;
        }
        foreach(var (id,v) in socialFeet){
            if(world.Get(id) is not {} a||a.Moving||a.Encounter!=null||a.BusyField||Distant(a)||
               a.Cargo.Count!=0||formation.ContainsKey(id)||socialParts.ContainsKey(id))continue;
            if(a.Party is {Members.Count:>=2} o){
                if(o.Stage==OutingStage.Pause)Circle(a,v,o);
                else BeckonTraveller(a,v,o);
                continue;
            }
            bool young=a.Playmate!=0&&a.Pastime==Pastime.Chat&&!World.WalkingToPlay(FieldTime);
            bool lesson=a.Act==Work.Teach;
            bool talk=a.TalkWith!=0;
            bool moment=world.TryMoment(a,out var m);
            if(!young&&!lesson&&!talk&&!moment)continue;
            int peer=young?a.Playmate:lesson?a.Focus:talk?a.TalkWith:m.Peer;
            if((moment&&id!=m.Lead)||peer==id||!socialFeet.TryGetValue(peer,out var at)||
               world.Get(peer) is not {} b||b.Moving||b.Encounter!=null||b.BusyField||b.Cargo.Count!=0||
               Distant(b)||formation.ContainsKey(peer)||socialParts.ContainsKey(peer)||a.Site!=b.Site&&!(moment&&m.AtTent)||
               WatchingInside(a)!=WatchingInside(b))continue;
            if(moment){
                if(!WatchingInside(a)&&!NearEnough(a,v,at,m.Kind==Gesture.Spar?178:132))continue;
                float phase=(float)Math.Clamp((FieldTime-m.Start)/m.Duration,0,1);
                Pair(a,v,b,at,EventPoses(m.Kind,phase),m.Kind,phase);
            }else if(young){
                if(b.Playmate!=id||b.Pastime!=Pastime.Chat)continue;
                double u=(FieldTime%World.Month-World.MeetWalk)/(World.Month-2*World.MeetWalk);
                Pair(a,v,b,at,Discussion(a,b,u,true));
            }else{
                if(lesson?(b.Act!=Work.Learn||b.Focus!=id||a.Pending!=b.Pending):
                    (a.Act!=Work.Talk||b.Act!=Work.Talk||b.TalkWith!=id))continue;
                double u=Math.Clamp((FieldTime-a.Since)/Math.Max(1,a.Until-a.Since),0,1);
                Pair(a,v,b,at,lesson?Lesson(u):Discussion(a,b,u,false));
            }
        }
        GatherRoadTalk();
        GatherFoundingInvites();
        GatherWayside();
    }
    void GatherFoundingInvites(){
        if(world.Funds.Count==0)return;
        foreach(var (v,a,_,_) in agents){
            if(a.HostingAssembly==0||a.Moving||a.Encounter!=null||a.Act!=Work.Rest||socialParts.ContainsKey(a.Id))continue;
            float reach=224*zoom,best=reach*reach;
            V delta=default;
            int guest=0;
            foreach(var (foot,b,_,_) in agents){
                if(b==a||b.Child||b.Encounter!=null||b.AirStep>=0||foot.Y<v.Y-9*zoom||WatchingInside(b))continue;
                var d=foot-v;
                float r=d.X*d.X+4*d.Y*d.Y;
                if(r>=best||!NearEnough(a,v,foot,224))continue;
                best=r;delta=d;guest=b.Id;
            }
            if(guest==0)continue;
            double t=((FieldTime-a.Since)%42)/42;
            var pose=AirPose.FoundingInvite(Math.Min(1,t*1.17));
            socialParts[a.Id]=new(guest,delta,pose,"拱手相邀");
        }
    }
    string SocialDetail(SocialPart part)=>part.Verb+"  ·  "+world.Who(part.Other);
    string SocialResponse(Actor actor,SocialPart part){
        if(socialParts.TryGetValue(part.Other,out var peer)&&peer.Other==actor.Id)
            return world.Who(part.Other)+"  ·  "+peer.Verb;
        return "同伴  ·  "+world.Who(part.Other);
    }
}
