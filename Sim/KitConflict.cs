namespace WenXian.Sim;

public readonly record struct KitHit(AttackKind Kind,Design Source,double Power,int Targets);
public readonly record struct Protection(double Remaining,string Used);

public sealed partial class World {
    static double Boost(int tier,int grade)=>1+tier*.35+grade*.18;

    partial void TrySchoolGuard(Actor p,ref double remaining,ref string used);
    // Spending happens here, once per strike, including an area attack.
    public KitHit? StrikeWithKit(Actor p,bool preferPaper=false)=>KitStrike(p,preferPaper,true,true);
    KitHit? KitStrike(Actor p,bool preferPaper,bool commit,bool refill){
        if(!HasKit(p))return null;
        var g=p.Bag.Worn(GearSlot.Attack);
        PaperStack? selected=null;
        if(preferPaper||g==null||g.Ready>Tick||g.Charge<GearCost(g)){
            foreach(var s in p.Bag.Papers)if(s.Kind is Design.Fire or Design.Thunder or Design.Blast&&
                (selected==null||PaperPower(s)>PaperPower(selected)))selected=s;
        }
        if(selected!=null&&CanAttackWith(p,AttackKind.Talisman)){
            if(commit){p.Bag.UsePaper(selected);RefreshOffers(p);if(refill)SeekGoods(p,(int)selected.Kind);}
            return new KitHit(AttackKind.Talisman,selected.Kind,FightingStats(p).Damage*PaperPower(selected),selected.Kind==Design.Blast?3:1);
        }
        if(g==null||!CanAttackWith(p,AttackKind.Artifact)||!(commit?Trigger(p,g):ReadyToUse(p,g)))return null;
        // The rest of combat uses pre-multiplier power. A relic's listed points are absolute.
        return new KitHit(AttackKind.Artifact,g.Kind,RelicPower(p,g),g.Info.Law?.Targets??(g.Info.Form==RelicForm.Stamp?3:1));
    }
    static double PaperPower(PaperStack s)=>Boost(s.Tier,s.Quality)*(s.Kind switch{Design.Thunder=>2.4,Design.Blast=>1.45,_=>1.2});

    // Compiled away outside the simulation tests. Capture defense before papers and school guards.
    partial void AuditWardHit(Actor p,double incoming,double left,string used,bool commit,bool maySpend,CombatBody? trial,double threat);
    public Protection DefendWithKit(Actor p,double incoming)=>KitGuard(p,incoming,true,true,out _);
    Protection KitGuard(Actor p,double incoming,bool commit,bool refill,out bool escaped,CombatBody? trial=null,bool patrol=false){
        escaped=false;
        if(!HasKit(p)||!double.IsFinite(incoming)||incoming<=0)return new(incoming,"");
        var stats=Stats(p);
        double left=incoming,defense=stats.Defense,threat=0;
        string used="";
        void Block(Design d,int tier,int quality,double factor){
            used+=(used==""?"":"、")+Formula.All[(int)d].Name;
            left=Math.Max(0,left-factor*defense*Boost(tier,quality));
        }
        bool maySpend=!IsPossessed(p)||PlayerGuarding(p);
        if(maySpend&&p.Bag.Worn(GearSlot.Defense) is {Info.Law:not null} high){
            // The hit connected. Estimate the unguarded loss before spending any item.
            threat=patrol?PatrolLoss(p,stats,incoming):
                Math.Min(1,incoming*C("duelForce")/(OwnBody(p)?.Meet?.MaxHealth??stats.Health));
            if(HighGuard(p,high,ref left,threat,commit,trial,out escaped))used=high.Info.Name;
        }else if(maySpend&&(trial==null||trial.TrialWardUntil<=Tick)&&p.Bag.Worn(GearSlot.Defense) is {} g&&(commit?Trigger(p,g):ReadyToUse(p,g)))
        {
            if(trial!=null)trial.TrialWardUntil=Tick+Month;
            used=g.Info.Name;
            left=Math.Max(0,left-g.FixedPower/C("duelForce"));
        }
        AuditWardHit(p,incoming,left,used,commit,maySpend,trial,threat);
        if(left>0&&maySpend){
            bool arena=p.Encounter is {MeetPriority:>0};
            // Save escape papers for blows a cheaper seal cannot stop.
            static int PaperKey(PaperStack s)=>((int)s.Kind*8+s.Tier)*4+s.Quality;
            PaperStack? best=null;
            double score=0;
            foreach(var s in p.Bag.Papers){
                if(arena&&s.Kind==Design.Escape)continue;
                double shield=Barrier(s)*defense;
                if(shield<=0||trial?.TrialPapers?.GetValueOrDefault(PaperKey(s))>=s.Count)continue;
                if(best==null||(score<left?shield>score:shield>=left&&shield<score)){best=s;score=shield;}
            }
            if(best!=null){
                escaped=best.Kind==Design.Escape;
                if(trial!=null){
                    var spent=trial.TrialPapers??=new();
                    int key=PaperKey(best);
                    spent[key]=spent.GetValueOrDefault(key)+1;
                }
                if(commit){p.Bag.UsePaper(best);RefreshOffers(p);if(refill)SeekGoods(p,(int)best.Kind);}
                Block(best.Kind,best.Tier,best.Quality,Barrier(best)/Boost(best.Tier,best.Quality));
            }
        }
        // A defensive garment provides a floor even when no ward is available.
        // A stronger kit block already scales with the increased defense.
        if(p.Benefits.Defense>0&&used==""){
            double armor=defense-stageStats[p.Rank,Stage(p)-1].Defense;
            left=Math.Max(0,left-armor);used="衣甲护身";
        }
        return new(left,used);
    }
    static double Barrier(PaperStack s)=>Boost(s.Tier,s.Quality)*(s.Kind switch{
        Design.Iron=>.65,Design.Ward=>1.25,Design.Haste=>.85,Design.Bind=>2,Design.Escape=>double.PositiveInfinity,_=>0
    });
    int HealingTime(Actor p,int months){
        if(months<=1)return Month;
        if(IsPossessed(p))return months*Month;
        foreach(var s in p.Bag.Papers)if(s.Kind==Design.Spring){
            int reduced=Math.Max(1,months-2-s.Tier-s.Quality);
            p.Bag.UsePaper(s);RefreshOffers(p);SeekGoods(p,(int)s.Kind);
            p.Shop.Note(Tick,$"用回春符，养伤由{months}月缩至{reduced}月");
            return reduced*Month;
        }
        return months*Month;
    }
    public (string Name,double Power) PreviewStrike(Actor a)=>ArmedStrike(a,false,false);
    (string Name,double Power) ArmedStrike(Actor a,bool commit,bool refill,int turn=0){
        var hit=ResolveArmedStrike(a,commit,refill,turn);
        return (hit.Name,hit.Power);
    }
    (string Name,double Power,int Source) ResolveArmedStrike(Actor a,bool commit,bool refill,int turn=0){
        var weapon=a.UsableWeapon;
        if(weapon!=null&&!Armory.Allows(a,weapon))weapon=null;
        // Body cultivators keep the range and timing of their actual weapon.
        // A keeper interleaves commands and staff bolts even with a full pack.
        if(weapon!=null&&(a.Path==Discipline.Body||a.Path==Discipline.Spirit&&turn%2==1)){
            double attack=FightingStats(a).Damage;
            return (weapon.Name,weapon.Style==Armory.Bow?BowSpec.For(weapon).Power(attack):attack,-1);
        }
        if(SchoolStrike(a,commit) is {} skill)return (skill.Name,skill.Power,skill.Source);
        if(weapon!=null)return (weapon.Name,FightingStats(a).Damage,-1);
        if(KitStrike(a,false,commit,refill) is not {} hit)return ("",0,-1);
        string name=Formula.All[(int)hit.Source].Name;
        double power=hit.Power;
        if(hit.Kind==AttackKind.Talisman&&a.Rank==0&&a.Spirit>=1&&C("imbue")>0){
            if(commit)a.Spirit--;
            power*=1+C("imbue")/100;name+="·注灵";
        }
        return (name,power,-1);
    }
    string KitAssault(Actor a,Actor p){
        bool started=Fight(a,p,DuelMotive.Assault,false)!=null;
        string why=started?$"心魔 {a.Demon} 层，在{Place(a.Site)}突袭{p.Name}":"心魔作祟，未能出手";
        FactOf(a,Deed.Malice,why,p.Id,personal:true);
        if(started)React(a,VoiceTopic.Assault,p.Name);
        return why;
    }
}
