using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed record Conversation(int Site,long Tick);
public enum ReportKind : byte { Warning, Witness, LastWish, Raid }
public sealed record PersonReport(int Source,long Tick,ReportKind Kind,long CautionUntil);

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<int,PersonReport>? Heard;
    public bool KnowsPerson(int id)=>Links.TryGetValue(id,out var bond)&&bond.Talked!=null;
    public bool HasContacts(int count){
        foreach(var bond in Links.Values)if(bond.Talked!=null&&--count<=0)return true;
        return false;
    }
}

public sealed partial class World {
    // No detection roll in the inspector or in a preview.
    bool CanRecognize(Actor a,Actor b)=>a.KnowsPerson(b.Id)&&
        (Within(a,b,1)||Within(a,b,Sense(a))&&(!b.Hidden||a.Pierced.GetValueOrDefault(b.Id)));
    bool CanJudgeRank(Actor a,Actor b)=>Within(a,b,Sense(a))&&(!b.Hidden||a.Pierced.GetValueOrDefault(b.Id));
    bool InConversation(Actor a,Actor b)=>a!=b&&Together(a,b)&&!a.InRealm&&!b.InRealm&&
        (!Wild||SameRoomOrNearby(a,b));
    bool SameRoomOrNearby(Actor a,Actor b){
        var left=IndoorAt(a);var right=IndoorAt(b);
        if(left==null&&right==null){
            var p=MotionAt(a);var q=MotionAt(b);
            return FaceToFace(a,p,q);
        }
        return left is {} l&&right is {} r&&l.Site==r.Site&&l.Room==r.Room;
    }
    // Only called at the actual exchange of words. A greeting animation, a rescue,
    // a sighting, a register or an invitation cannot establish a conversation.
    bool Converse(Actor a,Actor b){
        if(!InConversation(a,b))return false;
        var left=Link(a,b);var right=Link(b,a);
        if(left.Talked is {} old&&old.Tick==Tick&&old.Site==a.Site&&right.Talked==old)return true;
        left.Talked=right.Talked=new(a.Site,Tick);
        static void Introduced(Actor p,int id,Bond bond){
            if(p.Heard is not {} heard||!heard.Remove(id,out var report))return;
            bond.WarnedUntil=Math.Max(bond.WarnedUntil,report.CautionUntil);
            if(p.Heard.Count==0)p.Heard=null;
        }
        Introduced(a,b.Id,left);Introduced(b,a.Id,right);
        return true;
    }
    void HearOf(Actor listener,int subject,int source,ReportKind kind,long caution=0){
        if(!listener.KnowsPerson(source)||subject==listener.Id||source==listener.Id||source==subject)return;
        if(listener.KnowsPerson(subject)){
            var b=listener.Links[subject];b.WarnedUntil=Math.Max(b.WarnedUntil,caution);return;
        }
        var heard=listener.Heard??=[];
        heard[subject]=new(source,Tick,kind,Math.Max(caution,heard.GetValueOrDefault(subject)?.CautionUntil??0));
    }
    void CheckReports(Actor p){
        foreach(var (id,bond) in p.Links){
            if(bond?.Talked is not {} t)continue;
            if(!ValidSite(t.Site)||t.Tick<Math.Max(0,p.Start)||t.Tick>Tick||!KnownId(id)||id==p.Id||
               Get(id) is {} q&&q.Links.GetValueOrDefault(p.Id)?.Talked!=t)
                throw new InvalidDataException("相识缺少双方当面交谈的记录");
        }
        if(p.DeathSources!=null)foreach(var (id,source) in p.DeathSources)
            if(!Past.ContainsKey(id)||!KnownId(source)||source==id||source!=p.Id&&!p.KnowsPerson(source))
                throw new InvalidDataException("死讯缺少来源");
        if(p.Heard!=null)foreach(var (id,h) in p.Heard)
            if(h==null||p.KnowsPerson(id)||id==p.Id||!KnownId(id)||h.Source==p.Id||h.Source==id||
                !KnownId(h.Source)||!p.KnowsPerson(h.Source)||!Enum.IsDefined(h.Kind)||h.Tick<0||h.Tick>Tick||h.CautionUntil<0)
                throw new InvalidDataException("人物传闻缺少来源");
    }
    // The sender can ask a known person for a meeting. No departing for the
    // recipient's hidden coordinates without a reply or an actual sighting.
    int VisitSite(Actor a,Actor b)=>!a.KnowsPerson(b.Id)?-1:CanRecognize(a,b)?b.Site:a.Links[b.Id].Talked!.Site;
    static bool AwaitingPupil(Actor p,int art)=>PastOf(p).Taught?.Contains(art)!=true;
    bool SensesRuin(Actor p,int site){
        if(!ValidSite(site)||OnMap(p)!=Area[site]||p.InRealm)return false;
        int cell=ActualCell(p),r=Sense(p);
        return cell>=0&&Maps[Area[site]].DistanceSquared(cell,Cell(site))<=r*r;
    }
}
