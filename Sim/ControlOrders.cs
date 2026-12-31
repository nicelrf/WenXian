using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class World {
    // Commands validate before setting a deadline or spending supplies. Existing
    // completion code owns all payouts, purchased pills, lessons and ascensions.
    public string ControlWork(Work work){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(p.Child){
            var guardian=Get(p.Guardian);
            if(work!=Rest&&guardian is not {Moving:false,Pilot:null})return "需监护人在身旁";
            if(work==Meditate&&p.Age(Tick)<I("tutorAge"))return "尚未到启蒙年龄";
            if(work==Talk&&p.Age(Tick)<I("playAge"))return "年幼，尚不能出门玩耍";
            if(work is not (Rest or Meditate or Talk))return "成年后方可自行安排";
            if(work!=Rest&&OnPassage(p))return PassageNotice;
            if(work==Meditate&&!CanMeditateHere(p)||work==Talk&&!CanPlayHere(p,guardian!))return PrivateLeisure;
            EndPastime(p);
            p.Pastime=work switch{Meditate=>Pastime.Breathe,Talk=>Pastime.Play,_=>Pastime.None};
            return "";
        }
        if(work==Heal&&p.Act==Heal&&!p.Moving&&p.Encounter==null&&!p.BusyField){
            if(p.Until<=Tick+Month||p.Mind.Tended)return "伤势已在好转，静候痊愈";
            var paper=p.Bag.Papers.FirstOrDefault(s=>s.Kind==Design.Spring);
            if(paper==null)return "正在养伤，行囊中没有回春符";
            long due=Math.Max(Tick+Month,p.Until-(2+paper.Tier+paper.Quality)*Month);
            if(p.Mind.Request is {} plea&&plea.Delivered>=due)Dismiss(p,false);
            p.Until=due;p.Mind.Tended=true;
            p.Bag.UsePaper(paper);RefreshOffers(p);
            FactOf(p,Deed.Aid,"用回春符一张疗伤，缩短养伤时日");
            return "";
        }
        if(ControlBlock() is {Length:>0} busy)return busy;
        bool shortRest=work is Rest or Meditate or Calm or Retreat&&OnPassage(p)&&
            (LodgingAt(p)==null||OutdoorPost(p)||p.Cargo.Count!=0);
        if(shortRest&&(work!=Rest||!CanPauseAtCourt(p,checkNeighbours:true)))return PassageNotice;
        switch(work){
            case Heal:return "身上无须调养的伤势";
            case Rest:
                Set(p,Rest,shortRest?Month:Year,shortRest?"在本宗路旁短歇，遇人即让":"天道附身，原地歇息");
                Control!.Order="休息";break;
            case Meditate:
                if(!CanMeditateHere(p))return PrivateLeisure;
                Set(p,Meditate,I("rest")*Month,"天道附身，静坐吐纳");
                Control!.Order="打坐";break;
            case Calm:
                Set(p,Calm,Year,"天道附身，静心调息");Control!.Order="静心";break;
            case Retreat:
                if(p.Rank>=4)return "已至化神";
                if(p.Rank==3&&p.Roots!=31)return "化神须五行齐全";
                if(p.Retry>Tick)return "尚需调养至"+Date(p.Retry);
                if(p.Xp<Need(p))return p.Rank==0?"修为未满，可从行囊选择炼化筑基丹":"本境修为尚未圆满";
                long span=RetreatTicks(p);
                if(p.End<=Tick+span)return "余寿不足以完成闭关";
                Set(p,Retreat,span,"天道附身，闭关冲击"+Ranks[p.Rank+1]);
                Control!.Order="闭关";break;
            default:return "请先指定要交往的修士或行程";
        }
        return "";
    }

    public string ControlTalk(Actor other)=>ControlSocial(other,Talk);
    public string ControlSocial(Actor other,Work action){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(Get(other.Id)!=other||p==other||other.End<=Tick)return "请指定另一位在世修士";
        if(p.Child||other.Child)return "须双方均已成年";
        if(action==Plea)return ControlPlea(other);
        if(action==Keep)return ControlAnswer(other);
        if(action==Invite)return ControlOuting(OutingKind.Ramble,[other]);
        if(action==Summon)return ControlJoint(other);
        if(action==Share||action==Hoard)return ControlDivision(other,action);
        if(action==Reconcile)return ControlPeace(other);
        if(action==Aid)return ControlRespond(other);
        if(ControlBlock() is {Length:>0} busy)return busy;
        if(p.Site!=other.Site||other.Moving)return "须先抵达同一地点并停步";
        if(other.Encounter!=null||other.BusyField||p.Devil||other.Devil)return "对方正忙或尚未清醒";
        if(OnPassage(p)||OnPassage(other))return PassageNotice;
        if(p.TalkWith!=0)return "请先结束当前论道";
        switch(action){
            case Talk:
                if(!BeginTalk(p,other,Month*3))return "对方正忙，或因旧怨不愿相见";
                break;
            case Court:case Raise:
                if(FamilyBlock(p,other,action) is var stop&&stop!=Inhibit.Open)return Obstacle(stop);
                if(RetryAfter(p,action)>Tick||CoolUntil(p,action)>Tick)return "此事暂缓，稍后再议";
                ChooseFamily(p,new MindFrame{Choice=action,CompanionId=other.Id});
                if(p.Act!=action)return p.Why;
                break;
            case Teach:case Learn:{
                Actor t=action==Teach?p:other,u=action==Teach?other:p;
                if(!Receptive(other,action==Teach?Learn:Teach))return "对方眼下无意授业或求学";
                if(u.Teacher==0){
                    if(LessonBlock(t,u,-1) is {Length:>0} why)return why;
                    if(!Apprentice(t,u,false))return "对方无意结下师徒之缘";
                    p.Why=action==Teach?"收"+u.Name+"为徒":"拜"+t.Name+"为师";
                    return "";
                }
                if(u.Teacher!=t.Id)return "已有师承，不能另拜";
                int art=CanPass(t,u);
                if(art<0)return "暂时没有合适的功法可传";
                if(LessonBlock(t,u,art) is {Length:>0} reason)return reason;
                if(!BeginLesson(t,u,art))return "暂时无法授业";
                break;
            }
            default:return "请选择交往方式";
        }
        Control!.Order=Actions[(int)action];
        return "";
    }

    public string ControlLivelihood(string key){
        if(ControlBlock() is {Length:>0} busy)return busy;
        var p=Get(PossessedId)!;
        if(key=="开宗"&&p.HostingAssembly!=0&&Funds.Find(f=>f.Assembly?.Host==p.Id) is {} current)
            return PackAssembly(current,p)?"":"暂不能收摊";
        if(p.Child||!Free(p)||p.Plan!=null||p.TalkWith!=0)return "须成年且手头空闲";
        switch(key){
            case "百工":
                if(OnPassage(p))return PassageNotice;
                if(p.Shop.Job==Vocation.None)return "请先在百工选择手艺";
                Set(p,Rest,Math.Max(Year,p.Shop.Next-Tick+Year),"天道附身，依百工安排制作");
                break;
            case "采矿":
                var mine=Mines.Values.FirstOrDefault(v=>v.Mouth==p.Site&&v.Remaining>0);
                if(mine==null)return "请先到尚有余矿的矿洞入口";
                if(mine.Workers.Count>=mine.Capacity)return "本班矿位已满，请另寻矿点或稍后再来";
                if(!QueueShift(p,mine,true))return "此处暂无采矿资格";
                break;
            case "交货":
                if(p.GatherLoad!=null){
                    if(!ReturnCourtGathering(p))return "库房或交货路线暂不可用";
                    break;
                }
                if(p.Cargo.Count==0)return "没有待送的矿款";
                if(!DeliverCargo(p,p.Cargo[0]))return "库房或交货路线暂不可用";
                break;
            case "筑洞府":
                if(OnPassage(p))return PassageNotice;
                if(!BuildCave(p))return "须已筑基、无洞府、至少百枚灵石且当地可建";
                break;
            case "入宗":
                if(LocalSect(p) is not {} sect)return "请先前往欲拜入的宗门领地";
                if(AdmissionBlock(sect,p) is {Length:>0} error)return error;
                if(!Recruit(sect,p)||!Admit(sect,p))return "宗门暂未接纳";
                break;
            case "开宗":
                if(Funds.Find(f=>f.Founders.Contains(p.Id)) is {} fund){
                    if(fund.Short>0){
                        if(!PublishFoundingCall(fund,p))return "须由发起人在有空地时办会";
                    }else if(fund.Leader!=p.Id||!CompleteFund(fund))return "须当选主事亲赴山门，且地基可建";
                }else if(ArrangeFounding(p)==null)return "须筑基、无宗门且当地可立山门";
                break;
            case "探遗":
                if(shrines.FirstOrDefault(l=>l.Shrine==p.Site&&l.RuinOpen&&CanStudy(p,l)) is {} law){
                    DiscoverRuin(p,law);
                }else if(FindEstate(p) is {} drop)TakeEstate(p,drop);
                else if(Wild&&LostBooks.Remove(p.Site,out var books))(p.Biographies??=[]).AddRange(books);
                else return "当地尚无可承继的遗法或遗物";
                break;
            default:return "请选择事务";
        }
        Control!.Order=key;
        return "";
    }
}
