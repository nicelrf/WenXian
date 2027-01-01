using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// The first five values are the existing save and history indices.
public enum Aspiration { Longevity, Travel, Friends, Teach, Home, FoundCourt=6, GuardCourt, Study, Craft, Trade, Duel }

[Flags]
internal enum CraftMastery : byte { Forge=1, Scribe=2, Medicine=4 }

public sealed record GoalExperience(Aspiration Aim,int Points,long Tick,string Reason);
public sealed partial class Actor {
    [JsonIgnore] public Aspiration Aim=>(Aspiration)Goal;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long GoalChangedAt;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte CraftMasteries;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<GoalExperience>? GoalExperiences;
}

public sealed partial class World {
    const int GoalPatienceYears=3, GoalMargin=15, MaxGoalEvidence=32;
    const int CraftMasterySkill=80;
    const CraftMastery AllCraftMasteries=CraftMastery.Forge|CraftMastery.Scribe|CraftMastery.Medicine;

    static readonly (Work Method,int Prior)[] GoalMethods=[
        (Retreat,36),(Wander,16),(Talk,16),(Teach,9),(Work.Return,23),
        (Rest,0),(Summon,6),(Keep,6),(Learn,8),(Explore,7),(Talk,7),(Revenge,6)
    ];

    double GoalPreference(Actor p,Aspiration aim){
        var n=BehaviorNature(p);
        double disposition=aim switch{
            Aspiration.Longevity=>(n.Drive+n.Score(Meditate))*.5,
            Aspiration.Travel=>n.Score(Wander),
            Aspiration.Friends=>n.Score(Talk),
            Aspiration.Teach=>n.Score(Teach),
            Aspiration.Home=>n.Family,
            Aspiration.FoundCourt=>(2*n.Drive+n.Authority+n.Independence)/4,
            Aspiration.GuardCourt=>(2*n.Loyalty+n.Discipline+n.Giving)/4,
            Aspiration.Study=>(2*n.Curiosity+n.Discipline+n.Score(Learn))/4,
            Aspiration.Craft=>(2*n.Discipline+n.Curiosity+n.Prudence)/4,
            Aspiration.Trade=>(n.Drive+n.Prudence+n.Social+100-n.Giving)/4,
            Aspiration.Duel=>(2*n.Courage+n.Drive+n.Discipline)/4,
            _=>50
        };
        var method=GoalMethods[(int)aim].Method;
        return BlendNature(Method(method,p.Values[Axis(method)]),disposition);
    }

    int FirstGoal(Actor p,int draw){
        Span<double> weights=stackalloc double[GoalMethods.Length];
        double total=0;
        foreach(var aim in AspirationChoices){
            int i=(int)aim;
            weights[i]=GoalMethods[i].Prior*Math.Exp((GoalPreference(p,aim)-50)*.078);
            total+=weights[i];
        }
        double roll=draw*total/1000000d;
        foreach(var aim in AspirationChoices)
            if((roll-=weights[(int)aim])<0)return (int)aim;
        return (int)AspirationChoices[^1];
    }

    int GoalEvidence(GoalExperience e)=>Math.Max(0,e.Points-(int)Math.Min(MaxGoalEvidence,(Tick-e.Tick)/Year));

    void EncourageGoal(Actor p,Aspiration aim,string reason,int points){
        if(p.Child||p.Aim==aim||IsPossessed(p)||p.End<=Tick)return;
        var notes=p.GoalExperiences??=[];
        int i=notes.FindIndex(e=>e.Aim==aim);
        if(i>=0){
            var past=notes[i];
            // Routine work is evidence of a pursuit only when it spans years.
            if(points<12&&Tick-past.Tick<Year)return;
            notes[i]=new(aim,Math.Min(MaxGoalEvidence,GoalEvidence(past)+points),Tick,reason);
        }else notes.Add(new(aim,points,Tick,reason));
        ReconsiderGoal(p);
    }

    bool NewCraftMastery(Actor p,CraftMastery craft,int skill)=>
        skill>=CraftMasterySkill&&(p.CraftMasteries&(byte)craft)==0&&!IsPossessed(p);
    void RecognizeCraftMastery(Actor p,CraftMastery craft,int skill){
        byte mark=(byte)craft;
        if(!NewCraftMastery(p,craft,skill))return;
        p.CraftMasteries|=mark;
        string reason=craft switch{
            CraftMastery.Forge=>"炼器技艺大成，亲手炼成一件器物",
            CraftMastery.Scribe=>"制符技艺大成，亲手制成一批符箓",
            CraftMastery.Medicine=>"炼丹技艺大成，亲手炼成一炉丹药",
            _=>throw new ArgumentOutOfRangeException(nameof(craft))
        };
        EncourageGoal(p,Aspiration.Craft,reason,18);
    }

    void GoalFromFact(Actor p,Deed type,FactTag tag){
        switch(type){
            case Deed.Ally when tag!=FactTag.ChildhoodFriend:
                EncourageGoal(p,Aspiration.Friends,"萍水相逢而得知己",9);break;
            case Deed.Cross:
                EncourageGoal(p,Aspiration.Travel,"越界游历，愿再访远方",8);break;
            case Deed.Pass when tag==FactTag.Lesson:
                EncourageGoal(p,Aspiration.Teach,"多年为后辈传法",7);break;
            case Deed.Succession:
                EncourageGoal(p,Aspiration.GuardCourt,"承门人相托接掌宗门",18);break;
            case Deed.Win:
                EncourageGoal(p,Aspiration.Longevity,"破境之后，更愿精进求长生",12);break;
            case Deed.Marriage:
                EncourageGoal(p,Aspiration.Home,"已与道侣结缘，愿安顿家业",12);break;
            case Deed.Create:
                EncourageGoal(p,Aspiration.Study,"自悟功法，深感术理无穷",13);break;
            case Deed.Learn when tag==FactTag.Lesson:
                EncourageGoal(p,Aspiration.Study,"数次研习师门功法",7);break;
            case Deed.Spar:
                EncourageGoal(p,Aspiration.Duel,"屡与同道切磋印证",7);break;
        }
    }

    void ReconsiderGoal(Actor p,string? change=null){
        if(p.Child||p.Devil||IsPossessed(p)||p.End<=Tick||
            Tick-Math.Max(p.Start,p.GoalChangedAt)<GoalPatienceYears*Year)return;
        var evidence=p.GoalExperiences;
        if(evidence==null&&change==null)return;
        // One note per aim. Compact expired evidence in the original order,
        // then score only eligible choices, preserving the usual tie order.
        Span<int> notes=stackalloc int[GoalMethods.Length];
        notes.Clear();
        bool eligible=change!=null;
        if(evidence!=null){
            int count=0;
            for(int i=0;i<evidence.Count;i++){
                var note=evidence[i];
                int strength=GoalEvidence(note);
                if(strength==0)continue;
                if(count!=i)evidence[count]=note;
                notes[(int)note.Aim]=++count;
                if(strength>=12&&note.Aim!=p.Aim)eligible=true;
            }
            if(count<evidence.Count)evidence.RemoveRange(count,evidence.Count-count);
            if(count==0)p.GoalExperiences=null;
        }
        if(!eligible)return;
        var best=p.Aim;
        double high=GoalPreference(p,best)+GoalMargin;
        string? reason=null;
        foreach(var aim in AspirationChoices){
            if(aim==p.Aim)continue;
            int index=notes[(int)aim];
            var note=index==0?null:evidence![index-1];
            int strength=note==null?0:GoalEvidence(note);
            if((change==null||aim==Aspiration.Craft)&&strength<12)continue;
            double score=GoalPreference(p,aim)+strength;
            if(score<=high)continue;
            high=score;best=aim;
            reason=note?.Reason??change;
        }
        if(reason!=null)Vow(p,(int)best,reason);
    }

    // Refresh pending evidence from the old rules without rewriting a person's vows.
    internal void RestoreAspirations(Actor p){
        if(p.Goal==RetiredAspiration){
            var suspended=Control is {} c&&c.Id==p.Id&&c.Goal==p.Goal&&c.Intent==p.Intent?c:null;
            p.Goal=(int)Aspiration.Friends;
            p.Intent="旧愿已放下，愿多访故友";
            if(suspended!=null){
                suspended.Goal=p.Goal;
                suspended.Intent=p.Intent;
            }
        }
        if(p.GoalExperiences is {} notes&&
            notes.RemoveAll(e=>e!=null&&((int)e.Aim==RetiredAspiration||
                e.Aim==Aspiration.Craft&&e.Reason is "经年在百工炉台磨练" or "多年守炉炼药"))>0&&notes.Count==0)
            p.GoalExperiences=null;
    }

    internal static bool ValidGoalHistory(Actor p,long now){
        if(p.GoalChangedAt<0||p.GoalChangedAt>now||(p.CraftMasteries&~(byte)AllCraftMasteries)!=0)return false;
        if(p.GoalExperiences is not {} notes)return true;
        if(notes.Count>AspirationChoices.Length)return false;
        int seen=0;
        foreach(var e in notes){
            if(e==null||!ValidAspiration((int)e.Aim)||e.Points is <1 or >MaxGoalEvidence||
                e.Tick<0||e.Tick>now||string.IsNullOrWhiteSpace(e.Reason))return false;
            int bit=1<<(int)e.Aim;
            if((seen&bit)!=0)return false;
            seen|=bit;
        }
        return true;
    }
}
