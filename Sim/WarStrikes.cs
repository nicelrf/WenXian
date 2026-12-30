namespace WenXian.Sim;

public sealed partial class World {
    // Resolve all decisions in phases, including bolts still in flight after
    // their caster was forced out. No attack can cancel another release this tick.
    void StepField(Campaign c){
        foreach(int site in ActiveDuels.Where(d=>d.CampaignId==c.Id&&d.Live!=null).Select(d=>d.Site).Distinct().ToArray())
            StepField(c,site,FieldOf(c,site));
    }
    // Personal raids and armies use identical movement, projectiles and impacts.
    // Only armies can bring in reserves or split off a chase while others fight.
    readonly List<Duel> movementPeers=[];
    void StepField(Campaign? c,int site,List<FieldRow> field){
        if(field.Count==0||field[0].View.Next>Tick)return;
        long deadline=field[0].View.Live!.Deadline;
        foreach(var r in field){FinishPose(r.Body,Tick);if(!r.Up)StopWolfOrder(r.Body);}
        int owner=c==null?field.Find(r=>r.View.Stake!=null)!.View.Stake!.Owner:0;
        bool claimGone=c==null&&field.Exists(r=>r.Id==owner&&(r.State.Escaped||r.State.Disengaged));
        if(c==null&&!claimGone){
            ReassessRaid(field,owner);
            foreach(var r in field)
                if(r.Body.Cast is {Resolved:0} s&&s.Release>=Tick&&
                   Get(s.AimedAt)?.Encounter?.Live?.A.Withdrawing==true)DropAim(r.Body);
        }
        ChooseTargets(field);
        foreach(var r in field){
            if(r.Up&&!claimGone)CompleteHealing(r.View,r.Person,r.Body);
            else StopWolfOrder(r.Body);
        }
        if(!claimGone)FieldSecrets(field);
        foreach(var r in field)if(r.Up&&r.Next!=null)RespondOnField(r,field);
        // Membership is stable only during movement. Preserve ActiveDuels
        // order (not field's ID order), even across sites of one campaign.
        // The bodies remain live so earlier moves affect the following ones.
        var first=field[0].View;
        movementPeers.Clear();
        foreach(var d in ActiveDuels)
            if(d.CampaignId==first.CampaignId&&d.RaidLeader==first.RaidLeader&&d.Live!=null)
                movementPeers.Add(d);
        foreach(var r in field){
            if(r.Up&&r.Next!=null)WalkInFight(r.View,r.Person,r.Body,r.Next.Body,r.Next.Person,field,movementPeers);
            else if(c!=null&&r.State.Fleeing)WithdrawStep(c,r,field);
            TrackFightStride(r.Body);
        }
        movementPeers.Clear();
        foreach(var r in field){
            if(!r.Up||r.Next==null){
                if(r.Body.Cast is {Resolved:0} windup&&windup.Release>=Tick)r.Body.Cast=null;
                StopWolfOrder(r.Body);
                continue;
            }
            if(!claimGone)StartCast(r.View,r.Person,r.Body,r.Next.Body,r.Next.Person,field);
            if(r.Body.Cast is {AimedAt:0,Untargeted:false} s){
                s.AimedAt=r.Next.Id;
                if(s.Kind==CastKind.Ground){
                    double x=s.AimX,y=s.AimY;
                    if(!s.Manual)PlaceArea(s,r,field);
                    if(ArrayWall(Area[site],s.FromX,s.FromY,s.AimX,s.AimY)||s.Blow.Move==Stomp&&!Sight(Area[site],s.FromX,s.FromY,s.AimX,s.AimY)){s.AimX=x;s.AimY=y;}
                }
            }
            // A new order affects the next shot. Keep sighting the original
            // opponent, or retain the last visible line if they leave.
            if(r.Body.Cast is {} arrow&&arrow.CanAimAt(Tick)){
                var mark=r.Next.Id==arrow.AimedAt?r.Next:field.Find(e=>e.Id==arrow.AimedAt);
                if(mark is {Up:true}&&r.Enemy(mark))AimArrow(site,r.Body,mark.Body);
            }
            Launch(r.View,r.Person,r.Body);
            ReleasePack(r.View,r.Person,r.Body,r.Next.Body,r.Next.Person);
        }
        List<(FieldRow Source,FieldRow Target,SkillCast Shot)>? wolfHits=null;
        foreach(var r in field){
            if(!r.Up||r.Body.Pack is not {Deployed:true})continue;
            var bites=new List<SkillCast>();var target=claimGone?null:r.Next;
            StepPack(r.View,r.Person,r.Body,target?.Person,target?.Body,bites);
            if(target!=null)foreach(var bite in bites)(wolfHits??=[]).Add((r,target,bite));
        }
        var impacts=new List<(FieldRow source,FieldRow target,ExchangeBlow blow)>();
        // Freeze blockers for this short time slice. A lethal contact must not
        // open a hole for another arrow travelling through the same moving body.
        var exposed=field.FindAll(e=>e.Up);
        foreach(var r in field)ResolveFieldStrike(r,field,exposed,impacts);
        foreach(var (source,target,blow) in impacts)AfterContact(source.Body,target.Body,blow);
        if(wolfHits!=null)foreach(var (source,target,bite) in wolfHits){
            if(!target.Up)continue;
            var hit=ApplyFieldHit(source,target,BlockStrike(bite,target.Person,target.Body,false));
            LogContact(source,target,bite,hit);
        }
        if(!claimGone)ResolveFieldSecrets(field);
        if(c!=null)BreakLines(c,field);
        else CheckRaidExits(field);
        bool done=Tick>=deadline||!field.Exists(f=>f.Fighting&&f.State.Red)||!field.Exists(f=>f.Up&&!f.State.Red)||
            !field.Exists(f=>f.Up&&FightArmed(f.Person,f.Body));
        if(!done&&c!=null&&Campaigns.Count!=0&&field.All(r=>!r.Up||r.Next==null)&&
            field.Exists(r=>r.Up&&field.Exists(e=>e.Up&&r.Enemy(e)&&Separated(r,e))))done=true;
        if(c==null&&field.Exists(r=>r.Id==owner&&(r.State.Escaped||r.State.Disengaged)))done=true;
        bool waiting=false;
        foreach(var r in field){
            // Remove defeated targets only after all impacts have been applied.
            if(!r.Up||done)StopWolfOrder(r.Body);
            if(!r.Up&&r.Body.Cast is {Resolved:0} windup&&windup.Release>Tick)r.Body.Cast=null;
            if(done&&r.Body.Cast is {Resolved:0} pending&&pending.Release>Tick&&r.Next==null)r.Body.Cast=null;
            if(r.Body.Cast!=null)waiting=true;
            if(!r.Up){r.State.Support=r.State.Order=0;r.Person.Why=r.State.Disengaged?"已脱离战圈":r.State.Escaped?"遁地撤离":"负伤退阵";}
        }
        if(field.Exists(r=>r.Next is {Up:false}||r.State.Support!=0&&!field.Exists(x=>x.Id==r.State.Support&&x.Up)))
            ChooseTargets(field);
        foreach(var r in field){
            // A new arrival still needs a valid opposing body for save/load
            // if the last opponent ran this tick. This is not an attack order.
            if(r.Focus==0&&r.Next==null)r.Next=field.Find(r.Enemy);
            Publish(r);
        }
        if(c==null){
            if(done&&!waiting)EndRaid(field);
            return;
        }
        if(done){
            if(!waiting)EndField(c,false,site:site);
            return;
        }
        if(field.Exists(f=>f.Up&&f.Body.Withdrawing)){
            field=WithdrawCasters(c,site,field,waiting);
            if(field.Count==0)return;
        }
        if(field.Exists(f=>f.State.Fleeing))PeelOff(c,field,site);
    }

    List<FieldRow> WithdrawCasters(Campaign c,int site,List<FieldRow> field,bool waiting){
        var leaving=field.FindAll(f=>f.Up&&f.Body.Withdrawing&&
            !field.Exists(e=>f.Enemy(e)&&(e.Up&&FightGap(f.Body,e.Body)<=DisengageGap||
                e.Body.Cast is {Resolved:0} shot&&Threatens(shot,f.Body,f.Id))));
        if(leaving.Count==0)return field;
        // If a whole side is leaving, first let all live shots finish.
        // Their source and target must stay linked across a save.
        bool empty=!field.Exists(f=>f.Up&&f.State.Red&&!leaving.Contains(f))||
            !field.Exists(f=>f.Up&&!f.State.Red&&!leaving.Contains(f));
        if(empty&&waiting)return field;
        return LeaveWarRanks(c,site,leaving,null);
    }
    List<FieldRow> LeaveWarRanks(Campaign c,int site,List<FieldRow> leaving,string? flight){
        foreach(var r in leaving){
            LeaveLine(r);ActiveDuels.Remove(r.View);
            SaveSortie(r,Sortie(r,r.Next,Tick,false) with{Result=flight??(IsPossessed(r.Person)?"附身退离战圈":"主动退离战圈")},false,null);
        }
        var remaining=FieldOf(c,site);
        if(!remaining.Exists(f=>f.Up&&f.State.Red)||!remaining.Exists(f=>f.Up&&!f.State.Red)){
            if(remaining.Count>0)EndField(c,false,site:site);
            c.Front=ActiveDuels.FirstOrDefault(d=>d.Live!=null&&d.CampaignId==c.Id)?.Site??-1;
            return [];
        }
        ChooseTargets(remaining);
        foreach(var r in remaining){
            if(r.Next==null&&leaving.Exists(e=>e.Id==r.Focus))r.Next=remaining.Find(e=>r.Enemy(e)&&e.Up);
            Publish(r);
        }
        return remaining;
    }

    // An area caster can place the circle between two close opponents. This is
    // the last adjustment, made only at wind-up. Each foe may leave independently.
    static void PlaceArea(SkillCast s,FieldRow owner,List<FieldRow> field){
        if(s.Blow.Move=="焚天火雨")s.Radius=38;
        if(s.Blow.Move=="震地")s.Radius=32;
        if(s.Blow.Move=="落雷术"||s.Blow.Move.StartsWith("落雷符",StringComparison.Ordinal))s.Radius=21;
        if(s.Manual||s.Blow.Move=="惊潮鼓")return;
        double x=s.AimX,y=s.AimY;
        int most=1;
        double best=double.MaxValue;
        foreach(var e in field){
            if(!owner.Enemy(e)||!e.Fighting||e.Id==s.AimedAt)continue;
            double px=(s.AimX+e.Body.X)/2,py=(s.AimY+e.Body.Y)/2;
            double gap=LengthOf(px-s.AimX,py-s.AimY);
            if(gap>s.Radius*.91||LengthOf(px-s.FromX,py-s.FromY)>s.Reach)continue;
            int n=1;
            foreach(var p in field)
                if(p.Fighting&&owner.Enemy(p)&&p.Id!=s.AimedAt&&LengthOf(px-p.Body.X,py-p.Body.Y)<s.Radius)n++;
            if(n>most||n==most&&gap<best){most=n;best=gap;x=px;y=py;}
        }
        s.AimX=x;s.AimY=y;
    }
    // Earliest entry into a moving defender's collision circle. The closest
    // approach can be later and must not decide which of two bodies blocks a bolt.
    internal static bool FirstTouch(SkillCast s,CombatBody target,out double entry)=>
        FirstTouch(s,target.PrevX,target.PrevY,target.X,target.Y,s.Radius,out entry);
    static bool FirstTouch(SkillCast s,double prevX,double prevY,double xNow,double yNow,double radius,out double entry){
        entry=0;
        double x=s.PrevX-(s.Kind==CastKind.Melee?xNow:prevX);
        double y=(s.PrevY-(s.Kind==CastKind.Melee?yNow:prevY))/Aspect;
        double vx=s.X-xNow-x,vy=(s.Y-yNow)/Aspect-y;
        double c=x*x+y*y-radius*radius;
        if(c<=0)return true;
        double a=vx*vx+vy*vy,b=x*vx+y*vy;
        double disc=b*b-a*c;
        if(a<=1e-12||b>=0||disc<0)return false;
        entry=c/(-b+Math.Sqrt(disc));
        return entry<=1;
    }
    void ResolveFieldStrike(FieldRow r,List<FieldRow> field,List<FieldRow> exposed,List<(FieldRow,FieldRow,ExchangeBlow)> impacts){
        if(r.Body.Cast is not {Resolved:0} s||Tick<s.Release)return;
        MoveShot(s,r.Body);
        var hitList=new List<FieldRow>();
        double wall=WallHit(r.View.Site,s),entry=wall;
        WolfTarget? wolf=null;
        bool physical=PhysicalManualCast(r.View,s);
        if(s.Untargeted&&!physical){
            if(wall<=1)HitWall(s,wall);
            else if(Tick<s.End)return;
            s.Miss=true;s.Resolved=Tick;
            s.Blow=s.Blow with{Guard=wall<=1?"被障碍挡下":"招式落空"};
            return;
        }
        var contacts=physical?ManualContacts(r.View.Site,r.Person,s,wall):null;
        if(contacts!=null&&s.Kind!=CastKind.Ground)entry=contacts[0].Entry;
        if(!physical)foreach(var e in exposed){
            if(!r.Enemy(e)||ArrayWall(Area[r.View.Site],s.FromX,s.FromY,e.Body.X,e.Body.Y))continue;
            if(s.Kind==CastKind.Ground){
                if(Touches(s,e.Body,out _)&&Sight(Area[r.View.Site],s.AimX,s.AimY,e.Body.X,e.Body.Y))hitList.Add(e);
                continue;
            }
            if(!FirstTouch(s,e.Body,out double t)||t>=entry||
                !Sight(Area[r.View.Site],s.PrevX,s.PrevY,e.Body.X,e.Body.Y))continue;
            entry=t;hitList.Clear();hitList.Add(e);
        }
        if(s.Kind!=CastKind.Ground||hitList.Count==0&&contacts==null)foreach(var e in exposed){
            if(!e.Up||!r.Enemy(e)||FindWolfTarget(r.View,e.Person,e.Body,s,entry) is not {} pet)continue;
            wolf=pet;entry=pet.Entry;hitList.Clear();hitList.Add(e);
        }
        if(contacts!=null&&wolf==null){
            ResolveManualTouch(s,contacts);
            foreach(var hit in contacts){
                if(exposed.Find(e=>e.Person==hit.Person) is {} row)hitList.Add(row);
                else collateralHits.Add((r.Person,hit,s));
            }
            if(hitList.Count==0)return;
        }else{
            if(hitList.Count==0&&wall<=1)HitWall(s,wall);
            else if(hitList.Count==0&&Tick<s.End)return;
            s.Miss=hitList.Count==0;s.Resolved=Tick;
        }
        if(hitList.Count>1){
            hitList.Sort((a,b)=>{
                int dist=LengthOf(a.Body.X-s.AimX,a.Body.Y-s.AimY).CompareTo(LengthOf(b.Body.X-s.AimX,b.Body.Y-s.AimY));
                return dist!=0?dist:a.Id.CompareTo(b.Id);
            });
            int limit=VictimLimit(s.Blow.Move);
            if(hitList.Count>limit)hitList.RemoveRange(limit,hitList.Count-limit);
        }
        if(contacts==null||wolf!=null)s.Victims=hitList.Select(e=>e.Id).ToArray();
        s.Intercepted=!s.Miss&&s.Kind==CastKind.Bolt&&s.AimedAt!=0&&hitList[0].Id!=s.AimedAt;
        if(!s.Miss&&s.Kind==CastKind.Bolt&&(contacts==null||wolf!=null)){
            s.X=s.PrevX+(s.X-s.PrevX)*entry;s.Y=s.PrevY+(s.Y-s.PrevY)*entry;
        }
        if(wolf is {} victim){
            if(s.Kind!=CastKind.Bolt){s.X=victim.Foot.X;s.Y=victim.Foot.Y;}
            HitFightWolf(r.View,s,victim);LogContact(r,hitList[0],s,s.Blow,victim.Foot);return;
        }
        if(s.Miss){
            var aimed=field.Find(f=>f.Id==s.AimedAt);
            s.Evaded=wall>1&&aimed is {Up:true}&&s.Evaders?.Contains(s.AimedAt)==true;
            s.Blow=s.Blow with{Guard=wall<=1?"被障碍挡下":s.Evaded?"闪身避开":"招式落空"};
            if(aimed!=null)impacts.Add((r,aimed,s.Blow));
            LogContact(r,aimed,s,s.Blow);
            return;
        }
        ExchangeBlow? first=null;
        foreach(var e in hitList){
            if(ForgeEvent!=null&&s.RelicId!=0&&e.Up)TraceForge(r.Person,Formula.Relics[s.Blow.Move],"混战命中");
            var blow=e.Up?BlockStrike(s,e.Person,e.Body,false):s.Blow with{Guard="同刻退阵",Loss=0};
            if(physical&&!r.Enemy(e))Resent(e.Person,r.Person,Offense.Assault,Tick,e.Person.Site,-1);
            // Don't charge damage beyond the remaining health. The first lethal
            // contact owns the defeat; an equally timed shot cannot claim it again.
            blow=ApplyFieldHit(r,e,blow);
            impacts.Add((r,e,blow));
            LogContact(r,e,s,blow);
            first??=blow;
        }
        s.Blow=first!;
    }
    static void LogContact(FieldRow r,FieldRow? t,SkillCast s,ExchangeBlow blow,FightWolf? wolf=null){
        int victim=t?.Id??s.AimedAt;
        var row=new DuelRound(s.Resolved,false,blow,NoBlow){
            Source=r.Id,Target=victim,AimedAt=s.AimedAt,Targets=s.Victims.Length,
            SourceLoss=r.State.Loss,TargetLoss=t?.State.Loss??0,Intercepted=s.Intercepted,
            Rush=s.Rush,Counter=s.Counter,FollowUp=s.FollowUp,Predicted=s.Predicted,
            CastAt=s.Start,Launched=s.Release,Miss=s.Miss,Dodged=s.Miss&&s.Evaded,Kind=s.Kind,
            AimX=s.AimX,AimY=s.AimY,ImpactX=s.X,ImpactY=s.Y,TargetX=wolf?.X??t?.Body.X??s.AimX,TargetY=wolf?.Y??t?.Body.Y??s.AimY};
        r.View.Rounds.Add(row);
        if(t!=null)t.View.Rounds.Add(row with{SecondLeads=true,Attack=NoBlow,Reply=blow});
    }
}
