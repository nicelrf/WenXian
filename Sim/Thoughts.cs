using static WenXian.Sim.Lore;
using V = WenXian.Sim.VoiceTopic;

namespace WenXian.Sim;

internal static partial class VoiceBook {
    // Shared endings for the new pursuits. The opening still follows the actual event and personality.
    internal static readonly string[] NewGoalEndings=[
        "总想亲手立一座山门。","师门交到我手里，总得护好。","世间术理，还想再求证几分。",
        "且把这一门手艺磨细。","日后要把这门生意做稳。","还想在交手中印证所学。"
    ];
    public static string Line(V topic,int heart,int goal,string detail="",string? ending=null){
        int row=(int)topic-1;
        string lead=Starts[row].Lines[heart];
        var endings=Ends[row/3];
        return lead.Replace("@",detail)+(ending??(goal<endings.Length?endings[goal]:NewGoalEndings[goal-(int)Aspiration.FoundCourt]));
    }
}

public sealed partial class World {
    string VoiceLine(Actor p,V topic,string detail,int other=0){
        string? ending=NaturalEnding(p,topic);
        return RememberedLine(p,topic,detail,other,ending)??VoiceBook.Line(topic,p.Type,p.Goal,detail,ending);
    }
    // A real outcome can supersede an earlier plan at the very same tick.
    // Biographical facts are recorded at their source via FactOf, never here.
    void React(Actor p,string text,ThoughtKind kind=ThoughtKind.Event,V topic=V.None){
        if(IsPossessed(p))return;
        p.Voice=new(Tick,text,kind,topic);
        if(kind==ThoughtKind.TurningPoint)p.QuietAfter=Tick+2*Year;
        if(kind==ThoughtKind.Daily)p.DailyAfter=Tick+5*Year;
    }
    void React(Actor p,V topic,string detail="",int other=0)=>React(p,VoiceLine(p,topic,detail,other),ThoughtKind.Event,topic);
    void TurningPoint(Actor p,V topic,string detail="",int other=0)=>React(p,VoiceLine(p,topic,detail,other),ThoughtKind.TurningPoint,topic);
    bool Recent(Actor p,V topic,string detail)=>p.Voice is {} v&&
        (v.Kind==ThoughtKind.TurningPoint&&v.Tick==Tick||
         Tick-v.Tick<3*Year&&v.Topic==topic&&(topic!=V.None||v.Text==detail));
    void Think(Actor p,string text){
        if(!Recent(p,V.None,text))React(p,text);
    }
    void Think(Actor p,V topic,string detail="",int other=0){
        if(other!=0&&p.Voice is {Kind:ThoughtKind.TurningPoint} v&&v.Tick==Tick)return;
        if(other!=0||!Recent(p,topic,detail))React(p,topic,detail,other);
    }

    readonly record struct Idea(V Topic,string Detail="",int Other=0);
    void Passing(Actor p,string daily){
        if(Tick<p.QuietAfter||p.Voice is {} last&&Tick-last.Tick<Year)return;
        bool allowDaily=Tick>=p.DailyAfter;
        if(!p.Child){
            uint variation=IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Year)+4096));
            var thought=PressingConcern(p);
            if(thought is {} urgent&&Recent(p,urgent.Topic,urgent.Detail))return;
            if(thought==null&&(!allowDaily||variation%6!=0))thought=Reflect(p,variation/6);
            if(thought is {} idea){
                React(p,idea.Topic==V.None?idea.Detail:VoiceLine(p,idea.Topic,idea.Detail,idea.Other),ThoughtKind.Reflection,idea.Topic);
                return;
            }
        }
        if(allowDaily)React(p,daily,ThoughtKind.Daily);
    }
    Idea? PressingConcern(Actor p){
        if(p.Devil)return new(V.Haunted);
        if(p.DarkPath)return new(V.Lucid);
        if(p.GriefUntil>Tick&&p.Teacher!=0)return new(V.Grief);
        if(p.Ties?.Cases is {} cases)foreach(var d in cases){
            if(!d.Active||d.Known>Tick||d.Master!=0&&!p.KnowsDeath(d.Master))continue;
            if(d.Proof is {} proof)return proof.Role==LostBond.Master?new(V.Blood,Who(d.Target),d.Target):new(V.None,BloodThought(p,d));
            if(d.Master!=0)return new(V.None,$"师父临终托付的事，还得找{Who(d.Target)}问个明白。");
            if(d.Severity>=3)return new(V.Resent,Who(d.Target),d.Target);
        }
        if(p.Left(Tick)<=I("legacy")){
            foreach(int id in p.Arts)if(AwaitingPupil(p,id))return new(V.Legacy,Laws[id].Name);
            return new(V.Late);
        }
        if(p.InjuryUntil>Tick)return new(V.OldWound);
        if(p.Stress>70)return new(V.Strain);
        if(p.Retry>Tick&&PastOf(p).Failures>0)
            return new(V.Retry);
        return null;
    }
    Idea? Reflect(Actor p,uint variation){
        int first=FirstReflection(p,variation);
        for(int i=0;i<4;i++){
            Idea? idea=((first+i)%4) switch{
                0=>ThinkOfSomeone(p,variation),
                1=>CultivationWish(p),
                2=>HomeWish(p),
                _=>PersonalWish(p)
            };
            if(idea is {} t&&!Recent(p,t.Topic,t.Detail))return t;
        }
        return null;
    }
    Idea? ThinkOfSomeone(Actor p,uint variation=0){
        if(variation%3==1&&PastOf(p).LastGrief is >0 and var id){
            return id==p.Teacher?new(V.Grief):new(V.Remember,Who(id),id);
        }
        if(p.Wards is {Count:>0} children)return new(V.None,$"等{children[0].Name}长大，会愿意走我这条路么？");
        if(p.Family?.Mate>0&&!p.KnowsDeath(p.Family.Mate))return new(V.Companion,Who(p.Family.Mate),p.Family.Mate);
        if(p.KnowsPerson(p.Friend)&&!p.KnowsDeath(p.Friend)&&!Shuns(p,p.Friend)){
            if(Owed(p,p.Friend)!=null)return new(V.Owe,Who(p.Friend),p.Friend);
            if(p.Friend==p.Teacher)return new(V.Teacher);
            if(p.Pupils.Contains(p.Friend))return new(V.None,$"下次指点{Who(p.Friend)}，得留些余地让徒儿自己悟。");
            return new(V.Friend,Who(p.Friend),p.Friend);
        }
        if(p.Teacher>0&&!p.KnowsDeath(p.Teacher)&&!Shuns(p,p.Teacher))return new(V.Teacher);
        if(p.Teacher==0)return new(V.Alone);
        if(p.Friend==0)return new(V.Confidant);
        return null;
    }
    Idea? CultivationWish(Actor p){
        if(p.Rank==3&&p.Roots!=31)return new(V.Roots,RootText(31^p.Roots));
        if(p.Rank<4&&p.Xp>=Need(p)*.9)return new(V.Near,Ranks[p.Rank+1]);
        if(p.Rank==0&&!p.Refining){
            int missing=MissingPills(p);
            if(missing==0)return new(V.PillReady);
            if(p.Shop.MissedPractice>0&&PillOffer.Available(missing)&&PillBill(p)>p.Available)
                return new(V.None,p.Shop.Job==Vocation.Forge?"炼器能攒下丹钱，可耽搁的修行，多少灵石也买不回来。":
                    $"买齐筑基丹还差{CN(PillBill(p)-p.Available)}枚灵石。还得拿多少修行的日子去换？");
            return new(V.NeedPill,CN(missing));
        }
        if(p.Arts.Count>0){
            string name=Laws[p.Arts[0]].Name;
            if(p.Pupils.Count>0&&p.Voice?.Topic!=V.TeachWish)return new(V.TeachWish,name);
            return new(V.Method,name);
        }
        return p.Rank<4?new(V.RankWish,Ranks[p.Rank+1]):null;
    }
    Idea? HomeWish(Actor p){
        if(p.Cave>=0)return new(V.Home);
        if(MemberOf(p) is {} s)return new(V.Member,s.Name);
        if(Wild&&!p.Settled)return new(V.Unsettled);
        if(p.Site!=p.Birthplace)return new(V.Homeland);
        if(p.Trips>0)return new(V.WanderWish);
        return null;
    }
    Idea? PersonalWish(Actor p)=>p.Goal switch{
        0 when p.Rank<4=>new(V.RankWish,Ranks[p.Rank+1]),
        1=>new(V.WanderWish),
        2=>new(V.Confidant),
        3 when p.Arts.Count>0=>new(V.TeachWish,Laws[p.Arts[0]].Name),
        4=>new(V.Homeland),
        _ when p.Aim>=Aspiration.FoundCourt=>new(V.None,VoiceBook.NewGoalEndings[p.Goal-(int)Aspiration.FoundCourt]),
        _=>null
    };
}
