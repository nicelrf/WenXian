namespace WenXian.Sim;

public sealed partial class World {
    bool ValidSortie(Duel d,bool scattering=false){
        // In a raid a single area cast can hit every defender. Each fighter
        // can log both its own hits and those received from each opponent.
        long maxContacts=d.RaidLeader==0?4096:128L*Seq;
        if(d.Unit is not {} u||d.First==d.Second||
           (d.RaidLeader==0?d.Motive!=DuelMotive.War||d.CampaignId<=0:
               d.Motive!=DuelMotive.Wealth||d.CampaignId!=0||(d.Chase!=null)!=(scattering||d.RaidRun!=null))||
           d.Rounds==null||d.Rounds.Count>maxContacts||d.Started<0||d.Started>d.Tick||d.Tick>Tick||
           d.Attack==null||d.Reply==null||!KnownId(d.First)||!KnownId(d.Second)||
           d.Attack.Loss is not (>=0 and <=1)||u.Loss is not (>=0 and <=1)||d.Reply.Loss!=u.Loss||
           d.Reply.Escaped!=u.Escaped||u.Out!=(u.Escaped||u.Fleeing||u.Disengaged)||u.Loss>=1&&!u.Out||
           u.Disengaged&&(d.RaidLeader==0||d.Live==null||u.Fleeing||u.Escaped||u.Loss>=1)||
           u.Fleeing&&(u.Escaped||u.Loss<=0||u.FledAt<d.Started||u.FledAt>d.Tick)||
           !u.Fleeing&&u.FledAt!=0||(d.Chase==null?u.Hunter!=0:u.Hunter!=d.Second)||u.Changed<d.Started||u.Changed>d.Tick||
           d.Stayed&&(d.Ongoing||d.Winner!=0||d.Fallen!=0)||d.Fallen!=0&&d.Chase==null)return false;
        long when=d.Started;
        if(u.PriorLoss is not (>=0 and <1)||u.PriorLoss>0&&!KnownId(u.PriorHit)||u.PriorLoss==0&&u.PriorHit!=0)return false;
        double loss=u.PriorLoss;
        int last=u.PriorHit;
        bool escaped=false;
        foreach(var h in d.Rounds){
            if(h==null||h.Tick<when||h.Tick>d.Tick||h.CastAt<0||h.CastAt>=h.Launched||h.Launched>h.Tick||
               h.Source==h.Target||!KnownId(h.Source)||!KnownId(h.Target)||h.AimedAt!=0&&!KnownId(h.AimedAt)||
               (h.SecondLeads?h.Target:h.Source)!=d.First||h.SourceLoss is not (>=0 and <=1)||h.TargetLoss is not (>=0 and <=1)||
               h.Targets<0||h.Targets>(d.RaidLeader==0?48:Seq-1)||h.Miss!=(h.Targets==0)||h.Targets>1&&h.Kind!=CastKind.Ground||
               h.Intercepted!=(h.Kind==CastKind.Bolt&&!h.Miss&&h.AimedAt!=0&&h.AimedAt!=h.Target)||h.Dodged&&!h.Miss||
               h.Rush&&h.Kind!=CastKind.Melee||h.Counter&&h.FollowUp||!Enum.IsDefined(h.Kind)||
               !double.IsFinite(h.AimX+h.AimY+h.ImpactX+h.ImpactY+h.TargetX+h.TargetY))return false;
            var hit=h.SecondLeads?h.Reply:h.Attack;
            if(hit==null||string.IsNullOrEmpty(hit.Move)||hit.Guard==null||hit.Loss is not (>=0 and <=1)||
               hit.Swing is <-30 or >30||(h.SecondLeads?h.Attack:h.Reply)!=NoBlow||h.Miss&&(hit.Loss>0||hit.Escaped))return false;
            if(h.SecondLeads){
                if(hit.Loss>0||hit.Escaped){last=h.Source;escaped=hit.Escaped;}
                loss+=hit.Loss;
                if(loss!=h.TargetLoss)return false;
            }
            when=h.Tick;
        }
        if(loss!=u.Loss||last!=u.LastHit||escaped!=u.Escaped)return false;
        if(d.Chase is not {} trail)return u.HunterHit==0&&d.Ongoing==(d.Live!=null)&&(!d.Ongoing||d.Winner==0);
        if(d.Attack.Loss>0?u.HunterHit==d.Second||!KnownId(u.HunterHit):u.HunterHit!=0)return false;
        return u.Fleeing&&u.Hunter==d.Second&&d.Live==null&&trail.Start>=when&&trail.Start<=d.Tick&&trail.End>trail.Start&&
            double.IsFinite(trail.HunterX+trail.HunterY+trail.RunnerX+trail.RunnerY)&&
            (d.Ongoing?d.Winner==d.Second&&d.Next==trail.End:d.Tick<=trail.End&&(d.Fallen==0||trail.Caught&&d.Tick==trail.End));
    }
    void RestoreSortie(Duel d){
        var f=d.Live!;
        if(!ValidSortie(d)||d.Tick!=Tick||d.Next!=Tick+1||d.Fallen!=0||d.Result==null||d.Property!=""||
           !ValidSite(d.Site)||Get(d.First) is not {} p||p.Encounter!=null||p.Pilot!=null||p.Child||p.Moving||p.Act!=Work.Rest||
           p.Site!=d.Site||p.Until!=d.Next||p.Focus!=0||p.Plan!=null||p.DuelReady>Tick||string.IsNullOrWhiteSpace(d.Challenger)||
           string.IsNullOrWhiteSpace(d.Opponent)||f.Deadline<=d.Started||f.Deadline>d.Started+240||!ValidLiveBody(d,f.A)||
           f.A.Cast is {} shot&&(!shot.Untargeted&&!KnownId(shot.AimedAt)||shot.Victims==null||shot.Victims.Length>(d.RaidLeader==0?48:People.Count-1)||
             shot.Victims.Distinct().Count()!=shot.Victims.Length||shot.Victims.Any(id=>!KnownId(id))||
             shot.Resolved>0&&(shot.Miss!=(shot.Victims.Length==0))||shot.Resolved==0&&shot.Victims.Length>0))
            throw new InvalidDataException("宗战出阵记录、修士状态或在途招式异常");
        p.Encounter=d;
    }
    void LinkSortie(Duel d){
        var u=d.Unit!;
        var c=Campaigns.Find(w=>w.Id==d.CampaignId);
        bool Member(int id)=>Get(id)?.Encounter is {Unit:not null,Live:not null} other&&other.CampaignId==d.CampaignId&&other.Site==d.Site;
        if(c==null||!c.Shared||u.Red!=c.SideA.Contains(d.First)||!Member(d.Second)||
           u.Support!=0&&(!Member(u.Support)||u.Support==d.First||u.Red!=c.SideA.Contains(u.Support))||
           u.Order!=0&&(!Member(u.Order)||u.Order==d.First)||
           d.Live!.A.Cast is {Untargeted:false} s&&(!c.Contains(s.AimedAt)||c.SideA.Contains(s.AimedAt)==u.Red||
              !PhysicalManualCast(d,s)&&s.Victims.Any(id=>!c.Contains(id)||c.SideA.Contains(id)==u.Red)))
            throw new InvalidDataException("宗战敌我、援护或转火对象异常");
        var peer=Get(d.Second)!.Encounter!;
        if(peer.Live!.Deadline!=d.Live!.Deadline)throw new InvalidDataException("临阵时限不一致");
        d.Live.B=peer.Live.A;
    }
}
