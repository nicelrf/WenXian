using Godot;
using WenXian.Sim;
using R=WenXian.Sim.RambleAct;
using S=WenXian.Game.SocialPose;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    double RamblePhase(Outing o)=>Math.Clamp((FieldTime-o.PauseStart)/Math.Max(1,o.Deadline-o.PauseStart),0,1);
    static int RambleHost(Outing o)=>o.Members.Contains(o.Showman)?o.Showman:o.Leader;
    static int NextGuest(Outing o,int id)=>o.Members[(o.Members.IndexOf(id)+1)%o.Members.Count];
    V RambleFoot(int id,V fallback){
        if(socialFeet.TryGetValue(id,out var p))return p;
        if(world.Get(id) is not {} guest)return fallback;
        var pos=world.MotionAt(guest,Math.Min(carry,1));
        return Screen(pos.X,pos.Y);
    }
    V Outlook(Outing o,V fallback){
        var m=world.Maps[current];
        return (uint)o.ViewCell<m.Cells.Length?CellScreen(m,o.ViewCell):fallback;
    }
    static float RestBeat(float t)=>.5f-.5f*MathF.Cos(t*Mathf.Tau);
    static float RambleFade(float t)=>EaseSeat(t/.10)*EaseSeat((1-t)/.10);
    static float SkipToss(Outing o,Actor p,float t){
        int k=o.Members.IndexOf(p.Id),n=o.Members.Count;
        return Math.Clamp((t-.49f*k/(n-1))/.51f,0,1);
    }
    // Spread responses over all eight places, using the same beat for hands
    // and for the item in them. Adjacent seats don't move in unison.
    static float SeatLag(int place)=>((place*5)%8)*.01f;
    static float GuestBeat(float t,int place)=>Math.Clamp((t-SeatLag(place))/.92f,0,1);
    const float ToastBegin=.14f,ToastEnd=.61f;
    static (float Length,float Interval) ToastTiming(int count){
        float span=ToastEnd-ToastBegin;
        float length=Math.Max(.18f,span/count);
        return (length,(span-length)/(count-1));
    }
    static float ToastLift(float beat)=>EaseSeat(beat/.31f)*EaseSeat((1-beat)/.40f);
    static float DrinkTime(float t,int place)=>Math.Clamp((t-ToastEnd-SeatLag(place))/.32f,0,1);
    void RambleCircle(Actor p,V here,Outing o){
        int host=RambleHost(o),peer=NextGuest(o,host),k=o.Members.IndexOf(p.Id);
        bool star=p.Id==host;
        int other=star?peer:host;
        V towards=RambleFoot(other,here)-here;
        V scene=Outlook(o,here+towards)-here;
        float t=ActingTime(o);
        int place=GuestNumber(o,p.Id);
        float u=GuestBeat(t,place);
        float lilt=RestBeat(t*2+k*.33f);
        string verb;
        AirPose pose;
        AirPose Demonstrate()=>Keys(u,(0,S.Rest),(.15,S.Fist),(.38,S.Form),(.52,S.Teach),(.74,S.Form),(.88,S.Fist),(1,S.Rest));
        switch(o.Activity){
            case R.View:
                towards=scene;
                pose=star?ActOut(t,S.Look,S.Point,S.Skyward):Keys(u,(0,S.Rest),(.2,S.Listen),(.42,S.Look),(.69,S.Skyward),(.87,S.Look),(1,S.Rest));
                verb=star?"指点远山":"举目远眺";break;
            case R.Skim:
                towards=scene;
                float toss=SkipToss(o,p,t);
                pose=Keys(toss,(0,S.Look),(.16,S.Scoop),(.34,S.WindUp),(.41,S.WindUp),(.54,S.Skim),(.68,S.Skim),(.89,S.Look),(1,S.Nod));
                verb=toss<.27?"俯身拾石":toss<.60?"侧身打水漂":"数石子落点";
                break;
            case R.Splash:
                if(u<.31f)towards=scene;
                pose=Keys(u,(0,S.Rest),(.17,S.Scoop),(.28,S.Scoop),(.40,S.Heal),(.54,S.OpenArms),(.69,S.Refuse),(.85,S.Cheer),(1,S.Rest));
                verb=u<.30?"掬水":u<.61?"拨水相戏":"抬袖避水";break;
            case R.Flowers:
                towards=scene;
                pose=star?ActOut(t,S.PlaceStone,S.LiftCup,S.Sip):ActOut(u,S.Look,S.Scoop,S.Point);
                verb=star?"俯身闻花":"指看繁花";break;
            case R.Stars:
                towards=new V((p.Id%3-1)*12+12,8);
                pose=Keys(u,(0,S.Rest),(.18,S.Look),(.36,S.Skyward),(.72,S.Skyward),(.91,S.Look),(1,S.Rest));
                verb=star?"指认星宿":"仰观星斗";break;
            case R.Shade:
                int chatting=o.Members[Math.Min((int)(t*o.Members.Count),o.Members.Count-1)];
                other=p.Id==chatting?NextGuest(o,chatting):chatting;
                towards=RambleFoot(other,here)-here;
                float fanBeat=t*o.Members.Count%1;
                float motion=EaseSeat(fanBeat/.29)*EaseSeat((1-fanBeat)/.29);
                pose=AirPose.Social(S.Fan,p.Id==chatting?S.Explain:(place&1)==0?S.Listen:S.Nod,
                    motion*(p.Id==chatting?1:.25f+.6f*RestBeat(2*t+k*.18f)));
                verb=p.Id==chatting?"摇扇闲谈":"听同伴说笑";break;
            case R.Chase:case R.Race:
                if(rambleFeet.TryGetValue(p.Id,out var run)){
                    towards=run.Aim;
                    if(run.Air)pose=AirPose.Social(S.Fist,S.Form,lilt);
                    else{
                        var model=Sky.Model(world.OutfitOf(p),RescueAge(p),Grouped(p)?2:0);
                        double gait=run.Distance/(BodyScale*StrideBank.Span(model,Gait.Run));
                        pose=AirPose.Track(StrideBank.Walk+24*(int)Gait.Run,24,gait*24);
                        if(run.Speed<1)pose=new(pose.First,0,1-run.Speed);
                    }
                    verb=o.Activity==R.Chase?(star?"回身追逐":"侧身闪避"):run.Air?"御剑折返":"竞速折返";
                }else{
                    pose=t<.5?ActOut(t*2,S.Fist,S.Form,S.Fist):p.Id==o.Winner?ActOut(t*2-1,S.OpenArms,S.Cheer,S.Fist):Applaud(t*2-1);
                    verb=t<.5?"比划步法":p.Id==o.Winner?"举手欢呼":"击掌喝彩";
                }
                break;
            case R.Tea:case R.Wine:{
                if(t<ToastBegin){
                    pose=Keys(t/ToastBegin,(0,S.Rest),(.62,S.Receive),(1,S.LiftCup));verb="捧起茶盏";
                    if(o.Activity==R.Wine)verb="端起酒盏";
                }else if(t<ToastEnd){
                    // Start the next invitation while the last cup is coming
                    // down. Every guest gets time to raise, hold and lower it.
                    int n=o.Members.Count,prior=(place+n-1)%n;
                    int first=o.Members.IndexOf(host);
                    var (length,interval)=ToastTiming(n);
                    float elapsed=t-ToastBegin;
                    float give=ToastLift((elapsed-place*interval)/length);
                    float reply=.78f*ToastLift(((elapsed-prior*interval)/length-.16f)/.84f);
                    int previous=o.Members[(first+prior)%n],next=NextGuest(o,p.Id);
                    float attention=Math.Clamp((elapsed-.46f*length)/interval,0,n-1);
                    int hostTurn=(int)attention;
                    int LookAt(int turn){
                        int caller=o.Members[(first+Math.Min(n-1,turn))%n];
                        return caller==p.Id?next:caller;
                    }
                    int caller=LookAt(hostTurn);
                    V gaze=RambleFoot(caller,here).Lerp(RambleFoot(LookAt(hostTurn+1),here),EaseSeat(attention-hostTurn));
                    if(give+reply>0){
                        V cups=RambleFoot(previous,here).Lerp(RambleFoot(next,here),give/(give+reply));
                        gaze=gaze.Lerp(cups,Math.Max(give,reply));
                    }
                    towards=gaze.Lerp(BoardAt(o,here),.48f)-here;
                    if(Math.Abs(towards.X)>8*zoom)towards.Y*=.55f;
                    other=give>=reply&&give>.04f?next:reply>.04f?previous:caller;
                    pose=AirPose.Social(S.LiftCup,S.Give,Math.Max(give,reply));
                    verb=give>=reply&&give>.04f?(o.Activity==R.Tea?"举盏敬茶":"举杯相邀"):
                        reply>.04f?"举盏回敬":"含笑听谈";
                }else{
                    float sip=DrinkTime(t,place);
                    pose=Keys(sip,(0,S.LiftCup),(.4,S.Sip),(.65,S.Sip),(.84,S.LiftCup),(1,S.Rest));
                    verb=sip>.82f?"放下杯盏":o.Activity==R.Tea?"啜茗回甘":"仰首小酌";
                }
                break;
            }
            case R.Chess:
                if(star||p.Id==peer){
                    float turn=t*4;
                    bool placing=((int)turn%2==0)==star;
                    pose=placing?Keys(turn%1,(0,S.Think),(.42,S.PlaceStone),(.62,S.PlaceStone),(1,S.Think)):AirPose.Social(S.Think,S.Listen,RestBeat(turn));
                    verb=placing?(star?"执黑落子":"执白应手"):"凝神思索";
                }else{
                    float play=t*4;
                    other=((int)play&1)==0?host:peer;
                    var center=BoardAt(o,here);
                    towards=center.Lerp(RambleFoot(other,here),.28f)-here;
                    float beat=play%1;
                    int response=(place+(int)play)%3;
                    float watch=Math.Clamp((beat-SeatLag(place))/.92f,0,1);
                    pose=response switch{
                        0=>Keys(watch,(0,S.Listen),(.32,S.Think),(.55,S.Look),(.84,S.Nod),(1,S.Listen)),
                        1=>Keys(watch,(0,S.Listen),(.37,S.Look),(.71,S.Think),(1,S.Listen)),
                        _=>Keys(watch,(0,S.Listen),(.42,S.Look),(.68,S.Nod),(.86,S.Look),(1,S.Listen))
                    };
                    verb=watch<.48f?"随棋沉思":watch<.65f?"看清落点":response==1?"推敲后手":"颔首会意";
                    if(t>.90f&&o.Winner>0){
                        other=o.Winner;towards=RambleFoot(other,here)-here;
                        pose=ActOut((t-.90f)*10,S.Nod,S.Fist,S.Nod);verb="向胜者道贺";
                    }
                }
                break;
            case R.Qin:
                if(star){
                    towards=new(.14f,1);pose=AirPose.Social(S.Pluck,S.Tune,RestBeat(t*6));verb="按弦拨奏";
                }else if(t>.76f){
                    pose=Applaud(Math.Clamp((t-.76f-SeatLag(place)*.55f)/.195f,0,1));verb="曲终抚掌";
                }else if(place%3==2){
                    pose=AirPose.Social(S.ClapOpen,S.Clap,RestBeat(t*6+place*.04f));verb="随曲击节";
                }else if(place%3==0){
                    pose=AirPose.Social(S.Listen,S.Think,RestBeat(t*2+place*.09f));verb="凝神听弦";
                }else{
                    pose=AirPose.Social(S.Listen,S.Nod,RestBeat(t*3+place*.21f));verb="侧耳和拍";
                }
                break;
            case R.Poetry:
                int line=Math.Min(o.Members.Count-1,(int)(t*o.Members.Count));
                int poet=o.Members[(o.Members.IndexOf(host)+line)%o.Members.Count];
                star=p.Id==poet;
                other=p.Id==poet?NextGuest(o,poet):poet;
                towards=RambleFoot(other,here)-here;
                float verse=t*o.Members.Count-line;
                var listen=((place+line)%3) switch{0=>S.Think,1=>S.Look,_=>S.Nod};
                pose=p.Id==poet?Keys(verse,(0,S.Listen),(.25,S.Pledge),(.52,S.Skyward),(.8,S.Explain),(1,S.Listen)):
                    AirPose.Social(S.Listen,listen,RestBeat(verse));
                verb=p.Id==poet?(line==0?"起句吟诗":"接句咏怀"):"听诗酝酿";break;
            case R.Paint:
                if(star){
                    towards=new(.15f,1);
                    pose=AirPose.Social(S.DipBrush,S.Write,RestBeat(t*5));verb="提笔写山水";
                }else{
                    bool suggest=(place-1)==Math.Min(o.Members.Count-2,(int)(t*(o.Members.Count-1)));
                    towards=RambleFoot(host,here)+V.Down*PersonSize*4-here;
                    double beat=t*(o.Members.Count-1)%1;
                    pose=suggest?Keys(beat,(0,S.Listen),(.26,S.Point),(.5,S.Explain),(.8,S.Nod),(1,S.Listen)):
                        (place&1)==0?AirPose.Social(S.Listen,S.Nod,RestBeat(t*3+place*.13f)):
                        AirPose.Social(S.Look,S.Think,RestBeat(t*2+place*.21f));
                    verb=suggest?(t<.38f?"指点远山":t<.66f?"提议添云":"商议落款"):(place&1)==0?"应声点头":"细看笔意";
                }
                break;
            case R.Picnic:
                other=NextGuest(o,p.Id);
                towards=RambleFoot(other,here).Lerp(BoardAt(o,here),.54f)-here;
                pose=Keys(u,(0,S.Rest),(.17,S.PlaceStone),(.30,S.Give),(.43,S.Receive),(.51,S.LiftCup),(.64,S.Sip),(.8,S.LiftCup),(1,S.Rest));
                verb=u<.19?"拈起点心":u<.42?"请同伴尝鲜":"品尝点心";break;
            case R.Fish:
                towards=scene;
                bool caught=o.Winner==host;
                if(star){
                    pose=Keys(t,(0,S.Rest),(.12,S.Teach),(.22,S.CastRod),(.66,S.CastRod),(.79,S.Teach),(.89,S.CastRod),(1,S.Rest));
                    verb=t<.22?"扬竿抛线":t<.67?"静候鱼讯":caught&&t>.8?"收获鲜鱼":"提竿收线";
                }else{
                    if(t>.76)towards=RambleFoot(host,here)-here;
                    pose=Keys(u,(0,S.Rest),(.16,S.Look),(.33,S.Think),(.60,S.Look),
                        (.71,caught?S.Point:S.Listen),(.85,caught?(p.Id==peer?S.Receive:S.Cheer):S.Nod),(1,S.Rest));
                    verb=t<.67?"岸边观漂":caught?(p.Id==peer?"伸手接鱼":"击掌叫好"):"招呼收竿";
                }
                break;
            case R.Spell:
                pose=star?Demonstrate():Keys(u,(0,S.Rest),(.19,S.Pray),(.37,S.Form),(.53,S.Pray),(.72,S.Heal),(.83,S.Mimic),(1,S.Rest));
                verb=star?"起诀引灵":"结印应和";break;
            case R.Sense:
                pose=ActOut(u,S.Pray,S.Skyward,S.Point);verb="凝神探灵";break;
            case R.Arts:
                pose=star?Demonstrate():ActOut(u,S.Think,S.Mimic,S.Form);verb=star?"演示功诀":"比照推演";break;
            case R.Guard:
                if(!star)towards=-towards;
                pose=star?AirPose.Field(FieldCycle.Breathe,(FieldTime-o.PauseStart)*.28):ActOut(u,S.FoldArms,S.Fist,S.Form);
                verb=star?"静心行气":"戒备护法";break;
            default:return;
        }
        socialParts[p.Id]=new(other,towards,pose,verb,Phase:t,Lead:star);
    }
}
