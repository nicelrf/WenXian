using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    static readonly Color fighterA=new("934626"),fighterB=new("176951");
    CombatBody? dodgeGuide;
    int terrainHitCount;
    CombatBody? SelectedCombatant(){
        if(view!=Page.Game||placing||compassOpen||world.Get(selected)?.Encounter is not {Live:{} fight} d||
            current!=world.Area[d.Site])return null;
        return selected==d.First?fight.A:fight.B;
    }
    bool GuidingDodge=>dodgeGuide!=null&&ReferenceEquals(dodgeGuide,SelectedCombatant());
    void ToggleDodgeGuide(){
        toastLife=0;
        if(GuidingDodge){dodgeGuide=null;return;}
        if(SelectedCombatant() is not {} body)return;
        string reason=world.DodgeBlock(world.Get(selected)!);
        if(reason!=""){Notice(reason);return;}
        dodgeGuide=body;
    }
    V DodgeOrigin(CombatBody body){
        if(formation.TryGetValue(selected,out var post)&&ReferenceEquals(post.Body,body))return post.Foot;
        var point=BattlefieldPoint(body);
        return Screen(point.X,point.Y);
    }
    void IssueDodge(){
        if(dodgeGuide is not {} body||!GuidingDodge)return;
        var actor=world.Get(selected)!;
        string reason=world.DodgeBlock(actor);
        if(reason!=""){Notice(reason);return;}
        var offset=pointer-DodgeOrigin(body);
        if(offset.Length()<4){Notice("请点向脚边以外，选定闪身方向");return;}
        // Derive the direction from the visible, interpolated foot, then apply
        // that delta to the actual body position on the current simulation tick.
        if(!world.DodgeToward(actor,body.X+offset.X/zoom,body.Y+offset.Y/zoom)){
            Notice("这个方向走不通，请换个方向");return;
        }
        dodgeGuide=null;
        Notice(speed==0?world.PossessedId!=0?"已指明闪身方向，按 0 继续":"已指明闪身方向，按空格继续":"已指明闪身方向");
    }
    void DodgeArrow(CombatBody body,Color color){
        if(!OverMap||pointer.Y is <=85 or >=820)return;
        var foot=DodgeOrigin(body);
        if(foot.Y is <85 or >820||foot.X<0||foot.X>(Inspecting?ProfileLeft:1440))return;
        V delta=pointer-foot;
        float distance=delta.Length();
        if(distance<4)return;
        V forward=delta/distance,side=forward.Orthogonal();
        // Indicate the order's heading. Actual progress depends on each step's terrain.
        V tip=foot+forward*Math.Min(89,distance);
        if(distance>98)DrawDashedLine(tip,pointer,new Color(color,.64f),1.5f,6,true);
        void Arrow(float width,Color c){
            DrawLine(foot,tip,c,width,true);
            if(distance<12)return;
            DrawLine(tip,tip-forward*11+side*6,c,width,true);
            DrawLine(tip,tip-forward*11-side*6,c,width,true);
        }
        Arrow(6,dark);Arrow(2.7f,color);
        DrawArc(pointer,7,0,Mathf.Tau,20,dark,4,true);
        DrawArc(pointer,7,0,Mathf.Tau,20,color,2,true);
    }
    static ExchangeBlow StrikeOf(DuelRound r)=>r.SecondLeads?r.Reply:r.Attack;
    static Color CueColor(string cue)=>cue switch{
        "反击" or "可反击"=>jade,"突进"=>ochre,"连招" or "可连招"=>ochre,
        "预判" or "截击"=>new("305980"),"受击" or "击退"=>red,"群攻"=>ochre,_=>mute
    };
    void FightCue(int x,int y,string cue,int width=54){
        var color=CueColor(cue);
        Fill(x,y-18,width,23,new Color(color,.12f));
        T(x+width/2,y,cue,15,color,width-4,1);
    }
    string BoutSpan(Duel d)=>d.Chase==null?"交锋中":d.Chase.Airborne?"空中追杀":"追逃中";
    string BodyState(CombatBody body,long deadline){
        long now=world.Tick;
        if(body.DodgeUntil>now)return body.DodgeUntil==now+5?"待闪身":"闪避";
        if(body.PushUntil>now)return "击退";
        if(body.RushUntil>now&&body.Cast is {Rush:true} rush&&now>rush.Start&&now>=rush.Release-2&&
            (body.X!=body.PrevX||body.Y!=body.PrevY))return "突进";
        if(body.HitUntil>now)return "受击";
        if(body.Cast is {Resolved:0} cast){
            if(cast.IsArrow){
                double at=CombatTime;
                return at<cast.Release-(cast.Manual?0:BowSpec.LockTicks)?"蓄力":at<cast.Release?"定向":at<cast.Release+1?"离弦":"在途";
            }
            string cue=cast.Counter?"反击":cast.FollowUp?"连招":cast.Rush?"突进":cast.Predicted?"预判":"";
            if(cue!="")return cue;
            if(now<cast.Release)return cast.Kind==CastKind.Melee?"蓄势":"瞄准";
            return cast.Kind switch{CastKind.Bolt=>"在途",CastKind.Melee=>"近击",_=>"施法"};
        }
        if(body.Withdrawing)return "撤离中";
        if(body.Pack is {Deployed:false})return World.SummonWolves;
        if(body.HealRelease>now)return body.HealWolf>0?"疗伤":"增伤";
        if(now+1<deadline&&body.CounterUntil>now)return "可反击";
        if(now+1<deadline&&body.FollowUntil>now)return "可连招";
        if(body.X!=body.PrevX||body.Y!=body.PrevY)return "走位";
        if(body.Pack is {Target:>0,Wolves.Count:>0})return "御狼";
        return body.Casts==0?"戒备":body.Ready>now?"收势":"待机";
    }
    string BattleSummary(Duel d){
        if(d.Live is not {} live)return d.Result;
        if(d.Unit!=null)return WarIntent(d);
        string Action(CombatBody b)=>BodyState(b,live.Deadline)+(b.Cast is {Resolved:0} s?" · "+s.Blow.Move:"");
        return Action(live.A)+"    /    "+Action(live.B);
    }
    (string State,string Note) FighterStatus(Duel d,Actor a){
        if(d.Chase?.Airborne==true&&a.Pilot is {} flight)
            return (a.Id==d.Winner?"追杀":"飞逃",World.WayName(a.Mode)+(flight.Capacity==int.MaxValue?" · 不限":
                $" · {flight.Remaining:0.#} "+(a.Mode==Way.Escape?"里":"格")));
        if(d.Live is not {} live)return (d.Stage(a.Id),"");
        if(d.Unit!=null&&a.Encounter?.Unit is {Out:true} routed)return (routed.Fleeing?"退走中":"已脱身","");
        var body=a.Id==d.First?live.A:live.B;
        string state=BodyState(body,live.Deadline);
        string note=body.Cast is {} cast&&(cast.Resolved==0||state=="突进")?cast.Blow.Move:
            body.Pack is {Deployed:true} pack?$"{pack.Wolves.Count(w=>w.Placed)} 狼在场":body.Ready>world.Tick?"调息中":"";
        if(state is "蓄力" or "定向"&&body.Cast is {} arrow){
            double ticks=Math.Ceiling(arrow.Release-Math.Max(arrow.Start,CombatTime));
            note+=$" {ticks/World.TickRate:0.0}秒";
        }
        if(state=="突进"&&body.Cast is {} action&&(action.Counter||action.FollowUp)){
            string combined=(action.Counter?"反击":"连招")+" · "+note;
            if(Measure(combined,15)<=118)note=combined;
        }
        return (state,note);
    }
    void DrawWatchState(Duel d,Actor a,int y){
        var (state,note)=FighterStatus(d,a);
        FightCue(138,y,state);
        T(202,y,note,15,mute,118);
    }
    void DuelHud(){
        if(world.ActiveDuels.Count==0)return;
        if(world.Get(selected)?.Encounter is not {} d)return;
        if(world.Area[d.Site]!=current)return;
        if(d.CampaignId!=0){
            if(GuidingDodge)DodgeArrow(dodgeGuide!,d.Unit?.Red==true?arenaCoral:arenaMint);
            return;
        }
        if(world.Get(d.First) is not {} first||world.Get(d.Second) is not {} second)return;
        V Foot(Actor a){
            if(formation.TryGetValue(a.Id,out var post))return post.Foot;
            var m=world.MotionAt(a,Math.Min(carry,1));return Screen(m.X,m.Y);
        }
        void Mark(Actor a,Color color){
            V v=Foot(a);
            if(v.X<16||v.X>ProfileLeft-23||v.Y<204||v.Y>788)return;
            GroundRing(v,14*PersonSize,color,2.5f);
            if(d.Chase is not {} trail)return;
            var end=trail.At(a,d.Winner,trail.End);
            V goal=Screen(end.X,end.Y);
            if(v.DistanceTo(goal)<18||goal.X>ProfileLeft-12||goal.X<12||goal.Y<199||goal.Y>797)return;
            DrawDashedLine(v,goal,new Color("122622c6"),4,9,true);
            DrawDashedLine(v,goal,color,2,9,true);
        }
        Color one=fighterA,two=fighterB;
        Mark(first,gold);Mark(second,new Color("90ffe2"));
        var player=selected==d.First?first:second;
        Color accent=selected==d.First?gold:new Color("90ffe2");
        string reason=world.DodgeBlock(player);
        if(SelectedCombatant()?.DodgeUntil==world.Tick+5)reason="已指明方向";
        if(GuidingDodge)DodgeArrow(dodgeGuide!,reason==""?accent:new Color("ff9787"));
        Panel(24,590,494,185,true);
        T(45,619,d.Title+"   ·   "+BoutSpan(d),18,jade,224);
        T(392,619,d.MeetPriority>0?"擂台气血":d.Motive==DuelMotive.Spar?"余分":"气血",15,mute,117,2);
        void Row(Actor a,int y,double loss,Color accent){
            T(46,y,a.Name,17,accent,92);
            DrawWatchState(d,a,y);
            Fill(325,y-9,93,6,line);
            if(loss<1)Fill(325,y-9,93*(float)(1-loss),6,accent);
            var hp=(a.Id==d.First?d.Live?.A:d.Live?.B)?.Meet?.Health;
            T(496,y,hp.HasValue?Math.Ceiling(hp.Value).ToString():$"{(1-loss)*100:0.#}%",16,ink,76,2);
        }
        Row(first,650,d.Reply.Loss,one);Row(second,679,d.Attack.Loss,two);
        Line(45,691,451,line);
        if(d.Chase?.Airborne==true)T(46,735,$"相距 {world.PursuitGap(d):0.0} 格    ·    拉开至 {world.I("airChaseGap")} 格可脱身",16,ink,445);
        else if(d.Chase!=null)T(46,735,d.Result,16,ink,445);
        else T(46,715,"空格"+(speed>0?"暂停":"继续")+"    ·    F6 查看双方",15,mute,446);
        if(Hit(24,590,494,185,OpenDuels))Border(24,590,494,185,jade);
        Btn(413,599,84,30,"详情 F6",OpenDuels,5,14);
        if(d.MeetPriority>0){
            T(45,751,world.Who(d.MeetPriority)+" 执先手签　·　仅可观战　·　10 点止战",15,mute,446);
        }else if(d.Live!=null){
            string note=reason!=""?reason:GuidingDodge?"点地图选方向  ·  Esc 取消":"闪身就绪  ·  E 朝鼠标方向";
            T(45,751,Short(player.Name,5)+"  ·  "+note,15,reason==""?jade:mute,307);
            Btn(356,728,141,33,GuidingDodge?"取消指引  Q":"指引闪身  Q",ToggleDodgeGuide,GuidingDodge?2:reason==""?4:5,15);
        }
    }
}
