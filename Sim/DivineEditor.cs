using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

// Edits never change a permanent identity. Dormant knowledge stays in the
// transmission record and can still become a ruin if this is its last holder.
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool DivineRoots;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? SealedArts;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SleepingPack? SealedPack;
}
public sealed record SleepingPack(List<SpiritWolf> Wolves,int Serial,long Next);
public sealed record DivineVital(string Name,int Roots,int Rank,Discipline Path,double Xp,
    int? Years,double? Spirit,double? Stamina,bool Disabled);
public sealed record DivineMind(int Type,int Goal,int Mood,double Stress,int Demon,int[] Values);
public sealed record DivineWealth(long Stones,int Pills,long Ore,long Hide,long Sheets,long Ink,long Brushes){
    public static DivineWealth Read(long coins,int pills,Satchel bag)=>
        new(coins,pills,bag.Ore,bag.Hide,bag.Sheets,bag.Ink,bag.Brushes);
    internal string Error(long max){
        if(Stones<0||Stones>max)return $"灵石须在 0 至 {max:N0} 之间";
        if(Pills<0)return "筑基丹不可为负";
        return new[]{Ore,Hide,Sheets,Ink,Brushes}.Any(v=>v<0||v>(1L<<50))?"材料数量超出范围":"";
    }
    internal void Write(Satchel bag){
        bag.Ore=Ore;bag.Hide=Hide;bag.Sheets=Sheets;bag.Ink=Ink;bag.Brushes=Brushes;
    }
}
public sealed record DivineBond(int Like,int Trust,int PeerLike,int PeerTrust);
public sealed record DivineArt(string Name,int Kind,int Power,int Cost,int Up,int Down,LawCondition Condition);
public enum DivineTie { Study, Teach, Pair, Unpair, Admire, ClearAdmiration, Unbind }
public enum DivineOffice { Enter, Leave, Elder, Disciple, Head, Heir }

public sealed partial class World {
    static bool ValidDivineName(string name,int max)=>name.Length>0&&name.Length<=max&&
        name.Any(char.IsLetterOrDigit)&&name.All(c=>char.IsLetterOrDigit(c)||c=='·');
    string DivineActor(Actor p,bool allowPossessed=false)=>Get(p.Id)!=p||p.End<=Tick?"这位修士已不在世":
        !allowPossessed&&IsPossessed(p)?"请先退出这位修士的附身，再修改本人":"";
    static string DivineBusy(Actor p)=>p.Encounter!=null?"交手或追击结束后再修改":
        p.BusyField||p.Plan!=null||p.Party!=null||p.Act is Work.Learn or Work.Teach or Work.Construct||
        p.Refining||p.Reserved!=0?"请待现有差事、约定或授课结束":"";
    void CheckSealedArts(Actor p,int[] counts){
        if(p.SealedArts is {} ids){
            if(p.Child||ids.Count==0||ids.Distinct().Count()!=ids.Count)throw new InvalidDataException("封存功法记录异常");
            foreach(int id in ids){
                if((uint)id>=Laws.Count||Laws[id]==null||p.Arts.Contains(id)||Qualified(p,Laws[id]))
                    throw new InvalidDataException("封存功法与所修境界不符");
                counts[id]++;
            }
        }
        if(p.SealedPack is {} pack){
            if(p.Path==Discipline.Spirit||p.SealedArts?.Any(id=>Laws[id].School==Discipline.Spirit)!=true)
                throw new InvalidDataException("封存灵契记录异常");
            ValidateWolves(new Actor{Path=Discipline.Spirit,Wolves=pack.Wolves,WolfSerial=pack.Serial,NextWolf=pack.Next});
        }
    }
    bool DivineRestoreArts(Actor p){
        if(p.SealedArts==null)return false;
        bool own=false;
        foreach(int id in p.SealedArts.ToArray()){
            var f=Laws[id];if(!Qualified(p,f))continue;
            p.SealedArts.Remove(id);p.Arts.Add(id);
            if(f.School==p.Path&&f.Origin=="筑基择道"&&f.Author==p.Id)own=true;
        }
        if(p.SealedArts.Count==0)p.SealedArts=null;
        if(p.Path==Discipline.Spirit&&p.SealedPack is {} pack){
            p.Wolves=pack.Wolves;p.WolfSerial=pack.Serial;p.NextWolf=pack.Next;p.SealedPack=null;
        }
        if(!p.ManualArts)AutoArts(p);
        return own;
    }
    void DivineSetPath(Actor p,int rank,Discipline path){
        var oldPath=p.Path;
        if(oldPath==Discipline.Spirit&&oldPath!=path){
            p.SealedPack=new(p.Wolves!,p.WolfSerial,p.NextWolf);
            p.Wolves=null;p.WolfSerial=0;p.NextWolf=0;
        }
        p.Rank=rank;p.Path=path;p.PlannedPath=Discipline.None;
        foreach(int id in p.Arts.ToArray())if(!Qualified(p,Laws[id])){
            (p.SealedArts??=[]).Add(id);p.Arts.Remove(id);
        }
        if(p.Suspended is {} suspended){
            suspended.RemoveAll(id=>!p.Slotted(id));
            if(suspended.Count==0)p.Suspended=null;
        }
        if(!DivineRestoreArts(p)&&oldPath!=path&&path!=Discipline.None)FirstArt(p);
        if(p.Bag.AttireItems!=null)foreach(var item in p.Bag.AttireItems)
            if(item.Equipped&&(rank<item.Info.Rank||!Armory.Allows(p,item.Info)))SetPiece(p,item.Info.Slot,null);
        if(p.Rank>=3&&!p.Auto)p.Star=p.Auto=true;
        p.LastSense=-1;
    }
    public string EditVital(Actor p,DivineVital d){
        if(DivineActor(p,allowPossessed:true) is {Length:>0} denied)return denied;
        var name=d.Name.Trim();
        if(name!=p.Name&&!ValidDivineName(name,8))return "姓名限一至八字，可用汉字、字母、数字和间隔号";
        if(d.Roots is <1 or >31)return "请至少保留一种灵根";
        if(d.Roots!=p.Roots&&p.MendedRoots!=0)return "已有补根记录，须保留其灵根";
        if(d.Rank is <0 or >4||!Enum.IsDefined(d.Path)||(d.Rank==0)!=(d.Path==Discipline.None))return "筑基后请选择修途";
        if(d.Years is <1 or >1000000)return "余寿请输入 1 至 1000000 年";
        if(d.Years is int years&&Tick+(long)years*Year<p.MatureAt)return "幼年修士的寿限不得早于成年";
        if(d.Stamina is {} energy&&(!double.IsFinite(energy)||energy<0||energy>100))return "体力请输入 0 到 100 的百分数";
        if(d.Spirit is {} qi&&(!double.IsFinite(qi)||qi<0||qi>100))return "灵力请输入 0 到 100 的百分数";
        if(!double.IsFinite(d.Xp)||d.Xp<0||d.Xp>Need(new Actor{Rank=d.Rank})&&d.Xp!=p.Xp)return "修为超出所选境界上限";
        bool change=d.Rank!=p.Rank||d.Path!=p.Path;
        bool appearance=name!=p.Name||d.Roots!=p.Roots;
        if(p.Child&&(change||d.Xp!=p.Xp||d.Disabled))return "成年后才能改变境界、修为或伤残";
        if(change&&d.Rank==0&&MemberOf(p) is {} s&&(p.Id==s.Leader||s.Elders.Contains(p.Id)||p.Id==s.Heir||s.Rival==p.Id))
            return "请先交卸宗门职务及传位资格，再降至炼气";
        if(!change&&!appearance&&d.Xp==p.Xp&&d.Years==null&&d.Spirit==null&&d.Stamina==null&&d.Disabled==p.DisabledByWound)
            return "本页尚未改动";
        if(d.Years==null&&change&&d.Rank<=p.Rank&&p.NaturalEnd<=Tick&&p.Benefits.Months>0)
            return "现靠装备延寿，请一并填写新的余寿";
        if(p.Encounter is {Chase.Airborne:true} pursuit&&!CombatFlightRank(new Actor{Rank=d.Rank,Xp=d.Xp}))
            Disengage(pursuit,true);
        if(change){
            if(p.Act==Work.Retreat){p.Refining=false;Halt(p,"天道改定境界，结束本次闭关");}
            if(d.Rank<2&&p.Rank>=2)DivineEndEscape(p);
            DivineResetCombat(p,d.Path);
        }
        if(name!=p.Name){
            string old=p.Name;p.Name=name;Names.Add(name);
            if(!People.Any(a=>a.Name==old)&&!Past.Values.Any(a=>a.Name==old))Names.Remove(old);
            FactOf(p,Deed.Rename,"经天道更名，由"+old+"改为"+name,major:true);
        }
        if(d.Roots!=p.Roots){p.Roots=d.Roots;p.DivineRoots=true;}
        if(change){
            bool higher=d.Rank>p.Rank;
            DivineSetPath(p,d.Rank,d.Path);
            if(OwnBody(p) is {Meet:null} body&&!HasStaff(p)){
                body.HealWolf=0;body.HealRelease=body.LastHeal=0;body.PracticeCare=false;
            }
            if(p.Act is Work.Teach or Work.Learn&&
                (p.Act==Work.Teach?!p.Arts.Contains(p.Pending):!CanStudy(p,Laws[p.Pending])))
                EndDivineLesson(p);
            if(higher)p.NaturalEnd=Tick+(long)(I("life"+p.Rank)+p.ExtraLife)*Year;
        }
        p.Xp=d.Xp;EditDisability(p,d.Disabled);
        if(d.Years is int left)p.End=Tick+(long)left*Year;
        double limit=Stats(p).Spirit;
        p.Spirit=d.Spirit is double rate?limit*(rate/100):change?limit:Math.Min(limit,p.Spirit);
        if(d.Stamina is double rest){
            p.Fatigue=1-rest/100;
            if(p.Leg is {Cost:>0} leg)
                p.Leg=leg with{FatigueOffset=p.Fatigue-leg.StartFatigue-leg.Cost*LegDistance(p,leg,Tick)};
            if(p.Water is {} water)water.Stamina=FightingStats(p).Stamina*rest/100;
        }
        FactOf(p,Deed.Gift,$"天道改命，{RootText(p.Roots)}灵根，{RealmName(p)}{(p.Rank>0?PathName(p.Path):"")}，余寿{p.Left(Tick)}年",personal:true);
        RefreshOffers(p);return "";
    }

    void EndDivineLesson(Actor p){
        const string reason="天道改定修士信息，面授中止";
        if(Get(p.Focus) is {} partner&&partner.Focus==p.Id&&partner.Act is Work.Teach or Work.Learn)Halt(partner,reason);
        Halt(p,reason);
    }

    void DivineResetCombat(Actor p,Discipline path){
        if(p.Path!=path&&p.Encounter is {MeetPriority:>0} match){
            AbortMeetFight(match);
            MeetResult(match with{Tick=Tick,Next=0,Live=null,Result="天道改定修途，交手中断"},0);
        }
        ForgetOpening(p);
        if(OwnBody(p) is {} body){
            body.Cast=null;body.RushUntil=0;
            if(body.Orders is {} orders)orders.Strike=null;
            if(p.Path!=path){
                body.Pack=null;body.HealWolf=0;body.HealRelease=body.LastHeal=0;
                body.PracticeCare=body.Withdrawing=false;
            }
        }
        if(p.Path!=path)ClearPursuitWolves(p);
        if(WildFighters?.GetValueOrDefault(p.Id) is {} hunt){
            if(p.Path!=path)hunt.Pack=null;
            if(hunt.Attack is {} attack&&attack.Shot.Release>Tick)hunt.Attack=null;
        }
    }

    void DivineEndEscape(Actor p){
        const string reason="天道改定境界，结束遁行";
        if(p.Rescuing!=0&&FlightFor(p) is {Mode:Way.Escape})LostRescuer(p);
        if(p.Mode==Way.Escape&&p.Pilot is {} pilot){
            if(!CanTouchDown(p,pilot.X,pilot.Y)){pilot.X=pilot.SafeX;pilot.Y=pilot.SafeY;}
            TouchDown(p,pilot);
            if(OverOpenWater(p))Fall(p);
            Groups();
        }else if(p.Mode==Way.Flight&&p.CrossingId!=0||p.Mode==Way.Escape&&p.OwnJourney){
            int map=Area[p.Site];var m=Maps[map];
            var border=Passage(p)?.BorderPilot;
            int care=Math.Max(p.RestAfterEscape,border?.Care??0);
            bool severe=p.SevereWound||border?.Severe==true;
            var foot=p.CrossingId!=0?new Motion(p.X,p.Y,p.Facing):MotionAt(p);
            if(p.CrossingId!=0)Resolve(p,reason);
            else if(!CanTouchDown(p,foot.X,foot.Y))foot=new(p.FromX,p.FromY,p.Facing);
            Blocked(p,reason);
            StandAtFoot(p,map,m.CellAt(foot.X,foot.Y),foot);
            if(care>0){p.SevereWound=severe;p.RestAfterEscape=care;ResumeCare(p,reason+"，继续养伤");}
            else if(IsPossessed(p))ControlIdle(p);
            Groups();
        }
    }
    public static int[] DivineAxes(int seed,int id,int type){
        var values=Enumerable.Repeat(15,8).ToArray();
        for(int i=0;i<4;i++)values[Stacks[type][i]-'0']=i switch{0=>100,1=>80,2=>50,_=>25};
        for(int i=0;i<8;i++)values[i]=Math.Clamp(values[i]+(int)(IdentityRoll(seed,id,i+11)%19)-9,1,100);
        return values;
    }
    public string EditMind(Actor p,DivineMind d){
        if(DivineActor(p,allowPossessed:true) is {Length:>0} denied)return denied;
        if(d.Type is <0 or >=16||!ValidAspiration(d.Goal)||d.Values is not {Length:8}||d.Values.Any(v=>v is <0 or >100))
            return "请检查人格、志向及八维，八维限 0 到 100";
        if(d.Mood is <-100 or >100||!double.IsFinite(d.Stress)||d.Stress is <0 or >100||d.Demon is <0 or >10)
            return "心情限 −100 到 100，压力限 0 到 100，心魔限 0 到 10 层";
        if(d.Type==p.Type&&d.Goal==p.Goal&&d.Mood==p.Mood&&d.Stress==p.Stress&&d.Demon==p.Demon&&
           p.Values.SequenceEqual(d.Values))return "本页尚未改动";
        p.Type=d.Type;p.Values=[..d.Values];
        p.Mood=d.Mood;p.Stress=d.Stress;
        if(p.Demon!=d.Demon){p.Demon=d.Demon;p.HauntedMonths=p.QuietMonths=0;}
        Vow(p,d.Goal,"天道改志",divine:true);
        if(Control is {} control&&control.Id==p.Id){
            // 退出附身时恢复的应是玩家最后确认过的信息。
            control.Goal=p.Goal;control.Mood=p.Mood;control.Intent=p.Intent;
        }
        FactOf(p,Deed.Gift,$"天道改性，秉性为{Hearts[p.Type]}，心情{p.Mood}",personal:true);
        RefreshOffers(p);return "";
    }
    public string EditNatures(Actor p,int[] ids){
        if(DivineActor(p,allowPossessed:true) is {Length:>0} denied)return denied;
        if(NatureError(ids,false) is {Length:>0} error)return error;
        var old=p.NatureIds;if(old.SequenceEqual(ids.Order()))return "本页尚未改动";
        p.NatureIds=ids;
        foreach(int n in old.Except(ids)){
            p.Impressions?.RemoveAll(m=>m.Kind==n);
            FactOf(p,Deed.Tempered,"天道改性，「"+Natures[n].Name+"」消退",personal:true,change:new(n,null,"天道改性"));
        }
        foreach(int n in ids.Except(old)){
            p.Impressions?.RemoveAll(m=>m.Kind==n||m.Events>0&&conflicts[m.Kind,n]);
            (p.Impressions??=[]).Add(new(){Kind=n,Since=Tick});
            FactOf(p,Deed.Tempered,"天道改性，养成「"+Natures[n].Name+"」",personal:true,change:new(null,n,"天道改性"));
        }
        RefreshOffers(p);return "";
    }
    public string EditWealth(Actor p,DivineWealth d){
        if(DivineActor(p) is {Length:>0} denied)return denied;
        if(d.Error(int.MaxValue) is {Length:>0} error)return error;
        if(d.Stones<p.Reserved)return $"筹资已预留 {p.Reserved} 灵石，不能减少至此数以下";
        if(d==DivineWealth.Read(p.Stones,p.Bag.Pills,p.Bag))return "本页尚未改动";
        if(p.Encounter!=null)return "请待交锋结束，避免改动交战财物";
        p.Stones=(int)d.Stones;p.Bag.Pills=d.Pills;d.Write(p.Bag);
        FactOf(p,Deed.Treasure,$"天道调整行囊，现有灵石{p.Stones}枚、筑基丹{d.Pills}颗",personal:true);
        RefreshOffers(p);return "";
    }
}
