namespace WenXian.Sim;

public sealed partial class World {
    // Do not restart a duel when a third person reaches it. Both bodies,
    // including their cooldowns and projectiles, remain the very same objects.
    Duel ReinforceDuel(Duel pair,Actor mark){
        var thief=Get(pair.First)!;
        var live=pair.Live!;
        Duel View(Actor p,Actor enemy,CombatBody body,CombatBody peer,bool red){
            if(body.Cast is {Untargeted:false} shot){
                shot.AimedAt=enemy.Id;
                if(shot.Resolved>0&&!shot.Miss)shot.Victims=[enemy.Id];
            }
            return pair with{
                RaidLeader=thief.Id,SoloRaid=true,First=p.Id,Second=enemy.Id,Challenger=p.Name,Opponent=enemy.Name,
                Stake=red?new(mark.Id,RaidAsset.Ransom,0,"随身财物"):null,Relief=red?pair.Relief:null,
                Live=new(){A=body,B=peer,Deadline=live.Deadline},Rounds=[],
                Unit=new(){Red=red,Changed=pair.Tick},Attack=red?pair.Attack:pair.Reply,Reply=red?pair.Reply:pair.Attack,
                Evidence=thief.Name+"拦劫"+mark.Name+"，有人前来相救"
            };
        }
        var a=View(thief,mark,live.A,live.B,true);
        var b=View(mark,thief,live.B,live.A,false);
        foreach(var h in pair.Rounds){
            var source=h.SecondLeads?b:a;var target=h.SecondLeads?a:b;
            var blow=h.SecondLeads?h.Reply:h.Attack;
            if(blow.Loss>0){
                target.Unit!.LastHit=source.First;target.Unit.LastHitAt=h.Tick;
                target.Unit.Loss+=blow.Loss;
            }
            var hit=h with{SecondLeads=false,Attack=blow,Reply=NoBlow,
                Source=source.First,Target=target.First,AimedAt=target.First,Targets=h.Miss?0:1,
                SourceLoss=source.Unit!.Loss,TargetLoss=target.Unit!.Loss};
            source.Rounds.Add(hit);
            target.Rounds.Add(hit with{SecondLeads=true,Attack=NoBlow,Reply=blow});
        }
        ActiveDuels[ActiveDuels.IndexOf(pair)]=thief.Encounter=a;
        ActiveDuels.Add(b);mark.Encounter=b;
        return a;
    }

    bool ValidRaidAid(Duel d,RaidAid aid){
        if(!Wild||d.Live==null||d.Guided||d.Motive!=DuelMotive.Wealth||
           d.Unit!=null&&d.First!=d.RaidLeader||aid.Letters==null||aid.Coming==null||aid.Answered==null||
           aid.Answered.Any(id=>!KnownId(id)||id==d.First||id==(d.Stake?.Owner??d.Second))||
           aid.Coming.Distinct().Count()!=aid.Coming.Count||aid.Coming.Any(id=>!aid.Answered.Contains(id))||
           aid.Letters.Any(x=>x==null||!KnownId(x.Helper)||x.Helper==d.First||x.Helper==(d.Stake?.Owner??d.Second)||aid.Answered.Contains(x.Helper)||
               x.Due<=d.Started||x.Due>=d.Live.Deadline||x.Accepted&&x.Due>Tick+1))return false;
        return aid.Letters.Select(x=>x.Helper).Distinct().Count()==aid.Letters.Count;
    }
}
