namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckFightPacks(Rules rules,Action<bool,string> check){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Same(World world,long ticks){
            var copy=Copy(world);check(Storage.Hash(world)==Storage.Hash(copy),"战中状态逐项读回");
            world.Advance(ticks);for(int i=0;i<ticks;i++)copy.Advance(1);
            check(Storage.Hash(world)==Storage.Hash(copy),"存读后逐刻与步长合并结果一致");
        }
        void Until(World w,Func<bool> reached,int ticks,string step){
            while(ticks-->0&&!reached())w.Advance(1);
            if(!reached())foreach(var d in w.ActiveDuels)Console.WriteLine($"tick={w.Tick} view={d.First}->{d.Second} gap={FightGap(d.Live!.A,d.Live.B):F1} wolf={d.Live.A.Pack?.Target} feet={string.Join(',',d.Live.A.Pack?.Wolves.Select(x=>$"{x.Number}:{x.Contact}/{LengthOf(x.X-d.Live.B.X,x.Y-d.Live.B.Y):F1}")??[])} hits={d.Rounds.Count}");
            check(reached(),step);
        }
        (World World,Actor Keeper,Actor Enemy,Duel Duel) Solo(bool staff=true,bool practice=false){
            var w=new World(418,0,rules,new(rules.Default){["duelForce"]=1,["evadeWill"]=0,["visitors"]=0},
                [Region.Generate(418,0,129,129,pixels:Enumerable.Repeat((byte)Ground.Grass,129*129).ToArray())]);
            var p=w.SpawnOnLand();var e=w.SpawnOnLand();
            p.Stones=e.Stones=5000;p.Until=e.Until=Year;
            w.PlanPath(p,Discipline.Spirit);w.Promote(p,true);
            w.PlanPath(e,Discipline.Spell);w.Promote(e,true);w.Promote(e,true);
            e.Bag.Gear.Clear();e.Bag.Papers.Clear();e.Spirit=0;w.RefreshOffers(e);
            p.Xp=w.Need(p)*.375;p.Wolves!.Add(new(){Number=++p.WolfSerial,Born=w.Tick});
            if(staff)w.AcquireWear(p,Armory.Weapon(1,Armory.Staff),true);
            var at=w.Sites[p.Site];p.X=at.X-60;e.X=at.X+60;p.Y=e.Y=at.Y;
            if(practice)e.Bag.AddPaper(Design.Fire,0,0);
            var d=w.Challenge(p,e,practice?DuelMotive.Spar:DuelMotive.Wealth)!;
            d.Live!.A.Ready=1;d.Live.B.Ready=d.Live.Deadline;
            return (w,p,e,d);
        }
        {
            var (w,p,e,d)=Solo();var b=d.Live!.A;
            double mana=p.Spirit;
            Until(w,()=>b.Pack is {Deployed:false},4,"单挑先唤狼蓄势");
            check(b.Cast==null&&p.Spirit==mana&&d.Rounds.Count==0,"唤狼蓄势无投射物、无伤害、无灵力消耗");
            Same(w,4);
            var pack=b.Pack!;
            check(pack.Wolves.Count==3&&p.Spirit==mana-8&&d.Rounds.Count==0&&
                pack.Wolves.Select(x=>x.Number).SequenceEqual(p.Wolves!.Select(x=>x.Number)),"三只存活狼一次出战，接敌前扣一次唤狼灵力");
            Until(w,()=>b.HealRelease>w.Tick,8,"健康狼群进入法杖增伤蓄势");
            Same(w,b.HealRelease-w.Tick);
            check(b.LastHeal==w.Tick&&p.Spirit==mana-16&&pack.Wolves.All(x=>x.Blessed>w.Tick),"法杖增伤到释放刻才生效");
            Until(w,()=>pack.Wolves.All(x=>x.Contact>=0),24,"三只狼分别扑咬并结算");
            check(b.Cast==null&&b.Casts==0&&d.Rounds.All(r=>r.Attack.Move==WolfBite)&&
                d.Rounds.Count>=3&&d.Rounds.All(r=>r.Attack.Loss>0),"伤害全部来自到位的狼，灵修没有法杖弹道");
            check(Storage.Hash(w)==Storage.Hash(Copy(w)),"扑咬后狼脚步和回合战报读回");
        }
        {
            var (w,p,e,d)=Solo(staff:false);var b=d.Live!.A;
            var victim=p.Wolves![1];p.Wolves.RemoveAt(2);
            check(w.Possess(p),"斗法中附身灵修");
            w.Advance(8);
            check(b.Pack==null&&w.PlayerAttacks(p).SequenceEqual([SummonWolves]),"附身等待唤狼指令，无杖仍可御狼");
            check(w.PlayerStrike(p,b.X,b.Y)=="","附身下达唤狼指令");
            Until(w,()=>b.Pack is {Deployed:true},10,"附身确实召出仅剩的两只狼");
            check(b.Pack!.Wolves.Count==2&&w.PlayerAttacks(p).Length==0,"伤亡空位不产生替身，没带法杖没有辅助招式");
            var hit=new SkillCast{Power=w.WolfHealth(p,victim)*1.25,Blow=new("试剑","",0,false)};
            w.HitFightWolf(d,hit,new(b.Pack.Wolves[1],victim,p,b,0));
            check(p.Wolves.Count==1&&b.Pack.Wolves.Count==1&&hit.Blow.Guard.Contains("战死"),"受击伤亡从实际名册与战场一起移除");
            check(w.PlayerWithdraw(p)=="","附身可从御狼状态撤离");
            int hits=d.Rounds.Count;
            Same(w,12);
            check(b.Pack.Target==0&&d.Rounds.Count==hits&&b.Withdrawing,"主动撤退时灵狼回归，停止扑咬");
        }
        {
            var (w,p,e,d)=Solo(practice:true);var b=d.Live!.A;
            double mana=p.Spirit;
            Until(w,()=>b.Pack is {Deployed:true},12,"切磋同样召出真实狼群");
            var pet=b.Pack!.Wolves[1];var wolf=p.Wolves![1];
            var shot=new SkillCast{Power=w.WolfHealth(p,wolf)*2,Blow=new("试剑","",0,false)};
            w.HitFightWolf(d,shot,new(pet,wolf,p,b,0));
            check(b.Pack.Wolves.Count==2&&p.Wolves.Count==3&&wolf.Health==1&&p.Spirit==mana,"普通切磋狼只退场，气血与灵力无永久损耗");
            Same(w,12);
        }
        {
            var w=FreeWarTests.Field(rules,3,3,wolves:true);
            var war=w.Campaigns.Single();var p=w.Get(war.SideA[0])!;var ally=w.Get(war.SideA[1])!;
            var foe=w.Get(war.SideB[1])!;var body=p.Encounter!.Live!.A;
            var b=foe.Encounter!.Live!.A;
            Until(w,()=>body.Pack is {Deployed:true},18,"宗战共享战场中的三狼出战");
            var pack=body.Pack!;
            check(w.OrderWar(p,foe.Id)&&w.OrderWar(ally,p.Id)&&ally.Encounter?.Unit?.Support==p.Id,
                "灵修转火与体修掩护可同时下令");
            w.Advance(1);
            check(pack.Target==foe.Id&&p.Encounter!.Live!.B==b&&ReferenceEquals(body.Pack,pack),"转火保留原狼群与真实落脚");
            Same(w,8);
            check(w.ActiveDuels.SelectMany(x=>x.Rounds).Any(h=>h.Source==p.Id&&h.Target==foe.Id&&
                (h.Attack.Move==WolfBite||h.Reply.Move==WolfBite)),"多人战中狼咬伤指定修士");
        }
        {
            const int n=64,mid=32*n+32;
            var pixels=Enumerable.Repeat((byte)1,n*n).ToArray();pixels[mid]=3;
            var map=Region.Generate(418,0,n,n,pixels:pixels);
            var w=new World(418,0,rules,maps:[map]);
            foreach(var (first,last) in TerrainBrush.Rows(map,mid,6))
                for(int k=first;k<=last;k++)map.SuppressedTrees.Add(k);
            var p=w.SpawnAt(0,mid-1);var e=w.SpawnAt(0,mid+1);
            w.PlanPath(p,Discipline.Spirit);w.Promote(p,true);
            var (x,y)=map.Point(mid);int site=p.Site;
            var pet=new FightWolf{X=x-56,Y=y,PrevX=x-56,PrevY=y,Number=p.Wolves![0].Number,Placed=true};
            var foe=new CombatBody{X=x+56,Y=y,PrevX=x+56,PrevY=y};
            var body=new CombatBody{X=pet.X,Y=pet.Y,Pack=new(){Strength=1,Reach=146,Interval=17,Wolves=[pet]}};
            var d=new Duel(0,site,DuelMotive.Wealth,true,p.Id,e.Id,p.Name,e.Name,NoBlow,NoBlow,0,0,""){
                Live=new(){A=body,B=foe,Deadline=99}};
            bool clear=true,detour=false;var hits=new List<SkillCast>();
            for(int t=4;t<48&&hits.Count==0;t++){
                w.Advance(t-w.Tick);w.StepPack(d,p,body,e,foe,hits);
                clear&=w.WolfTerrain(0,pet.PrevX,pet.PrevY,pet.X,pet.Y,pet.Radius);
                detour|=Math.Abs(pet.Y-y)>8;
            }
            check(clear&&detour&&hits is [{Blow.Move:WolfBite}]&&LengthOf(pet.X-foe.X,pet.Y-foe.Y)<=pet.Radius+w.PersonRadius(e)+6,
                "岩石挡住直线时，狼逐步绕过，只有实际贴身才扑咬");
        }
        {
            var w=new World(418,0,rules,maps:[Region.Generate(418,0,129,129,pixels:Enumerable.Repeat((byte)Ground.Grass,129*129).ToArray())]);
            var keeper=w.SpawnOnLand();var other=w.SpawnOnLand();
            w.PlanPath(keeper,Discipline.Spirit);w.Promote(keeper,true);
            var wolves=keeper.Wolves!;wolves[1].Health=.35;
            check(w.StartMeetFight(keeper,other,keeper.Site,keeper.Id),"大会擂台开战");
            var d=keeper.Encounter!;var b=d.Live!.A;
            d.Live.B.Ready=90;
            Until(w,()=>b.Pack is {Deployed:true},18,"擂台的临时灵狼出战");
            var wolf=w.CombatPack(keeper)![1];var pet=b.Pack!.Wolves[1];
            var strike=new SkillCast{Power=w.WolfHealth(keeper,wolf)*.5,Blow=new("试剑","",0,false)};
            w.HitFightWolf(d,strike,new(pet,wolf,keeper,b,0));
            check(strike.Blow.Guard.Contains("退场")&&strike.Blow.Loss==0&&w.CombatPack(keeper)!.Count==1&&
                wolves.Count==2&&wolves[1].Health==.35,"大会后位灵狼可先退场，真实名册保留原伤");
            var saved=Copy(w);var owner=saved.Get(keeper.Id)!;
            check(saved.CombatPack(owner)!.Count==1&&Storage.Hash(w)==Storage.Hash(saved),"擂台退场与出战同序读回");
            saved.AbortMeetFight(owner.Encounter!);
            check(saved.CombatPack(owner)!.Count==2&&owner.Wolves![1].Health==.35,"下台恢复真实狼群及原伤");
        }
    }
}
