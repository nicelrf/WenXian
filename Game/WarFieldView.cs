using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    static readonly Color warPaper=new("0c2726dd"),warShade=new("092321ca");
    int WarActorUnder(V pos){
        foreach(var (id,at) in roofPins)if(pos.DistanceSquaredTo(at)<=100)return id;
        return ActorAt(pos);
    }

    // Only an explicit order on a combatant should override normal map navigation.
    bool WarOrderAt(V cursor){
        if(view!=Page.Game||Arena||GuidingDodge||placing||compassOpen||!OverMap||cursor.Y is <=85 or >=820||
            world.Get(selected) is not {Encounter:{Unit:{Out:false},Live:not null} fight} p)return false;
        for(int i=terrainHitCount;i<hits.Count;i++)if(hits[i].r.HasPoint(cursor))return false;
        int id=WarActorUnder(cursor);
        if(id==0||world.Campaigns.Find(w=>w.Id==fight.CampaignId) is not {} c||!c.Contains(id))return false;
        bool clear=id==p.Id;
        if(!clear&&InThisWar(c,id) is not {Unit:{Out:false},Live:not null}){
            Notice("这位修士尚未接战或已经撤出");
            return true;
        }
        if(!clear&&InThisWar(c,id)?.Site!=fight.Site){
            Notice("两人相距太远，尚未在同一处交锋");
            return true;
        }
        bool aid=c.SideA.Contains(id)==c.SideA.Contains(p.Id);
        if(!world.OrderWar(p,clear?0:id))Notice("当前无法变更指令");
        else Notice(clear?"已恢复自主交锋":aid?"已下令支援 "+world.Who(id):"已下令转火 "+world.Who(id)+"，已发招式仍往原处");
        return true;
    }

    string MarchState(Campaign c,int id){
        if(world.Get(id) is not {} p)return "已故";
        bool first=c.SideA.Contains(id);
        if(Chasing(c,id) is {} d)return d.Stage(id);
        if(Withdrawing(p))return "撤离";
        if(first&&c.Hold>0&&Occupier(c)==id)return "夺占";
        var alarm=first?c.AlarmA:c.AlarmB;
        if(alarm.Relief.Contains(id))return p.Moving?"驰援":first?"接应":"护山";
        if(p.Moving)return p.Why switch{
            _ when p.Why.StartsWith("绕行戒备",StringComparison.Ordinal)=>"巡防",
            "出门截击来敌"=>"截击","沿侧翼包抄据点"=>"包抄","侧击，支援同门"=>"支援",
            _=>first?c.Vanguard.ContainsKey(id)?"推进":"进军":"驰援"
        };
        return first?"抵近":"防守";
    }
}
