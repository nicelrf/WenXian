using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public enum Terms : byte { Unspecified, Together, Separate }
public sealed record Secret(int Peer,int Art,long Tick,int Site,Terms Terms);
readonly record struct Division(Actor Peer,Law Art,Terms Terms,bool Guide);

public sealed partial class World {
    public static string Agreement(Terms terms)=>terms switch{
        Terms.Together=>"约好共享",Terms.Separate=>"各凭本事",_=>"未议归属"
    };
    Terms Offer(Actor a,Actor b){
        // The first invitation fixes the terms, before anyone learns who succeeds.
        double trust=(a.Links.GetValueOrDefault(b.Id)?.Trust??0)*.28;
        double offer=25+trust-Doubt(a,b.Id)+(a.Teacher==b.Id||b.Teacher==a.Id?18:0);
        offer=PersonalChance(offer,50+(a.Values[2]-50)*.08,a.Temper.Score(Share));
        int draw=Pick(100);
        return draw<offer?Terms.Together:draw>70+offer*.16?Terms.Separate:Terms.Unspecified;
    }
    static bool Competing(Actor a,Actor b)=>a.Rank==b.Rank&&a.Goal==b.Goal&&a.Goal is 0 or 3;
    static void WeighDivisionStyle(Actor a,Division d,ReadOnlySpan<int> axes,MindFrame f){
        // The style of deliberation determines how much to rely on a trusted
        // partner, an agreed plan or a real conflict. Neither Te nor Fe is a
        // standing moral preference for keeping or sharing a book.
        var tie=a.Links[d.Peer.Id];
        double history=Math.Clamp((tie.Trust+tie.Like-100)/100d,-1,1);
        double plan=d.Terms==Terms.Together?1:d.Terms==Terms.Separate?-1:0;
        double caution=Competing(a,d.Peer)||tie.Trust<0?1:0;
        int style=(int)Math.Round(history*(axes[7]+axes[6])*.04+plan*(axes[2]+axes[5])*.05-caution*(axes[4]+axes[5])*.035);
        f.Personality[(int)Share]=(byte)(50+style);
        f.Personality[(int)Hoard]=(byte)(50-style);
    }
    void Stakes(Actor a,MindFrame f,Division? prize){
        Put(f,Share,0,Inhibit.NoPrize);Put(f,Hoard,0,Inhibit.NoPrize);
        Put(f,Revenge,0,Inhibit.NoDispute);Put(f,Reconcile,0,Inhibit.NoDispute);
        if(prize is {} d){
            var peer=d.Peer;var law=d.Art;
            var bond=a.Links[peer.Id];
            bool need=a.Rank<4&&(a.Left(Tick)<=I("legacy")||a.Xp>=Need(a)*.8);
            bool rival=Competing(a,peer);
            bool rare=law.Lineage.Count(t=>t.Kind!=Succession.Lost)<=2;
            double resentment=0;
            if(a.Ties?.Cases is {} matters)foreach(var x in matters)
                if(x.Master==0&&x.Target==peer.Id&&x.Active)resentment+=12*x.Severity;
            // Claim() always gives the finder the whole text. Only the cost of
            // granting a competitor or a hostile peer access differs.
            bool hostile=resentment>0||bond.Trust<0||bond.Like<0;
            double exposure=rival||hostile?ExposureToArt(peer,law)*(hostile?1.6:.55):0;
            double gain=54+(rare?10:2)+resentment+exposure+(rival?18:0)+(rival&&need?28:0)+Doubt(a,peer.Id)+
                (d.Terms==Terms.Separate?58:0);
            double care=32+bond.Like*.14+bond.Trust*.20+Gratitude(a,peer.Id,out var kindness)+
                (d.Guide?18:12)+(d.Terms==Terms.Together?45:0)+(peer.Teacher==a.Id?28:0);
            Put(f,Share,care);Put(f,Hoard,gain);
            f.Stakes=Agreement(d.Terms)+"。"+peer.Name+(d.Guide?"引路":"助悟")+
                (kindness is {} owed?"，曾有"+owed.Title:bond.Trust>=65?"，素来可信":peer.Teacher==a.Id?"，是我弟子":a.Teacher==peer.Id?"，是我师父":a.Friend==peer.Id?"，是我故友":"，信任尚浅")+
                "。"+(rival&&need?"破境或寿限在即，":"")+(rival?"同境同道争先，":"")+(hostile?"须防资敌。":rare?"孤本可共习。":"彼此皆可习得。");
        }else if(a.Ties is {} ties)WeighDispute(a,f,ties);
    }
    double ExposureToArt(Actor peer,Law law){
        if(!law.HasFixedGain)return Math.Max(0,law.Power-100*Bonus(peer,law.Kind));
        double basis=AttributeValue(stageStats[peer.Rank,Stage(peer)-1],law.Attribute);
        Span<Contribution> rows=stackalloc Contribution[3];
        double gain=Math.Max(0,law.FixedGain-Contributions(peer,law.Attribute,rows));
        return basis>0?Math.Min(100,100*gain/basis):0;
    }
    void Divide(Actor lead,Actor peer,Law law,Terms terms,bool guide){
        var f=IsPossessed(lead)?new MindFrame{Guided=true,Choice=Control!.KeepRelic?Hoard:Share}:lead.Mind.Begin();
        if(!IsPossessed(lead)){
            Observe(lead,f,new Division(peer,law,terms,guide));
            f.Guided=lead.Mind.Guided=false;
            f.Choice=Choose(f);
        }
        if(f.Choice==Rest){
            // Neither action was available. Leave the inscription in situ.
            f.Reason=lead.Why="未议定归属，古卷仍留原地";
            FactOf(lead,Deed.Division,f.Reason,peer.Id,law.Id);
            React(peer,"此番未议定，改日再来看这卷古法。");return;
        }
        Claim(lead,law);
        Reward(lead,f.Choice);
        string title="《"+law.Name+"》";
        if(f.Choice==Share){
            // Either reader may finish first. Both inherit from the original inscription.
            if(law.TimedStudy)ReceiveArt(peer,law,Succession.Shared,law.Lineage[^1].Person,partner:lead.Id);
            else Study(peer,law,Succession.Shared,lead.Id);
            f.Reason="与"+peer.Name+"分享"+title;
            FactOf(lead,Deed.Pass,f.Reason,peer.Id,law.Id);
            FactOf(peer,Deed.Relic,"蒙"+lead.Name+"分享"+title,lead.Id,law.Id,true);
            if(!Repay(lead,peer,"分享遗法",3))Owe(peer,lead,Grace.SharedLaw,law.Id);
            if(guide)React(lead,"若无此人引路，我哪有今日所得。");else React(lead,VoiceTopic.Share,other:peer.Id);
            React(peer,"多亏"+lead.Name+"愿与我分享遗法，这份情我记下了。");
            bool honored=terms==Terms.Together&&HasNature(lead,"寡信");
            Shape(lead,honored?Experience.Conviction:Experience.Interest,honored?"守信":"慷慨",
                (honored?"照约与":"与")+peer.Name+"分享遗法",other:peer.Id);
        }else{
            double risk=(terms==Terms.Together?48:23);
            bool hide=!IsPossessed(lead)&&terms!=Terms.Separate&&Chance(PersonalChance(Math.Clamp(risk,5,90),
                50+(lead.Values[4]-50)*.08,100-(lead.Temper.Honesty*.8+lead.Temper.Candor*.2)));
            f.Reason=(hide?"瞒着"+peer.Name+"私藏":terms==Terms.Separate?"依约独得":"拒分给"+peer.Name+"，独留")+title;
            if(hide){
                var secrets=(lead.Ties??=new()).Secrets??=new(3);
                secrets.Add(new(peer.Id,law.Id,Tick,lead.Site,terms));
                FactOf(peer,Deed.Lost,lead.Name+"称未参透古卷，空手而归",lead.Id,law.Id,personal:true);
                React(peer,"他说未悟出心法，看来只能改日再试了。");
            }else if(terms==Terms.Separate){
                FactOf(peer,Deed.Lost,"原约各凭本事，"+lead.Name+"独得"+title,lead.Id,law.Id);
                React(peer,"早已有言在先，此番我技不如人。");
            }else{
                Resent(peer,lead,terms==Terms.Together?Offense.Breach:Offense.Refused,Tick,peer.Site,law.Id);
            }
            React(lead,VoiceTopic.Hoard,other:peer.Id);
            if(terms!=Terms.Separate){
                bool lied=hide&&terms==Terms.Together&&!HasNature(lead,"慷慨")&&
                    (HasNature(lead,"真诚")||HasNature(lead,"坦荡")||HasNature(lead,"质朴"));
                Shape(lead,lied?Experience.Conviction:Experience.Interest,lied?"虚伪":"吝啬",hide?"瞒着"+peer.Name+"独占遗法":"拒分遗法给"+peer.Name,hide?2:1,peer.Id);
            }
        }
        FactOf(lead,Deed.Division,Agreement(terms)+"，"+f.Reason,peer.Id,law.Id,personal:true);
        Set(lead,f.Choice,Month,f.Reason);
        if(f.Choice==Share)ShowMoment(Gesture.Scroll,lead,peer);
    }
    void Demonstrate(Actor a){
        var secrets=a.Ties!.Secrets!;
        for(int i=secrets.Count-1;i>=0;i--){
            var s=secrets[i];
            if(Get(s.Peer) is not {} witness){secrets.RemoveAt(i);continue;}
            // An actual witness at the same settlement sees the old seal during practice.
            if(!witness.Moving&&witness.Site==a.Site&&Free(witness)&&Chance(45))
                Reveal(a,witness,"亲见行功，认出旧卷印记",s.Art);
        }
    }
    void Reveal(Actor owner,Actor witness,string proof,int art=-1){
        if(owner.Ties?.Secrets is not {} secrets)return;
        for(int i=secrets.Count-1;i>=0;i--){
            var s=secrets[i];
            if(s.Peer!=witness.Id||s.Tick>=Tick||art>=0&&art!=s.Art||!owner.Arts.Contains(s.Art))continue;
            secrets.RemoveAt(i);
            FactOf(witness,Deed.Exposed,proof+"，方知"+owner.Name+"当年谎称未悟",owner.Id,s.Art,personal:true);
            FactOf(owner,Deed.Exposed,"昔日私藏《"+Laws[s.Art].Name+"》被"+witness.Name+"识破",witness.Id,s.Art,personal:true);
            Resent(witness,owner,Offense.Deceit,s.Tick,s.Site,s.Art);
            React(owner,"当日藏下的古卷，今日终究露了痕迹。");
        }
    }
}
