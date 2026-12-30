using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    bool ReadyAtMeet(MeetWorld m,MeetEntry e)=>Get(e.Person) is {MeetWaiting:true,Moving:false,
        Encounter:null,Plan:null,Refining:false,SevereWound:false,Act:Work.Rest} p&&p.Site==m.Site&&e.Arrived>=0;
    void DrawMeet(MeetWorld m){
        m.Drawn=true;
        foreach(var e in m.Entries)if(!e.Out){
            if(e.Arrived<0||e.Arrived>m.OpenAt||Get(e.Person)?.Site!=m.Site)DropMeetSeat(m,e,"未按时到场");
            else if(!ReadyAtMeet(m,e))DropMeetSeat(m,e,"点名时无法上台");
            else{e.Name=Who(e.Person);e.Court=MemberOf(Get(e.Person)!)!.Name;}
        }
        for(int rank=0;rank<2;rank++){
            var g=m.Groups[rank];
            int[] ids=m.Entries.Where(e=>e.Rank==rank&&!e.Out).Select(e=>e.Person).ToArray();
            g.Count=ids.Length;
            if(ids.Length<4){g.Cancelled=$"仅{ids.Length}人到场，未开赛";continue;}
            for(int i=ids.Length-1;i>0;i--){
                int j=Pick(i+1);
                (ids[i],ids[j])=(ids[j],ids[i]);
            }
            MakeMeetDraw(g,ids);
        }
        string State(int rank)=>MeetRank(rank)+(m.Groups[rank].Count<4?"人数不足":m.Groups[rank].Count+"人");
        MeetNews(m,State(0)+"，"+State(1));
    }
    // Build once. Slots resolving to a bye go straight into the next round.
    internal static void MakeMeetDraw(MeetGroup g,int[] ids){
        int Add(int n,int a,int b){
            g.Bouts.Add(new(){Round=n,Left=a,Right=b,Field=Math.Min(n,ids.Length)});
            return -g.Bouts.Count;
        }
        int size=4;
        while(size<ids.Length)size*=2;
        int byes=size-ids.Length,cursor=0;
        var slots=new List<int>(size/2);
        for(int pair=0;pair<size/2;pair++){
            // Distribute byes over both halves. Players have already drawn random positions.
            int id=ids[cursor++];
            bool bye=(pair+1)*byes/(size/2)!=pair*byes/(size/2);
            slots.Add(bye?id:Add(size,id,ids[cursor++]));
        }
        while(slots.Count>2){
            var next=new List<int>(slots.Count/2);
            for(int i=0;i<slots.Count;i+=2)next.Add(Add(slots.Count,slots[i],slots[i+1]));
            slots=next;
        }
        Add(3,slots[0],slots[1]);Add(2,slots[0],slots[1]);
    }
    public static int MeetDrawPerson(MeetGroup g,MeetBout match,int slot){
        if(slot>=0)return slot;
        var prev=g.Bouts[-1-slot];
        return match.Round==3?prev.Loser:prev.Winner;
    }
    void NextMeetBout(MeetWorld m){
        var (rank,match)=UpcomingMeet(m);
        var g=m.Groups[rank];
        if(match==null){if(m.Returning==null)FinishMeet(m,"");return;}
        if(!RelayReady(m,rank,match))return;
        match.First=MeetDrawPerson(g,match,match.Left);
        match.Second=MeetDrawPerson(g,match,match.Right);
        Actor? Fighter(int id){
            if(id<=0||m.Entries.Find(e=>e.Person==id&&!e.Out&&e.Rank==rank) is not {} e)return null;
            if(ReadyAtMeet(m,e))return Get(id);
            DropMeetSeat(m,e,"赛前离场或无法登台");return null;
        }
        var a=Fighter(match.First);var b=Fighter(match.Second);
        if(a==null||b==null){
            match.Note="缺席";match.Winner=a?.Id??b?.Id??0;
            match.Ended=Tick;g.Next++;m.LastRank=rank;return;
        }
        if(match.Priority==0)match.Priority=Pick(2)==0?a.Id:b.Id;
        m.LastRank=rank;
        if(m.Preparing is {} ready){
            m.Rite=ready;m.Preparing=null;SetRitePhase(m,ready,"就位");
        }else BeginMeetRite(m,match,a,b,false);
        string label=MeetRank(rank)+match.Title;
        m.NewsAt=Tick;m.News=$"{Maps[m.Map].Name} · {label}　{a.Name} 对 {b.Name}";
    }
    internal void MeetResult(Duel d,int winner){
        var m=MeetAt(Area[d.Site]);
        if(m?.Running is not {} match||match.First!=d.First||match.Second!=d.Second)return;
        if(winner==0){match.Started=-1;m.NextBout=Tick+1;return;}
        match.Winner=winner;match.Loser=winner==d.First?d.Second:d.First;match.Ended=Tick;
        var g=m.Groups[m.LastRank];
        string title=$"第{CN(m.Number)}届斗法大会{MeetRank(m.LastRank)}{match.Title}";
        if(Get(winner) is {} a)FactOf(a,Deed.Spar,$"{title}，胜{Who(match.Loser)}",match.Loser,personal:true);
        if(Get(match.Loser) is {} b)FactOf(b,Deed.Spar,$"{title}，负于{Who(winner)}",winner,personal:true);
        g.Next++;m.NextBout=Tick+1;
        if(Get(d.First) is {} first&&Get(d.Second) is {} second)BeginMeetRite(m,match,first,second,true);
    }
    void AwardMeet(MeetWorld m,int rank,int place,int person,List<MeetMedal> result){
        if(person==0||m.Entries.Find(e=>e.Person==person&&e.Rank==rank) is not {} entry)return;
        int purse=MeetPrize(place,false),vault=MeetPrize(place,true);
        string label=MeetRank(rank)+MeetPlace(place);
        if(Get(person) is {} a){
            bool paid=GrantStones(a,purse,false);
            if(!paid)purse=0;
            var group=m.Groups[rank];
            var bout=place==3?group.Bouts.Count>=2?group.Bouts[^2]:null:group.Bouts.LastOrDefault();
            int peer=bout==null?0:place==2?bout.Winner:bout.Loser;
            string exchange=peer==0?"":place==2?$"，决赛负于{Who(peer)}":$"，{(place==3?"季军战":"决赛")}胜{Who(peer)}";
            string thought=place switch{
                1=>"这一届拿下了魁首。大会已经结束，回去再慢慢琢磨这一轮的所得。",
                2=>peer>0?$"只差最后一场。{Who(peer)}是怎么抓住那个破绽的？":"拿到了亚军，还有最后一关没能过。",
                _=>"得了季军。输过的那一场，还值得回去再想一遍。"
            };
            LifeEvent(a,Deed.Spar,$"获第{CN(m.Number)}届斗法大会{label}"+exchange+
                (paid?$"，领赏灵石{purse}枚":"，未能领入奖金"),thought,peer,tag:FactTag.MeetOutcome);
        }else purse=0;
        if(CourtById(entry.Sect) is {} s&&s.Stones<=(1L<<50)-vault){
            s.Stones+=vault;PostVault(s,vault,"大会"+label,person);
        }else vault=0;
        result.Add(new(rank,place,person,entry.Sect,entry.Name,entry.Court,purse,vault));
        RememberEvent(m.Site,$"{entry.Court}弟子{entry.Name}获斗法大会{label}，个人领{purse}灵石，宗门领{vault}灵石","宗门",person,entry.Sect,category:"斗法夺魁");
    }
    void FinishMeet(MeetWorld m,string reason){
        if(m.History.Count>=m.Number)return;
        // A complete edition is committed in one simulation step. The archive is also the payout receipt.
        var medals=new List<MeetMedal>();
        for(int rank=0;rank<2;rank++){
            var g=m.Groups[rank];
            if(reason!=""){
                g.Cancelled=reason;
                if(g.Current is {} current)current.Started=-1;
            }else if(g.Cancelled==""&&g.Bouts.Count>=4){
                var final=g.Bouts[^1];
                AwardMeet(m,rank,1,final.Winner,medals);
                AwardMeet(m,rank,2,final.Loser,medals);
                AwardMeet(m,rank,3,g.Bouts[^2].Winner,medals);
            }
        }
        foreach(var entry in m.Entries){
            string cancelled=m.Groups[entry.Rank].Cancelled;
            if(!entry.Out&&cancelled!=""&&(entry.Departed>=0||entry.Arrived>=0)&&Get(entry.Person) is {} p&&p.End>Tick)
                LifeEvent(p,Deed.Contest,$"为第{CN(m.Number)}届斗法大会{MeetRank(entry.Rank)}赴会，{cancelled}，此行提前结束",
                    entry.Arrived>=0?"人已经到了，会却办不成，只能收拾回程。":"为赴会已上路，收到停办的消息，只好折返。",
                    tag:FactTag.MeetOutcome);
        }
        m.History.Add(new(m.Number,m.OpenAt,m.Groups[0].Cancelled,m.Groups[1].Cancelled,medals));
        if(reason==""){
            string names=string.Join("　",medals.Where(x=>x.Place==1).Select(x=>MeetRank(x.Rank)+" · "+x.Name));
            MeetNews(m,names==""?"两组均未成赛":names+"　夺魁");
        }
        m.Preparing=m.Returning=null;
        m.Announced=false;m.Drawn=false;m.OpenAt+=MeetPeriod;
        foreach(var e in m.Entries)EndMeetTrip(e);
        WithdrawMeetPlatforms(m);
        if(reason=="")MoveMeetSite(m);
    }
}
