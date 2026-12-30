namespace WenXian.Sim;

// Keep the original participants and the combat totals until a chase actually
// ends. A helper can leave, die or become unavailable before the split.
public sealed record RaidAftermath(int[] Attackers,int[] Present,int Moves,int Misses,int Dodges){
    // Only the active intercept occupies the hunter. Every other runner has
    // a private retreat route, body history and original deadline.
    public List<Duel> Fugitives {get;init;}=[];
    public List<int> Killed {get;init;}=[];
    public int[] Defenders {get;init;}=[];
    public int Completed {get;set;}
    public string Spoils {get;set;}="";
}

public sealed partial class World {
    static RaidDeparture RaidTally(FieldRow row){
        int moves=0,misses=0,dodges=0;
        long previous=-1;
        foreach(var h in row.View.Rounds){
            if(h.SecondLeads||h.CastAt==previous)continue;
            previous=h.CastAt;moves++;
            if(h.Miss)misses++;
            if(h.Dodged)dodges++;
        }
        return new(row.Id,row.State.Red,moves,misses,dodges);
    }
    static RaidAftermath TallyRaid(List<FieldRow> rows,List<Actor> present,RaidPrize prize){
        var all=rows.Select(RaidTally).Concat(prize.Departed??[]).ToList();
        return new(all.Where(r=>r.Red).Select(r=>r.Id).ToArray(),present.Select(p=>p.Id).ToArray(),
            all.Sum(r=>r.Moves),all.Sum(r=>r.Misses),all.Sum(r=>r.Dodges)){
            Defenders=all.Where(r=>!r.Red).Select(r=>r.Id).ToArray()
        };
    }
    void RecoverRaider(Actor p,int hit,double loss,string result){
        p.DuelReady=Tick+Month*I("duelWait");
        if(loss>0)Wound(p,hit,loss);
        else p.Why=result;
        RefreshOffers(p);
    }
    Duel RecordRaid(Duel record,RaidAftermath recap){
        Raids++;RaidHelpers+=recap.Attackers.Length-1;RaidDefenders+=recap.Defenders.Length-1;
        DuelRounds+=recap.Moves;Misses+=recap.Misses;Dodges+=recap.Dodges;
        if(recap.Moves>=2)LongDuels++;
        if(Duels.Count==DuelLimit)Duels.RemoveAt(0);
        Duels.Add(OutcomeOnly(record));
        DuelResolved?.Invoke(record);
        return record;
    }
    bool ValidRaidPursuit(Duel d){
        if(d.RaidLeader<=0||d.CampaignId!=0||d.Motive!=DuelMotive.Wealth||d.Guided||
            d.Live!=null||d.Chase==null||d.Unit is not {Fleeing:true,Loss:1,Escaped:false} unit||
            d.Winner!=d.Second||d.Attack.Loss>=1||d.RaidRun is not {} run||
            d.Stake is not {Count:>0} prize||!Enum.IsDefined(prize.Kind)||string.IsNullOrEmpty(prize.Title)||
            run.Attackers is not {Length:>=1 and <=8} ids||d.SoloRaid!=(ids.Length==1)||
            d.SoloRaid!=(prize.Kind==RaidAsset.Ransom)||run.Defenders is not {Length:>0} guards||
            !guards.Contains(prize.Owner)||guards.Any(id=>!KnownId(id)||ids.Contains(id))||
            guards.Distinct().Count()!=guards.Length||run.Present==null||run.Present.Length>ids.Length||
            !ids.Contains(d.RaidLeader)||ids.Contains(prize.Owner)||ids.Any(id=>!KnownId(id))||
            ids.Distinct().Count()!=ids.Length||run.Present.Distinct().Count()!=run.Present.Length||
            run.Present.Any(id=>!ids.Contains(id))||run.Dodges<0||run.Misses<run.Dodges||
            run.Moves<=run.Misses||run.Moves>(ids.Length+guards.Length)*128)return false;
        return unit.Red?guards.Contains(d.Second)&&ids.Contains(d.First)&&guards.Contains(unit.LastHit):
            guards.Contains(d.First)&&d.Second==d.RaidLeader&&ids.Contains(unit.LastHit)&&
                (d.SoloRaid||run.Present.Length>=2)&&run.Present.Contains(d.RaidLeader);
    }

    Duel StartRaidPursuit(List<FieldRow> rows,FieldRow hunter,FieldRow runner,Pursuit path,
                          RaidAftermath recap,RaidPrize prize,List<FieldRow> chase){
        // Each pursuit has its own outcome. A prior surrender or catch may
        // already have settled the owner's property before this runner flees.
        runner.State.Hunter=hunter.Id;
        runner.State.HunterHit=hunter.State.LastHit;
        var d=Sortie(runner,hunter,Tick,false) with{
            Chase=path,Next=path.End,Stake=prize,RaidRun=recap,Relief=null,
            Result=runner.Person.Name+"求饶未获准，"+hunter.Person.Name+"追击"+runner.Person.Name
        };
        Schedule(d,runner.Person,hunter.Person);
        foreach(var r in chase){
            if(r==runner||PlanPursuit(hunter.Person,r.Person,true) is not {} flight)continue;
            r.State.Hunter=hunter.Id;r.State.HunterHit=hunter.State.LastHit;
            var escape=Sortie(r,hunter,Tick,false) with{Chase=flight,Next=flight.End,Stake=null,Relief=null,
                Result=r.Person.Name+"趁乱逃离"+hunter.Person.Name+"的追击"};
            recap.Fugitives.Add(escape);
            EnterDuel(escape,r.Person,hunter.Person);
        }
        var mark=Get(prize.Owner)!;
        foreach(var r in rows)if(r.State.Red)Resent(mark,r.Person,Offense.Robbery,Tick,mark.Site,-1);
        foreach(var r in rows){
            if(r.Person.Encounter!=null)continue;
            if(Wild&&(r.State.Disengaged||r.Body.Withdrawing||!r.State.Red&&r.Person!=mark))SetBattleSite(r.Person,WarSite(r.Person));
            if(!r.State.Red){
                FactOf(r.Person,Deed.Duel,(r.Person==mark?"遭劫":"援护"+mark.Name)+"，"+d.Result,
                    r.Person==mark?d.RaidLeader:mark.Id,personal:true);
            }
            RecoverRaider(r.Person,r.State.LastHit,r.State.Loss,d.Result);
            if(r.Person.Act==Work.Heal)WoundAlert(r.Person);
        }
        return d;
    }

    Duel EndRaidPursuit(Duel d,Actor runner,Actor hunter,string result,bool fatal,Actor? departing){
        var recap=d.RaidRun!;
        var u=d.Unit!;
        var prize=d.Stake!;
        Release(runner,hunter);
        Chases++;recap.Completed++;
        if(!d.Chase!.Caught&&departing==null&&!d.Stayed)Escapes++;
        string? goods=null;
        if(fatal)result=hunter.Name+"拒绝求饶，"+(d.Chase.Airborne?"飞身":"")+"追上并击杀"+runner.Name;
        if(fatal&&runner.Id==prize.Owner&&!d.SoloRaid){
            // Pay the agreed shares exactly once, then let the existing
            // estate system process only what remains on the victim.
            var present=recap.Present.Select(Get).OfType<Actor>().Where(p=>
                HasKit(p)&&!p.Moving&&p.Site==d.Site&&p.Encounter==null).ToList();
            goods=DivideSpoils(hunter,present,runner,prize);
            recap.Spoils=goods??"";
            result+=goods!=null?"，按约分赃":"，未能按约分赃";
        }
        int site=d.Site;
        if(departing==null){
            site=WarSite(runner);
            SetBattleSite(runner,site);
            SetBattleSite(hunter,fatal?site:WarSite(hunter));
        }
        var mark=u.Red?hunter:runner;
        var attacker=u.Red?runner:hunter;
        foreach(int id in recap.Attackers.Append(mark.Id)){
            if(u.Red&&id!=runner.Id&&id!=hunter.Id)continue;
            if(Get(id) is not {} p||p==departing||p.End<=Tick||fatal&&p==runner)continue;
            FactOf(p,Deed.Duel,(d.SoloRaid?"争财，":"合伙夺宝，")+result,p==mark?attacker.Id:mark.Id,personal:true,
                tag:fatal&&p==hunter?FactTag.Kill:FactTag.None);
        }
        if(fatal){
            DuelDeaths++;
            recap.Killed.Add(runner.Id);
            TurningPoint(hunter,VoiceTopic.Killed,runner.Name,runner.Id);
            if(!u.Red)Shape(hunter,Experience.Contest,"残暴","夺宝，追杀败退的"+runner.Name,2,runner.Id);
            Die(runner,(u.Red?"夺宝不成，被":runner.Id==prize.Owner?"遭人夺宝，被":"出手相救，被")+hunter.Name+"追击杀害",hunter);
            SetBattleSite(hunter,WarSite(hunter));
            if(Estates.TryGetValue(site,out var drops)&&drops.Exists(e=>e.Owner==runner.Id))
                result+="，遗物留在当地";
        }
        if(!fatal&&runner!=departing&&runner.End>Tick)RecoverRaider(runner,u.LastHit,u.Loss,result);
        if(recap.Fugitives.Count>0){
            if(departing==null&&!d.Stayed&&!IsPossessed(hunter)&&HasKit(hunter)&&hunter.Pilot==null&&
               (!d.Chase.Airborne||fatal)&&ResumeHunt(d,hunter) is {} next){
                if(runner.Act==Work.Heal&&HasKit(runner))WoundAlert(runner);
                return next;
            }
            foreach(var fugitive in recap.Fugitives.ToArray())
                FinishEscape(recap,fugitive,d.Stayed?"天道止戈，追击中止":"追击中止");
        }
        if(hunter!=departing&&hunter.End>Tick)RecoverRaider(hunter,u.HunterHit,d.Attack.Loss,result);
        foreach(var p in new[]{runner,hunter})
            if(p!=departing&&p.Act==Work.Heal&&HasKit(p))WoundAlert(p);
        if(recap.Killed.Count>1||recap.Killed.Count>0&&!fatal){
            string toll=hunter.Name+(u.Red?"反杀":"追杀")+string.Join("、",recap.Killed.Select(Who))+"，共"+recap.Killed.Count+"人";
            result=fatal?toll:toll+"。"+result;
        }
        // Restore the public record's attacker/defender order after the chase,
        // whose first actor is always the runner.
        return RecordRaid(d with{Tick=Tick,Next=0,Site=site,First=attacker.Id,Second=mark.Id,
            Challenger=attacker.Name,Opponent=mark.Name,Unit=null,RaidRun=null,Stake=null,
            RaidFallen=recap.Killed.Count==0||!u.Red&&recap.Defenders.Length==1?null:recap.Killed.ToArray(),
            Fallen=fatal?runner.Id:0,Result=result,Property=recap.Spoils,
            Attack=u.Red?d.Attack:d.Reply,Reply=u.Red?d.Reply:d.Attack},recap);
    }
}
