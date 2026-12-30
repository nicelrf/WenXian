namespace WenXian.Sim;

public sealed partial class World {
    // Think at individual intervals. The variation in nerve is fixed for the
    // encounter, so staying in the same situation doesn't reroll a panic die.
    bool WeighEscape(Duel d,Actor p,CombatBody body)=>
        !body.WolfWindup&&!IsPossessed(p)&&
        Tick<d.Live!.Deadline&&Tick-d.Started>=5&&(Tick-d.Started+p.Id)%5==0;

    double RemainingForce(Actor p,double loss)=>Math.Max(.01,RaidStrength(p))*(1-.55*loss);

    void ConsiderEscape(Duel d,Actor p,CombatBody body,double loss,double own,double enemy,
                        int focused,bool attacking,Actor owner){
        if(enemy<=0||own<=0)return;
        var n=p.Temper;
        bool helping=!attacking&&p!=owner;
        double nerve=BlendNature(.007*(p.Values[3]-p.Values[2])+.003*(p.Values[5]-50),
            .013*(n.Courage-n.Prudence)+.004*(n.Drive-50)+
            (helping?.011*(n.Loyalty-50):attacking&&HasNature(p,"贪婪")?.45:0));
        if(helping){
            if(ImmediateKin(p,owner.Id)||p.Teacher==owner.Id||owner.Teacher==p.Id)nerve+=.24;
            nerve+=p.Affinity(owner.Id)*.0015;
        }
        double resolve=1.72+nerve+(IdentityRoll(Seed,p.Id,unchecked((int)d.Started+7859))%401-200.0)/1000;
        // It takes a clear improvement to turn back. The same odds that
        // persuaded someone to flee can never immediately call them back.
        double odds=Math.Log2(enemy/own);
        double pressure=.08*Math.Clamp(focused-1,0,4);
        if(focused>0)pressure+=Math.Max(0,loss-.68)*3.5;
        if(body.Withdrawing){
            double risk=Math.Max(odds,-1.75)+pressure+1.8*loss+.35*p.Fatigue;
            if(risk>=resolve-1.9)return;
        }else if(Math.Max(odds,-.45)+.66*loss+pressure<resolve)return;

        string role=attacking?"劫财":helping?"援护"+owner.Name:"遭劫";
        int other=p!=owner?owner.Id:d.RaidLeader!=0?d.RaidLeader:d.First;
        body.Withdrawing=!body.Withdrawing;
        if(!body.Withdrawing){
            p.Why=helping?"折返援护"+owner.Name:"回身反击";
            FactOf(p,Deed.Duel,role+"时见局势好转，"+p.Why,other,personal:true);
            return;
        }
        string reason=loss>=.68?"伤势渐重":focused>=3?"遭多人围攻":"见势不利";
        p.Why=reason+"，正设法脱身";
        FactOf(p,Deed.Duel,role+"时"+reason+"，决定撤离",other,personal:true);
    }

    bool CanTurnBack(Duel d,Actor p)=>
        !ShouldWithdraw(p,d)&&OwnBody(p) is {} body&&FightArmed(p,body);

    void ReassessRaid(List<FieldRow> field,int ownerId){
        if(!field.Exists(r=>r.Up&&WeighEscape(r.View,r.Person,r.Body)))return;
        var owner=Get(ownerId)!;
        double red=0,blue=0;
        var targeted=new Dictionary<int,int>();
        // Freeze the field before any decisions. A runner can count their
        // own return, never the speculative return of every other ally.
        foreach(var r in field){
            if(!r.Fighting)continue;
            double power=RemainingForce(r.Person,r.State.Loss);
            targeted[r.Focus]=targeted.GetValueOrDefault(r.Focus)+1;
            if(r.State.Red)red+=power;else blue+=power;
        }
        foreach(var r in field){
            if(!r.Up||!WeighEscape(r.View,r.Person,r.Body))continue;
            double own=r.State.Red?red:blue,enemy=r.State.Red?blue:red;
            if(r.Body.Withdrawing){
                if(enemy<=0)continue;
                var foe=field.Where(e=>e.Fighting&&r.Enemy(e)).MinBy(e=>FightGap(r.Body,e.Body));
                if(foe==null||FightGap(r.Body,foe.Body)>DisengageGap||
                   !CanTurnBack(r.View,r.Person))continue;
                own+=RemainingForce(r.Person,r.State.Loss);
            }
            ConsiderEscape(r.View,r.Person,r.Body,r.State.Loss,own,enemy,
                targeted.GetValueOrDefault(r.Id),r.State.Red,owner);
        }
    }

    void ReassessRobbery(Duel d,Actor a,Actor b){
        var f=d.Live!;
        bool runningA=f.A.Withdrawing,runningB=f.B.Withdrawing;
        if((runningA||runningB)&&FightGap(f.A,f.B)>DisengageGap)return;
        bool left=!runningB&&WeighEscape(d,a,f.A)&&(!runningA||CanTurnBack(d,a));
        bool right=!runningA&&WeighEscape(d,b,f.B)&&(!runningB||CanTurnBack(d,b));
        if(!left&&!right)return;
        double thief=RemainingForce(a,d.Reply.Loss),owner=RemainingForce(b,d.Attack.Loss);
        if(left)ConsiderEscape(d,a,f.A,d.Reply.Loss,thief,owner,1,true,b);
        if(right)ConsiderEscape(d,b,f.B,d.Attack.Loss,owner,thief,1,false,b);
    }

    // Aim for an opening to avoid bouncing between the two closest
    // pursuers. Compare a few strides of clearance, but commit one legal
    // ground step only. Walls, stamina and the other bodies still matter.
    void RunFromRaid(Duel d,Actor p,CombatBody me,CombatBody foe,double stride,List<FieldRow>? field){
        double loss=d.Unit?.Loss??(p.Id==d.First?d.Reply.Loss:d.Attack.Loss);
        stride=RunStride(p,stride)*(1-.68*loss);
        double away=Math.Atan2((me.Y-foe.PrevY)/Aspect,me.X-foe.PrevX);
        double best=double.NegativeInfinity,nx=me.X,ny=me.Y;
        for(int i=0;i<12;i++){
            double angle=away+i*Math.PI/6;
            double vx=Math.Cos(angle)*stride,vy=Math.Sin(angle)*stride*Aspect;
            double x=me.X+vx,y=me.Y+vy;
            double tx=me.X+6*vx,ty=me.Y+6*vy;
            double nearest=LengthOf(tx-foe.PrevX,ty-foe.PrevY),pressure=0;
            if(field!=null)foreach(var other in field){
                if(!other.Fighting||other.State.Red==d.Unit!.Red)continue;
                double gap=LengthOf(tx-other.Body.PrevX,ty-other.Body.PrevY);
                nearest=Math.Min(nearest,gap);
                pressure+=Math.Max(0,95-gap);
            }
            double score=nearest-.15*pressure;
            if(score<=best||!MayStep(d,me,x,y))continue;
            best=score;nx=x;ny=y;
            if(i==0&&d.RaidLeader==0)break;
        }
        if(double.IsNegativeInfinity(best))return;
        if(me.Cast==null)me.East=nx>=me.X;
        SpendRun(p,nx-me.X,ny-me.Y);
        me.SpacingStep=RangedFighter(p);
        me.X=nx;me.Y=ny;me.Steps++;
    }

    // Keep the fighter's view for in-flight attacks, saving and settlement.
    // Only a real gap from every pursuer and a clear path out remove them
    // from targeting. A failed break can still end in surrender or pursuit.
    void CheckRaidExits(List<FieldRow> field){
        foreach(var r in field){
            var u=r.State;
            if(!r.Up){
                if(u.Loss>=1&&!u.Escaped&&!u.Fleeing){u.Fleeing=true;u.FledAt=Tick;}
                continue;
            }
            if(!r.Body.Withdrawing||r.Body.Cast is {Resolved:0} own&&own.Release>Tick||
               field.Exists(e=>r.Enemy(e)&&(e.Fighting&&FightGap(r.Body,e.Body)<=DisengageGap||
                   e.Body.Cast is {Resolved:0} shot&&Threatens(shot,r.Body,r.Id))))continue;
            u.Disengaged=u.Out=true;
        }
    }
}
