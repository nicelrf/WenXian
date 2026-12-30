namespace WenXian.Sim;
public sealed partial class World {
    void WildTerrainChanged(int map){
        if(Mountains is not {} w)return;
        var m=Maps[map];
        foreach(var b in w.Beasts)if(b.Map==map){
            if(!m.Land(b.From)||!m.Land(b.Cell)||!BeastPatrolGround(b,b.MountainHome)||
               !BeastTerritory(b,b.From)||!BeastTerritory(b,b.Cell)){
                ReturnWildRoamer(b);
            }else{
                if(b.Strike>0&&(!m.Land(b.Aim)||!BeastTerritory(b,b.Aim)))DropTarget(b);
                if(b.Scout is {Focus:>=0} scout&&!m.Land(scout.Focus))ClearWildImpact(scout);
            }
        }
    }
    // A complete former roster identifies the last shipped map. Preserve
    // its terrain, player trip, loot timers, bosses and actual patrols.
    static void RetireOldWildlife(WildCountry w){
        ReadOnlySpan<int> former=[0,2,2,0,5,0, 2,3,1,3,2,5, 5,0,3,4,5,2, 3,6,7,3,2,5];
        for(int i=0;i<former.Length;i++)if(w.Dens[i]?.Kind!=former[i])return;
        w.Beasts.RemoveAll(b=>b!=null&&b.Scout==null&&(uint)b.Den<DenKinds.Length&&
            b.Kind==w.Dens[b.Den].Kind&&!LesserBoss(b.Kind));
        for(int i=0;i<DenKinds.Length;i++)w.Dens[i].Kind=DenKinds[i];
    }
    internal void ValidateWilds(){
        if(Mountains is not {} w)return;
        var m=Maps[GreatWildMap];
        if(MountainGates==null||HumanMountainGates==null||
           MountainGates.Count!=0&&MountainGates.Count is <4 or >8||
           MountainGates.Distinct().Count()!=MountainGates.Count||
           MountainGates.Any(g=>!ValidSite(g)||Area[g]!=GreatWildMap||!m.Land(Cell(g))||EdgeDistance(m,Cell(g))!=0)||
           HumanMountainGates.Distinct().Count()!=HumanMountainGates.Count||
           HumanMountainGates.Any(g=>!ValidSite(g)||IsGreatWild(Area[g]))||
           HumanMountainGates.GroupBy(g=>Area[g]).Any(group=>group.Count()>3))
            throw new InvalidDataException("山界界门位置或数量异常");
        if(!Wild||m.Name!="十万大山"||m.Width!=WildSide||m.Height!=WildSide||w.Random==0||
            w.Dens is not {Count:24}||w.Beasts==null||w.Visits==null||w.Fighters==null||
            w.Beasts.Count>120||w.Serial<8||w.Departures<0||w.Slain<0||w.Victims<0||
            w.Foraged<0||w.Returned<0||w.Broods<0||w.Aged<0||Sects.Keys.Concat(Caves.Keys).Concat(Funds.Select(f=>f.Site)).Any(i=>IsGreatWild(Area[i])))
            throw new InvalidDataException("十万大山地貌、居所或兽群异常");
        RetireOldWildlife(w);
        foreach(var p in People)if(IsGreatWild(Area[p.Birthplace])||IsGreatWild(Area[p.Home])||
            IsGreatWild(Area[p.Site])!=w.Visits.ContainsKey(p.Id)||p.NextWild<0)
            throw new InvalidDataException("十万大山访客身世或归期异常");
        foreach(var (id,v) in w.Visits)if(Get(id)==null||v==null||!ValidSite(v.Origin)||IsGreatWild(Area[v.Origin])||
            v.Arrived<0||v.Arrived>Tick||v.Collected<0||v.Slain<0)
            throw new InvalidDataException("入山行程异常");
        if(w.Scars==null||w.Scars.Count>64||w.Scars.Any(s=>s==null||s.At>Tick||s.At<0||s.At+65<=Tick||
            !Enum.IsDefined(s.Move)||!double.IsFinite(s.X+s.Y+s.Angle+s.Radius)||s.Radius is <=0 or >60||
            Math.Abs(s.X)>10000||Math.Abs(s.Y)>10000||!m.Land(m.CellAt(s.X,s.Y))))
            throw new InvalidDataException("战斗地痕异常");
        ValidateWildFighters(w.Fighters,w.Serial);
        for(int i=0;i<w.Dens.Count;i++){
            var d=w.Dens[i];
            if(d==null||d.Kind!=DenKinds[i]||d.Depth!=i/6||d.Fresh<0||
            !m.OpenGround(d.Cell)||!m.OpenGround(d.View)||!m.OpenGround(d.Detail))
            throw new InvalidDataException("兽巢位置或遗材记录异常");
        }
        if(w.Dens.Select(d=>d.Cell).Distinct().Count()!=24)
            throw new InvalidDataException("兽巢分布异常");
        foreach(int kind in new[]{1,4,6}){
            if(w.Dens.Count(d=>d.Kind==kind)!=1||w.Beasts.Count(b=>b?.Kind==kind)>1)
                throw new InvalidDataException("小首领或据点重复");
        }
        CheckPatrols(w,m);
        var seen=new HashSet<int>();
        foreach(var b in w.Beasts){
            if(b?.Scout is {Team:-1,Focus:>=0} scout&&(uint)b.Map<Maps.Length&&!Maps[b.Map].Land(scout.Focus))
                ClearWildImpact(scout);
            if(b==null||b.Mountain||b.ChiefRank!=0||b.Contribution!=null||b.Id<=0||b.Id>=MountainIdStart||b.Id>w.Serial||!seen.Add(b.Id)||(uint)b.Map>=Maps.Length||b.Born<0||b.Born>Tick||b.End<=b.Born||
                (uint)b.Den>=w.Dens.Count||!PatrolIdentity(b)||b.Bulk is <85 or >115||b.Boss&&(b.Size%3!=0||b.Map!=GreatWildMap)||b.Grade is <0 or >4||
                !Maps[b.Map].Land(b.Cell)||!Maps[b.Map].Land(b.From)||b.Dir is <0 or >7||b.Title==null||
                b.Stride is <0 or >80||!double.IsFinite(b.GaitPhase)||b.GaitPhase is <0 or >=1||
                b.GroundWalk&&(b.Boss||TravelCycle(b.Kind)<=0)||b.RouteLeft is <0 or >11||b.BogDelay is <0 or >36||b.Stepped<0||b.Stepped>Tick||b.NextStep<0||b.NextAttack<0||b.Hit>Tick||
                !double.IsFinite(b.Hp)||b.Hp is <0 or >1||(b.Hp==0)!=(b.Dead>=0)||b.Dead>Tick||
                (b.RoamUntil==0)!=IsGreatWild(b.Map)||b.Target!=0&&Get(b.Target)==null||
                (b.Strike==0?b.Aim!=-1:b.Strike<=Tick||b.Charge>Tick||b.Target==0||(uint)b.Aim>=Maps[b.Map].Cells.Length))
                throw new InvalidDataException("妖兽个体、足迹或攻击预警异常");
            if(!ValidBossCast(b,m))throw new InvalidDataException("首领招式或预警记录异常");
            if(b.Boss&&(m.DistanceSquared(b.Cell,b.From)>2||!BossTerrain(b.Den,b.Size,b.From,b.Cell)))
                throw new InvalidDataException("小首领体型与据点地形冲突");
        }
        foreach(int map in w.Beasts.Where(b=>!IsGreatWild(b.Map)).Select(b=>b.Map).Distinct().ToArray())
            WildTerrainChanged(map);
    }
    void ValidateWildFighters(SortedDictionary<int,WildFighter> fighters,int nativeSerial){
        bool InvalidBeast(int id)=>id<0||id>nativeSerial&&(id<=MountainIdStart||id>MountainIdStart+(MountainLife?.Serial??0));
        bool InvalidPack(HuntPack? pack,Actor keeper){
            if(pack==null)return false;
            return (uint)pack.Map>=Maps.Length||pack.Called<0||pack.Called>Tick||pack.Delay is <4 or >42||
                pack.Until>Tick+84||pack.Blessed>Tick+42||pack.Release>Tick+4||
                pack.Heal<0||pack.Heal>keeper.WolfSerial||!double.IsFinite(pack.Strength+pack.Restored)||
                pack.Strength<=0||pack.Restored is <0 or >1||pack.Wolves is not {Count:>0}||
                pack.Wolves.Any(w=>w==null||w.Number<1||w.Number>keeper.WolfSerial||
                    !w.Valid(Tick,28)||!double.IsFinite(w.Loss)||w.Loss is <0 or >1||
                    w.Contact>Tick||w.Ready<0||w.Ready>Tick+42)||
                pack.Wolves.Select(w=>w.Number).Distinct().Count()!=pack.Wolves.Count;
        }
        bool InvalidCast(HuntCast? c,bool landed){
            if(c==null)return false;
            var s=c.Shot;
            return (uint)c.Map>=Maps.Length||!double.IsFinite(c.LastX+c.LastY)||s==null||
                s.Start<0||s.Start>Tick||s.Release<=s.Start||s.End<s.Release||s.AimedAt<=0||InvalidBeast(s.AimedAt)||
                !Enum.IsDefined(s.Kind)||s.SpellForm>Actor.SpellForms||s.Blow==null||string.IsNullOrEmpty(s.Blow.Move)||
                s.RelicId!=0&&(!HighMove(s.Blow.Move,out _)||s.RelicId<0||s.RelicId>GearSeq||(s.Release<=Tick)!=(s.Power>0))||
                s.Victims==null||s.Victims.Any(InvalidBeast)||s.Radius<0||s.Reach<0||s.Power<0||
                !double.IsFinite(s.FromX+s.FromY+s.X+s.Y+s.PrevX+s.PrevY+s.AimX+s.AimY+s.Reach+s.Radius+s.Power+s.Blow.Loss)||
                (landed?s.Resolved<=0||s.Resolved>Tick||s.Resolved<s.Release||s.Resolved>s.End||s.Miss!=(s.Victims.Length==0):
                    s.Resolved!=0||s.End<=Tick||s.Victims.Length!=0);
        }
        if(LastShots!=null)foreach(var cast in LastShots){
            if(cast==null||cast.Fallen<=0||cast.Fallen>Seq||Get(cast.Fallen)!=null||cast.Shot==null||
                cast.Shot.Kind!=CastKind.Bolt||cast.Shot.Release>Tick||InvalidCast(cast,cast.Shot.Resolved>0))
                throw new InvalidDataException("遗招记录异常");
        }
        foreach(var (id,h) in fighters)if(Get(id)==null||h==null||h.Struck>Tick||InvalidBeast(h.Impactor)||
            !double.IsFinite(h.PushX+h.PushY)||Math.Abs(h.PushX)>40||Math.Abs(h.PushY)>20||!double.IsFinite(h.Loss)||h.Loss is <0 or >=1||
            (h.SpellBearing is float yaw&&!float.IsFinite(yaw))||h.FleeAgain<0||h.AttackAt>Tick||h.Last<0||h.Last>Tick||
            h.VeilUntil<0||h.VeilUntil>Tick+20||h.WardAt>Tick||
            h.Ward is {} ward&&(!ForgeLaw.Is(ward)||PatternOf(ward).Wind!=0)||
            h.ThunderHits is {} hits&&(hits.Length>6||hits.Any(InvalidBeast))||
            h.NextAttack<0||h.Evade<0||h.Ready<h.Evade||InvalidBeast(h.LastTarget)||
            InvalidPack(h.Pack,Get(id)!)||InvalidCast(h.Attack,false)||InvalidCast(h.Contact,true))
            throw new InvalidDataException("御兽交锋记录异常");
    }
}
