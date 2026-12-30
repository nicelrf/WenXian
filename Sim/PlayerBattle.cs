namespace WenXian.Sim;

// One owner's live body is shared by all observers of a battle. A saved order
// names the chosen move, not its current menu index. Inventory can change while
// waiting for a cooldown. Never silently cast the next item in the menu.
public sealed class PlayerOrders {
    public double X,Y;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? MoveX,MoveY;
    public bool Moving,Guard,Pursue;
    public string? Strike;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Untargeted;
}

public sealed partial class World {
    const string WolfCare="治疗灵狼";
    static CombatBody? OwnBody(Actor p)=>p.Encounter is {Live:{} f} d?p.Id==d.First?f.A:f.B:null;
    static PlayerOrders OrdersOf(CombatBody b)=>b.Orders??=new();
    void BeginPlayerBattle(Actor p){
        if(OwnBody(p) is not {} b)return;
        // Missiles in the air and physical recoil remain real. Stop unlaunched
        // AI orders before they can draw on the player's spirit, gear or papers.
        b.Withdrawing=false;
        if(b.Cast is {Resolved:0,Manual:false} c&&c.Release>Tick){
            b.Cast=null;b.RushUntil=0;
        }
        bool preparing=b.WolfWindup;
        StopWolfOrder(b);
        if(preparing)b.Ready=Tick;
        if(p.Encounter!.Unit is {} unit)unit.Order=unit.Support=0;
        p.Why="附身临阵，等待指令";
    }
    void EndPlayerBattle(Actor p){
        if(OwnBody(p) is not {} b)return;
        if(b.Orders!=null){
            b.Withdrawing=false;
            b.Orders=null;
        }
        // A player-committed shot retains its exact cost and bearing. The
        // autonomous caster waits for the original release/cooldown.
    }
    public string PlayerChallenge(Actor p,Actor target,DuelMotive motive)=>PlayerFight(p,target,motive,null);
    public string ChallengeBlood(Actor p,Dispute d){
        if(d.Proof==null||!d.Active||p.Ties?.Cases?.Contains(d)!=true)return "没有这桩未结血仇";
        return Get(d.Target) is {} target?PlayerFight(p,target,DuelMotive.Blood,d):p.KnowsDeath(d.Target)?"对方已故":"未见对方";
    }
    string PlayerFight(Actor p,Actor target,DuelMotive motive,Dispute? grievance,OpeningStrike? opening=null){
        if((!IsPossessed(p)&&opening==null)||Get(p.Id)!=p)return "请先附身";
        if(Get(target.Id)!=target||target==p||Area[p.Site]!=Area[target.Site])return "请选择同界的另一位修士";
        if(motive is not (DuelMotive.Spar or DuelMotive.Wealth or DuelMotive.Blood or DuelMotive.Attack))return "不可发起这种交锋";
        if(p.Party!=null||target.Party!=null||InCampaign(p)||InCampaign(target))return "结伴或行军中，无法私斗";
        if(p.Moving)return "请先停步再交手";
        bool intercept=Wild&&target.Moving&&motive==DuelMotive.Attack;
        if(target.Moving&&!intercept)return "双方停步后才能交手";
        if(Wild&&(IndoorAt(p)!=null||IndoorAt(target)!=null))return "请在室外交手";
        var foot=intercept?MotionAt(target):default;
        if(Wild&&opening==null&&(StepsBetween(p,target)>DisengageGap||!Sight(Area[p.Site],p.X,p.Y,intercept?foot.X:target.X,intercept?foot.Y:target.Y)))
            return "请走近对方，避开山石和建筑";
        if(intercept){
            // Check the actual foot before taking the walker off their route. Rejected attacks never stop a traveller.
            int map=Area[target.Site],cell=Maps[map].CellAt(foot.X,foot.Y);
            if(!HasKit(target)||target.BusyField||target.Encounter!=null||target.Plan!=null||target.Passenger||
               target.CrossingId!=0||foot.Airborne||!Maps[map].Land(cell)||target.RestAfterEscape>0||
               target.Act is not (Work.Wander or Work.Away or Work.Stroll or Work.Rejoin or Work.Return or Work.Lodge or Work.Arrive)||
               target.TaskMine>=0||target.GiftFrom!=null||target.Mind.Interrupted||target.Devil||AboardMeetBoat(target))
                return "只能拦截在地面正常赶路的成年修士";
            if(DuelStatus(p) is {Length:>0} stop)return stop;
            if(opening==null&&!Armed(p))return "发起者没有可用招式、器符或武器";
            if(target.DuelReady>Tick)return "对方尚在战后休整";
            StandAtFoot(target,map,cell,foot);
            CancelHerbTrip(target);target.ProduceTrip=null;
            Groups();
        }
        // Wild coordinates use a site per cell. Group the encounter under
        // one site, exactly like a field battle, without moving either body.
        int origin=p.Site;
        if(Wild)p.Site=target.Site;
        string reason=CheckDuel(p,target,motive,true,opening!=null);
        if(reason!=""){p.Site=origin;return reason;}
        LeaveTalk(p);LeaveTalk(target);
        if(Fight(p,target,motive,true,grievance,opening)==null){p.Site=origin;return "当前无法开战";}
        if(p.Site!=origin)MoveBattleWards(p);
        p.Why=motive==DuelMotive.Attack?"主动攻击"+target.Name+"，等待出招":"附身与"+target.Name+p.Encounter!.Title+"，等待指令";
        return "";
    }

    string PlayerCombatBlock(Actor p){
        if(!IsPossessed(p)||Get(p.Id)!=p)return "请先附身";
        if(p.Encounter is not {Live:not null} d)return p.Encounter?.Chase!=null?"追逃中":"尚未交手";
        if(d.Unit!=null?d.Unit.Out:d.Attack.Loss>=1||d.Reply.Loss>=1||d.Attack.Escaped||d.Reply.Escaped)
            return "已分胜负";
        if(Tick>=d.Live.Deadline)return "交锋收尾中";
        return "";
    }
    public string PlayerTarget(Actor p,Actor target){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        var d=p.Encounter!;
        if(d.Unit==null)return target.Id==(p.Id==d.First?d.Second:d.First)?"":"单挑中，不能更换对手";
        if(Get(target.Id)!=target||target.Encounter is not {Unit:{Out:false} u,Live:{} peer} other||
            d.Site!=other.Site||d.CampaignId!=other.CampaignId||d.RaidLeader!=other.RaidLeader||u.Red==d.Unit.Red)
            return "请选择同一战场的敌人";
        if(d.Live!.A.Withdrawing)return "先停止撤退";
        int i=ActiveDuels.IndexOf(d);
        if(i<0)return "战场已经结束";
        d.Live.B=peer.A;d.Unit.Changed=Tick;
        d.Unit.Order=d.Unit.Support=0;
        ActiveDuels[i]=p.Encounter=d with{Second=target.Id,Opponent=target.Name,Attack=d.Attack with{Loss=u.Loss,Escaped=u.Escaped}};
        p.Why="附身转攻"+target.Name;
        return "";
    }
    public bool PlayerGuarding(Actor p)=>OwnBody(p)?.Orders?.Guard==true;
    public bool PlayerPursuing(Actor p)=>OwnBody(p)?.Orders?.Pursue==true;
    public string PlayerGuard(Actor p,bool enabled){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        OrdersOf(OwnBody(p)!).Guard=enabled;
        return "";
    }
    public string PlayerPursue(Actor p,bool pursue){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        if(p.Encounter!.Motive is DuelMotive.Spar or DuelMotive.Assault)return "本场点到即止";
        OrdersOf(OwnBody(p)!).Pursue=pursue;
        return "";
    }
    public string PlayerBattleStatus(Actor p){
        if(!IsPossessed(p)||p.Encounter is not {} d)return "";
        if(d.Chase?.Airborne==true){
            string role=p.Id==d.Winner?"空中追击":p.Pilot==null?"落地奔逃":"空中逃离";
            return $"{role}  ·  相距 {PursuitGap(d):0.0} 格  ·  拉开至 {I("airChaseGap")} 格脱身";
        }
        if(d.Chase!=null)return p.Id==d.Winner?"追击中 · 可收手":"败退中 · 可用遁地符";
        var b=OwnBody(p);
        if(b==null||d.Unit?.Out==true)return "已退阵";
        string foe=Who(p.Id==d.First?d.Second:d.First);
        double loss=d.Unit?.Loss??(p.Id==d.First?d.Reply.Loss:d.Attack.Loss);
        string phase=b.Pack is {Deployed:false}?"唤狼":b.HealRelease>Tick?(b.HealWolf>0?WolfCare:BoostWolves):b.Cast is {Resolved:0} c?
            Tick>=c.Release?"已出招":CanSteer(c,Tick)?(c.IsArrow?"拉弓":"蓄势")+" · 可改向":"蓄势":
            b.Withdrawing?"撤退":Tick<b.DodgeUntil?"闪避":b.Orders?.Strike!=null?"已备招":
            b.Orders?.Moving==true?"移步":Tick<b.Ready?$"调息 {(b.Ready-Tick)/10d:0.0} 秒":"待命";
        return $"对手 {foe} · 自身{(d.Motive==DuelMotive.Spar?"余分":"气血")} {1-loss:0%} · {phase}";
    }

    // Attack alternatives share the simulation's actual gear, spell, charge
    // and school eligibility. Preview and release use the same resolver.
    public string[] PlayerAttacks(Actor p)=>PlayerAttacks(p,Control is {} c&&(p.Encounter==null?c.TargetId==0:c.FreeCast));
    string[] PlayerAttacks(Actor p,bool practice){
        if(!IsPossessed(p)||!HasKit(p))return [];
        if(AuraOf(p)?.Art==SecretArt.Giant)return [Stomp];
        var names=new List<string>();
        var secret=CombatSecret(p);
        if(secret!=SecretArt.None&&(p.Encounter==null||p.Encounter is {Live:not null,Motive:not DuelMotive.Assault})&&Tick>=SecretReady(p,secret))
            names.Add(BookOf(secret).Name);
        if(Keeper(p)){
            var body=OwnBody(p)??OpeningBody(p);
            if((body?.Pack==null||body.Pack is {Untargeted:true,Deployed:true})&&MayCall(p))names.Add(SummonWolves);
            if(body!=null&&p.Encounter?.Motive!=DuelMotive.Assault&&ActivePack(p,body)&&HasStaff(p)&&p.Spirit>=I("staffCost")){
                if(C("staffBoost")>0)names.Add(BoostWolves);
                if(p.Encounter?.Motive!=DuelMotive.Spar&&CombatPack(p)?.Exists(w=>(practice||w.Health<=.7)&&
                   body.Pack!.Wolves.Exists(pet=>pet.Number==w.Number))==true)names.Add(WolfCare);
            }
            return names.ToArray();
        }
        AddPlayerBlows(p,names);
        return names.ToArray();
    }
    void AddPlayerBlows(Actor p,List<string> names){
        if(p.UsableWeapon is {} w&&Armory.Allows(p,w))names.Add(w.Name);
        if(PreviewSchool(p) is {} top)names.Add(top.Name);
        for(int i=0;i<p.Slots;i++){
            var f=Laws[p.Arts[i]];
            if(f.Skills.Length==0)continue;
            var title=SkillName(f.Skills[0]);
            if(!names.Contains(title)&&SchoolStrike(p,false,title) is {} move&&!names.Contains(move.Name))names.Add(move.Name);
        }
        if(SchoolStrike(p,false,"近身搏击") is {Name:"近身搏击"}&&!names.Contains("近身搏击"))names.Add("近身搏击");
        if(p.Bag.Worn(GearSlot.Attack) is {} g&&ReadyToUse(p,g))names.Add(g.Info.Name);
        foreach(var stack in p.Bag.Papers){
            if(stack.Kind is not (Design.Fire or Design.Thunder or Design.Blast))continue;
            string name=Formula.All[(int)stack.Kind].Name;
            if(names.Contains(name))continue;
            names.Add(name);
            if(CanImbue(p))names.Add(name+"·注灵");
        }
    }
    bool CanImbue(Actor p)=>p.Rank==0&&p.Spirit>=1&&C("imbue")>0;
    (string Name,double Power,int Source) PlayerBlow(Actor p,string choice,bool commit){
        if(p.UsableWeapon is {} w&&w.Name==choice&&Armory.Allows(p,w)){
            double attack=FightingStats(p).Damage;
            return (choice,w.Style==Armory.Bow?BowSpec.For(w).Power(attack):attack,-1);
        }
        if(p.Bag.Worn(GearSlot.Attack) is {} g&&g.Info.Name==choice&&(commit?Trigger(p,g):ReadyToUse(p,g)))
            return (choice,RelicPower(p,g),-1);
        bool boost=choice.EndsWith("·注灵",StringComparison.Ordinal);
        string title=boost?choice[..^3]:choice;
        PaperStack? selected=null;
        foreach(var s in p.Bag.Papers){
            if(s.Kind is not (Design.Fire or Design.Thunder or Design.Blast)||Formula.All[(int)s.Kind].Name!=title)continue;
            if(selected==null||PaperPower(s)>PaperPower(selected))selected=s;
        }
        if(selected!=null&&(!boost||CanImbue(p))){
            double power=FightingStats(p).Damage*PaperPower(selected)*(boost?1+C("imbue")/100:1);
            if(commit){p.Bag.UsePaper(selected);if(boost)p.Spirit--;RefreshOffers(p);}
            return (choice,power,-1);
        }
        if(SchoolStrike(p,false,choice) is {} skill&&skill.Name==choice){
            if(commit)p.Spirit-=skill.Mana;
            return (choice,skill.Power,skill.Source);
        }
        return ("",0,-1);
    }
    static bool GoodAim(double x,double y)=>double.IsFinite(x+y)&&Math.Abs(x)<10_000_000&&Math.Abs(y)<10_000_000;
    static (double x,double y,double length) PlayerBearing(CombatBody b,double reach){
        double x=b.Orders!.X-b.X,y=b.Orders.Y-b.Y;
        double length=LengthOf(x,y);
        return length>reach?(x*reach/length,y*reach/length,reach):(x,y,length);
    }
    public string PlayerStrike(Actor p,double x,double y,int slot=0,bool untargeted=false,bool queueDuringWindup=false){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        var b=OwnBody(p)!;
        var d=p.Encounter!;
        if(!GoodAim(x,y))return "落点无效";
        if(d.Motive==DuelMotive.Assault&&(d.First!=p.Id||b.Casts>0))return "突袭只可闪避或防御";
        if(b.WolfWindup)return "正在御狼施法";
        if(!queueDuringWindup&&b.Cast is {Resolved:0} arrow&&Tick<arrow.Release){
            if(!CanSteer(arrow,Tick))return "已锁定方向";
            double tx=x-b.X,ty=y-b.Y,span=LengthOf(tx,ty);
            if(span<.1)return "请指向射击方向";
            Steer(b,arrow,tx,ty);
            return "";
        }
        var moves=PlayerAttacks(p,untargeted);
        if((uint)slot>=moves.Length)return "暂无这招，请检查灵力、器符和武器";
        var secret=CombatSecret(p);
        if(secret!=SecretArt.None&&moves[slot]==BookOf(secret).Name){
            if(b.Withdrawing||Tick<b.PushUntil||Tick<b.DodgeUntil)return "请先站稳再施展神通";
            return InvokeManualSecret(p,b.X,b.Y,x,y)?"":"此处无法施展神通";
        }
        if(LengthOf(x-b.X,y-b.Y)<.1&&moves[slot] is not (WolfCare or BoostWolves or SummonWolves))return "请指向出招方向";
        var orders=OrdersOf(b);
        orders.Moving=b.Withdrawing=false;
        orders.X=x;orders.Y=y;orders.Strike=moves[slot];orders.Untargeted=untargeted&&moves[slot]!=SummonWolves;
        p.Why="附身备招 · "+orders.Strike;
        return "";
    }
    public string PlayerDodge(Actor p,double x,double y){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        block=DodgeBlock(p);if(block!="")return block;
        if(!GoodAim(x,y)||!DodgeToward(p,x,y))return "此向受阻，无法闪身";
        if(OwnBody(p)?.Orders is {} q){q.Strike=null;q.Moving=false;}
        p.Why="附身闪避";
        return "";
    }
    // Called only by an explicit right-click on an existing opponent. Use
    // ordinary battle footwork, including obstructions, recoil and fatigue.
    public bool ApproachBasic(Actor p,string move){
        if(p.Encounter is not {Live:{} live,Chase:null} d||d.Motive==DuelMotive.Assault||
            !IsPossessed(p)||ControlSlot(move)!=1||move is Stomp or SummonWolves)return false;
        var me=p.Id==d.First?live.A:live.B;
        var foe=p.Id==d.First?live.B:live.A;
        if(me.Cast!=null||me.WolfWindup)return false;
        var blow=PlayerBlow(p,move,false);
        if(blow.Power<=0)return false;
        var range=DescribeBlow(p,move,blow.Source).Range;
        if(FightGap(me,foe)<=range)return false;
        return PlayerMove(p,foe.X,foe.Y)=="";
    }
    public string PlayerMove(Actor p,double x,double y,bool keepStrike=false){
        string block=PlayerCombatBlock(p);if(block!="")return block;
        if(!GoodAim(x,y))return "位置无效";
        var b=OwnBody(p)!;
        var orders=OrdersOf(b);
        b.Withdrawing=false;
        if(!keepStrike)orders.Strike=null;
        orders.MoveX=x;orders.MoveY=y;orders.Moving=LengthOf(x-b.X,y-b.Y)>.1;
        p.Why=orders.Moving?"附身移步":"附身驻足";
        return "";
    }
    public string PlayerWithdraw(Actor p){
        if(!IsPossessed(p)||Get(p.Id)!=p||p.Encounter is not {} d)return "当前无法撤离";
        if(d.Chase!=null){
            if(d.Chase.Airborne&&d.Winner==p.Id){
                int index=ActiveDuels.IndexOf(d);
                if(index<0)return "追击已经结束";
                FinishAirPursuit(index,d,"追兵主动收手");return "";
            }
            if(d.Winner==p.Id)return Disengage(d,false)!=null?"":"追击已经结束";
            if(LeadingHunt(d)!=null)return "正随众败退";
            if(p.Bag.Papers.Find(s=>s.Kind==Design.Escape) is not {} paper)return "败退中，缺少遁地符";
            if(Disengage(d,false)==null)return "追击已经结束";
            p.Bag.UsePaper(paper);RefreshOffers(p);
            FactOf(p,Deed.Duel,"施用遁地符，摆脱追击",d.Winner,personal:true);
            return "";
        }
        string block=PlayerCombatBlock(p);if(block!="")return block;
        if(d.Motive==DuelMotive.Spar)return Disengage(d,false)!=null?"":"切磋已经结束";
        var b=OwnBody(p)!;
        if(b.Cast!=null||b.WolfWindup)return "收招后方可撤退";
        if(d.Motive==DuelMotive.Assault)return "突袭中请闪身避开";
        var q=OrdersOf(b);q.Moving=q.Pursue=false;q.Strike=null;
        b.Withdrawing=!b.Withdrawing;
        p.Why=b.Withdrawing?"附身退离战圈":"停止撤退";
        return "";
    }
    void WalkPlayer(Duel d,Actor p,CombatBody b,CombatBody foe){
        bool direct=DirectX!=0||DirectY!=0;
        var q=b.Orders;
        if(direct){
            b.Withdrawing=false;
            if(q!=null)q.Moving=false;
        }else if(q==null||!q.Moving&&!b.Withdrawing)return;
        bool winding=b.WolfWindup||b.Cast is {Resolved:0} shot&&Tick<=shot.Release;
        double dx=direct?DirectX:b.Withdrawing?b.X-foe.PrevX:(q!.MoveX??q.X)-b.X;
        double dy=direct?DirectY*Aspect:b.Withdrawing?b.Y-foe.PrevY:(q!.MoveY??q.Y)-b.Y;
        double len=LengthOf(dx,dy);
        if(len<.001&&b.Withdrawing){dx=b.East?-1:1;len=1;}
        if(len<.001){if(q!=null)q.Moving=false;return;}
        bool running=(direct||!b.Withdrawing&&q?.Moving==true)&&Control!.Run&&p.Fatigue<1;
        double speed=(4.1+.4*p.Rank)*StrideLength(p);
        if(running)speed=RunStride(p,speed);
        speed=Math.Min(35.99,speed)*b.Mobility*(winding?.5:1);
        double scale=direct||b.Withdrawing?speed/len:Math.Min(1,speed/len);
        for(int i=0;i<3;i++){
            double x=b.X+(i==2?0:dx*scale),y=b.Y+(i==1?0:dy*scale);
            if((x==b.X&&y==b.Y)||!MayStep(d,b,x,y))continue;
            if(running){SpendRun(p,x-b.X,y-b.Y);b.SpacingStep=true;}
            if(!winding)b.East=x>=b.X;
            b.X=x;b.Y=y;b.Steps++;
            if(!direct&&!b.Withdrawing&&q!=null&&LengthOf(x-(q.MoveX??q.X),y-(q.MoveY??q.Y))<.1){q.Moving=false;p.Why="附身驻足";}
            return;
        }
        if(q!=null)q.Moving=false;
        if(!winding)p.Why="退路或落脚点受阻";
    }
}
