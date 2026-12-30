using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckReunions(Rules rules,Action<bool,string> check){
        const int center=32*64+32;
        World New(int maps=1)=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["sectChance"]=0,["shopChance"]=0,["plunder"]=0,["disciples"]=0,
            ["socialWalk"]=100,["meetAgain"]=100,["fond"]=1,["trustPair"]=1,["consent"]=100,
            ["mindPCourt"]=4,["familyReturn"]=100
        },Enumerable.Range(0,maps).Select(i=>Region.Generate(418,i,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray())).ToArray());
        static Actor Person(World w,bool woman,int cell=center,int map=0){
            var p=w.SpawnAt(map,cell,new(){Woman=woman});
            p.Until=p.Shop.Next=w.Tick+Year*10;
            return p;
        }
        static void Pair(World w,Actor a,Actor b){
            w.Link(a,b).Like=w.Link(b,a).Like=70;
            w.Link(a,b).Trust=w.Link(b,a).Trust=60;a.PreviouslyMet(b);
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Reject(Action action,string note){
            try{action();}catch(InvalidDataException){check(true,note);return;}
            check(false,note);
        }
        foreach(var id in new[]{"socialWalk","meetAgain","dateGrace","familyReturn"})
            Reject(()=>rules.Validate(new(rules.Default){[id]=rules.ById[id].Max+1}),"设置越界被拒绝 "+id);
        var w=New();var a=Person(w,false);var b=Person(w,true);
        var f=new MindFrame();w.Groups();w.Observe(a,f);
        check(f.Block(Court)==Inhibit.NoPair&&a.Beloved==0,"同地但尚未结识，不能直接表白");
        w.Social(a,b,true);
        check(a.Beloved==b.Id&&b.Beloved==a.Id&&a.Links[b.Id].Meetings==1,"一见倾心，无固定见面次数要求");
        w=New();a=Person(w,false);b=Person(w,true);Pair(w,a,b);w.RememberMeeting(a,b);
        var date=a.Appointment!;
        check(date!=null&&date.Due>=6*Month&&date.Due<=Year&&date.Until-date.Due==3*Month&&
            b.Appointment==date with{Peer=a.Id}&&a.Plan==null&&b.Plan==null,"约定半年至一年后重逢，双方不被占用");
        var hash=Storage.Hash(w);for(int i=0;i<20;i++)w.Observe(a,f);
        check(Storage.Hash(w)==hash,"打开识海不影响约期、好感、随机序列和地点");
        var copy=Copy(w);check(Storage.Hash(copy)==hash,"远期约定读回一致");
        copy.Get(b.Id)!.Appointment=null;
        Reject(()=>Copy(copy),"单方面残留的约定被拒绝");
        copy=Copy(w);copy.Get(a.Id)!.Interests!.Add(b.Id);
        Reject(()=>Copy(copy),"重复记挂同一个人被拒绝");
        copy=Copy(w);copy.Get(a.Id)!.Links[b.Id].LastMet++;
        Reject(()=>Copy(copy),"未来的相聚记录被拒绝");
        var reverse=Copy(w);
        int trust=a.Links[b.Id].Trust;
        w.Advance(date!.Due);reverse.Advance(date.Due);
        check(a.Appointment==null&&b.Appointment==null&&a.Links[b.Id].Meetings==2&&
            a.Links[b.Id].Trust>trust&&Storage.Hash(w)==Storage.Hash(reverse),"到期确实同地，守约增信且存读续推一致");

        w=New();a=Person(w,false);b=Person(w,true);Pair(w,a,b);w.RememberMeeting(a,b);
        date=a.Appointment!;w.Set(b,Heal,Year*4,"重伤休养");trust=a.Links[b.Id].Trust;
        w.Advance(date.Due);
        check(b.Act==Heal&&a.Appointment is {Postponed:true} later&&later.Due>date.Due&&
            b.Appointment==later with{Peer=a.Id},"受伤时可传讯改约，不中断疗伤");
        w.Advance(a.Appointment!.Until-w.Tick);
        check(a.Appointment==null&&b.Appointment==null&&a.Links[b.Id].Trust==trust,"再次因伤耽搁，有解释时不减信任");

        w=New(2);a=Person(w,false);b=Person(w,true,center,1);Pair(w,a,b);
        w.ReconsiderInterest(a,b);w.Groups();w.Observe(a,f);
        check(f.Block(Court)==Inhibit.Unreachable&&w.PersonalVisit(a)==b&&w.VisitSite(a,b)==a.Site&&!w.CanMessage(a,b.Site),"分隔两界的炼气修士不能隔界约见");
        w.AgreeDate(a,b,a.Site,false);date=a.Appointment!;trust=a.Links[b.Id].Trust;
        w.Advance(date.Until);
        check(w.Area[b.Site]==1&&!b.Moving&&a.Appointment==null&&a.Links[b.Id].Trust<trust&&b.Links[a.Id].Trust==60,
            "无法跨界不瞬移，只有等候却没听到解释的一方失望");
        w=New();a=Person(w,false);b=Person(w,true);Pair(w,a,b);w.RememberMeeting(a,b);
        w.Haunt(b,10,"入魔检验");
        check(Solitary(b)&&a.Appointment==null&&b.Appointment==null&&w.FamilyBlock(a,b,Court)!=Inhibit.Open,"心魔失控时撤约，不与他人结缘");
        w=New();a=Person(w,false);b=Person(w,true);Pair(w,a,b);w.RememberMeeting(a,b);
        check(w.Apprentice(a,b,true)&&a.Appointment==null&&b.Appointment==null&&a.Beloved==0&&b.Beloved==0,
            "结成师徒后解除此前的约定与倾慕");

        w=New();a=Person(w,false);
        for(int i=0;i<6;i++){
            b=Person(w,true);Pair(w,a,b);a.Links[b.Id].Like=20+i*12;w.RememberMeeting(a,b);
        }
        check(a.Interests?.Count==3&&a.Beloved==b.Id&&a.Appointment?.Peer==2&&w.People.Count(p=>p.Appointment!=null)==2,
            "只记挂三位实识之人，保留一位意中人与一份已接受的约定");
        w.Die(b,"测试离世");
        check(a.Beloved!=b.Id&&a.Interests?.Count==2,"意中人离世后重新考虑相识的故人");
        b=w.Get(a.Beloved)!;var other=Person(w,false);other.PreviouslyMet(b);
        check(w.EditTie(other,b,DivineTie.Pair)==""&&a.Beloved!=b.Id&&other.Interests==null,"他人成婚后放下倾慕");
        w.Die(w.Get(2)!,"测试离世");check(a.Appointment==null,"约见对象离世及时解除约定");
        w=New();a=Person(w,false);b=Person(w,true);
        w.Attune(b,Keep,2);Pair(w,a,b);w.Social(a,b,true);
        check(a.Appointment==null&&b.Appointment==null,"一方压制应约时不成立约定");
        w.Config["consent"]=0;
        var proposal=new MindFrame{Choice=Court,CompanionId=b.Id};w.ChooseFamily(a,proposal);
        check(a.Beloved==0&&a.Family==null&&a.Mind.Again[(int)Court]>w.Tick,"谢绝表白后保留冷却");

        w=New();a=Person(w,false);b=Person(w,true);
        a.PreviouslyMet(b);
        check(w.EditTie(a,b,DivineTie.Pair)==""&&a.Family!.SharedSite==a.Site&&b.Family!.SharedSite==a.Site&&
            a.Cave<0&&b.Cave<0&&w.Caves.Count==0,"两名炼气散修也能约定共同落脚处，无需洞府");
        var k=a.Family!;check(k.StayUntil-w.Tick is >=3*Month and <=Year,"成家后安排三至十二个月相处");
        check(w.NextChild(k)==k.Married+2*Year&&w.FamilyBlock(a,b,Raise)==Inhibit.FamilyWait,"保留首胎等待与双方意愿");
        copy=Copy(w);check(Storage.Hash(copy)==Storage.Hash(w),"共同住处和归期读回一致");
        copy.Get(a.Id)!.Family!.LastTogether++;
        Reject(()=>Copy(copy),"夫妻之间相聚时间不一致被拒绝");
        int destination=w.Locate(0,center+5);
        check(w.Send(a,destination,true)&&a.Moving&&b.Site==k.SharedSite,"各自出门，另一方不被带走");
        w.Advance(a.Until-w.Tick);
        a.Until=w.Tick+Year*5;
        check(a.Site==destination&&!w.FamilyJourney(a),"分别不足半年可以各自游历");
        w.Advance(3*Year);
        bool went=false;
        for(int i=0;i<10&&!went;i++)went=w.FamilyJourney(a);
        check(went&&a.Moving&&a.Site==destination&&a.Focus==k.SharedSite,"长期分居时走实际路线归家");
        copy=Copy(w);long span=a.Until-w.Tick+Month;
        w.Advance(span);copy.Advance(span);
        check(w.AccompanyFamily(a)&&k.LastTogether>w.Tick-Month&&k.LastTogether==b.Family!.LastTogether&&
            Storage.Hash(copy)==Storage.Hash(w),"归家途中读档，抵达后相聚与续推一致");
        w.Die(b,"测试离世");check(k.Mate==b.Id&&!w.FamilyJourney(a)&&w.FamilyBlock(a,b,Court)==Inhibit.AlreadyPaired&&
            w.FamilyBlock(a,null,Raise)==Inhibit.Bereaved,"道侣亡故，保留终身关系且不再寻访");

        w=New();a=Person(w,false);b=Person(w,true,center+8);
        void House(Actor p,int level){
            var c=w.Caves[p.Site]=new(){Site=p.Site,Level=level};
            w.Maps[0].OccupiedPlots.Add(w.Cell(p.Site));w.Own(p,c,"安居");
        }
        House(a,1);House(b,3);
        a.PreviouslyMet(b);
        check(w.EditTie(a,b,DivineTie.Pair)==""&&a.Family!.SharedSite==b.Cave&&w.Caves[a.Cave].Owner==a.Id&&
            w.Caves[b.Cave].Owner==b.Id,"各自有房时选高阶洞府，不改产权");
        var third=Person(w,false,center+14);int previous=b.Cave;
        check(w.Relinquish(b,third),"原住处转让给第三人");
        w.Advance(Month);
        check(a.Family!.SharedSite==previous&&b.Family!.SharedSite==previous,"远方产权变更不会隔空替道侣另择住处");
        w.PlaceAt(b,a.Site);w.Groups();w.Advance(Month);
        check(a.Family!.SharedSite==a.Cave&&b.Family!.SharedSite==a.Cave&&third.Cave==previous,
            "原洞府失去使用权后，改选双方可用的住处");

        // Visit an actual sensed neighbour. One branch keeps the meeting and
        // another loses the opportunity before arrival.
        bool talked=false;
        for(int i=0;i<12&&!talked;i++){
            w=New();a=Person(w,false);b=Person(w,true,center+1);
            for(int j=0;j<i;j++)w.Pick(11);
            w.Groups();
            if(!w.VisitPeer(a,true))continue;
            check(a.Moving&&a.CallingOn==b.Id&&a.MarketVisit&&!a.Links.ContainsKey(b.Id),"赴山集时先赶路，不提前建立关系");
            copy=Copy(w);var lost=Copy(w);
            lost.Set(lost.Get(b.Id)!,Heal,Year*4,"临时疗伤");
            long leg=a.Until-w.Tick;lost.Advance(leg);
            check(!lost.Get(a.Id)!.Links.ContainsKey(b.Id)&&lost.Get(b.Id)!.Act==Heal,"对方临时有事，途经当地也不算见面");
            w.Advance(leg);copy.Advance(leg);
            if(a.TalkWith!=b.Id)continue;
            w.Advance(3*Month);copy.Advance(3*Month);
            talked=a.Links[b.Id].Meetings==1&&a.History.Any(h=>h.Text.Contains("赶集"))&&Storage.Hash(w)==Storage.Hash(copy);
        }
        check(talked,"山集相遇后当面论道，途中存读续推一致");
        w=New();a=Person(w,false);b=Person(w,true);
        w.Link(a,b).ChildhoodMeetings=w.Link(b,a).ChildhoodMeetings=FriendsAfter;
        Pair(w,a,b);w.RememberPlaymates(b);
        check(a.Beloved==b.Id&&b.Beloved==a.Id&&a.Appointment==null,"成年后保留儿时熟识，不凭空订下约期");
        w.Attune(b,Keep,2);w.Config["socialWalk"]=0;
        check(!w.VisitPeer(a,true),"关闭访道时不自行赶集访友");
        w=New();a=Person(w,false);b=Person(w,true);Pair(w,a,b);w.RememberMeeting(a,b);
        date=a.Appointment!;
        int meetingSite=a.Site;
        check(w.Send(a,w.Locate(0,center+6),true),"约期未到仍能自由出行");
        w.Advance(a.Until-w.Tick);
        check(a.Site!=meetingSite&&a.Appointment==date,"外出不改变已约地点");
        w.Attune(a,Keep,1);
        w.Set(a,Meditate,Year*3,"静心修炼");
        copy=Copy(w);long until=date.Until-w.Tick;
        w.Advance(until);copy.Advance(until);
        check(a.History.Any(h=>h.Tick>=date.Due&&h.Tick<=date.Until&&h.Text.Contains("依约在"))&&
            Storage.Hash(copy)==Storage.Hash(w),"临近约期自行动身，按时到达并记下相聚");
        w=New();a=Person(w,false);b=Person(w,true);
        w.Apply(rules,new(w.Config){["fond"]=16,["trustPair"]=6});
        w.Converse(a,b);w.Link(a,b).Like=w.Link(b,a).Like=11;w.Link(a,b).Trust=w.Link(b,a).Trust=4;
        w.RememberMeeting(a,b);
        check(a.Beloved==0&&b.Beloved==0&&a.Appointment?.Peer==b.Id&&w.FamilyBlock(a,b,Court)!=Inhibit.Open,
            "初识投契可以约下次见面，尚不够表白");
        date=a.Appointment!;w.Advance(date.Due);
        check(a.Links[b.Id].Meetings==2&&a.Appointment==null&&a.Links[b.Id].Trust>6,
            "相约后从实际相处中增加信任");
        w=New();a=Person(w,false);b=Person(w,false);Pair(w,a,b);w.Social(a,b,true);
        check(w.Send(a,w.Locate(0,center+3),false),"初识同道后离开当地");
        w.Advance(a.Until+Month-w.Tick);w.Groups();
        bool sent=false;
        for(int i=0;i<20&&!sent;i++)sent=w.WriteAcquaintance(a);
        check(sent&&a.Invitation?.Host==b.Id&&b.Incoming==null&&a.Links[b.Id].Meetings==1,
            "想再见老友时先发拜帖，不能隔空算见面");
        copy=Copy(w);w.Advance(Year);copy.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(copy),"主动重访熟人发帖后存读续推一致");
    }
}
