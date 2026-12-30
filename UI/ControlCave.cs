using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void OpenCaveOrders(Actor p){
        ChooseControl(p);sub=3;
        FindControlPeople(p,"");
    }
    void CaveOrders(Actor p,Actor? recipient){
        T(643,395,"个人洞府",24,jade,305,0,true);
        void Run(CaveOrder order,string success,string confirm=""){
            void Apply()=>OrderResult(world.ControlCave(order,recipient),success,false);
            if(confirm=="")Apply();else Ask(confirm,Apply);
        }
        if(!world.Caves.TryGetValue(p.Cave,out var c)){
            T(643,443,"名下无私人洞府。须筑基，建造与接管均须亲至当地。",17,mute,628);
            Btn(642,471,197,44,"开辟洞府",()=>Run(CaveOrder.Build,"已开辟洞府","花费百枚灵石开辟洞府？"),1);
            Btn(851,471,197,44,"接管无主洞府",()=>Run(CaveOrder.Take,"已接管洞府"),1);
            return;
        }
        string name=world.Place(c.Site);
        T(643,443,$"{name}  ·  {c.Level} 级   ·  "+(c.Ask>0?$"挂牌 {c.Ask:N0} 灵石":"未挂牌"),17,mute,628);
        Btn(642,470,151,44,c.Level<4?$"扩建 · {(c.Level+1)*100} 石":"已达四级",()=>Run(CaveOrder.Upgrade,"已扩建洞府",
            c.Level<4?$"花费 {(c.Level+1)*100} 灵石扩建洞府？":""),1);
        if(world.MemberOf(p) is {} s)
            Btn(805,470,151,44,"捐给本宗",()=>Run(CaveOrder.Donate,"已捐府入宗",$"将洞府捐给{s.Name}并撤下原挂牌？"),0);
        Btn(968,470,151,44,"放弃洞府",()=>Run(CaveOrder.Abandon,"已放弃洞府","放弃洞府后将成为无主洞府，并自动撤下挂牌。确定放弃？"),2);
        T(643,572,c.Heir==0?"尚未指定继承人":("指定继承人 · "+world.Who(c.Heir)),17,jade,625,0,true);
        if(recipient!=null){
            Btn(642,597,169,44,"指定此人继承",()=>Run(CaveOrder.NameHeir,"已指定继承人"),1);
            Btn(823,597,169,44,"将洞府赠给此人",()=>Run(CaveOrder.Give,"已赠出洞府",
                $"将洞府无偿赠给{recipient.Name}并撤下原挂牌？"),0);
        }
        if(c.Heir>0)Btn(1004,597,169,44,"撤回指定",()=>Run(CaveOrder.ClearHeir,"已撤回继承指定"),0);
        T(643,697,"赠与和指定继承人使用左侧选中的修士。",16,mute,628);
    }
}
