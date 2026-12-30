namespace WenXian.Sim;

public enum CaveOrder { Build, Take, Upgrade, Give, Donate, Abandon, NameHeir, ClearHeir }

public sealed partial class World {
    public string ControlCave(CaveOrder order,Actor? recipient=null){
        if(Get(PossessedId) is not {Child:false} p)return "须先附身成年修士";
        if(ControlBlock() is {Length:>0} busy)return busy;
        if(!OpenShop(p)||!Free(p)||p.Plan!=null||p.TalkWith!=0)return "须停步并得闲";
        if(order==CaveOrder.Build)return ControlLivelihood("筑洞府");
        if(order==CaveOrder.Take)
            return TakeCave(p)?"":"须已筑基、名下无府，并站在无主洞府处";
        if(!Caves.TryGetValue(p.Cave,out var cave)||cave.Owner!=p.Id)return "本人尚无私人洞府";
        switch(order){
            case CaveOrder.Upgrade:
                return Upgrade(p)?"":p.Site!=cave.Site?"须先回到自己的洞府":
                    cave.Level>=4?"已是四级洞府":"须备足灵石，并让出扩建地基";
            case CaveOrder.Give:
            case CaveOrder.NameHeir:
                if(recipient==null||recipient==p||Get(recipient.Id)!=recipient||recipient.End<=Tick)
                    return "请选一位在世修士";
                if(!KnownGuest(p,recipient))return "须先当面交谈相识";
                if(!CanMessage(p,recipient.Site))return "传讯未能送达此人";
                if(order==CaveOrder.Give)return Relinquish(p,recipient)?"":"对方已有私人洞府";
                if(cave.Heir!=recipient.Id){
                    cave.Heir=recipient.Id;
                    FactOf(p,Deed.Move,"指定"+recipient.Name+"继承洞府",recipient.Id,personal:true);
                }
                return "";
            case CaveOrder.ClearHeir:
                if(cave.Heir!=0){
                    cave.Heir=0;
                    FactOf(p,Deed.Move,"撤回洞府的继承指定",personal:true);
                }
                return "";
            case CaveOrder.Donate:
                return MemberOf(p) is {} sect&&Relinquish(p,donation:sect)?"":"须是本宗门人";
            case CaveOrder.Abandon:
                return Relinquish(p)?"":"洞府归属已变";
            default:
                return "请选择洞府事务";
        }
    }
}
