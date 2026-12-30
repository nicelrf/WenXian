using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    bool rightDown,steeringMouse;
    long steerTick;
    int windupCell=-1;
    int attackId;
    bool approaching;
    long approachTick;
    string? repeatBlow;
    CombatBody? attackingBody;
    const string ControlCombatHint="上排 1–5 出招，WASD 或右键走位，E 闪身";
    const string HaltHint="退格键停步。交锋中可停止右键连击，Z 撤离。";
    void EndRepeat(){
        if(attackingBody?.Orders is {} order){
            if(approaching)order.Moving=false;
            if(order.Strike==repeatBlow)order.Strike=null;
        }
        approaching=false;attackId=0;repeatBlow=null;attackingBody=null;
    }
    void ReleaseSteering(){
        if(!rightDown)return;
        rightDown=steeringMouse=false;
        if(world.PossessedId!=0)world.DirectX=world.DirectY=0;
    }
    void HaltControl(Actor p){
        ClearHeldDirections();controlAim=false;controlPicker=0;
        world.CancelGreeting();orderUntil=0;
        if(p.Pilot is { } flight){
            if(!flight.Returning)flight.Destination=false;
            return;
        }
        if(p.Encounter is {Live:{} fight} d){
            var self=p.Id==d.First?fight.A:fight.B;
            OrderResult(world.PlayerMove(p,self.X,self.Y));
        }else OrderResult(world.ControlStop());
    }
    void TargetOrder(Actor p,Actor target){
        ClearHeldDirections();
        if(p.Encounter==null){
            MarkTarget(p,target);
            if(Marked(p)==target)SocialOrder(p,false);
            return;
        }
        if(world.PlayerTarget(p,target) is {Length:>0} block){Notice(block);return;}
        world.Control!.FreeCast=false;world.Control.TargetId=target.Id;
        controlPicker=0;
        var moves=world.ControlAttacks();
        var basic=MoveAt(p,0,moves);
        if(basic==null||!moves.Contains(basic))basic=Array.Find(moves,m=>world.ControlSlot(m)==1);
        if(basic==null){Notice("已锁定"+target.Name+"，选择招式出手");return;}
        if(p.Encounter is {Live:{} live} duel&&p.Path!=Discipline.Spirit&&basic!=World.Stomp){
            attackingBody=p.Id==duel.First?live.A:live.B;
            repeatBlow=basic;attackId=target.Id;
            if(!AdvanceBasic(p,target,basic))return;
        }else if(world.ControlAttack(target,basic) is {} error){Notice(error);return;}
        SignalCommand(true);toastLife=0;
    }
    bool AdvanceBasic(Actor p,Actor foe,string basic){
        approachTick=world.Tick;
        approaching=world.ApproachBasic(p,basic);
        if(approaching)return true;
        if(world.ControlAttack(foe,basic) is {} error){EndRepeat();Notice(error);return false;}
        return true;
    }
    // Repeat only the explicitly chosen basic attack on that same live body.
    // Cooldowns, recoil, aiming, range and gear checks stay in the combat resolver.
    bool ContinueBlows(Actor p){
        if(repeatBlow==null)return false;
        if(p.Encounter is not {Live:{} live,Chase:null} d||Marked(p) is not {} foe||foe.Id!=attackId||
           (p.Id==d.First?live.A:live.B)!=attackingBody||attackingBody is not {} me||
           me.Withdrawing||!approaching&&me.Orders?.Moving==true){
            EndRepeat();return false;
        }
        var other=p.Id==d.First?live.B:live.A;
        world.ControlAim(other.X-me.X,other.Y-me.Y);
        if(me.Cast==null&&me.Orders?.Strike==null&&world.Tick!=approachTick&&world.Tick>=Math.Max(me.Ready,Math.Max(me.PushUntil,me.DodgeUntil)))
            return AdvanceBasic(p,foe,repeatBlow);
        return true;
    }
    // A tap keeps its route. Holding switches to ordinary manual strides after
    // two ticks, with no new path search or journey log per mouse sample.
    void StartSteering(Actor p){
        if(speed==0||world.OnMap(p)!=current)return;
        rightDown=true;steerTick=world.Tick+2;
    }
    void SteerAtPointer(Actor p){
        if(windupCell<0&&(!rightDown||world.Tick<steerTick))return;
        if(world.OnMap(p)!=current){windupCell=-1;ReleaseSteering();return;}
        if(windupCell<0&&!ControlGround()){ReleaseSteering();return;}
        var foot=world.MotionAt(p);
        var origin=p.Encounter is {Live:{} fight} d?BodyScreen(p,p.Id==d.First?fight.A:fight.B):Screen(foot.X,foot.Y);
        var delta=pointer-origin;
        // During an opening shot a route cannot replace the caster's stride.
        // Keep a tap as a world point, then issue a single order after release.
        if(windupCell>=0){
            if(rightDown&&world.Tick>=steerTick)windupCell=-1;
            else{
                int cell=windupCell;
                delta=Screen(orderPoint.X,orderPoint.Y)-origin;
                if(!world.ControlCharging(p)){
                    windupCell=-1;
                    if(p.Encounter is {Live:{} battle} duel){
                        var me=p.Id==duel.First?battle.A:battle.B;
                        OrderResult(world.PlayerMove(p,me.X+delta.X/zoom,me.Y+delta.Y/zoom,keepStrike:true));
                    }else if(world.Cell(p.Site)!=cell)OrderResult(world.ControlMove(current,cell));
                    return;
                }
            }
        }
        if(delta.Length()<10){
            if(windupCell<0&&!steeringMouse)HaltControl(p);
            return;
        }
        // A map tile projects at half its width vertically.
        var heading=new V(delta.X,delta.Y*2).Normalized()*1024;
        world.DirectX=Mathf.RoundToInt(heading.X);world.DirectY=Mathf.RoundToInt(heading.Y);
        if(windupCell<0&&!steeringMouse){steeringMouse=true;world.BeginControlTravel();}
    }
}
