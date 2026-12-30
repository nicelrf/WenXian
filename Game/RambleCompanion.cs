using Godot;
using WenXian.Sim;
using S=WenXian.Game.SocialPose;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Keep the presenter's partner fixed for this stop. If the partner
    // leaves the frame don't substitute another person's hand mid-gesture.
    bool RambleCompanion(Actor lead,V here,Outing o){
        if(zoom<.63f||agents.Count>=400)return false;
        double t=RamblePhase(o);
        if(t<.5||t>=.95)return false;
        int mate=lead.Family?.Mate??0;
        bool couple=mate!=0&&o.Members.Contains(mate);
        int id=couple?mate:lead.Friend;
        if(id==0||!o.Members.Contains(id)||id==lead.Id||
           !socialFeet.TryGetValue(id,out var foot)||world.Get(id) is not {} friend||
           friend.Party!=o||friend.Moving||friend.Encounter!=null||friend.BusyField||
           friend.Cargo.Count!=0||formation.ContainsKey(id)||WatchingInside(friend)!=WatchingInside(lead)||
           WaryOf(lead,id)||WaryOf(friend,lead.Id)||!NearEnough(lead,here,foot,104))return false;
        double u=(t-.50)/.45;
        if(o.Activity==RambleAct.Flowers){
            var give=Keys(u,(0,S.LiftCup),(.2,S.Look),(.41,S.Give),(.62,S.Give),(.87,S.Nod),(1,S.Rest));
            var take=Keys(u,(0,S.Look),(.3,S.Listen),(.47,S.Receive),(.63,S.Receive),(.8,S.Sip),(1,S.Rest));
            Pair(lead,here,friend,foot,new(give,couple?"折花相赠":"分花与友",take,"接花轻嗅"),Gesture.Gift,(float)u);
        }else{
            var speak=Keys(u,(0,S.Look),(.25,S.Point),(.46,S.Explain),(.78,S.Listen),(1,S.Look));
            var hear=Keys(u,(0,S.Look),(.24,S.Listen),(.48,S.Nod),(.74,S.Point),(1,S.Look));
            bool night=o.Activity==RambleAct.Stars;
            Pair(lead,here,friend,foot,new(speak,night?"相邀看星":couple?"相伴赏景":"指山话旧",
                hear,night?"指认星辰":couple?"低声相应":"笑谈旧游"),phase:(float)t);
            if(night){
                socialParts[lead.Id]=SitTogether(o,socialParts[lead.Id]);
                socialParts[friend.Id]=SitTogether(o,socialParts[friend.Id]);
            }
        }
        return true;
    }
    void PassWildflower(Actor actor,SocialPart part,V foot,float size,Basis view,Attire look,int stage,bool grouped){
        float u=part.Phase;
        var model=Sky.Model(look,stage,grouped?2:0);
        var here=foot+Sky.SocialHand(model,part.Pose,view,part.Lead?0:-1)*size;
        socialHands[actor.Id]=here;
        if(!socialHands.TryGetValue(part.Other,out var there))return;
        var (start,finish)=part.Lead?(here,there):(there,here);
        float progress=EaseSeat((u-.39)/.20);
        var point=start.Lerp(finish,progress)-V.Down*(size*15*progress*(1-progress));
        batch.Prop(TourPiece.Flower,point,size,-.16f+.32f*progress,opacity:EaseSeat((1-u)/.18));
    }
}
