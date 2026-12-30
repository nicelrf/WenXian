using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    int controlViewId,visitId;
    Actor[] controlPeople=[];
    bool controlAim;
    string huntChoice=World.AutoHuntMove;
    void ResetControlView(){
        controlViewId=world.PossessedId;
        ClearHeldDirections();greetingPanel=controlSheet=false;controlPicker=0;
        orderUntil=moveUntil=0;visitId=0;controlAim=false;controlPeople=[];companions.Clear();huntChoice=World.AutoHuntMove;
    }
    void CheckControlEnded(){
        if(controlViewId==0||world.PossessedId==controlViewId)return;
        int id=controlViewId;
        ResetControlView();Speed(1);carry=0;
        if(world.Get(id)==null&&selected!=id)Notice(world.Who(id)+"已身故，附身结束");
    }
    void FocusControl(Actor p,bool showProfile=false){
        if(inArena||trackedWar!=null)ExitArena();
        Select(p.Id,true,showProfile);
    }
    void ChangeControl(Actor p){
        if(world.IsPossessed(p)){
            UpdateAim(p);
            if(world.ReleasePossession()){
                ResetControlView();Speed(1);carry=0;
                Notice("已退出附身  ·  "+world.PossessionNote);
            }else Notice(world.PossessionNote);
            return;
        }
        if(!world.Possess(p)){Notice(world.PossessionNote);return;}
        ResetControlView();Speed(1);carry=0;FocusControl(p);
        Notice("已附身于"+p.Name+"  ·  "+(p.Child?"H 选行动":"WASD 或右键移动，按键盘上排 1 至 5 出招")+"，F 退出");
    }
    void OrderResult(string error,string success="",bool close=true){
        if(error!=""){Notice(error);return;}
        if(close&&view is Page.Possession or Page.Confirm)Open(Page.Game);
        if(success!="")Notice(success+(speed==0?"  ·  按 0 继续":""));
        else toastLife=0;
    }
    void ToggleMovePicker()=>controlPicker=controlPicker==2?0:2;
    void NextHuntAttack(Actor p){
        var moves=world.HuntAttacks(p);
        if(moves.Length==0)return;
        huntChoice=moves[(Array.IndexOf(moves,huntChoice)+1)%moves.Length];
        Notice("猎妖选招  ·  "+huntChoice);
    }
    bool ControlKey(Key key){
        if(placing||compassOpen)return false;
        var a=world.Get(selected);
        var p=world.Get(world.PossessedId);
        if(key==Key.I){
            if((a??p) is {} who)OpenDivine(who);else Notice("先双击要编辑的修士");
            return true;
        }
        if(key==Key.F||key==Key.R&&p==null){
            if((p??a) is {} who)ChangeControl(who);else Notice("先点选要附身的修士");
            return true;
        }
        if(p==null)return false;
        switch(key){
            case Key.Key0:Speed(speed==0?1:0);break;
            case Key.Space:FlightOrder(p);break;
            case Key.Backspace when !p.Child:HaltControl(p);break;
            case Key.Shift when !p.Child:
                world.Control!.Run=!world.Control.Run;
                Notice(world.Control.Run?"已切换为跑步":"已切换为步行");break;
            case Key.Left or Key.Right or Key.Up or Key.Down or Key.W or Key.A or Key.S or Key.D:
                if(DirectKeys)HoldDirection(p,key);
                else if(current!=world.OnMap(p))Notice("先按 L 回到本人");
                break;
            case >=Key.Key1 and <=Key.Key5:
                if(controlPicker==1)SelectFlight(p,(int)key-(int)Key.Key1);
                else StrikeSlot(p,(int)key-(int)Key.Key1);
                break;
            case Key.L:FocusControl(p);break;
            case Key.F10:
                if(Inspecting&&selected==p.Id)CloseProfile();
                else FocusControl(p,true);
                break;
            case Key.H:ChooseControl(p);break;
            case Key.J:SocialOrder(p,false);break;
            case Key.O:SocialOrder(p,true);break;
            case Key.F4:OpenExchange(p);break;
            case Key.X when !p.Child:
                if(controlPicker==0&&p.Encounter==null&&world.Control!.TargetId==0&&
                    (world.WildThreat(p)!=null||ControlGround()&&WildAtPointer()!=null))NextHuntAttack(p);
                else ToggleMovePicker();
                break;
            case Key.E when p.Encounter!=null:IssueCombat(p,2);break;
            case Key.E when world.WildThreat(p)!=null:OrderResult(world.WildEvade(p),"闪身");break;
            case Key.Q when p.Encounter!=null:ToggleControlDodge();break;
            case Key.Z:controlPicker=0;ClearHeldDirections();world.CancelGreeting();
                if(p.Encounter?.Chase?.Airborne==true)OrderResult(world.PlayerWithdraw(p));
                else if(world.Piloting)FlightOrder(p);
                else if(p.Encounter==null)OrderResult(world.ControlStop(),"已停下");else OrderResult(world.PlayerWithdraw(p));break;
            default:return false;
        }
        return true;
    }
    void ToggleControlDodge(){
        controlAim=!controlAim;Notice(controlAim?"左键选闪身方向，右键取消":"取消闪身指引");
    }
    // The command strip and side panel must never also send an order to terrain underneath.
    bool ControlGround(){
        if(view!=Page.Game||placing||compassOpen||!OverMap||!displayBounds.HasPoint(pointer)||InToolStrip(pointer))return false;
        if(CompactControl){
            if(pointer.Y>=804||pointer.X<=923&&pointer.Y<=90)return false;
        }else if(pointer.Y<90||pointer.Y>=798||pointer.X<=922&&pointer.Y>=614)return false;
        for(int i=terrainHitCount;i<hits.Count;i++)if(hits[i].r.HasPoint(pointer))return false;
        return true;
    }
    bool ControlMouse(InputEventMouseButton m){
        if(view!=Page.Game||world.Get(world.PossessedId) is not {} p||m.AltPressed||placing||compassOpen)return false;
        bool right=m.ButtonIndex==MouseButton.Right;
        if(right&&controlAim){controlAim=false;toastLife=0;return true;}
        if(!ControlGround())return false;
        if(right){
            ClearHeldDirections();
            if(!p.Child&&!world.Piloting&&world.Get(ActorAt(pointer)) is {} person&&person!=p){
                TargetOrder(p,person);return true;
            }
        }
        if(p.Encounter!=null&&!world.Piloting&&(right||controlAim)){
            if(IssueCombat(p,right?1:2)&&right)StartSteering(p);
            return true;
        }
        if(!right&&ActorAt(pointer)!=0)return false;
        if(!right||!p.Child&&!world.Piloting&&WildAtPointer()!=null){
            if(p.Encounter!=null)return false;
            if(world.InCampaign(p)&&ArrayCornerAt(pointer) is {} target){
                OrderResult(world.ControlArray(target.Court,target.Corner),"已锁定"+World.ArrayCompass[target.Corner]+"阵角");
                return true;
            }
            if(WildAtPointer() is not {} b)return false;
            world.CancelGreeting();
            string strikeError=world.ControlStrikeBeast(p,b,huntChoice);
            if(strikeError=="")SignalCommand(true);
            OrderResult(strikeError,b.Dead>=0?"已击杀"+b.Name:"");return true;
        }
        if(p.Child){Notice("年幼时跟随监护人出行");return true;}
        world.CancelGreeting();controlPicker=0;
        if(world.Piloting){
            if(world.OnMap(p)!=current){Notice("按 L 回到本人所在的界域");return true;}
            var dest=camera+(pointer-new V(720,450))/zoom;
            string reason=world.LandThere(dest.X,dest.Y)??"";
            if(reason==""){SignalCommand(false);StartSteering(p);}
            OrderResult(reason);return true;
        }
        int cell=HoverCell();
        if(cell<0){Notice("请在地图内选择落脚处");return true;}
        if(world.ControlCharging(p)&&current==world.OnMap(p)){
            windupCell=cell;SignalCommand(false);StartSteering(p);return true;
        }
        string error=world.ControlMove(current,cell);
        if(error==""&&current!=world.OnMap(p))FocusControl(p);
        if(error==""){SignalCommand(false);StartSteering(p);}
        OrderResult(error,speed==0?"已指定落脚处":"");
        return true;
    }
    V BodyScreen(Actor p,CombatBody body){
        if(formation.TryGetValue(p.Id,out var post)&&ReferenceEquals(post.Body,body))return post.Foot;
        var pos=BattlefieldPoint(body);
        return Screen(pos.X,pos.Y);
    }
    bool IssueCombat(Actor p,int order){
        if(!ControlGround()){Notice("将鼠标移到战场上");return false;}
        if(p.Encounter is not {Live:{} fight} d){Notice("交锋已结束");return false;}
        if(world.Area[d.Site]!=current){Notice("按 L 返回交锋处");return false;}
        var body=p.Id==d.First?fight.A:fight.B;
        var delta=(pointer-BodyScreen(p,body))/zoom;
        double x=body.X+delta.X,y=body.Y+delta.Y;
        EndRepeat();
        string error=order==1?world.PlayerMove(p,x,y,keepStrike:true):world.PlayerDodge(p,x,y);
        if(error==""){controlAim=false;SignalCommand(false);}
        OrderResult(error,speed==0?"已发令":"");
        return error=="";
    }
    void ControlHud(Actor p){
        if(Arena)return;
        if(p.Encounter is {Chase.Airborne:true} chase&&controlPicker!=1){
            AirChaseHud(p,chase);return;
        }
        DrawCommandSignal(p);
        bool battle=p.Encounter!=null;
        if(!battle)controlAim=false;
        bool hunting=!battle&&world.Control!.TargetId==0&&!world.Piloting&&controlPicker==0&&
            (world.WildThreat(p)!=null||world.IsGreatWild(current)&&world.WildCombat.ContainsKey(p.Id));
        if(!p.Child&&!hunting)DrawCommandBar(p,CompactControl);
        if(p.Encounter is {Live:{} fight} d&&world.Area[d.Site]==current){
            var self=p.Id==d.First?fight.A:fight.B;
            V foot=BodyScreen(p,self);
            GroundRing(foot,15*PersonSize,BarMint,2.6f);
            if(controlAim&&ControlGround()&&foot.DistanceTo(pointer)>5){
                DrawDashedLine(foot,pointer,BarMint,2.4f,7,true);
                DrawArc(pointer,9,0,Mathf.Tau,22,BarGold,2,true);
            }
        }
        if(CompactControl){DrawNarrowControls(p);return;}
        Ribbon(20,678,900,115);
        Shortcut(31,686,164,40,"hud-person",Short(p.Name,6)+"  L",()=>FocusControl(p),"回到附身者身边。切换查看对象不会转交控制权。",true,17);
        BarRule(200,706);
        string status=battle?world.PlayerBattleStatus(p):"附身  ·  "+FlightControlStatus(p);
        T(217,713,status,Measure(status,17)>445?15:17,BarWhite,452,0,true);
        var contact=world.ControlRequest(p);
        if(contact!=null)Shortcut(667,686,111,40,"","有来讯",()=>OpenCompany(p,contact),"查看"+contact.Name+"的消息，决定是否应邀或援助。",true,17);
        else Shortcut(667,686,111,40,"","行事  H",()=>ChooseControl(p),"展开行动清单。",false,17);
        Shortcut(780,686,127,40,"","退出附身  F",()=>ChangeControl(p),"恢复原志向与心情，保留亲历之事。",false,16);
        Line(36,731,870,new Color(BarGold,.38f));
        void Act(int x,int w,string label,Action action,string tip,bool on=false)=>Shortcut(x,737,w,45,"",label,action,tip,on,16);
        if(battle){
            Act(31,96,world.Control!.Run?"跑步 Shift":"步行 Shift",()=>ControlKey(Key.Shift),"按 Shift 切换走跑，蓄势中减速移动。",world.Control.Run);
            Act(130,98,"飞离 空格",()=>FlightOrder(p),world.CombatFlightHint);
            Act(231,106,"换敌  J",()=>ChooseControl(p,true),"在混战中选择目标。");
            Act(339,108,controlAim?"取消闪身":"闪身  Q",ToggleControlDodge,"左键选方向，也可按 E 直接闪身。",controlAim);
            Act(450,109,world.PlayerGuarding(p)?"护身开":"护身关",()=>OrderResult(world.PlayerGuard(p,!world.PlayerGuarding(p))),"防护可消耗符箓和灵力，法器补灵时可能花费灵石。",world.PlayerGuarding(p));
            Act(561,107,world.PlayerPursuing(p)?"追击":"留手",()=>OrderResult(world.PlayerPursue(p,!world.PlayerPursuing(p))),"选择是否追击落败者。",world.PlayerPursuing(p));
            Act(672,111,"撤离  Z",()=>OrderResult(world.PlayerWithdraw(p)),"切磋停手，实战尝试撤离。");
            if(world.RobberyOf(p)!=null||p.Encounter!.CampaignId>0)
                Act(785,120,"传讯求援",()=>OrderResult(world.ControlPlea(),"已传讯求援"),"向能赶来的亲友求救，或向本宗传警。");
            else Act(785,120,"战况  F6",OpenDuels,"查看交手记录。");
        }else if(!p.Child&&(world.IsGreatWild(world.OnMap(p))||world.WildThreat(p)!=null)){
            WildOrders(p);
        }else if(p.Child){
            Act(32,158,"歇息",()=>OrderResult(world.ControlWork(Work.Rest),"歇息"),"留在监护人身边。");
            Act(191,158,"吐纳",()=>OrderResult(world.ControlWork(Work.Meditate),"吐纳"),"随监护人学习。");
            Act(350,158,"玩耍",()=>OrderResult(world.ControlWork(Work.Talk),"玩耍"),"结识玩伴。");
            T(535,766,"年幼时由监护人照料，成年后可独立出行。",16,mute,367);
        }else{
            if(p.Act==Work.Heal&&!p.Moving)Act(31,143,"传讯求援",()=>OrderResult(world.ControlPlea(),"已传讯求援"),"向最快能赶到的亲友求助，或在同行页指定一人。");
            else Act(31,143,FlightLabel(p)+"  空格",()=>FlightOrder(p),"WASD 控制方向，松键悬停，右键选落点，空格降落。"+FlightHint(p),world.Piloting);
            Act(176,111,"停下  Z",()=>ControlKey(Key.Z),"停步或中止可以打断的动作。");
            Act(289,111,"打坐",()=>OrderResult(world.ControlWork(Work.Meditate),"打坐"),"在此地修炼。");
            Act(402,112,"交往  J",()=>SocialOrder(p,false),"先选人，按 J 招呼交往，按 O 论道。");
            Act(516,109,"储物袋",()=>{FocusControl(p);OpenPouch();},"查看、使用或佩戴物品。");
            Act(627,109,"百工",()=>{FocusControl(p);OpenKit(KitPage.Workbench);},"选择手艺和图谱，再到行事页开工。");
            Act(738,166,"论道  O",()=>SocialOrder(p,true),"招呼目标后走近论道。按 F4 进入交易行。");
        }
    }
}
