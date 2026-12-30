namespace WenXian.Sim;

// An appraisal belongs to the person who bears the grudge. Preserve the actual
// (clamped) change, even if the two friends later reconcile or part ways.
public sealed record FriendReaction(int Friend,long Tick,int Type,int BeforeLike,int AfterLike,int BeforeTrust,int AfterTrust,
    int NatureWeight=0,double Forbearance=50) {
    [System.Text.Json.Serialization.JsonIgnore] public FriendStance Stance=>FriendStance.For(Type).Blend(Forbearance,NatureWeight);
}

public readonly record struct FriendStance(string Title,string Thought,int Like,int Trust,int Peace) {
    public string Tendency=>Peace>0?"更愿化解旧怨":Peace<0?"更想追究旧怨":"恩怨照旧";
    internal FriendStance Blend(double patience,int weight){
        if(weight==0)return this;
        // Same ranges as the sixteen judgements below. A historical judgement
        // continues to use the rule in force when the friend was discovered.
        int Mix(int value,double tendency)=>(int)Math.Round(World.Mix(value,tendency,weight));
        int like=Mix(Like,-12+.12*patience),trust=Mix(Trust,-15+.19*patience);
        int peace=Mix(Peace,-45+1.2*patience);
        if(Math.Sign(peace)==Math.Sign(Peace)&&weight<100)
            return this with{Like=like,Trust=trust,Peace=peace};
        return peace switch{
            >0=>new("愿听缘由","看在故友的份上，我愿听听另一方的说法。",like,trust,peace),
            <0=>new("难消芥蒂","故友与那人交好，我更得问个明白。",like,trust,peace),
            _=>new("另作分论","这层交情，且与旧怨分开再论。",like,trust,0)
        };
    }
    public static FriendStance For(int type)=>Lore.Types[type] switch{
        "INTJ"=>new("有所保留","再要谋事，有些话得留在心里。",-4,-10,-20),
        "INTP"=>new("暂缓定论","两人为何交好，我还得弄清楚。",0,-2,5),
        "ENTJ"=>new("心生不满","这件事，我定要当面问个清楚。",-10,-15,-30),
        "ENTP"=>new("兼听两方","若换个说法，当日的事又会如何？",0,-4,25),
        "INFJ"=>new("留有余地","或许旧事里，还有我没看见的苦衷。",0,0,45),
        "INFP"=>new("暗自失落","原以为这份委屈，至少有一个人懂。",-6,-3,15),
        "ENFJ"=>new("有意说和","有这层交情在，或许能坐下谈谈。",0,4,75),
        "ENFP"=>new("愿解心结","若能一同饮盏茶，兴许还有转圜。",0,2,55),
        "ISTJ"=>new("公私分明","旧账归旧账，交情归交情。",0,0,0),
        "ISFJ"=>new("顾念旧情","往日待我的好，我都记得。莫叫故友为难。",0,2,35),
        "ESTJ"=>new("渐生疏意","是非若都能搁下，往后如何托付？",-12,-12,-45),
        "ESFJ"=>new("珍惜情谊","若我肯退一步，故友便不必左右为难。",0,3,65),
        "ISTP"=>new("少些来往","各走各的路，少碰面便是。",-5,-5,0),
        "ISFP"=>new("心有芥蒂","我不想为难谁，只是再难像从前那般自在。",-3,-2,20),
        "ESTP"=>new("不愿退让","交情再深，该讨的说法我也要讨。",-8,-8,-35),
        "ESFP"=>new("盼人宽解","我也有一肚子苦水，找个时候说开吧。",-2,-3,30),
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
}

public sealed partial class World {
    // The interlocutor can speak about their own friendship. Deliberation alone
    // must never intersect other actors' contact lists.
    void TellFriendship(Actor a,Actor friend){
        if(a.Ties?.Cases is not {} cases||!InConversation(a,friend)||!CloseBond(a,friend))return;
        foreach(var d in cases){
            if(!d.Active||!d.PersonalFeud||d.Known>Tick||Get(d.Target) is not {} enemy||
               !CloseBond(friend,enemy)||!CloseBond(a,friend))continue;
            HearFriendship(a,enemy,d,friend);
        }
    }
    void HearFriendship(Actor a,Actor enemy,Dispute d,Actor friend){
        static bool AlreadyKnown(Dispute dispute,int id){
            var reactions=dispute.Reactions;
            if(reactions==null)return false;
            if(reactions.Count>=8){
                // Only historical reactions are immutable. Friendship, kinship
                // and grudges are always evaluated against the live world.
                var seen=dispute.ReactedFriends;
                if(seen==null||seen.Count!=reactions.Count){
                    seen=dispute.ReactedFriends=new(reactions.Count);
                    foreach(var r in reactions)seen.Add(r.Friend);
                }
                return seen.Contains(id);
            }
            foreach(var r in reactions)if(r.Friend==id)return true;
            return false;
        }
        int id=friend.Id,min=I("friendLike");
        if(AlreadyKnown(d,id))return;
        double patience=(2*a.Temper.Score(Work.Reconcile)+a.Temper.Loyalty)/3;
        var stance=FriendStance.For(a.Type).Blend(patience,NatureWeight);
        var tie=a.Links[id];
        int like=tie.Like,trust=tie.Trust;
        tie.Like=Math.Clamp(like+stance.Like,-100,100);
        tie.Trust=Math.Clamp(trust+stance.Trust,-100,100);
        (d.Reactions??=new()).Add(new(id,Tick,a.Type,like,tie.Like,trust,tie.Trust,NatureWeight,patience));
        d.ReactedFriends?.Add(id);
        string loss=tie.Like<min?$"，不再视{friend.Name}为挚友":"";
        FactOf(a,Deed.Counsel,$"听{friend.Name}当面说起与仇人{enemy.Name}的挚友情分，{stance.Title}{loss}",
            id,personal:true,tag:FactTag.FriendConflict,also:enemy.Id);
        Think(a,$"{friend.Name}竟与{enemy.Name}是挚友。{stance.Thought}");
        if(tie.Like<min&&like>tie.Like)Shape(a,Experience.Bond,"狭隘","因与仇家交好而疏远"+friend.Name,other:id);
    }
}
