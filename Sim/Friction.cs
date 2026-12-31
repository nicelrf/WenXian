using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    // Past slights are not monthly triggers. Keep all blood cases and up to six ordinary grievances.
    bool FreshDispute(Actor witness,int target,Offense cause){
        if(witness.Ties?.Cases is {} items)foreach(var d in items)
            if(d.Master==0&&d.Target==target&&(d.Active||d.State==Response.Severed||
                d.Cause==cause&&Tick-d.Known<MemorySpan))return false;
        return true;
    }

    // Called by Observe, including UI previews. No draws, timers or memories here.
    Work Temptation(Actor a,MindFrame f,Invitation m){
        if(m.Purpose!=Visit||m.Depart>Tick||m.Meet>0&&Tick>=m.Meet||f.Priority[(int)Keep]>3||
            a.Mind.Interrupted||a.Devil||a.Left(Tick)<=3||f.Available(Aid)||f.Available(Calm)||
            f.Available(Retreat)||f.Bias[(int)Keep]!=0)return Rest;
        int other=a.Id==m.Guest?m.Host:m.Guest;
        if(Get(other) is not {} peer||!CanMessage(a,peer.Site)||a.Teacher==other||peer.Teacher==a.Id||
            !FreshDispute(a,other,Offense.Absence))return Rest;
        var trust=a.Links.GetValueOrDefault(other)?.Trust??0;
        double loyalty=trust*.22+a.Affinity(other)*.16+Gratitude(a,other);
        double urge=Doubt(a,other)-loyalty;
        // Compare just one feasible alternative against keeping the appointment.
        // A guest's Keep weight already includes integrity. The host instead
        // stays through ordinary local activities, with no separate Keep node.
        Work k=f.Available(Explore)?Explore:
            f.Available(Wander)&&(a.Goal==1||!f.Available(Away))?Wander:
            f.Available(Away)?Away:Rest;
        if(k==Rest)return k;
        int i=(int)k;
        // A guest must beat Keep in the normal draw. A host may still stay and practise.
        if(a.Id==m.Guest)f.Priority[i]=Math.Max(f.Priority[i],f.Priority[(int)Keep]);
        double incentive=Math.Clamp((k==Explore?3.5:2)+urge/24,.15,5);
        if(a.Id==m.Host)incentive*=.40/f.HeartFactor(Keep,a);
        f.Weight[i]*=(float)incentive;
        f.Motive=k==Explore?"知有遗法可寻，却已与"+peer.Name+"约好相见。":
            "与"+peer.Name+"有约，却又想"+(k==Wander?"云游":"出游")+"，若先动身便要失信。";
        return k;
    }
    static bool Detour(Work k)=>k is Away or Wander or Stroll or Explore;
    void Admit(Actor writer,Actor recipient,Offense cause,int site){
        var d=new Dispute{Target=writer.Id,Origin=Tick,Site=site,Cause=cause};
        if(!KnownGuest(writer,recipient))return;
        if(InConversation(writer,recipient))HearAdmission(recipient,writer,d);
        else if(CanMessage(writer,recipient.Site))Dispatch(writer,recipient,d,NoticeKind.Admission);
    }
    void HearAdmission(Actor a,Actor b,Dispute d){
        if(d.Cause!=Offense.Absence&&!FreshDispute(a,b.Id,d.Cause))return;
        if(d.Cause==Offense.Absence){
            Remember(Link(a,b),new(Grace.Absence,d.Origin,d.Site));
            Resent(a,b,d.Cause,d.Origin,d.Site,-1);
            FactOf(a,Deed.PromiseLost,"得知"+b.Name+"为私事改道，失了相见之约",b.Id,personal:true);
            React(a,"既已约好，为何又为私事改了主意？");
        }else Resent(a,b,d.Cause,d.Origin,d.Site,-1);
    }
    void WalkAway(Actor a,Invitation m,Work next){
        if(m.Depart<=0||m.Meet>0&&Tick>=m.Meet||!Detour(next)||
            a.Mind.Recent.Count==0||a.Mind.Recent[0] is not {Draw:>=0} f||f.Tick!=Tick||f.Choice!=next||
            Get(a.Id==m.Guest?m.Host:m.Guest) is not {} peer||!CanMessage(a,peer.Site))return;
        string reason="为"+(next==Explore?"独自探遗":next==Wander?"云游":"自行出游")+"失约，传讯告知"+peer.Name;
        FactOf(a,Deed.Reneged,reason,peer.Id,personal:true);
        f.Motive=reason;Admit(a,peer,Offense.Absence,m.Site);
        Shape(a,Experience.Conviction,"寡信","为私事失约于"+peer.Name,other:peer.Id);
        React(a,"这次要负"+peer.Name+"之约了。");
    }

    // Only an explicit, feasible request may compete with the helper's personal plans.
    void WeighPlea(Actor a,Actor? patient,MindFrame f){
        if(patient==null||!f.Available(Aid)||!f.Available(Meditate)||f.Bias[(int)Aid]!=0||
            patient.Mind.Rescuer!=a.Id||a.Plan!=null||a.Devil||a.Rank>=4||f.Available(Retreat)||
            (patient.Site!=a.Site&&(a.Alert is not {} r||r.Delivered>Tick||!CanMessage(a,patient.Site))))return;
        bool urgent=a.Xp>=Need(a)*.88||a.Left(Tick)<=I("legacy");
        // Personality and disposition enter the preference once, in Observe.
        double cost=.43+(urgent?.28:0)+Doubt(a,patient.Id)/90;
        if(a.Site==patient.Site)cost*=.65;
        f.Priority[(int)Meditate]=Math.Max(f.Priority[(int)Meditate],f.Priority[(int)Aid]);
        f.Weight[(int)Meditate]*=(float)cost;
        f.Motive=(f.Motive??patient.Name+"求援。")+(urgent?"我修行正到紧要处，可伤势也耽搁不得。":"先搁下自己的功课，救人要紧。");
        f.MayDecline=true;
    }
    void RefusePlea(Actor a,Actor patient,MindFrame f){
        bool lifesaver=Owed(a,patient.Id)?.Kind==Grace.Rescue;
        string why=(lifesaver?"曾受救命之恩，仍":"")+"为自身修行回绝"+patient.Name+"的求救";
        FactOf(a,Deed.TurnedAway,why,patient.Id,personal:true);
        f.Motive=why;
        React(a,lifesaver?$"明知{patient.Name}曾救我一命，我还是没肯停功。":
            a.History.SkipLast(1).Any(h=>h.Type==Deed.TurnedAway)&&HasNature(a,"薄情")?"从前也推辞过，如今再听人求救，竟也能照常运功了。":
            "这番修行耽搁不得，只好回绝求救了。");
        Admit(a,patient,lifesaver?Offense.Forsaken:Offense.Abandoned,patient.Site);
        if(patient.Mind.Request==null)patient.Mind.Rescuer=0;
        Shape(a,Experience.Bond,HasNature(a,"无私")&&!HasNature(a,"重情")?"自私":"薄情",(lifesaver?"拒救恩人":"为修行拒救")+patient.Name,lifesaver?2:1,patient.Id);
    }

    // Only inspect the already selected local companion at the start of meditation.
    // Displacement interrupts real practice and bars the previous occupant for one month.
    bool ContestSeat(Actor a,MindFrame f){
        if(a.Rank>=4||f.Partner==0||a.Plan!=null||f.MayDecline||
            a.Mind.Interrupted||f.Available(Aid)||a.Xp<Need(a)*.82||a.Xp>=Need(a)||
            Get(f.Partner) is not {Act:Meditate} b||b.Site!=a.Site||b.Rank!=a.Rank||
            b.Plan!=null||b.Mind.Interrupted||b.Since>Tick-Month||b.Until<=Tick+Month||
            b.Teacher==a.Id||a.Teacher==b.Id||a.Affinity(b.Id)>=45||Owed(a,b.Id)!=null||
            !FreshDispute(b,a.Id,Offense.Displaced)||!FreshDispute(b,a.Id,Offense.Sabotaged))return false;
        // A site address alone does not put both meditators on the same ground.
        // Use current aura, and keep private lodgings and through routes out of disputes.
        if(!Free(a)||IsPossessed(a)||!CanMeet(a,b)||a.TalkWith!=0||b.TalkWith!=0||
            OnPassage(a)||OnPassage(b)||LodgingAt(a) is {Room:null}||IndoorAt(b) is {Room:null}||
            !CanMeditateHere(b)||Aura(a.Site)<1.15)return false;
        bool critical=b.Xp>=Need(b)*.9&&b.Xp<Need(b);
        var n=a.Temper;
        double drive=2+(a.Left(Tick)<=I("legacy")?5:0)-a.Affinity(b.Id)*.15;
        double pressure=(n.Drive+n.Authority+200-n.Fairness-n.Mercy)/4;
        if(drive<=0||!Chance(PersonalChance(Math.Min(30,drive),50,pressure)))return false;
        b.Mind.Interrupted=true;b.Until=Tick+1;
        Defer(b,Meditate,Inhibit.Displaced,Tick+Month);
        f.Motive="破境心切，强占"+b.Name+"的吐纳之地，迫其停功";
        FactOf(a,Deed.Contest,f.Motive,b.Id,personal:true);
        Resent(b,a,critical?Offense.Sabotaged:Offense.Displaced,Tick,b.Site,-1);
        Shape(a,Experience.Contest,"霸道","强占"+b.Name+"的修行地",other:b.Id);
        return true;
    }

    // A later pupil can take precedence for a specific art. An unqualified bystander
    // or someone who arrives after the decision cannot be passed over.
    int PreferenceGap(Actor master){
        // At neutral fairness it takes 24 points of extra affection to skip
        // a qualified senior. An impartial teacher may refuse to skip anyone.
        double fair=PersonalChance(50,50,master.Temper.Fairness);
        return (int)Math.Clamp(Math.Round(24*fair/(100-fair)),1,100);
    }
    int PreferredPupil(Actor master,Actor first,int law){
        if(master.Pupils.Count<2)return first.Id;
        int pick=first.Id,score=master.Affinity(first.Id)+PreferenceGap(master);
        foreach(int id in master.Pupils){
            if(id==first.Id||master.Affinity(id)<=score||Get(id) is not {} p||
                !Receptive(p,Learn)||CanPass(master,p)!=law)continue;
            score=master.Affinity(id);pick=id;
        }
        return pick;
    }
    Actor? EligibleSenior(Actor teacher,Actor pupil,int id,int art){
        var senior=Get(id);
        return senior!=null&&Receptive(senior,Learn)&&senior.Arts.Count<=pupil.Arts.Count&&
            CanPass(teacher,senior)==art?senior:null;
    }
    // A junior may ask first. Only a genuine request calls for a response
    // from the teacher. The elder has not actually been taught at this point.
    bool WaitForSenior(Actor teacher,Actor pupil,int art){
        if(teacher.Pupils.Count<2)return false;
        long finish=Tick+LessonLength(pupil,Laws[art]);
        if(teacher.End<=finish||pupil.End<=finish)return false;
        foreach(int id in teacher.Pupils){
            if(id==pupil.Id)break;
            if(EligibleSenior(teacher,pupil,id,art) is not {} senior||senior.End<=finish)continue;
            double preference=(teacher.Affinity(id)-teacher.Affinity(pupil.Id))*.016;
            if(!Chance(PersonalChance(Odds(28,preference),50,teacher.Temper.Fairness)))return false;
            string why="求授《"+Laws[art].Name+"》，师父念及"+senior.Name+"入门在先，请我稍候";
            pupil.Mind.Recent[0].Motive=why;
            WaitAfter(pupil,Learn,Inhibit.WaitingTurn,why);
            return true;
        }
        return false;
    }
    void LessonRivalry(Actor teacher,Actor pupil,int art,Actor deciding){
        if(teacher.Pupils.Count<2)return;
        foreach(int id in teacher.Pupils){
            if(id==pupil.Id)break;
            if(EligibleSenior(teacher,pupil,id,art) is not {} senior)continue;
            bool preference=deciding==teacher;
            if(preference&&teacher.Affinity(pupil.Id)<=teacher.Affinity(id)+PreferenceGap(teacher))continue;
            if(!preference&&(pupil.Affinity(id)>=45||pupil.Arts.Count==0&&teacher.Left(Tick)>I("legacy")&&
                pupil.Goal!=0))continue;
            var cause=preference?Offense.Favored:Offense.Preempted;
            if(!FreshDispute(senior,deciding.Id,cause))continue;
            string why=preference?"偏爱"+pupil.Name+"，越过"+senior.Name+"先授":"抢在"+senior.Name+"之前求授";
            string text=why+"《"+Laws[art].Name+"》";
            deciding.Mind.Recent[0].Motive=text;
            FactOf(deciding,Deed.Partiality,text,id,art,personal:true);
            if(preference){
                bool rank=pupil.Rank>senior.Rank&&!HasNature(teacher,"公正");
                Shape(teacher,Experience.Interest,rank?"势利":"偏私","越过"+senior.Name+"优先传法给"+(rank?"高境弟子":"")+pupil.Name,other:pupil.Id);
            }
            double hurt=32-Gratitude(senior,deciding.Id)+(teacher.Left(Tick)<=I("legacy")?25:0);
            if(Chance(PersonalChance(Math.Clamp(hurt,5,90),senior,Revenge)))Resent(senior,deciding,cause,Tick,teacher.Site,art);
            else React(senior,"这次先让同门受业，往后我还有机会。");
            break;
        }
    }
}
