namespace WenXian.Sim;

public sealed partial class World {
    // Count each cast once, even if it hit several fighters in the field.
    void CountSortie(Duel d){
        WarDuels++;
        int attacks=0;
        long start=-1;
        foreach(var hit in d.Rounds){
            if(hit.SecondLeads||hit.CastAt==start)continue;
            start=hit.CastAt;
            attacks++;DuelRounds++;
            if(hit.Miss)Misses++;
            if(hit.Dodged)Dodges++;
        }
        if(attacks>=2)LongDuels++;
    }
    void LeaveLine(FieldRow f){
        CommitFootwork(f.Person,f.Body);
        var p=f.Person;
        p.Encounter=null;p.Since=Tick;p.Until=Tick+Month;p.Why="收兵，暂歇调息";
    }
    void SaveSortie(FieldRow row,Duel record,bool pending,Actor? departed,bool closingAtPost=false){
        var p=row.Person;
        CountSortie(record);CountWarDuel(record);
        DuelResolved?.Invoke(record);
        if(p==departed||pending||p.End<=Tick)return;
        if(!closingAtPost){
            string outcome=row.State.Escaped?"施术脱身":row.State.Out&&row.State.Loss>0?"负伤撤出":
                row.Body.Withdrawing?"主动离开战圈":"随队收兵";
            string opposition=record.Second>0?$"，与{Who(record.Second)}交锋":"";
            LifeEvent(p,Deed.Duel,$"在{Place(record.Site)}参加宗战{opposition}，此番{outcome}",
                row.State.Out?"这一阵已打不下去，先想办法保住性命。":"这一阵已收兵，方才的攻守还得回想一遍。",record.Second);
        }
        p.DuelReady=Tick+Month*I("duelWait");
        if(row.State.Loss>0){
            Wound(p,row.State.LastHit,row.State.Loss);
            if(p.Act==Work.Heal&&(record.Stayed||!row.State.Out||Campaigns.Find(c=>c.Id==record.CampaignId) is not {} war||
                !ReachShelter(p,war)))WoundAlert(p);
        }
        RefreshOffers(p);
    }
    Duel Sortie(FieldRow r,FieldRow? last,long tick,bool stopped){
        var u=r.State;
        var d=r.View;
        string note=stopped?"鸣金收兵":u.Escaped?"施术脱身撤出":u.Fleeing?"负伤撤离":"守至收兵";
        int opponent=u.Hunter!=0?u.Hunter:u.Out&&u.LastHit>0?u.LastHit:last?.Id??d.Second;
        u.Order=u.Support=0;
        return d with{Tick=tick,Next=0,Live=null,Stayed=stopped,
            Second=opponent,Opponent=Who(opponent),
            Attack=d.Attack with{Loss=last?.State.Loss??d.Attack.Loss,Escaped=last?.State.Escaped??false},
            Reply=d.Reply with{Loss=u.Loss,Escaped=u.Escaped},
            Winner=!stopped&&u.Out?opponent:0,
            Result=note};
    }
    void EndField(Campaign war,bool stopped,Actor? departed=null,int site=-1,HashSet<int>? atPost=null){
        var field=FieldOf(war,site);
        if(field.Count==0)return;
        foreach(var r in field)LeaveLine(r);
        ActiveDuels.RemoveAll(d=>d.Unit!=null&&d.Live!=null&&d.CampaignId==war.Id&&(site<0||d.Site==site));
        war.Front=ActiveDuels.FirstOrDefault(d=>d.Live!=null&&d.CampaignId==war.Id)?.Site??-1;
        var pursuits=new Dictionary<int,(FieldRow Hunter,Pursuit Trail)>();
        var hunters=new HashSet<int>();
        if(!stopped)foreach(var r in field.OrderByDescending(r=>r.State.FledAt)){
            if(HunterFor(r,field,hunters,true) is not {} killer||
                PlanPursuit(killer.Person,r.Person) is not {} chase)continue;
            pursuits.Add(r.Id,(killer,chase));hunters.Add(killer.Id);
        }
        foreach(var r in field){
            var peer=field.Find(f=>f.Id==(r.State.Out?r.State.LastHit:r.Focus));
            var report=Sortie(r,peer,Tick,stopped);
            if(pursuits.TryGetValue(r.Id,out var plan)){
                StartHunt(war,r,plan.Hunter,plan.Trail);
                continue;
            }
            bool onward=!stopped&&r.Up&&r.State.Loss*100<C("severeAt")&&!hunters.Contains(r.Id)&&
                !field.Exists(e=>e.Up&&e.Enemy(r)&&!Separated(r,e))&&Tick<war.End;
            if(onward){
                // Preserve prior damage across skirmishes. Apply treatment once,
                // on final withdrawal. A later relief column can still cut them off.
                war.Vanguard.Add(r.Id,new(r.State.Loss,r.State.LastHit));
                int cell=ActualCell(r.Person);int map=Area[war.Site];
                if(Maps[map].OpenGround(cell))r.Person.Site=Locate(map,cell);
                r.Person.Why=r.State.Red?"击退拦截，继续推进":"击退来敌，回防据点";
                report=report with{Result=report.Result.Replace("守至收兵",r.Person.Why)};
            }
            if(hunters.Contains(r.Id))report=report with{Result=report.Result.Replace("守至收兵","乘胜追击")};
            SaveSortie(r,report,onward||hunters.Contains(r.Id),departed,atPost?.Contains(r.Id)==true);
        }
    }
    void RemoveFromLine(Duel d,Actor leaving,bool terrain){
        if(Campaigns.Find(w=>w.Id==d.CampaignId) is not {} c)return;
        var field=FieldOf(c,d.Site);
        var row=field.Find(r=>r.Id==leaving.Id)!;
        if(terrain&&leaving.End>Tick)
            LifeEvent(leaving,Deed.Duel,$"在{Place(d.Site)}与{Who(row.Focus)}交战时，因地形变化退出战场",
                "脚下的战场已不能立足，先退到能站稳的地方。",row.Focus);
        if(!field.Exists(r=>r!=row&&r.State.Red==row.State.Red&&r.Up)){
            EndField(c,true,leaving,d.Site);return;
        }
        LeaveLine(row);ActiveDuels.RemoveAt(row.Index);
        SaveSortie(row,Sortie(row,null,Tick,true) with{Result=terrain?"地形突变，撤离战场":"另因身故，退出战场"},false,leaving);
        field=FieldOf(c,d.Site);
        ChooseTargets(field);
        foreach(var other in field){
            if(other.Next==null&&other.Focus==leaving.Id)
                other.Next=field.Find(f=>other.Enemy(f)&&f.Up)??field.Find(f=>other.Enemy(f));
            // A natural death may run before the current tick resolves.
            // Retarget without marking the survivors as already advanced.
            Publish(other,preserveClock:true);
        }
    }
}
