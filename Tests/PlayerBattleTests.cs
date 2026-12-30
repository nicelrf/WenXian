using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.DuelMotive;

internal static class PlayerBattleTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,int ticks,string label){
            var again=Copy(w);
            check(Storage.Hash(w)==Storage.Hash(again),label+" · 读回不改动现场");
            w.Advance(ticks);
            for(int i=0;i<ticks;i++)again.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(again),label+" · 续推一致");
        }
        (World w,Actor p,Actor foe) Pair(bool armed=false,bool bow=false,int force=1){
            // These tests assert exact distances from (0,0), including charged rushes
            // and wolf placement. Make the measured lane traversable on the live map.
            const int side=128,center=64*side+64;
            var terrain=Region.Generate(3871,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
            foreach(var (first,last) in TerrainBrush.Rows(terrain,center,18))
                for(int k=first;k<=last;k++)terrain.SuppressedTrees.Add(k);
            var sim=new World(3871,0,rules,new(rules.Default){
                ["evadeWill"]=0,["visitors"]=0,["duelForce"]=force,["raidKill"]=0,["risk"]=0,["concede"]=0
            },[terrain]);
            var p=sim.SpawnOnLand();var foe=sim.SpawnOnLand();
            p.Until=foe.Until=Year;
            p.X=p.ToX=p.FromX=0;foe.X=foe.ToX=foe.FromX=114;
            p.Y=p.ToY=p.FromY=foe.Y=foe.ToY=foe.FromY=0;
            p.Bag.Papers.Clear();foe.Bag.Papers.Clear();foe.Stones=500;
            if(!armed)foe.Bag.Gear[0].Ready=Month;
            if(bow){
                sim.PlanPath(p,Discipline.Body);sim.Promote(p,true);
                if(!sim.AcquireWear(p,Armory.Weapon(1,Armory.Bow),true))throw new Exception("长弓装备失败");
            }
            sim.RefreshOffers(p);sim.RefreshOffers(foe);
            if(!sim.Possess(p))throw new Exception(sim.PossessionNote);
            return (sim,p,foe);
        }
        {
            var (sim,self,other)=Pair();
            other.X=other.ToX=other.FromX=360;
            sim.Control!.TargetId=other.Id;
            self.Bag.AddPaper(Design.Fire,0,0);
            sim.RefreshOffers(self);
            string fire=Formula.All[(int)Design.Fire].Name;
            check(sim.ControlSlot("玄铁针")==3&&sim.ControlSlot(fire)==4,"可用法器与符纸映射到稳定的攻击键");
            sim.ControlAim(1,0);
            check(sim.ControlAttack(other,fire)==null&&sim.ControlCharging(self)&&sim.ControlPaceScale==.5,
                "射程外允许蓄势，平地半速");
            var first=sim.OpeningBody(self)!.Cast!;
            Replay(sim,(int)(first.Release-sim.Tick),"射程外蓄势");
            check(self.Encounter==null&&other.Encounter==null&&self.X==0&&self.Bag.Papers.Count==0&&
                first.Power>0&&sim.ControlPaceScale==1,"远距离符纸正常消耗，出手不追敌，不惊动远处修士");
            Replay(sim,(int)(first.End-sim.Tick+4),"脱靶在途");
            check(first.Miss&&self.Encounter==null&&other.Encounter==null&&sim.PrivateDuels==0,
                "打空收招不创建私斗");
        }
        {
            var (sim,self,other)=Pair();
            var passer=sim.SpawnOnLand();
            passer.Until=Year;
            passer.X=passer.ToX=passer.FromX=58;
            passer.Y=passer.ToY=passer.FromY=0;
            sim.Control!.TargetId=other.Id;
            sim.ControlAim(0,40);
            check(sim.ControlAttack(other,"玄铁针")==null,"未开战直接出手，无需二次确认");
            var shot0=sim.OpeningBody(self)!.Cast!;
            sim.Advance(shot0.Release-sim.Tick-1);
            check(other.Encounter==null&&self.Bag.Gear[0].Charge==100,"蓄力中扫过敌人不触发战斗");
            sim.ControlAim(1,0);
            Replay(sim,1,"末刻针锋改向");
            check(self.Encounter==null&&shot0.Power>0&&self.Bag.Gear[0].Charge==75,"飞针离手先飞行，接触前无人交战");
            sim.ControlAim(0,60);
            Replay(sim,(int)(shot0.End-sim.Tick),"交战后飞针命中");
            check(shot0.AimY==0&&!shot0.Miss&&shot0.Victims.SequenceEqual([passer.Id])&&other.Encounter==null&&
                sim.HostileToControl(passer)&&!sim.HostileToControl(other)&&self.Bag.Gear[0].Charge==75,
                "离手后不转向，首先碰到的路人挡住飞针并产生敌意，只扣一次消耗");
        }
        {
            var (sim,self,other)=Pair(true,true);
            sim.Control!.TargetId=other.Id;
            sim.ControlAim(1,0);
            string weapon=self.UsableWeapon!.Name;
            check(sim.ControlSlot(weapon)==1&&sim.ControlAttack(other,weapon)==null,"附身弓箭归兵器栏");
            var opening=sim.OpeningBody(self)!.Cast!;
            check(!sim.ChangeWear(self,self.Wearing(BodySlot.Weapon)!)&&!sim.AutoEquip(self),
                "首击蓄势中不得临时更换武器或法器");
            sim.Advance(opening.Release-sim.Tick-1);
            sim.ControlAim(0,1);
            check(other.Encounter==null&&opening.AimY>0,"拉弓末刻可偏离选中目标");
            sim.Advance(1);
            check(self.Encounter==null&&sim.ReleasePossession(),"射偏不触怒对方，可在离弦后退出");
            Replay(sim,(int)(opening.End-sim.Tick+3),"脱离附身仍结算飞箭");
            check(opening.Miss&&opening.AimX==0&&other.Encounter==null,"离弦后保留原方向并落空");
        }
        {
            var (sim,self,other)=Pair(true,true);
            sim.Control!.TargetId=other.Id;sim.ControlAim(1,0);
            check(sim.ControlAttack(other,self.UsableWeapon!.Name)==null,"退出前已承诺拉弓");
            var first=sim.OpeningBody(self)!.Cast!;
            sim.Advance(2);
            check(sim.ReleasePossession(),"蓄势中退出，保留已承诺的箭");
            Replay(sim,(int)(first.Release-sim.Tick),"退出后完成拉弓");
            check(self.Encounter==null&&first.Power>0&&sim.PossessedId==0&&
                sim.OpeningBody(self)?.Cast==first,"退出后离弦，接触前保留原招式");
            check(sim.Possess(self)&&sim.OpeningBody(self)?.Cast==first,"飞箭途中再次接管，不打断首击");
            Replay(sim,5,"附身重入");
        }
        {
            var (sim,self,other)=Pair(true);
            sim.Control!.TargetId=other.Id;sim.ControlAim(1,0);
            check(sim.ControlAttack(other,"玄铁针")==null,"未交战时飞针起手");
            var first=sim.OpeningBody(self)!.Cast!;
            sim.Advance(1);
            check(sim.Challenge(other,self,Wealth)?.Live?.B.Cast==first&&sim.OpeningBody(self)==null,
                "对方抢先发难，原首击转入守方且保留招式");
            Replay(sim,(int)(first.End-sim.Tick+2),"转为守方");
            check(first.Power>0&&self.Bag.Gear[0].Charge==75,"守方首击只消耗一次");
        }
        {
            var (sim,self,other)=Pair(true);
            var thief0=sim.SpawnOnLand();thief0.Until=Year;
            thief0.X=thief0.ToX=thief0.FromX=50;thief0.Y=thief0.ToY=thief0.FromY=0;
            sim.Control!.TargetId=other.Id;sim.ControlAim(1,0);
            check(sim.ControlAttack(other,"玄铁针")==null,"第三人闯入前起手");
            var first=sim.OpeningBody(self)!.Cast!;
            sim.Advance(1);
            check(sim.Challenge(thief0,self,Wealth)?.Live?.B.Cast==first,"突然受袭，保留已承诺的攻击");
            Replay(sim,(int)(first.End-sim.Tick+1),"第三人发难接入");
            check(!first.Miss&&first.AimedAt==other.Id&&first.Victims.SequenceEqual([thief0.Id])&&self.Bag.Gear[0].Charge==75,
                "沿原来的方向飞行，闯入者碰到飞针时受击");
        }
        {
            var (sim,self,other)=Pair();
            self.Bag.AddPaper(Design.Thunder,0,0);sim.RefreshOffers(self);
            sim.Control!.TargetId=other.Id;sim.ControlAim(-30,30);
            check(sim.ControlAttack(other,"落雷符")==null,"定点攻击锁定选中修士当时的位置");
            var first=sim.OpeningBody(self)!.Cast!;
            sim.Advance(1);sim.ControlAim(0,-20);
            check(other.Encounter==null&&first.AimX==114&&first.AimY==0,"落雷命中前维持原落点，未交战");
            Replay(sim,(int)(first.Release-sim.Tick),"落雷符首击");
            check(self.Bag.Papers.Count==0&&first.AimX==114&&sim.HostileToControl(other),"定点符纸落地时按原落点命中并引发敌意");
        }
        {
            var (sim,self,other)=Pair();
            sim.PlanPath(self,Discipline.Spirit);sim.Promote(self,true);
            double beforeSpirit=self.Spirit;
            sim.Control!.TargetId=other.Id;
            check(sim.ControlAttacks().SequenceEqual([SummonWolves])&&sim.ControlSlot(SummonWolves)==1&&
                sim.ControlAttack(other,SummonWolves)==null,"未开战可直接唤狼");
            Replay(sim,4,"首击唤狼");
            check(self.Encounter?.Live?.A.Pack is {Deployed:true}&&self.Spirit<beforeSpirit,
                "唤狼进入实战，按现有消耗出战");
        }
        {
            var (sim,self,other)=Pair();
            sim.PlanPath(self,Discipline.Body);sim.Promote(self,true);
            other.X=other.ToX=other.FromX=360;
            sim.Control!.TargetId=other.Id;
            check(sim.ControlAttack(other,"近身搏击")==null,"超出近战距离仍可打空");
            var first=sim.OpeningBody(self)!.Cast!;
            Replay(sim,(int)(first.End-sim.Tick+1),"近身短冲");
            check(first.Miss&&first.Drive>0&&Math.Abs(first.Drive-self.X)<.001&&self.Encounter==null&&!self.Moving,
                "只保留招式原有短冲，不自动追近");
        }
        {
            var (sim,self,other)=Pair();
            sim.Control!.TargetId=other.Id;
            sim.ControlAim(1,0);
            check(sim.ControlAttack(other,"玄铁针")==null,"死亡中断前出招");
            sim.Die(self,"寿元已尽");
            check(sim.Openings==null&&sim.Control==null,"出招者身故时清除未收招状态");
            Replay(sim,2,"出招者身故");
        }
        {
            var (sim,self,other)=Pair();
            self.DuelReady=sim.Tick+6*Month;
            sim.Control!.TargetId=other.Id;
            check(sim.ControlAttack(other,"玄铁针")!=null,"战后休整仍禁止向他人发起私斗");
            sim.Control.TargetId=0;
            self.Act=Work.Heal;self.SevereWound=true;
            check(sim.ControlAttack(null,"玄铁针")!=null,"重伤调养时不允许空放");
            self.Act=Work.Rest;self.SevereWound=false;
            check(sim.ControlAttack(null,"玄铁针")==null&&sim.ControlAttack(null,"玄铁针")!=null,
                "战后休整可自行练招，前招未完时仍须等待");
            Replay(sim,12,"休整期间练招");
            check(self.Bag.Gear[0].Charge==75&&self.DuelReady==6*Month&&other.Encounter==null,
                "空放照常消耗，不改变休整期限");
        }
        foreach(var skill in new[]{Skill.Fist,Skill.Charge,Skill.Quake,Skill.Fireball,Skill.IceNeedle,Skill.Lightning,Skill.Inferno}){
            var (sim,self,other)=Pair();
            other.Y=other.ToY=other.FromY=170;
            bool melee=skill is Skill.Fist or Skill.Charge or Skill.Quake;
            sim.PlanPath(self,melee?Discipline.Body:Discipline.Spell);sim.Promote(self,true);
            var law=self.Arts.Select(id=>sim.Laws[id]).First(f=>f.School==self.Path);
            if(skill is Skill.Lightning or Skill.Inferno){
                law.PrivateTeaching=false;law.Grade=Grade.Heaven;law.Skills=[skill,Skill.Ward,Skill.Conserve,Skill.Concentrate];
            }else law.Skills[0]=skill;
            string move=SkillName(skill);
            sim.ControlAim(900,0);
            double mana=self.Spirit;
            check(sim.ControlAttacks().Contains(move)&&sim.ControlSlot(move)==2&&sim.ControlAttack(null,move)==null,
                "无目标可施展"+move);
            var opening=sim.OpeningBody(self)!.Cast!;
            check(opening.Untargeted&&opening.AimedAt==0&&opening.Power==0&&opening.AimX>0&&
                opening.AimX<=opening.Reach+opening.Drive+.001&&sim.Control!.TargetId==0&&self.Spirit==mana,
                move+" 朝鼠标出手、超距截断，前摇不预扣");
            double early=opening.AimX;
            sim.Control!.TargetId=other.Id;
            sim.ControlAim(-600,0);
            check(opening.Kind==CastKind.Bolt?opening.AimX<0:opening.AimX==early,
                move+" 仅直射跟随末次鼠标方向");
            sim.ControlAim(600,0);
            Replay(sim,(int)(opening.End-sim.Tick+2),move+" 空放存读");
            check(opening.Power>0&&opening.Miss&&self.Spirit<mana&&self.Encounter==null&&other.Encounter==null&&sim.PrivateDuels==0,
                move+" 空放扣灵力且切换目标不转伤");
        }
        {
            var (sim,self,other)=Pair(true,true);
            sim.ControlAim(1,0);
            check(sim.ControlAttack(null,self.UsableWeapon!.Name)==null,"无目标蓄弓");
            var arrow0=sim.OpeningBody(self)!.Cast!;
            sim.Advance(1);
            check(sim.Challenge(other,self,Wealth)?.Live?.B.Cast==arrow0&&sim.ReleasePossession(),
                "空放中遭袭保留原箭，随后退出附身");
            Replay(sim,(int)(arrow0.End-sim.Tick+1),"空放转守方");
            check(!arrow0.Miss&&arrow0.Power>0&&arrow0.AimedAt==0&&arrow0.Victims.SequenceEqual([other.Id]),"中途入战时仍按原箭方向命中");
        }
        {
            var (sim,self,other)=Pair(true);
            other.X=other.ToX=other.FromX=85;
            int cell=sim.Maps[0].CellAt(143,0);
            var near=sim.SpawnAt(0,cell,new BirthPlan{Name="临焰修士",Roots=1});near.Until=Year;
            near.X=near.ToX=near.FromX=143;near.Y=near.ToY=near.FromY=0;
            sim.RefreshOffers(near);
            self.Bag.AddPaper(Design.Blast,0,0);sim.RefreshOffers(self);
            sim.ControlAim(114,0);
            check(sim.ControlAttack(null,Formula.All[(int)Design.Blast].Name)==null,"未选人释放地面爆炎");
            var blast=sim.OpeningBody(self)!.Cast!;
            Replay(sim,(int)(blast.Release-sim.Tick),"地面范围命中后存读");
            check(!blast.Miss&&blast.Victims.SequenceEqual([other.Id,near.Id])&&sim.HostileToControl(other)&&sim.HostileToControl(near),
                $"爆炎同时击中两人并分别产生仇恨 · 命中 {string.Join(',',blast.Victims)} · {sim.HostileToControl(other)}/{sim.HostileToControl(near)} · {sim.MotionAt(near)}");
            Replay(sim,7,"多人仇恨读回续推");
        }
        {
            var (sim,self,other)=Pair();
            other.X=other.ToX=other.FromX=48;
            sim.PlanPath(self,Discipline.Body);sim.Promote(self,true);
            sim.ControlAim(1,0);
            check(sim.ControlAttack(null,"近身搏击")==null,"未选人释放近身搏击");
            var punch=sim.OpeningBody(self)!.Cast!;
            Replay(sim,(int)(punch.Release-sim.Tick),"近战扫过修士实体");
            check(punch.Victims.SequenceEqual([other.Id])&&sim.HostileToControl(other),"近战碰到修士判定命中并获得仇恨");
        }
        {
            var (sim,self,other)=Pair(true);
            var duelist=sim.SpawnAt(0,sim.Cell(other.Site),new BirthPlan{Name="斗法修士",Roots=1});
            duelist.X=duelist.ToX=duelist.FromX=156;duelist.Y=duelist.ToY=duelist.FromY=0;
            duelist.Stones=500;
            check(sim.Challenge(other,duelist,Wealth) is {Live:{}},"另一位修士正在交手");
            var duel=other.Encounter!;
            duel.Live!.A.Ready=duel.Live.B.Ready=TickRate*3;
            self.Bag.AddPaper(Design.Thunder,0,0);sim.RefreshOffers(self);
            sim.ControlAim(other.X-self.X,other.Y-self.Y);
            check(sim.ControlAttack(null,"落雷符")==null,"可以朝已经交手的修士所在处直接出招");
            var stray=sim.OpeningBody(self)!.Cast!;
            sim.Advance(stray.Release-sim.Tick);
            check(stray.Victims.SequenceEqual([other.Id])&&self.Encounter==null&&other.Encounter?.Rounds.Last().Source==self.Id&&
                sim.HostileToControl(other),"命中已在交手的修士，照常结算并记录施术者");
            Replay(sim,5,"外来招式命中另一场交手后存读");
        }
        {
            var (sim,self,other)=Pair(true);
            other.Y=other.ToY=other.FromY=65;
            self.Bag.AddPaper(Design.Fire,0,0);sim.RefreshOffers(self);
            sim.ControlAim(1,0);
            check(sim.ControlAttack(null,Formula.All[(int)Design.Fire].Name)==null,"无目标火球符");
            var paper=sim.OpeningBody(self)!.Cast!;
            Replay(sim,(int)(paper.End-sim.Tick+1),"空放火球符");
            check(paper.Miss&&paper.Power>0&&self.Bag.Papers.Count==0&&other.Encounter==null,
                "朝空地释放照常耗符，未命中时无仇无伤");
            sim.Advance(60);
            check(sim.PlayerChallenge(self,other,Wealth)==""&&sim.ControlAttack(null,"玄铁针")==null,
                "已交战时也可主动空放");
            var me=self.Encounter!.Live!.A;
            for(int i=0;i<12&&me.Cast==null;i++)sim.Advance(1);
            var shot0=me.Cast!;
            Replay(sim,(int)(shot0.End-sim.Tick),"交战中取消目标");
            check(shot0 is {Miss:true,Untargeted:true,AimedAt:0}&&self.Bag.Gear[0].Charge==75&&shot0.Blow.Loss==0,
                "已交战空放也不把原对手作为受击者");
        }
        {
            var (sim,self,other)=Pair();
            sim.PlanPath(self,Discipline.Spirit);sim.Promote(self,true);
            check(sim.AcquireWear(self,Armory.Weapon(1,Armory.Staff),true)&&sim.ControlAttack(null,SummonWolves)==null,
                "灵修无需选定敌人即可唤狼");
            sim.Control!.TargetId=other.Id;
            Replay(sim,8,"无目标唤狼");
            var pack=sim.OpeningBody(self)!.Pack!;
            check(pack is {Deployed:true,Untargeted:true,Target:0}&&pack.Wolves.Exists(x=>x.Placed)&&
                pack.Wolves.TrueForAll(x=>x.Contact<0)&&self.Encounter==null&&other.Encounter==null,"无目标灵狼实体落地并守在主人身边");
            sim.Control.TargetId=0;
            double beforePractice=self.Spirit;
            check(sim.ControlAttacks().Contains("治疗灵狼")&&sim.ControlAttack(null,"治疗灵狼")==null,"无目标可向健康灵狼施展治疗");
            Replay(sim,4,"健康灵狼治疗蓄势");
            check(self.Wolves!.All(w=>w.Health==1)&&self.Spirit==beforePractice-sim.I("staffCost")&&
                sim.OpeningBody(self)!.LastHeal==sim.Tick,"健康灵狼受术仍扣足灵力，气血不越上限");
            sim.Advance(50);
            self.Wolves![0].Health=.4;
            check(sim.ControlAttack(null,"治疗灵狼")==null,"空放唤狼后可治疗自己的伤狼");
            Replay(sim,4,"无目标灵狼治疗");
            check(self.Wolves[0].Health>.4&&sim.ControlAttacks().Contains(BoostWolves),"未交战也可照常照料灵狼");
            sim.Advance(50);
            check(sim.ControlAttack(null,BoostWolves)==null,"空放唤狼后可使用增伤");
            Replay(sim,4,"无目标灵狼增伤");
            check(pack.Wolves.Exists(x=>x.Blessed>sim.Tick)&&sim.ReleasePossession(),"无目标增伤实效，退出附身");
            Replay(sim,2,"空放灵狼收回");
            check(sim.Openings==null&&other.Encounter==null,"空放灵狼退出后无残留");
        }
        var (w,p,foe)=Pair();
        p.Bag.AddPaper(Design.Fire,0,0);w.RefreshOffers(p);
        check(w.PlayerChallenge(p,foe,Blood)!=""&&w.PlayerChallenge(p,foe,Wealth)=="","附身选择对手，不能伪造血仇");
        var b=p.Encounter!.Live!.A;
        int mood=p.Mood;
        w.Advance(9);
        check(b.X==0&&b.Y==0&&b.Casts==0&&b.DodgeUntil==0&&p.Mood==mood,"等待指令时不自行走位出招");
        check(w.PlayerMove(p,0,18)==""&&b.Y==0&&w.PlayerMove(p,double.NaN,0)!="","暂停只登记合法落点");
        Replay(w,8,"附身移步");
        check(b.Y==18&&b.X==0&&b.Casts==0,"附身按战场速度移步并驻足");
        check(w.PlayerDodge(p,0,-50)==""&&w.PlayerDodge(p,0,-50)!="","闪身受原冷却约束");
        Replay(w,5,"附身闪身");
        check(b.Y<18&&w.PlayerStrike(p,114,0)==""&&w.PlayerStrike(p,0,0,99)!="","瞄准敌人，并拒绝不存在的招式");
        Replay(w,1,"已备招");
        var shot=b.Cast!;
        check(shot is {Manual:true,Blow.Move:"玄铁针"}&&p.Bag.Gear[0].Charge==100&&
            shot.AimX>114&&Math.Abs((shot.AimY-b.Y)*114+b.Y*shot.AimX)<1e-5,"直射沿指向蓄势，不预扣储灵");
        Replay(w,(int)(shot.Release-w.Tick),"附身蓄势");
        check(p.Bag.Gear[0].Charge==75&&shot.Power>0,"出招仅支付一次");
        Replay(w,10,"在途飞针");
        check(b.Casts==1&&p.Bag.Gear[0].Charge==75,"命中后不自动连击");
        check(w.PlayerWithdraw(p)=="","附身手动退离");
        Replay(w,1,"实战退离");
        check(w.PlayerWithdraw(p)==""&&w.ReleasePossession()&&b.Orders==null,"停止撤退，解除接管时移除玩家指令");
        Replay(w,3,"交还战斗控制");

        var (spar,a,t)=Pair(true,true);
        check(spar.PlayerChallenge(a,t,Spar)==""&&spar.PlayerStrike(a,114,0)=="","附身持弓切磋");
        var left=a.Encounter!.Live!.A;
        for(int n=0;n<7&&left.Cast==null;n++)spar.Advance(1);
        var arrow=left.Cast!;
        check(arrow is {Manual:true,IsArrow:true}&&spar.PlayerStrike(a,50,50)==""&&arrow.AimY>0,"附身拉弓期间能手动改向");
        Replay(spar,(int)(arrow.Release-spar.Tick-1),"离弦前最后一刻");
        check(spar.PlayerStrike(a,114,0)==""&&arrow.AimY==0,"附身拉弓末刻仍可手动改向");
        spar.DirectX=1;spar.Advance(1);spar.DirectX=0;
        check(left.X>0&&arrow.FromX==left.X&&arrow.FromY==left.Y&&arrow.AimY==0,"边拉弓边移动，离弦点取释放时的脚下");
        Replay(spar,2,"附身长弓");
        check(arrow.AimY==0&&spar.PlayerWithdraw(a)==""&&a.Encounter==null&&t.Encounter==null,"主动结束切磋");

        var (def,defender,thief)=Pair(true);
        defender.Bag.AddPaper(Design.Iron,0,0);def.RefreshOffers(defender);
        check(def.Challenge(thief,defender,Wealth)!=null,"附身者仍可受袭");
        var guarded=Copy(def);var guardedSelf=guarded.Get(defender.Id)!;
        check(guarded.PlayerGuard(guardedSelf,true)==""&&guarded.PlayerGuarding(guardedSelf),"明确允许以器符护体");
        Replay(def,17,"受击不自动消耗物品");
        Replay(guarded,17,"按令护体");
        check(defender.Bag.Papers.Count==1&&guardedSelf.Bag.Papers.Count==0,"玩家护体选择影响真实符箓消耗");
        check(defender.Encounter!.Live!.B.Casts==0&&defender.Encounter.Reply.Loss==0&&defender.Encounter.Attack.Loss>0,
            "被击中时照常受伤，不擅自反击");

        var (raid,raider,runner)=Pair(force:100);
        raider.Bag.AddPaper(Design.Thunder,0,0);raid.RefreshOffers(raider);
        int thunder=Array.IndexOf(raid.PlayerAttacks(raider),"落雷符");
        check(thunder>=0&&raid.PlayerChallenge(raider,runner,Wealth)==""&&raid.PlayerPursue(raider,true)==""&&
            raid.PlayerStrike(raider,runner.X,runner.Y,thunder)=="","主动选招，可在法器之外指定落雷符");
        for(int i=0;i<22&&raider.Encounter?.Live!=null;i++)raid.Advance(1);
        check(raider.Encounter is {Chase:not null} pursuit&&pursuit.Winner==raider.Id&&
            raider.Bag.Papers.Count==0&&raider.Bag.Gear[0].Charge==100,"胜后按玩家选择追击，只消耗落雷符");
        var escape=Copy(raid);
        check(raid.PlayerWithdraw(raider)==""&&runner.Encounter==null&&raid.DuelDeaths==0,"追击者可在途中收手");
        Replay(raid,1,"追击收手");
        var escaped=escape.Get(runner.Id)!;
        escaped.Bag.AddPaper(Design.Escape,0,0);escape.RefreshOffers(escaped);
        check(escape.ReleasePossession()&&escape.Possess(escaped)&&escape.PlayerWithdraw(escaped)==""&&
            escaped.Encounter==null&&escaped.Bag.Papers.Count==0,"接管败者，依令使用遁地符脱身");
        Replay(escape,1,"败者脱身");
        check(escaped.History.All(e=>!e.Text.StartsWith("天道附身，天道附身")),"附身战斗事件只标注一次来源");

        const int mid=32*64+32;
        var land=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
        foreach(var (first,last) in TerrainBrush.Rows(land,mid,4))
            for(int k=first;k<=last;k++)land.SuppressedTrees.Add(k);
        var wild=new World(418,0,rules,new(rules.Default){["visitors"]=0},[land]);
        var visitor=wild.SpawnAt(0,mid);
        var local=wild.SpawnAt(0,mid+1);
        check(wild.Possess(visitor)&&wild.PlayerChallenge(visitor,local,Spar)=="","野外相邻地点无需站在同一格即可切磋");
        Replay(wild,2,"山野近邻交手");
        check(wild.PlayerWithdraw(visitor)==""&&visitor.History.Any(e=>e.Type==Deed.Spar&&e.Text.StartsWith("天道附身，在")),
            "山野切磋收手并准确记录玩家来源");
        Replay(wild,3,"山野切磋结束");

        {
            var map=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
            foreach(var (startCell,endCell) in TerrainBrush.Rows(map,mid,10))
                for(int k=startCell;k<=endCell;k++)map.SuppressedTrees.Add(k);
            var sim=new World(418,0,rules,new(rules.Default){["visitors"]=0,["evadeWill"]=0},[map]);
            var self=sim.SpawnAt(0,mid);var other=sim.SpawnAt(0,mid+7);
            self.Until=other.Until=Year;
            sim.PlanPath(self,Discipline.Body);sim.Promote(self,true);
            check(sim.AcquireWear(self,Armory.Weapon(1,Armory.Bow),true)&&sim.Possess(self),"山野开弓");
            sim.Control!.TargetId=other.Id;sim.ControlAim(1,0);
            check(sim.ControlAttack(other,self.UsableWeapon!.Name)==null,"地面首箭蓄势");
            var first=sim.OpeningBody(self)!.Cast!;
            double from=self.X;
            sim.DirectX=-1;sim.Advance(first.Release-1-sim.Tick);
            sim.ControlAim(0,1);sim.Advance(1);sim.DirectX=0;
            check(self.X<from&&first.FromX==self.X&&first.AimX==self.X&&first.AimY>self.Y&&other.Encounter==null,
                "山野拉弓与自由移动并存，出手以释放刻位置及鼠标方向为准");
            Replay(sim,(int)(first.End-sim.Tick+12),"山野射偏");
        }

        {
            var map=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
            foreach(var (lo,hi) in TerrainBrush.Rows(map,mid,12))
                for(int k=lo;k<=hi;k++)map.SuppressedTrees.Add(k);
            var sim=new World(418,0,rules,new(rules.Default){["visitors"]=0,["evadeWill"]=0},[map]);
            var self=sim.SpawnAt(0,mid);var other=sim.SpawnAt(0,mid+2);
            self.Until=other.Until=Year;
            check(sim.Send(other,sim.Locate(0,mid+9),false)&&sim.Possess(self),"准备对赶路修士出手");
            sim.Control!.TargetId=other.Id;
            sim.ControlAim(-1,0);
            check(sim.ControlAttack(other,"玄铁针")==null,"向行人反向出招");
            var shot0=sim.OpeningBody(self)!.Cast!;
            sim.Advance(shot0.Release-sim.Tick-1);
            check(other.Moving&&other.Encounter==null,"末刻仍无实际威胁，行人不停");
            var mark=sim.MotionAt(other);
            sim.ControlAim(mark.X-self.X,mark.Y-self.Y);
            Replay(sim,(int)(shot0.End-sim.Tick),"弹道接触行人");
            check(self.Encounter?.Motive==Attack&&!other.Moving&&other.Encounter==self.Encounter&&
                shot0.Victims.SequenceEqual([other.Id]),"飞针命中后从行进处接敌");
            Replay(sim,4,"赶路中私斗");
        }

        {
            var group=FreeWarTests.Field(rules,2,2);
            var war0=group.Campaigns.Single();
            var self=group.Get(war0.SideA[0])!;
            var me=self.Encounter!.Live!.A;
            var mark=self.Encounter.Live.B;
            check(group.Possess(self),"接管宗战修士以试空放");
            group.ControlAim(mark.X-me.X,mark.Y-me.Y);
            check(group.ControlAttack(null,group.ControlAttacks()[0])==null,"已有宗战对手，仍可无目标空放");
            for(int step=0;step<12&&me.Cast==null;step++)group.Advance(1);
            var move=me.Cast!;
            check(move.Untargeted&&move.AimedAt==0,"宗战不指定默认目标");
            Replay(group,(int)(move.End-group.Tick+1),"宗战空放");
            check(!move.Miss&&move.Victims.Length>0&&move.Power>0,"宗战中自由出招按接触判定");
        }
        var field=FreeWarTests.Field(rules,2,2);
        var war=field.Campaigns.Single();
        var soldier=field.Get(war.SideA[0])!;
        var enemy=field.Get(war.SideB.Single(id=>id!=soldier.Encounter!.Second))!;
        var body=soldier.Encounter!.Live!.A;
        check(field.Possess(soldier)&&field.PlayerTarget(soldier,enemy)==""&&soldier.Encounter!.Second==enemy.Id,
            "宗战途中接管，指定转攻另一敌人");
        int before=body.Casts;
        Replay(field,6,"宗战接管");
        check(body.Casts==before&&soldier.Encounter!.Second==enemy.Id,"战场不自行攻敌换敌");
        var target=enemy.Encounter!.Live!.A;
        check(field.PlayerStrike(soldier,target.X,target.Y)==""&&field.PlayerPursue(soldier,true)=="","宗战手动瞄准与追击命令");
        Replay(field,3,"多人战场起手");
        check(body.Cast is {Manual:true} hit&&hit.AimedAt==enemy.Id,"宗战招式保留原选敌");
        check(field.ReleasePossession(),"蓄势中退出附身");
        Replay(field,20,"放手后已发出的箭保持原方向");
    }
}
