namespace WenXian.Sim;

public sealed partial class World {
    public long RaidHelpers;

    List<FieldRow> RaidField(int leader){
        var field=new List<FieldRow>();
        for(int i=0;i<ActiveDuels.Count;i++){
            var d=ActiveDuels[i];
            if(d.RaidLeader==leader&&d.Live!=null)field.Add(new(i,d,Get(d.First)!));
        }
        field.Sort((x,y)=>x.Id.CompareTo(y.Id));
        return field;
    }
    void BeginRaid(List<Actor> party,Actor mark,RaidPrize prize){
        var leader=party[0];
        string accomplices=string.Join("、",party.Skip(1).Select(p=>p.Name));
        string evidence=leader.Name+"纠集"+accomplices+"，欲夺"+mark.Name+"的"+prize.Title;
        foreach(var p in party.Append(mark)){
            FitForBattle(p,true);
            var body=new CombatBody{X=p.X,Y=p.Y,PrevX=p.X,PrevY=p.Y,HomeX=p.X,HomeY=p.Y,
                Ready=Tick+1+IdentityRoll(Seed,p.Id,unchecked((int)Tick+317))%6};
            var d=new Duel(Tick,mark.Site,DuelMotive.Wealth,false,p.Id,0,p.Name,"",NoBlow,NoBlow,0,0,"交锋中"){
                RaidLeader=leader.Id,Stake=p==leader?prize:null,
                Relief=p==leader&&!Solitary(mark)?new():null,Unit=new(){Red=p!=mark},
                Live=new(){A=body,Deadline=Tick+30*I("rounds")},Next=Tick+1,Evidence=evidence};
            ActiveDuels.Add(d);p.Encounter=d;
            p.Focus=0;p.Target=p.Pending=-1;
            Set(p,Work.Rest,1,p==mark?"遭"+leader.Name+"等人围攻，护住"+prize.Title:
                "围攻"+mark.Name+"，欲夺"+prize.Title);
            FactOf(p,Deed.Duel,evidence,p==mark?leader.Id:mark.Id,personal:true);
        }
        var rows=RaidField(leader.Id);
        ChooseTargets(rows);
        foreach(var row in rows){
            row.Body.East=row.Next!.Body.X>=row.Body.X;
            Publish(row);
        }
    }
    void LeaveRaidByAir(Duel d,Actor p,string note){
        var rows=RaidField(d.RaidLeader);
        var prize=rows.Single(r=>r.Id==d.RaidLeader).View.Stake!;
        var row=rows.Single(r=>r.Person==p);
        if(p.Id==prize.Owner||p.Id==d.RaidLeader){
            row.State.Disengaged=row.State.Out=true;
            EndRaid(rows,note);
            return;
        }
        // A helper leaving does not end the robbery. Retain identity and
        // totals for released shots and the recap, but no second live body.
        (prize.Departed??=[]).Add(RaidTally(row));
        LeaveLine(row);ActiveDuels.Remove(d);
        SetBattleSite(p,WarSite(p));
        if(row.State.Red)Resent(Get(prize.Owner)!,p,Offense.Robbery,Tick,d.Site,-1);
        FactOf(p,Deed.Duel,note,prize.Owner,personal:true);
        RecoverRaider(p,row.State.LastHit,row.State.Loss,note);
        var remaining=RaidField(d.RaidLeader);
        ChooseTargets(remaining);
        foreach(var other in remaining){
            if(other.Next==null&&other.Focus==p.Id)other.Next=remaining.First(other.Enemy);
            Publish(other);
        }
    }
    void RestoreRaids(){
        foreach(var d in ActiveDuels){
            if(d.Relief is {} aid&&!ValidRaidAid(d,aid))throw new InvalidDataException("争财求援记录异常");
            if(d.RaidRun!=null){
                if(!ValidRaidPursuit(d))throw new InvalidDataException("合伙夺宝追击记录异常");
                RestoreFugitives(d);
            }else if(d.RaidLeader<0||d.RaidLeader!=0&&(d.Unit==null||d.Live==null)||
                d.Stake!=null&&d.First!=d.RaidLeader)throw new InvalidDataException("夺宝领头人异常");
        }
        foreach(var batch in ActiveDuels.Where(d=>d.RaidLeader>0&&d.Live!=null).GroupBy(d=>d.RaidLeader)){
            var leader=batch.FirstOrDefault(d=>d.First==batch.Key);
            var left=leader?.Stake?.Departed??[];
            int attackers=batch.Count(d=>d.Unit!.Red)+left.Count(x=>x.Red);
            if(batch.Count()+left.Count<3||attackers is <1 or >8||batch.Count()+left.Count<=attackers||
               left.Any(x=>!KnownId(x.Id)||batch.Any(d=>d.First==x.Id)||x.Moves is <0 or >128||x.Dodges<0||x.Misses<x.Dodges||x.Misses>x.Moves)||
               left.Select(x=>x.Id).Distinct().Count()!=left.Count||
               leader?.Stake is not {} prize||!leader.Unit!.Red||!Enum.IsDefined(prize.Kind)||
               !batch.Any(d=>!d.Unit!.Red&&d.First==prize.Owner)||leader.SoloRaid!=(attackers==1)||
               leader.SoloRaid!=(prize.Kind==RaidAsset.Ransom)||
               string.IsNullOrEmpty(prize.Title)||prize.Count<=0)
                throw new InvalidDataException("合谋夺宝人数或目标异常");
            foreach(var d in batch){
                bool OnSide(int id,bool red)=>Get(id)?.Encounter is {Unit:{} u} other&&
                    other.RaidLeader==d.RaidLeader&&u.Red==red;
                var state=d.Unit!;
                bool Foe(int id)=>OnSide(id,!state.Red)||left.Exists(x=>x.Id==id&&x.Red!=state.Red);
                if(!OnSide(d.Second,!state.Red)||d.Site!=leader.Site||d.Started!=leader.Started||d.SoloRaid!=leader.SoloRaid||
                    d.Live!.Deadline!=leader.Live!.Deadline||d.Guided||state.Order!=0||
                    state.Support!=0&&(state.Support==d.First||!OnSide(state.Support,state.Red))||
                    d.Live.A.Cast is {Untargeted:false} s&&(!Foe(s.AimedAt)||!PhysicalManualCast(d,s)&&s.Victims.Any(id=>!Foe(id))))
                    throw new InvalidDataException("围攻双方身份或位置不符");
                d.Live.B=Get(d.Second)!.Encounter!.Live!.A;
            }
        }
    }

    // Retain one encounter in the public record. Each fighter still owns
    // their actual damage, spent items, wounds, relationships and recovery.
    Duel EndRaid(List<FieldRow> rows,string? halt=null,Actor? departed=null){
        var head=rows.Single(r=>r.Id==r.View.RaidLeader);
        var prize=head.View.Stake!;
        var guard=rows.Single(r=>r.Id==prize.Owner);
        var leader=head.Person;var mark=guard.Person;
        bool lone=head.View.SoloRaid;
        var assailants=rows.Where(r=>r.State.Red).ToList();
        foreach(var row in rows){
            LeaveLine(row);ActiveDuels.Remove(row.View);
            row.Person.Why="交手已毕，暂歇调息";
        }
        var present=assailants.Where(r=>!r.State.Escaped&&!r.State.Disengaged&&!r.Body.Withdrawing).Select(r=>r.Person).ToList();
        bool escaped=guard.State.Escaped||guard.State.Disengaged;
        bool abandoned=assailants.All(r=>!r.Up||r.Body.Withdrawing)&&assailants.Any(r=>r.State.Disengaged||r.Up&&r.Body.Withdrawing);
        var escort=rows.Where(r=>!r.State.Red&&r!=guard&&r.Up&&!r.Body.Withdrawing&&
            FightGap(r.Body,guard.Body)<=DisengageGap&&Sight(Area[mark.Site],r.Body.X,r.Body.Y,guard.Body.X,guard.Body.Y))
            .MinBy(r=>FightGap(r.Body,guard.Body));
        bool covered=escort!=null;
        bool defeated=!escaped&&!covered&&(!guard.Body.Withdrawing||guard.State.Loss>=1)&&head.Up&&present.Contains(leader)&&(lone||present.Count>=2)&&
            (guard.State.Loss>=1||guard.State.Loss>assailants.Max(r=>r.State.Loss));
        var recap=TallyRaid(rows,present,prize);
        string plea="";
        bool blocked=false,spared=false;
        foreach(var row in rows){
            if(row.State.Red||row==guard||row.Person==departed||row.Person.End<=Tick)continue;
            var helper=row.Person;
            if(halt==null&&mark.End>Tick&&!defeated&&row.View.Rounds.Count>0){
                if(!Repay(helper,mark,"危急时出手相救",4))Owe(mark,helper,Grace.Rescue);
                Shape(helper,Experience.Bond,"重情","为"+mark.Name+"挡下劫匪",other:mark.Id);
            }
        }
        if(halt==null&&!escaped){
            var victor=defeated?head:guard.Up&&!guard.Body.Withdrawing?guard:escort??guard;
            var chase=new List<FieldRow>();
            if(victor.Up&&!victor.Body.Withdrawing){
                foreach(var foe in rows){
                    if(!victor.Enemy(foe)||foe.State.Loss<1||foe.State.Escaped)continue;
                    bool player=IsPossessed(victor.Person);
                    if(player?victor.Body.Orders?.Pursue!=true:GrantMercy(victor.Person,foe.Person,defeated)){
                        if(foe==guard)spared=true;
                        plea=foe.Person.Name+"求饶获准，";
                        if(!defeated)Shape(victor.Person,Experience.Bond,"仁慈","放过求饶的劫财者"+foe.Person.Name,other:foe.Id);
                    }else if(player||HuntForLoot(victor.Person,foe.Person,defeated))chase.Add(foe);
                    else plea="求饶未获准，胜者未再追击，";
                }
            }
            // The original claim belongs to the owner alone. Spare or defeat
            // them without a chase and the split can precede another pursuit.
            foreach(var foe in chase.OrderByDescending(r=>r==guard).ThenBy(r=>FightGap(r.Body,victor.Body))){
                if(PlanPursuit(victor.Person,foe.Person) is {} path){
                    if(defeated&&!chase.Contains(guard))
                        recap.Spoils=Collect()??"";
                    return StartRaidPursuit(rows,victor,foe,path,recap,prize,chase);
                }
                plea="地形阻隔，"+foe.Person.Name+"脱身，";blocked|=foe==guard;
            }
        }
        string? Collect()=>halt!=null||!defeated||blocked?null:lone?
            (spared?PayRansom(mark,leader):null):DivideSpoils(leader,present,mark,prize);
        string? goods=Collect();
        string result=halt??(plea+(escaped?mark.Name+"脱身，未遭劫掠":
            abandoned?"劫匪撤走，"+mark.Name+"保住了"+prize.Title:
            covered?mark.Name+"在援护下保住了"+prize.Title:
            blocked?mark.Name+"保住了"+prize.Title:lone&&defeated?goods??"败退，未交付财物":
            goods!=null?"合力夺得"+prize.Title+"，按约分赃":
            defeated?"未取到约定的"+prize.Title+"，未能分赃":mark.Name+"保住了"+prize.Title));
        int winner=halt!=null||escaped?0:defeated?leader.Id:
            abandoned||!head.Up||guard.State.Loss<assailants.Max(r=>r.State.Loss)?mark.Id:0;
        var record=head.View with{Tick=Tick,Next=0,Live=null,Unit=null,Stake=null,Relief=null,Stayed=halt=="天道止戈",
            Second=mark.Id,Opponent=mark.Name,Attack=head.View.Attack with{Loss=guard.State.Loss},
            Winner=winner,Result=result,Property=goods??""};
        foreach(var row in rows){
            var p=row.Person;
            if(p==departed||p.End<=Tick)continue;
            if(Wild&&(row.State.Disengaged||row.Body.Withdrawing||!row.State.Red&&p!=mark))SetBattleSite(p,WarSite(p));
            if(p==mark)foreach(var thief in assailants)Resent(mark,thief.Person,Offense.Robbery,Tick,head.View.Site,-1);
            string role=p==mark?"遭"+leader.Name+(lone?"拦劫":"一伙围攻"):
                !row.State.Red?"出手援护"+mark.Name:(lone?"拦劫":"结伴围攻")+mark.Name;
            if(row.State.Disengaged&&p!=mark)role+="，中途脱身";
            FactOf(p,Deed.Duel,role+"，"+result,
                p==mark?leader.Id:mark.Id,personal:true);
            RecoverRaider(p,row.State.LastHit,row.State.Loss,result);
        }
        foreach(var row in rows)if(row.Person!=departed&&row.Person.Act==Work.Heal&&row.Person.End>Tick)
            WoundAlert(row.Person);
        return RecordRaid(record,recap);
    }
}
