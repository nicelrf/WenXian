namespace WenXian.Sim;

public sealed partial class World {
    public const string AutoHuntMove="自动选招", HuntPackMove="御狼";

    public string[] HuntAttacks(Actor p){
        if(!IsPossessed(p)||!HasKit(p)||p.Encounter!=null)return [];
        if(AuraOf(p)?.Art==SecretArt.Giant)return [AutoHuntMove,Stomp];
        var moves=new List<string>{AutoHuntMove};
        var secret=CombatSecret(p);
        if(secret!=SecretArt.None&&SecretReady(p,secret)<=Tick)moves.Add(BookOf(secret).Name);
        if(CanAttackWith(p,AttackKind.Wolves)&&p.Wolves is {Count:>0}&&PackLimit(p)>0)moves.Add(HuntPackMove);
        AddPlayerBlows(p,moves);
        return moves.ToArray();
    }
    public string ControlStrikeBeast(Actor p,WildBeast b,string choice){
        if(!IsPossessed(p))return "请先附身出招者";
        // Both input paths share one caster, recovery and pack of real wolves.
        var pending=OpeningBody(p);
        if(OpeningBlock(pending) is {} block)return block;
        string result=TryControlHunt(p,b,choice);
        if(result==""&&pending!=null)ForgetOpening(p);
        return result;
    }
    string TryControlHunt(Actor p,WildBeast b,string choice){
        if(choice==AutoHuntMove||choice==Stomp&&AuraOf(p)?.Art==SecretArt.Giant)return StrikeBeast(p,b);
        if(b.Dead>=0||BeastRoster(b)?.Contains(b)!=true||!WildExposed(p,b.Map))return "眼下无法出手";
        if(AuraOf(p)?.Art==SecretArt.Giant)return "巨灵化身时只能践踏";
        var m=Maps[b.Map];
        int cell=ActualCell(p);
        if(cell<0||!m.ClearPatch(cell,b.Cell)||!WildLine(b,p))return "出招路线受阻";
        if(WildFighters?.GetValueOrDefault(p.Id) is {} prior&&(Tick<prior.NextAttack||prior.Attack!=null))
            return "尚在收招";
        var secret=CombatSecret(p);
        if(secret!=SecretArt.None&&choice==BookOf(secret).Name){
            var at=MotionAt(p);var mark=m.Point(b.Cell);
            if(!InvokeSecret(p,at.X,at.Y,mark.X,mark.Y))return "神通尚未就绪、目标过远或落位受阻";
            var caster=WildBody(p);
            caster.LastTarget=b.Id;caster.Move=choice;
            return "";
        }
        if(choice==HuntPackMove){
            if(!CanAttackWith(p,AttackKind.Wolves)||p.Wolves is not {Count:>0}||PackLimit(p)==0)
                return "没有可出战的灵狼";
            var (_,reach,delay)=BeastAttack(p,b);
            if(m.DistanceSquared(cell,b.Cell)>reach*reach)return "尚未进入御狼范围";
            return CommandHuntPack(p,b,WildBody(p),delay);
        }
        var preview=PlayerBlow(p,choice,false);
        if(preview.Name=="")return "当前不能施展此招，请检查灵力、器符和兵器";
        var spec=DescribeBlow(p,choice,preview.Source);
        bool close=spec.Kind==CastKind.Melee||preview.Source>=0&&p.Path==Discipline.Body;
        int baseReach=close?2:6,baseDelay=close?8:12;
        if(spec.ArrowTicks!=0){
            baseReach=Math.Max(2,(int)Math.Round(spec.Range/45.25));
            baseDelay=spec.Windup+spec.ArrowTicks;
        }
        BeastMoveRules(preview.Source,ref baseReach,ref baseDelay);
        double range=baseReach+BossCore(b)/WildTileSpan;
        if(p.Bag.Worn(GearSlot.Attack) is {Info.Law:{} law} g&&g.Info.Name==choice){
            if(Math.Max(0,Math.Sqrt(m.DistanceSquared(cell,b.Cell))*WildTileSpan-BossCore(b))>WildRelicReach(g.Kind,law))
                return "法器够不到目标";
            return TryWildRelic(p,b,WildBody(p),m,cell,baseDelay,m.DistanceSquared(cell,b.Cell)>range*range,true)?
                "":"法器尚未就绪";
        }
        if(m.DistanceSquared(cell,b.Cell)>range*range)return "距离太远";
        if(close&&p.Moving&&p.Party is {Kind:OutingKind.Mountain} outing&&PartyFootwork(p,outing)&&
            p.Leg is {Style:Gait.Travel}&&!InMelee(p,b,cell,range))return "尚未进入攻击范围";
        var fighter=WildBody(p);
        var (name,power,source)=PlayerBlow(p,choice,true);
        if(name=="")return "所选招式已不可用";
        if(source<0)WearOnStrike(p,name);
        StartHuntCast(p,b,fighter,name,power,source,close,baseDelay,range);
        return "";
    }
}
