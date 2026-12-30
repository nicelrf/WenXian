using WenXian.Sim;
namespace WenXian.Game;
internal sealed class HuntTrial {
    static readonly int[] Rolls=[418,553,725];
    public readonly int Take,Mark;
    public readonly World W;
    public readonly Actor[] P;
    public readonly WildBeast B;
    readonly Outing Group;
    public double[] Lost=[0,0,0];
    public int[] Hits=[0,0,0], Landed=[0,0,0];
    public long Over=-1,First=-1;
    public string Outcome="";
    public double LastHP=1;
    readonly Action<string> Log;
    readonly bool unarmed;
    internal HuntTrial(Rules rules,int take,Action<string> log,bool trio=false,bool unarmed=false){
        Take=take;Log=log;
        this.unarmed=unarmed;
        if(unarmed&&!trio)throw new ArgumentException("空装复验须使用三修队伍");
        // Repeatable encounter, independent of travel and invitation decisions.
        const int seed=418;
        W=new World(seed,0,rules,maps:[Region.Generate(seed,0,96,96)],greatWild:true);
        var m=W.Maps[W.GreatWildMap];var wild=W.Mountains!;
        int origin=W.HumanMountainGates[0],gate=W.MountainGates.First(g=>W.MountainGateSide(g)==0);
        int C(int x,int y)=>y*m.Width+x;
        int kind=trio?14:8,den=wild.Dens.FindIndex(d=>d.Kind==kind);
        int spot=trio?Approach(m,wild.Dens[den].Cell):C(12,34);
        int seat=spot+8*m.Width;Mark=spot;
        var start=new[]{seat-m.Width,seat-1,seat+1};
        P=Enumerable.Range(0,3).Select(i=>W.SpawnAt(0,W.Cell(origin))).ToArray();
        Group=new Outing{Kind=OutingKind.Mountain,Stage=OutingStage.Walk,Leader=P[0].Id,Origin=origin,Destination=gate,
           Members=P.Select(p=>p.Id).ToList(),Route=[gate,W.Locate(1,seat),W.Locate(1,Mark)],Stop=3,Deadline=500,GraceLimit=600};
        W.Outings.Add(Group);
        for(int i=0;i<3;i++){
            var p=P[i];
            if(trio)EquipHunter(p,i);
            p.Xp=W.Need(p)*(trio?.375:.55);p.Spirit=W.Stats(p).Spirit;p.Fatigue=0;
            if(trio&&p.Path==Discipline.Spirit){
                // The test starts with a trained pack, including the third
                // bond available at mid Foundation. No replacements in battle.
                if(W.PackLimit(p)<3||p.Wolves?.Count!=2)throw new Exception("狼契上限或初始狼群异常");
                p.Wolves.Add(new SpiritWolf{Number=++p.WolfSerial,Born=W.Tick});
                Log($"PACK {p.Name} {string.Join('、',p.Wolves.Select(w=>w.Name(p.Id)))}");
            }
            if(p.Child||p.Moving||W.Stage(p)!=(trio?2:6)||p.Rank!=(trio?1:0)||!m.OpenGround(start[i]))throw new Exception("bad actor start");
            p.Site=W.Locate(1,seat);var pos=m.Point(start[i]);
            p.X=p.FromX=p.ToX=pos.X;p.Y=p.FromY=p.ToY=pos.Y;
            p.Focus=Group.Target;p.Target=-1;p.Party=Group;p.Act=i==0?Work.Invite:Work.Keep;p.Until=1;
            p.Why="与同伴围猎"+World.WildKinds[kind].Name;
            wild.Visits.Add(p.Id,new(){Origin=origin,Arrived=W.Tick});
            Log($"ACTOR {i} {p.Name} {W.RealmName(p)} atk={W.FightingStats(p).Damage:F6} hp={W.FightingStats(p).Health:F6} def={W.FightingStats(p).Defense:F6} gear={p.Bag.Gear.Count} papers={p.Bag.Papers.Count} stage={W.Stage(p)}");
        }
        wild.Beasts.Clear();wild.Patrols.Clear();
        B=new WildBeast{Id=++wild.Serial,Map=W.GreatWildMap,Kind=kind,Grade=wild.Dens[den].Depth,Den=den,Title="游荡",Scout=new(){Team=-1},
            Cell=spot,From=spot,Size=100,Dir=1,NextStep=6,Born=0,End=World.Year*24};
        wild.Beasts.Add(B);Group.Subject=B.Id;
        wild.Random=(uint)Rolls[take]^0xb2c350a9u;
        Log($"START {take+1} seed={seed} combat={Rolls[take]} {B.Name} hp={W.BeastHealth(B):F6} cell={B.Cell} members={P.Length}");
    }
    int Approach(Region m,int den){
        var trees=W.Trees(W.GreatWildMap);
        int best=-1,score=int.MaxValue;
        foreach(int c in Enumerable.Range(0,m.Cells.Length).Where(c=>m.DistanceSquared(c,den)<=32*32)
            .OrderBy(c=>m.DistanceSquared(c,den))){
            bool clear=true;
            for(int i=-2;i<=9&&clear;i++)for(int j=-2;j<=2;j++){
                int next=c+i*m.Width+j;
                if(!W.MountainGround(W.GreatWildMap,next)||!m.ClearPatch(c,next)){clear=false;break;}
            }
            if(!clear)continue;
            // Prefer an existing clearing without removing trees or changing
            // collision. Tall foreground props can hide a whole melee.
            int cover=0;
            for(int i=-4;i<=11;i++)for(int j=-4;j<=4;j++){
                int cell=c+i*m.Width+j;
                if(m.Cells[cell]==3)cover+=4;
                if(trees.TryGet(cell,out _))cover+=Math.Abs(j)<=2?5:1;
            }
            int cost=cover*10+m.DistanceSquared(c,den);
            if(cost<score){best=c;score=cost;}
        }
        if(best>=0)return best;
        throw new Exception("缺少连通的围猎空地");
    }
    void EquipHunter(Actor p,int index){
        var path=index switch{0=>Discipline.Body,1=>Discipline.Spell,_=>Discipline.Spirit};
        W.PlanPath(p,path);W.Promote(p,true);
        if(p.Path!=path||!W.GrantSet(p,1))throw new Exception("筑基配装失败");
        if(path!=Discipline.Spell&&p.UsableWeapon==null&&
           !W.AcquireWear(p,Armory.Weapon(1,path==Discipline.Spirit?Armory.Staff:0),true))
            throw new Exception("未佩兵器");
        foreach(var kind in new[]{Design.WindNail,Design.TwinFish}){
            if(!W.GiveTreasure(p,$"gear.{(int)kind}.1.3")||!W.Wear(p,p.Bag.Gear.Last()))
                throw new Exception("未佩攻防法器");
        }
        var worn=Enum.GetValues<BodySlot>().Select(p.Wearing).Where(x=>x!=null).ToArray();
        var relics=p.Bag.Gear.Where(g=>g.Equipped).ToArray();
        if(worn.Length!=(path==Discipline.Spell?9:10)||relics.Length!=2)throw new Exception("配装有缺");
        if(unarmed){
            // Build both cohorts identically, then remove the kit using the
            // normal slot logic. Otherwise the cached bonuses survive.
            foreach(var item in worn)if(!W.ChangeWear(p,item!))throw new Exception("卸装失败");
            // Leave the whole kit at the human gate. All item IDs still
            // have an owner for save/load, outside the hunting map.
            foreach(var g in p.Bag.Gear)g.Equipped=false;
            var stash=new Satchel{AttireItems=p.Bag.AttireItems,Gear=[..p.Bag.Gear],Papers=[..p.Bag.Papers]};
            if(!W.Estates.TryGetValue(Group.Origin,out var kept))W.Estates[Group.Origin]=kept=[];
            kept.Add(new Estate(0,Group.Origin,0,stash));
            p.Bag.AttireItems=null;
            p.Bag.Gear.Clear();p.Bag.Papers.Clear();
            if(!W.AutoEquip(p))throw new Exception("未能清空法器锁定");
            VerifyEmpty(p);
            Log($"KIT {p.Name} {World.PathName(path)} 空装 穿戴=0 兵器=0 法器=0 符纸=0");
            return;
        }
        Log($"KIT {p.Name} {World.PathName(path)} {string.Join('、',worn.Select(x=>x!.Info.Name))} 法器={string.Join('、',relics.Select(g=>Formula.Title(g.Kind,g.Tier,g.Quality)))}");
    }
    void VerifyEmpty(Actor p){
        if(!p.Benefits.Equals(default(WearBonus))||p.Bag.AttireItems is {Count:>0}||
           Enum.GetValues<BodySlot>().Any(slot=>p.Wearing(slot)!=null)||p.Bag.Gear.Count!=0||
           p.Bag.Papers.Count!=0||W.WildCombat.GetValueOrDefault(p.Id)?.Pack is {Release:>0} or {Blessed:>0})
            throw new Exception($"第 {W.Tick} 刻 {p.Name} 出现装备、符纸或法杖加成");
    }
    public void Step(){
        if(Over>=0)return;
        // Resolve the shot even if the hunter dies in the same tick and the
        // world retires their completed contact before this recorder samples it.
        var pending=P.Select(p=>W.WildCombat.GetValueOrDefault(p.Id)?.Attack?.Shot).ToArray();
        W.Advance(1);
        if(unarmed)foreach(var a in P)VerifyEmpty(a);
        var t=W.Tick;
        if(First<0&&B.Target!=0)First=t;double damages=0;
        for(int i=0;i<P.Length;i++){
            var p=P[i];
            var f=W.WildCombat.GetValueOrDefault(p.Id);
            double loss=W.Get(p.Id)==null?1:f?.Loss??Lost[i];
            if(Math.Abs(loss-Lost[i])>0.000001)Log($"HURT {t} {p.Name} loss={loss:F6} dead={W.Get(p.Id)==null} move={p.Why}");
            Lost[i]=loss;
            if(f?.Attack?.Shot is {} a&&a.Release==t)Log($"LAUNCH {t} {p.Name} {a.Blow.Move} start={a.Start} end={a.End} from={a.FromX:F1},{a.FromY:F1} to={a.AimX:F1},{a.AimY:F1}");
            if((f?.Contact?.Shot??W.LastShots?.FirstOrDefault(l=>l.Fallen==p.Id)?.Shot??pending[i]) is {} s&&s.Resolved==t){
                if(!s.Miss)Landed[i]++;
                damages+=s.Blow.Loss;
                if(s.Resolved<s.Release||s.Kind==CastKind.Bolt&&s.Resolved==s.Release||s.Miss&&s.Blow.Loss>0)
                    throw new Exception("Bad strike clock");
                Log($"CONTACT {t} {p.Name} {s.Blow.Move} start={s.Start} release={s.Release} missed={s.Miss} loss={s.Blow.Loss:F9} pos={s.X:F1},{s.Y:F1} kind={s.Kind}");
            }
            if(f?.Pack is {} pack){
                if(f.AttackAt==t)Log($"SUPPORT {t} {p.Name} {f.Move} wolves={pack.Wolves.Count} mana={p.Spirit:F2}");
                if(pack.Release==t)Log($"STAFF {t} {p.Name} {f.Move} heal={pack.Restored:F4} until={pack.Blessed} mana={p.Spirit:F2}");
                foreach(var pet in pack.Wolves)if(pet.Contact==t){
                    var wolf=p.Wolves!.First(w=>w.Number==pet.Number);
                    damages+=pet.Loss;Hits[i]++;if(pet.Loss>0)Landed[i]++;
                    Log($"BITE {t} {wolf.Name(p.Id)} owner={p.Name} number={pet.Number} boosted={pack.Blessed>t} loss={pet.Loss:F9} pos={pet.X:F1},{pet.Y:F1}");
                }
            }else if(f?.AttackAt==t&&f.LastTarget==B.Id){
                Hits[i]++;Log($"STRIKE {t} {p.Name} {f.Move} beast={B.Hp:F8} shots={Hits[i]}");
            }
        }
        if(t%10==0||B.Hp!=LastHP||t==First)Log($"FRAME {t} beast={B.Hp:F8} at={B.Cell} target={B.Target} stage={Group.Stage} stop={Group.Stop} "+string.Join(" / ",P.Select((p,i)=>$"{p.Name}={1-Lost[i]:F4} cell={(W.Get(p.Id)==null?-1:W.ActualCell(p))} {p.Why}")));
        // A survivor can now outrun the beast. Its first unopposed patrol
        // step regenerates health even before the film's disengage timeout.
        double recovery=B.Hp+damages-LastHP;
        if(recovery>1e-8&&Math.Abs(LastHP+recovery-Math.Min(1,LastHP+.012))<1e-8)
            Log($"RECOVER {t} gain={recovery:F9}");
        else if(Math.Abs(recovery)>1e-8)throw new Exception($"Damage mismatch at {t} {LastHP-B.Hp} vs {damages}");
        LastHP=B.Hp;
        if(B.Dead>=0)Outcome=B.Name+"倒下";
        else if(P.All(p=>W.Get(p.Id)==null)&&W.LastShots?.Any(c=>c.Shot.Resolved==0)!=true)Outcome="小队全员阵亡";
        else if(First>0&&B.Target==0&&B.Strike==0&&t-B.Hit>=25&&P.All(p=>W.Get(p.Id)==null||W.OnMap(p)!=1||W.Maps[1].DistanceSquared(W.ActualCell(p),B.Cell)>44))Outcome="小队脱战";
        else if(t>=450)Outcome="尚未分出胜负";
        if(Outcome!=""){
            Over=t;
            Log($"RESULT {Take+1} start={First} end={t} {Outcome} beast={B.Hp:F9} "+string.Join(" / ",P.Select((p,i)=>$"{p.Name}={1-Lost[i]:F8} attacks={Hits[i]} landed={Landed[i]}")));
        }
    }
}
