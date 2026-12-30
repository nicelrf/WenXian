using Godot;
using WenXian.Sim;
using S=WenXian.Game.SocialPose;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // One shared clock for both sides. The clip holds only this frame's pose,
    // not a second timer that would keep running on pause or survive a cut.
    readonly record struct SocialPart(int Other,V Facing,AirPose Pose,string Verb,
        Gesture Kind=Gesture.None,float Phase=0,bool Lead=false);
    readonly Dictionary<int,SocialPart> socialParts=[];
    readonly record struct ExchangePose(AirPose A,string First,AirPose B,string Second);

    static AirPose Keys(double at,params ReadOnlySpan<(double at,S pose)> keys){
        var left=keys[0];
        for(int i=1;i<keys.Length;i++){
            var right=keys[i];
            if(at<=right.at)return AirPose.Social(left.pose,right.pose,EaseSeat((at-left.at)/(right.at-left.at)));
            left=right;
        }
        return AirPose.Social(left.pose);
    }
    static AirPose ActOut(double u,S first,S main,S end)=>
        Keys(u,(0,S.Rest),(.22,first),(.46,main),(.60,main),(.84,end),(1,S.Rest));
    static AirPose Answer(double u,S first,S main,S end)=>
        Keys(u,(0,S.Rest),(.26,first),(.49,first),(.69,main),(.79,main),(.9,end),(1,S.Rest));
    static AirPose WaveTo(double u)=>Keys(u,(0,S.Rest),(.23,S.Wave),(.38,S.WaveBack),(.53,S.Wave),
        (.68,S.WaveBack),(.83,S.Wave),(1,S.Rest));
    static AirPose DeclinePose(double u)=>Keys(u,(0,S.Rest),(.3,S.Listen),(.46,S.Refuse),(.57,S.ShakeLeft),
        (.68,S.ShakeRight),(.8,S.ShakeLeft),(1,S.Rest));
    static AirPose Applaud(double u)=>Keys(u,(0,S.Rest),(.27,S.ClapOpen),(.39,S.Clap),(.51,S.ClapOpen),
        (.61,S.Clap),(.73,S.ClapOpen),(.84,S.Clap),(1,S.Rest));
    static AirPose Salutation(double u,bool deep=false)=>ActOut(u,S.Salute,deep?S.DeepBow:S.Bow,S.Salute);
    static AirPose SaluteBack(double u)=>Answer(u,S.Listen,S.ReturnSalute,S.Nod);

    void Pair(Actor a,V x,Actor b,V y,ExchangePose poses,Gesture kind=Gesture.None,float phase=0){
        var delta=y-x;
        socialParts[a.Id]=new(b.Id,delta,poses.A,poses.First,kind,phase,true);
        socialParts[b.Id]=new(a.Id,-delta,poses.B,poses.Second,kind,phase,false);
    }
    void MeetAt(Actor lead,V leadAt,Actor peer,V peerAt,Courtesy kind,double phase){
        double t=phase;
        bool lively=world.BehaviorNature(lead).Social>=58;
        ExchangePose poses=kind switch{
            Courtesy.Stranger when lively=>new(WaveTo(t),"挥手招呼",Answer(t,S.Look,S.Nod,S.Listen),"点头致意"),
            Courtesy.Stranger=>new(Salutation(t),"拱手问好",SaluteBack(t),"拱手还礼"),
            Courtesy.Respect=>new(Salutation(t,true),"向前辈行礼",Answer(t,S.Nod,S.Invite,S.Comfort),"抬手免礼"),
            Courtesy.Companion=>new(ActOut(t,S.Beckon,S.Comfort,S.Pledge),"关切道侣",Answer(t,S.Look,S.Pledge,S.Nod),"含笑颔首"),
            Courtesy.Kin=>new(ActOut(t,S.Salute,S.Bow,S.Listen),"向长辈请安",Answer(t,S.Look,S.Comfort,S.Nod),"关照晚辈"),
            Courtesy.Master=>new(Salutation(t,true),"拜见师父",Answer(t,S.Look,S.Teach,S.Nod),"指点弟子"),
            Courtesy.Sect=>new(ActOut(t,S.Fist,S.Salute,S.Nod),"同门见礼",SaluteBack(t),"同门回礼"),
            Courtesy.Friend=>new(WaveTo(t),"招呼故友",Answer(t,S.Look,S.OpenArms,S.Cheer),"迎接故友"),
            Courtesy.Childhood=>new(ActOut(t,S.Wave,S.Cheer,S.Beckon),"招呼儿时玩伴",Applaud(t),"拍手相迎"),
            Courtesy.Owes=>new(ActOut(t,S.Pledge,S.DeepBow,S.Thank),"躬身谢恩",Answer(t,S.Look,S.Invite,S.ReturnSalute),"抬手回礼"),
            Courtesy.Comfort=>new(ActOut(t,S.Listen,S.Comfort,S.Comfort),"温言宽慰",Answer(t,S.Hurt,S.Nod,S.Thank),"点头致谢"),
            Courtesy.Cold=>new(ActOut(t,S.FoldArms,S.ShakeLeft,S.FoldArms),"冷眼相对",Answer(t,S.Look,S.FoldArms,S.ShakeRight),"侧目戒备"),
            Courtesy.Guardian=>new(ActOut(t,S.Beckon,S.Teach,S.Comfort),"俯身叮嘱",Answer(t,S.Look,S.Mimic,S.Nod),"跟着比划"),
            Courtesy.Browse=>new(ActOut(t,S.Beckon,S.Give,S.Explain),"招呼看货",Answer(t,S.Look,S.Think,S.Point),"端详问价"),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
        Pair(lead,leadAt,peer,peerAt,poses);
    }
    static ExchangePose EventPoses(Gesture kind,double t){
        // Hand-off interval .37–.61 is common to the pass, the catch and
        // the single prop. The receiver acknowledges it only after closing.
        ExchangePose Pass(string giving,string taking)=>new(
            Keys(t,(0,S.Rest),(.14,S.Pledge),(.33,S.Give),(.57,S.Give),(.83,S.Nod),(1,S.Rest)),giving,
            Keys(t,(0,S.Rest),(.2,S.Look),(.43,S.Receive),(.66,S.Receive),(.86,S.Thank),(1,S.Rest)),taking);
        return kind switch{
            Gesture.Gift=>Pass("双手赠礼","接礼道谢"),
            Gesture.Pills=>Pass("递上筑基丹","收丹致谢"),
            Gesture.Scroll=>Pass("赠出书卷","接卷拜谢"),
            Gesture.Trade=>Pass("递交货物","接过货物"),
            Gesture.Visit=>new(Salutation(t),"登门拜访",Answer(t,S.Look,S.OpenArms,S.Invite),"迎客叙旧"),
            Gesture.Ally=>new(ActOut(t,S.Fist,S.Pledge,S.Salute),"结为挚友",Answer(t,S.Nod,S.Pledge,S.Salute),"结为挚友"),
            Gesture.Couple=>new(ActOut(t,S.Pledge,S.Bow,S.Pledge),"立约结为道侣",Answer(t,S.Think,S.Bow,S.Pledge),"回礼定情"),
            Gesture.Decline=>new(ActOut(t,S.Pledge,S.OpenArms,S.Bow),"表明心意",DeclinePose(t),"婉拒心意"),
            Gesture.Newborn=>new(ActOut(t,S.Look,S.Comfort,S.Beckon),"照看新生儿",Answer(t,S.Comfort,S.Nod,S.Look),"一同照看"),
            Gesture.Apprentice=>new(Salutation(t,true),"行拜师礼",Answer(t,S.FoldArms,S.Invite,S.Teach),"收徒训勉"),
            Gesture.Reunion=>new(Salutation(t,true),"归门拜见",Answer(t,S.Look,S.OpenArms,S.Comfort),"迎弟子归来"),
            Gesture.Farewell=>new(ActOut(t,S.Beckon,S.Teach,S.Comfort),"临别嘱托",Answer(t,S.Listen,S.DeepBow,S.Pray),"拜别师父"),
            Gesture.Learned=>new(ActOut(t,S.Mimic,S.Salute,S.DeepBow),"学成谢师",Answer(t,S.Look,S.Nod,S.Comfort),"颔首勉励"),
            Gesture.Tend=>new(Keys(t,(0,S.Rest),(.18,S.Form),(.36,S.Heal),(.68,S.Heal),(.85,S.Form),(1,S.Rest)),"运气疗伤",
                Keys(t,(0,S.Hurt),(.3,S.Hurt),(.56,S.Pray),(.77,S.Pray),(.92,S.Thank),(1,S.Rest)),"受助调息"),
            Gesture.Reconcile=>new(ActOut(t,S.Pledge,S.Salute,S.Bow),"拱手言和",Answer(t,S.FoldArms,S.ReturnSalute,S.Nod),"回礼释怨"),
            Gesture.Apology=>new(ActOut(t,S.Salute,S.DeepBow,S.Thank),"躬身致歉",Answer(t,S.Think,S.Invite,S.Nod),"受礼谅解"),
            Gesture.Confront=>new(ActOut(t,S.Fist,S.Point,S.FoldArms),"当面对质",Answer(t,S.FoldArms,S.Explain,S.Refuse),"出言分辩"),
            Gesture.Explore=>new(ActOut(t,S.Look,S.Point,S.Think),"指看遗迹",Answer(t,S.Look,S.Think,S.Explain),"共参遗法"),
            Gesture.Introduce=>new(ActOut(t,S.Invite,S.Point,S.OpenArms),"引荐入宗",Answer(t,S.Look,S.Salute,S.Bow),"入门谢礼"),
            Gesture.Spar=>new(ActOut(t,S.Fist,S.Salute,S.Bow),"收招抱拳",Answer(t,S.Fist,S.Salute,S.Bow),"切磋回礼"),
            Gesture.Rescue=>new(ActOut(t,S.Give,S.Comfort,S.Nod),"救起同道",Answer(t,S.Hurt,S.Thank,S.Bow),"脱险道谢"),
            Gesture.Refuse=>new(ActOut(t,S.Hurt,S.Receive,S.Hurt),"带伤求助",DeclinePose(t),"拒绝救护"),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
