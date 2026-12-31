using static WenXian.Sim.Work;

namespace WenXian.Sim;

// The selected clue travels with the order. A different estate or book at
// the same spot must not replace one that disappeared in the meantime.
public enum SoloTrip { Travel, Estate, Shrine }

public sealed partial class World {
    string DailyBlock(Actor p){
        if(!HasKit(p))return "成年后方可自行安排";
        if(ControlBlock() is {Length:>0} stop)return stop;
        if(InCampaign(p))return "出征期间须先完成军务";
        if(!Free(p)||p.TalkWith!=0||p.Mind.Interrupted)return "须先停步、结束交谈并得闲";
        return "";
    }
    string GoAlone(Actor p,int site,SoloTrip kind=SoloTrip.Travel,int subject=0){
        if(!ValidSite(site))return "暂无可去的地点";
        if(site==p.Site)return "已经到达"+Place(site);
        var error=ControlMove(Area[site],Cell(site));
        if(error!="")return error;
        Control!.Trip=kind;Control.Subject=subject;
        return "";
    }
    void FinishSoloTrip(Actor p,SoloTrip kind,int subject){
        if(kind==SoloTrip.Estate){
            if(Estates.TryGetValue(p.Site,out var all)&&all.LastOrDefault(d=>d.Owner==subject) is {} drop&&TakeEstate(p,drop))return;
            p.Why="未取到"+Who(subject)+"的遗物";
        }else if(kind==SoloTrip.Shrine){
            if((uint)subject<Laws.Count&&Laws[subject] is {} law&&law.Shrine==p.Site&&law.RuinOpen&&CanStudy(p,law)){
                DiscoverRuin(p,law);
                p.Why=(law.TimedStudy?"开始研习":"已习得")+"《"+law.Name+"》";return;
            }
            p.Why="遗法已有人承继或不再适合研习";
        }
    }
    public string ControlDaily(string task){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(DailyBlock(p) is {Length:>0} error)return error;
        if(!Wild)return "须在山野地图上行动";
        if(Control!.DirectFlight)return "请先取消起飞指令";
        int map=Area[p.Site];
        var s=MemberOf(p);
        switch(task){
            case "近郊漫步":
                if(!TryStroll(p))return "附近没有可供往返的步道";
                Control.Order="漫步";Groups();return "";
            case "四方云游":
                int dest=Destination(p,true);
                if(dest<0||dest==p.Site)return "暂无可达的云游去处";
                StartJourney(p,dest,Wander,"天道附身，云游至"+Place(dest),true);
                if(!p.Moving)return p.Why;
                Control.Order="赶路";Control.Trip=SoloTrip.Travel;Control.Subject=0;Groups();return "";
            case "寻找灵地":
                ObserveField(p,privateOnly:true);
                var land=Maps[map];
                foreach(var spot in p.Sights.Values.OrderByDescending(v=>v.Qi)){
                    if(spot.Map!=map||spot.Cell==Cell(p.Site)||spot.Qi<=Aura(p.Site)*1.02)continue;
                    if(land.Connected(Cell(p.Site),spot.Cell)||LocalFlight(p)&&Barrier(p,spot.Cell).Error=="")
                        return GoAlone(p,Locate(map,spot.Cell));
                }
                return "本界已知的可达地点中，未发现灵气更盛之地";
            case "采药":return GatherMedicine(p);
            case "收敛气息":case "显露气息":
                p.Hidden=task=="收敛气息";return "";
            case "回住处":return GoAlone(p,p.Home);
            case "回洞府":return p.Cave<0?"本人尚无私人洞府":GoAlone(p,p.Cave);
            case "回山门":return s==null?"尚未加入宗门":GoAlone(p,s.Site);
            case "道侣居所":
                if(p.Family is not {Mate:>0,SharedSite:>=0} family||Get(family.Mate) is not {} mate||
                    !CanLodge(family.SharedSite,p,mate))return "尚无可归的共同住处";
                return GoAlone(p,family.SharedSite);
            case "迁居洞府":case "迁居宗门":
                if(s==null||p.Cave<0)return "须兼有宗门和私人洞府";
                bool cave=task=="迁居洞府";
                if(p.CaveHome==cave)return "已经在此安居";
                if(cave?p.Site!=p.Cave:!AtSect(p,s))return "请先抵达新住处";
                if(!MoveResidence(p,cave))return "宗门暂无合适的空房";
                FactOf(p,Deed.Move,"移居"+Lodging(p));return "";
            case "寻徒":
                if(p.Arts.Count==0||p.Pupils.Count>=PupilLimit)return "须有功法可传且尚有弟子名额";
                if(ControlReady(p,Seek) is {Length:>0} why)return why;
                Groups();SeekPupil(p);
                Control.Order="寻徒";return "";
            case "寻遗物":case "寻遗法":
                if(CoolUntil(p,Explore)>Tick||RetryAfter(p,Explore)>Tick)return "探遗后还需休整";
                if(task=="寻遗物"){
                    if(FindEstate(p) is {} drop)return TakeEstate(p,drop)?"":"暂时无法拾取此处遗物";
                    return FindOutingTreasure(p) is {} loot?GoAlone(p,loot.Site,SoloTrip.Estate,loot.Owner):
                        "神识范围内未发现可取的遗物";
                }
                var law=shrines.Where(l=>l.RuinOpen&&SensesRuin(p,l.Shrine)&&CanStudy(p,l)&&(p.Site==l.Shrine||Next(p,l.Shrine)>=0))
                    .MinBy(l=>Distance(p.Site,l.Shrine));
                if(law==null)return "未发现可承继且能到达的遗法";
                if(law.Shrine==p.Site)return ControlLivelihood("探遗");
                return GoAlone(p,law.Shrine,SoloTrip.Shrine,law.Id);
            case "寻找矿口":
                ObserveField(p,privateOnly:true);
                var news=p.Prospects.Values.Where(n=>n.Mouth>=0&&Area[n.Mouth]==map&&
                    Mines.TryGetValue(n.Site,out var v)&&v.Remaining>0&&v.Mouth==n.Mouth&&
                    (n.Mouth==p.Site||Next(p,n.Mouth)>=0)).MinBy(n=>Distance(p.Site,n.Mouth));
                return news==null?"本界尚未探知可达的矿口":GoAlone(p,news.Mouth);
            case "立旗共采":case "夺矿":
                if(s==null)return "须先加入宗门";
                var mine=Mines.Values.FirstOrDefault(v=>v.Mouth==p.Site&&v.Remaining>0);
                if(mine==null)return "请先到尚有余矿的矿洞入口";
                if(mine.Flags.Contains(s.Site))return "本宗已经立旗";
                if(task=="夺矿"&&mine.Flags.Any(site=>ProtectsFlag(s,site)))return "与矿主有约，不可夺矿";
                bool raised=RaiseFlag(p,mine,task=="夺矿");
                return raised||p.Encounter!=null?"":task=="夺矿"?"未能夺下矿口":"未获准共采";
            case "离宗":
                if(s==null)return "尚未加入宗门";
                if(s.Leader==p.Id)return "宗主须先传位";
                if(WarOf(s)!=null||p.Cargo.Count!=0||p.TaskMine>=0||s.SiteWork?.Builder==p.Id||s.Orders.ContainsKey(p.Id))
                    return "宗战或本人的差事尚未结束";
                Depart(s,p);return "";
            case "照料灵狼":
                if(OnPassage(p))return PassageNotice;
                if(p.Path!=Discipline.Spirit||p.Wolves==null)return "须先修行灵修之道";
                if(p.Wolves.Count==0&&(Tick<p.NextWolf||p.Spirit<I("wolfCost")))return "尚不能补契，请检查灵力与结契间隔";
                Set(p,Rest,Year,"天道附身，照料灵狼、温养灵契");
                Control.Order="照料灵狼";return "";
            default:return "请选择行事方式";
        }
    }

    public string ControlContact(Actor other,string task,string? item=null){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(DailyBlock(p) is {Length:>0} busy)return busy;
        if(other==p||!HasKit(other))return "须指定另一位在世成年修士";
        if(Solitary(p)||Solitary(other))return "心魔缠身，独来独往";
        if(task=="追问旧怨"){
            if(ControlReady(p,Revenge) is {Length:>0} reason)return reason;
            if(ControlDispute(p,other) is not {} dispute)return "尚无可追问的旧怨，血仇另议";
            if(dispute.Next>Tick)return "未到再议此事的时日";
            if(p.Site!=other.Site||!Free(other))return "须双方同地停步并得闲";
            ResolveDispute(p,dispute,Revenge);return "";
        }
        if(Shuns(p,other.Id)||InConversation(p,other)&&Shuns(other,p.Id))return "旧怨未消，不便往来";
        if(task=="传讯拜访"){
            if(InConversation(p,other))return "对方就在此地，可当面交谈";
            if(!KnownGuest(p,other))return "须先相识";
            if(ControlReady(p,Visit) is {Length:>0} reason)return reason;
            if(!CanMessage(p,other.Site))return "传讯不及";
            if(!SendLetter(p,other,new MindFrame{Choice=Visit,Guided=true}))return "暂时不便相约";
            Control!.Order="拜访";return "";
        }
        if(task=="告知见闻"){
            if(!KnownGuest(p,other))return "须先相识";
            bool here=InConversation(p,other);
            if(!here&&!CanMessage(p,other.Site))return "传讯不及";
            var letter=FieldReport(p,other,here);
            if(letter.Land==null&&letter.Mine==null&&letter.Survey==null&&letter.Market<0&&letter.Assembly==0)return "尚无灵地、矿脉、集市或募捐见闻";
            if(!here&&FieldMail.Contains(letter))return "这份见闻已在传递中";
            if(here)ReadField(letter);else FieldMail.Add(letter);
            FactOf(p,here?Deed.Meet:Deed.Counsel,(here?"当面":"传讯")+"告知"+other.Name+"山野见闻",other.Id,tag:FactTag.Routine);
            return "";
        }
        if(p.Site!=other.Site||other.Moving)return "须先抵达同一地点并停步";
        if(!CanMeet(p,other)||InCampaign(other))return "对方正忙或不愿相见";
        if(task=="当面赠礼"&&item!=null){
            if(GiftFor(p,other,item)==null)return "此物已不适合赠送";
            if(!WillTakeGift(p,other,direct:item))return "对方婉拒了这份礼物";
            return FinishGiftVisit(p,other,item,direct:true)?"":"未能交付礼物";
        }
        if(task=="赠筑基丹"){
            if(!CanPassPills(p))return "仅余寿不足炼化且未能凑齐一份时可转赠";
            if(!ImmediateKin(p,other.Id)&&p.Teacher!=other.Id&&other.Teacher!=p.Id&&!IsCloseFriend(p,other.Id))
                return "仅可赠予亲人、师徒或挚友";
            if(other.Rank!=0||other.End<=Tick+RefiningTicks+1||MissingPills(other)==0)return "对方不缺丹药或来不及炼化";
            PassPills(p,other);return "";
        }
        return "请选择交往方式";
    }
}
