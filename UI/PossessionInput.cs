using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    readonly HashSet<Key> heldDirections=[];
    Vector2I tappedDirection;
    long directionTick=-1;
    bool controlFocusLost;
    int controlPicker;
    bool greetingPanel;
    void ClearHeldDirections(){
        heldDirections.Clear();tappedDirection=default;directionTick=-1;
        windupCell=-1;ReleaseSteering();EndRepeat();
        if(world!=null)world.DirectX=world.DirectY=0;
    }
    void OnControlFocusLost(){
        if(advanceJob!=null||timelineInput.Count>0){controlFocusLost=true;return;}
        ClearHeldDirections();
    }
    Vector2I KeyboardDirection(){
        int Down(Key a,Key b)=>heldDirections.Contains(a)||heldDirections.Contains(b)?1:0;
        return new(Down(Key.D,Key.Right)-Down(Key.A,Key.Left),Down(Key.S,Key.Down)-Down(Key.W,Key.Up));
    }
    void ReleaseDirection(Key key){
        if(!heldDirections.Contains(key))return;
        var before=KeyboardDirection();
        heldDirections.Remove(key);
        var after=KeyboardDirection();
        // Give a tap between two simulation ticks one stride on the next tick.
        if(after!=before){
            if(after!=Vector2I.Zero){directionTick=world.Tick;tappedDirection=default;}
            else if(directionTick==world.Tick)tappedDirection=before;
        }
        UpdatePossessionInput();
    }
    void HoldDirection(Actor p,Key key){
        if(speed==0){Notice("已暂停，按 0 继续");return;}
        controlPicker=0;
        if(world.GreetingActive)world.CancelGreeting();
        EndRepeat();windupCell=-1;ReleaseSteering();orderUntil=0;
        var before=KeyboardDirection();
        heldDirections.Add(key);
        if(KeyboardDirection()!=before){directionTick=world.Tick;tappedDirection=default;}
        if(following!=p.Id)FocusControl(p);
        UpdatePossessionInput();
        world.BeginControlTravel();
    }
    void UpdatePossessionInput(){
        if(world.PossessedId==0)return;
        if(!DirectKeys||speed==0){
            ClearHeldDirections();return;
        }
        if(directionTick!=world.Tick)tappedDirection=default;
        var direction=KeyboardDirection();
        if(direction==Vector2I.Zero)direction=tappedDirection;
        world.DirectX=direction.X;world.DirectY=direction.Y;
        if(world.Get(world.PossessedId) is {} p){
            SteerAtPointer(p);
            if(!ContinueBlows(p))UpdateAim(p);
        }
    }
    void UpdateAim(Actor p){
        if(current!=world.OnMap(p)||view!=Page.Game||!ControlGround())return;
        var pos=world.MotionAt(p);
        V center=p.Encounter is {Live:{} fight} d?BodyScreen(p,p.Id==d.First?fight.A:fight.B):Screen(pos.X,pos.Y);
        var delta=(pointer-center)/zoom;
        if(delta.LengthSquared()>.01f)world.ControlAim(delta.X,delta.Y);
    }

    void PickActor(){
        if(world.Get(ActorAt(pointer,out var prop)) is not {} person){
            if(prop is {MeetProp:3} tent&&world.Funds.Find(f=>f.Assembly?.Site==tent.AssemblySite) is {} fund){
                OpenFoundingDetail(fund);QueueRedraw();return;
            }
            if(world.Get(world.PossessedId) is {} held&&ControlGround()&&Marked(held)!=null)
                ClearControlTarget(held);
            return;
        }
        if(world.Get(world.PossessedId) is {} p){
            MarkTarget(p,person);
        }else{
            selected=person.Id;part=index=0;littleHud=true;
            weave.Prepare(person,world.Seed);
        }
        QueueRedraw();
    }
    void ClearControlTarget(Actor p){
        EndRepeat();
        world.CancelGreeting();controlPicker=0;
        world.Control!.TargetId=0;
        // A live duel still has an opponent. Keep the decision to cast at
        // empty space separate from that simulation relationship.
        world.Control.FreeCast=p.Encounter!=null;
        Notice("已取消目标");
    }
    void MarkTarget(Actor p,Actor other){
        EndRepeat();
        if(p==other){ClearControlTarget(p);return;}
        var c=world.Control!;
        if(world.OnMap(p)!=world.OnMap(other)){Notice("只能选择同一界域的修士");return;}
        if(p.Encounter!=null){
            if(world.PlayerTarget(p,other) is {Length:>0} block){Notice(block);return;}
        }
        int id=other.Id;
        c.FreeCast=false;
        if(id!=c.TargetId)world.CancelGreeting();
        c.TargetId=id;controlPicker=0;
        Notice("已选中"+other.Name+(p.Encounter==null?"  ·  J 交往   O 论道":""));
    }
    Actor? Marked(Actor p)=>p.Encounter is {} d?
        (world.Control!.FreeCast?null:world.Get(p.Id==d.First?d.Second:d.First)):world.Get(world.Control!.TargetId);
    void SocialOrder(Actor p,bool discuss){
        controlPicker=0;
        if(!discuss&&(p.Encounter!=null||world.Control!.TargetId==0)){ChooseControl(p,true);return;}
        if(world.Get(world.Control!.TargetId) is not {} target){Notice("先点选附近的修士");return;}
        ClearHeldDirections();UpdatePossessionInput();
        if(world.Greet(target,discuss) is {} error){Notice(error);return;}
        Notice("已招呼"+target.Name+(speed==0?"，按 0 继续":""));
        OpenGreeting();
    }
    void OpenGreeting(){
        if(view!=Page.Game||world.Get(world.PossessedId) is not {} p)return;
        if(world.TakeFlightNotice() is {Length:>0} flightNotice)Notice(flightNotice);
        if(world.TakeGreetingNotice() is {Length:>0} notice)Notice(notice);
        if(!world.GreetingReady)return;
        ChooseControl(p,true);
        world.TakeGreeting();greetingPanel=true;
    }

    string FlightLabel(Actor p)=>world.Piloting||p.Moving&&world.MotionAt(p).Airborne?"降落":"起飞";
    string FlightControlStatus(Actor p){
        string status=world.ControlStatus();
        if(p.Moving||p.Pilot!=null||p.BusyField||p.Child||status is not ("等待指令" or "行走" or "跑步" or "原地歇息"))return status;
        bool tools=p.ToolSpent>0&&(p.Sword>0||p.Boat>0),escape=p.EscapeSpent>0&&p.Rank is 2 or 3;
        if(!tools&&!escape)return status;
        Way tool=p.Sword>0&&(p.Boat==0||world.I("swordRange")>=world.I("boatRange"))?Way.Sword:Way.Boat;
        string text=tools&&escape?FlightSummary(p):escape?"遁空余程 "+FlightAmount(p,Way.Escape,true):
            "工具余程 "+FlightAmount(p,tool,true);
        return text+"  ·  每年恢复 "+world.FlightPerYear(p)+" 格";
    }
    void FlightOrder(Actor p){
        if(view==Page.Possession)Open(Page.Game);
        if(world.ControlCharging(p)){Notice("请等出招后再起飞");return;}
        if(controlPicker==1){controlPicker=0;return;}
        controlPicker=0;
        if(world.Piloting||p.Moving&&world.MotionAt(p).Airborne){
            OrderResult(world.ToggleFlight(Way.Road)??"","已落地");return;
        }
        var choices=world.FlyingWays();
        if(choices.Length==0){Notice("没有可用的飞行工具或遁术");return;}
        if(world.CombatFlightBlocked(p)){Notice(world.CombatFlightHint);return;}
        if(choices.Length==1)SelectFlight(p,0);
        else controlPicker=1;
    }
    void SelectFlight(Actor p,int index){
        var ways=world.FlyingWays();
        if((uint)index>=ways.Length){Notice("请选择可用的飞行方式");return;}
        controlPicker=0;world.CancelGreeting();
        if(world.ToggleFlight(ways[index]) is {} error){Notice(error);return;}
        controlAim=false;
        FocusControl(p);
        if(p.Encounter?.Chase?.Airborne==true){Notice("追兵跟上来了，WASD 改向，空格落地");return;}
        Notice(ways[index]==Way.Escape&&world.Maps.Length>1?"遁空  ·  M 查看诸界方位，向对应边界飞行可跨界，空格降落":
            World.WayName(ways[index])+"  ·  WASD 自由飞行，右键选落点，空格降落");
    }
    static readonly string[] MoveKinds=["兵器","功法","法器","符箓","秘籍"];
    static string MoveKind(Actor p,int index)=>p.Path==Discipline.Spirit&&index<3?
        index switch{0=>"唤狼",1=>"增伤",_=>"疗狼"}:MoveKinds[index];
    string? MoveAt(Actor p,int index,string[] moves){
        if(world.AuraOf(p)?.Art==SecretArt.Giant)return index==0?World.Stomp:null;
        var choice=world.Control!.Slots[index];
        if(choice!=null)return choice;
        foreach(var move in moves)if(world.ControlSlot(move)==index+1)return move;
        return null;
    }
    void StrikeSlot(Actor p,int index){
        controlPicker=0;
        if(world.OnMap(p)!=current){Notice("按 L 回到本人所在的界域");return;}
        var moves=world.ControlAttacks();
        if(MoveAt(p,index,moves) is not {} name){Notice("暂时没有可用的"+MoveKind(p,index)+"招式");return;}
        if(!moves.Contains(name)){
            Notice(name+(index==3?"已用完或灵力不足，按 X 换符":index==4?"尚未就绪，请检查主修与冷却":"暂不可用，请检查冷却、装备与灵力，按 X 换招"));return;
        }
        EndRepeat();world.CancelGreeting();UpdateAim(p);
        if(world.ControlAttack(null,name) is {} error){Notice(error);return;}
        if(name!=World.Stomp)world.Control!.Slots[index]=name;
        pressedMove=index;moveUntil=Time.GetTicksMsec()+360;
        if(speed==0)Notice(name+"  ·  按 0 继续");
        else toastLife=0;
    }

    void AirChaseHud(Actor p,Duel d){
        controlAim=false;
        bool hunting=d.Winner==p.Id,compact=CompactControl;
        var other=world.Get(d.First==p.Id?d.Second:d.First)!;
        int y=compact?774:674,w=compact?1402:900;
        Ribbon(20,y,w,112);
        Shortcut(33,y+9,153,41,"hud-person",Short(p.Name,5)+"  L",()=>FocusControl(p,compact),
            "L 回到本人，F10 展开或收起人物详情。",true,16);
        T(202,y+36,world.PlayerBattleStatus(p),17,BarGold,405,0,true);
        Shortcut(w-265,y+9,135,41,"","战况  F6",OpenDuels);
        Shortcut(w-126,y+9,134,41,"","退出附身  F",()=>ChangeControl(p));
        Line(36,y+54,w-30,new Color(BarGold,.38f));
        string Mode(Actor a)=>a.Pilot is not {} f?"奔逃":World.WayName(a.Mode)+(f.Capacity==int.MaxValue?" · 不限":
            $" · 余 {f.Remaining:0.0} "+(a.Mode==Way.Escape?"里":"格"));
        T(43,y+88,"自身  "+Mode(p),16,BarMint,195,0,true);
        T(245,y+88,Short(other.Name,5)+"  "+Mode(other),16,BarWhite,263,0,true);
        if(compact)T(520,y+88,hunting?"自动跟随，追上后击杀":p.Pilot==null?"落地后仍会被追击":"WASD 改向，右键指定落点，松键悬停",16,BarWhite,417,0,true);
        if(!hunting)Shortcut(w-305,y+62,162,41,"",FlightLabel(p)+"  空格",()=>FlightOrder(p),"落地不会解除追杀。");
        Shortcut(w-139,y+62,147,41,"",hunting?"收手  Z":"遁地符  Z",()=>ControlKey(Key.Z),
            hunting?"立即停止追击。":"消耗一张遁地符摆脱追兵。");
    }
    void DrawNarrowControls(Actor p){
        CommandIdentity(p);
        if(!p.Child){
            CommandButton(281,813,129,36,"停步",()=>HaltControl(p),HaltHint);
            CommandButton(281,856,129,32,world.Piloting?"飞行  空格":world.Control!.Run?"跑步  Shift":"步行  Shift",
                ()=>ControlKey(world.Piloting?Key.Space:Key.Shift),world.Piloting?FlightHint(p):"切换步行或跑步。",false,15);
            bool inFight=p.Encounter!=null;
            string status=inFight?world.PlayerBattleStatus(p):FlightControlStatus(p);
            if(controlPicker==0&&toastLife<=0&&status is not ("等待指令" or "行走" or "跑步")){
                float width=Math.Clamp(Measure(status,16)+44,165,550);
                CommandPlate(22,750,width,38,commandPaper);
                T(41,775,status,16,BarWhite,width-32,0,true);
            }
            if(inFight)CommandButton(1067,826,108,40,"闪身  Q",ToggleControlDodge,"点击后左键选方向，E 直接闪身，Z 撤离。"+world.CombatFlightHint,controlAim);
            else if(Marked(p)!=null)CommandButton(1067,826,108,40,"交往  J",()=>SocialOrder(p,false),"J 发起交往，O 论道。");
            else CommandButton(1067,826,108,40,FlightLabel(p)+"  空格",()=>FlightOrder(p),"空格起降，右键指定落点，WASD 自由飞行。"+FlightHint(p),world.Piloting);
        }
        if(world.ControlRequest(p) is {} contact&&!p.Child)
            CommandButton(1188,826,107,40,"有来讯",()=>OpenCompany(p,contact),"查看"+contact.Name+"的消息。",true);
        else CommandButton(1188,826,107,40,"行事  H",()=>ChooseControl(p),"F10 查看详情，L 回到本人。",false,16,"卷宗");
        CommandButton(1308,826,110,40,"退出  F",()=>ChangeControl(p),"交还控制权，恢复自主行动。",false,16,"退出");
    }
    void DrawCommandBar(Actor p,bool compact){
        var moves=world.ControlAttacks();
        if(p.Pilot is {Destination:true} flight&&world.OnMap(p)==current){
            var mark=Screen(flight.ToX,flight.ToY);
            var from=Screen(flight.X,flight.Y);
            if(from.DistanceTo(mark)>16)DrawDashedLine(from,mark,new Color(BarMint,.68f),1.5f,9,true);
            GroundRing(mark,12*PersonSize,BarMint,2.2f);
        }
        CommandSkills(p,compact,moves);
        int bottom=compact?801:610;
        if(controlPicker==1){
            var ways=world.FlyingWays();
            Ribbon(20,bottom-67,900,67);
            T(44,bottom-37,"选择飞行方式",18,BarGold,160,0,true);
            T(44,bottom-14,$"地面每年回 {world.FlightPerYear(p)} 格",14,BarMint,160);
            for(int i=0;i<ways.Length;i++){
                int n=i;
                string label=$"{i+1}  {World.WayName(ways[i])}  {FlightAmount(p,ways[i])}";
                Shortcut(202+181*i,bottom-56,174,44,"",label,()=>SelectFlight(p,n),FlightHint(p),world.FlightLeft(p,ways[i])>0);
            }
            Shortcut(757,bottom-56,140,44,"","取消  Esc",()=>controlPicker=0);
        }else if(controlPicker==2){
            int rows=Math.Max(1,(moves.Length+4)/5),y=bottom-rows*43-54;
            Ribbon(20,y,900,bottom-y);
            T(43,y+31,"点击招式更换对应按键",17,BarGold,320,0,true);
            Shortcut(752,y+6,150,34,"","收起  X",()=>controlPicker=0);
            if(moves.Length==0)T(44,y+72,"当前没有可用的招式",16,mute,480);
            for(int i=0;i<moves.Length;i++){
                var move=moves[i];int n=world.ControlSlot(move)-1;
                if((uint)n>=5)continue;
                Shortcut(32+175*(i%5),y+45+43*(i/5),171,39,"",(n+1)+"   "+move,()=>{
                    if(move!=World.Stomp)world.Control!.Slots[n]=move;
                    controlPicker=0;Notice("按 "+(n+1)+" 施展"+move);
                },MoveKind(p,n)+"  ·  "+move,MoveAt(p,n,moves)==move);
            }
        }
    }
}
