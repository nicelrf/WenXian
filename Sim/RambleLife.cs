using R=WenXian.Sim.RambleAct;

namespace WenXian.Sim;

public sealed partial class World {
    bool StillThere(Outing o,RamblePlace spot,Actor? performer){
        if(performer==null||!SuitablePlace(o.Activity,spot)||!CanDemonstrate(performer,o.Activity))return false;
        return o.Activity switch{
            R.Talk when o.Host!=0=>Get(o.Host) is {} visit&&visit.Site==o.Target&&MemberOf(visit) is {} home&&
                AtSect(visit,home)&&CanHost(o,visit),
            _=>true
        };
    }
    Actor? Presenter(Outing o){
        int first=Pick(o.Members.Count);
        for(int i=0;i<o.Members.Count;i++){
            var p=Get(o.Members[(first+i)%o.Members.Count])!;
            if(CanDemonstrate(p,o.Activity))return p;
        }
        return null;
    }
    int ContestWinner(Outing o,Actor primary){
        if(o.Activity==R.Fish)return Chance(45+Disposition(primary,Work.Meditate)*.32)?primary.Id:0;
        if(o.Activity is not (R.Chess or R.Skim or R.Chase or R.Race or R.Spell))return 0;
        int winner=0;double best=-1;
        int second=o.Members[(o.Members.IndexOf(primary.Id)+1)%o.Members.Count];
        foreach(int id in o.Members){
            if(o.Activity==R.Chess&&id!=primary.Id&&id!=second)continue;
            var p=Get(id)!;
            double skill=o.Activity switch{
                R.Race or R.Chase=>(o.SkyRace?AirSpeed(p,Way.Sword):WalkingPace(p))*(1-.45*p.Fatigue),
                R.Chess=>20+BlendNature(p.Values[4],p.Temper.Prudence),
                R.Skim=>20+BlendNature(p.Values[3],p.Temper.Discipline),
                R.Spell=>1+p.Rank+(p.Path==Discipline.Spell?1:0)+p.Arts.Count*.2,
                _=>0
            };
            double score=skill*(.80+Pick(401)*.001);
            if(score>best){best=score;winner=id;}
        }
        return winner;
    }
    string RambleReason(Outing o,Actor p)=>o.Activity switch{
        R.Talk when o.Host>0=>"登门拜会"+Who(o.Host)+"，相互请益",
        R.Talk=>"轮流论道，交换行旅见闻与百工心得",
        R.Cultivate=>"与同伴静心吐纳，各依当地灵气修炼",
        R.Sense=>"以神识探察四周，互证此地灵气",
        R.Guard=>"为"+p.Name+"护法调息，随后再看能否闭关",
        R.Arts=>"听"+p.Name+"讲解《"+Laws[p.Arts[0]].Name+"》的修行心得",
        R.Spell=>p.Name+"演绎术法，众人比试控灵",
        R.Race=>o.SkyRace?"同伴御剑竞速，相约原路折返":"同伴比试脚程，往来折返",
        R.Chase=>"在空地追逐嬉游，互试身法",
        R.Chess=>p.Name+"与"+Who(o.Members[(o.Members.IndexOf(p.Id)+1)%o.Members.Count])+"对弈",
        R.Tea=>p.Name+"烹茶，围聚闲谈",R.Wine=>"举杯互敬，聊起各自来处",
        R.Qin=>p.Name+"抚琴，同伴静听",R.Poetry=>p.Name+"起句，同伴轮流续诗",
        R.Paint=>p.Name+"写意山水，众人评画",R.Picnic=>"铺席共食，歇脚养神",
        R.Flowers=>"沿林缘寻芳，赏花解闷",R.Stars=>"相约观星，辨认天上星宿",
        R.Shade=>"树荫下歇息，消解一路疲惫",R.Fish=>p.Name+"垂钓，同伴守在岸边",
        R.Skim=>"临水投石，比谁激起的涟漪多",R.Splash=>"在水边嬉戏，互相泼水",
        _=>"与同伴驻足，远眺山水"
    };
    void BeginRamble(Outing o){
        if(!RambleGround(o)){Disband(o,"此处是私人领地，另约地方游玩");return;}
        PlanRambleLeg(o);
        var spot=SurveyRamble(Area[o.Target],Cell(o.Target));
        var p=Presenter(o);
        if(!StillThere(o,spot,p)){
            // The host, participants or landscape can change during the walk.
            o.Activity=o.Stops![o.Stop-1]=R.View;p=Get(o.Leader)!;
        }
        o.Showman=p!.Id;
        o.Stage=OutingStage.Pause;o.PauseStart=Tick;
        TraceParty(o,"leisure",o.Activity.ToString());
        o.ViewCell=o.Activity switch{
            R.Skim or R.Splash or R.Fish=>spot.Water,R.Flowers or R.Shade=>spot.Wood,
            R.View or R.Paint=>spot.Peak>=0?spot.Peak:spot.Water,_=>-1
        };
        o.SkyRace=o.Activity==R.Race&&o.Members.All(id=>Get(id) is {Sword:>0} rider&&FlightLeft(rider,Way.Sword)+1e-8>=2&&!CombatFlightBlocked(rider));
        o.Scene=o.Activity switch{
            R.View=>Pick(3) switch{0=>"相邀看日出",1=>"共赏落霞",_=>"远眺山水"},
            R.Talk when o.Host!=0=>"登门拜访",R.Race when o.SkyRace=>"御剑竞速",_=>null
        };
        o.Winner=ContestWinner(o,p);
        bool linger=o.Activity is R.Chess or R.Cultivate or R.Fish or R.Talk or R.Qin or R.Paint or R.Arts&&
            Chance(Math.Clamp(Disposition(p,Work.Stroll)*.66+(p.Stress>50?20:0),10,80));
        int span=linger?2*Month:Month;
        o.Deadline=Tick+span;
        string note=RambleReason(o,p);
        foreach(int id in o.Members){
            var member=Get(id)!;
            if(o.SkyRace)SpendFlight(member,Way.Sword,2,FlightCapacity(member,Way.Sword));
            Set(member,OutingRole(o,member),span,note);
        }
    }
    void FinishRamble(Outing o){
        var lead=Get(o.Showman)!;
        var spot=SurveyRamble(Area[o.Target],Cell(o.Target));
        if(!RambleGround(o)||!StillThere(o,spot,lead)||o.Activity is R.Fish or R.Splash or R.Skim&&o.ViewCell!=spot.Water||
            o.SkyRace&&o.Members.Any(id=>Get(id)!.Sword==0)){
            Disband(o,"此处情形有变，先散了吧");return;
        }
        string memory=o.ActivityText;
        int months=(int)((o.Deadline-o.PauseStart)/Month);
        if(o.Activity==R.Talk&&o.Host>0){
            var host=Get(o.Host)!;
            Social(Get(o.Leader)!,host,true);
            memory="登门拜访"+host.Name;
        }
        if(o.Activity==R.Fish)memory=o.Winner==0?"垂钓未有鱼汛":lead.Name+"钓得鲜鱼，同席分食";
        else if(o.Activity==R.Arts)memory=lead.Name+"讲解《"+Laws[lead.Arts[0]].Name+"》";
        else if(o.Activity==R.Guard)memory="为"+lead.Name+"护法调息";
        else if(o.Winner>0)memory+="，"+Who(o.Winner)+"胜出";
        for(int i=0;i<o.Members.Count;i++){
            var member=Get(o.Members[i])!;var next=Get(o.Members[(i+1)%o.Members.Count])!;
            SettleRambleMember(o,member,next,lead,months);
        }
        // Sightseeing can be on the bank, not in the water. Use the
        // actual observed cell when it has a name. Keep a generic view
        // without an observed landmark as a simple description.
        int map=Area[o.Target];
        if(o.Activity!=R.View||o.ViewCell>=0){
            var feature=GeoAt(map,o.ViewCell)??GeoAt(map,Cell(o.Target));
            if(feature!=null){
                string near=feature.Kind is GeoKind.Sea or GeoKind.Lake or GeoKind.River?"畔":
                    o.ViewCell>=0&&feature.Kind==GeoKind.Ridge?"下":"";
                memory="在"+feature.Name+near+"，"+memory;
            }
        }
        (o.Memories??=new(4)).Add(memory);
        if(o.Winner!=0&&o.Activity is R.Race or R.Chess or R.Spell or R.Skim)
            AfterContest(o);
    }
    void SettleRambleMember(Outing o,Actor p,Actor next,Actor lead,int months){
        bool quiet=o.Activity is R.Shade or R.Tea or R.Picnic or R.Qin or R.Stars or R.Fish;
        int mood=quiet?3:o.Activity is R.Flowers or R.Poetry or R.Paint or R.Splash or R.Wine?4:2;
        if(o.Winner==p.Id)mood+=2;
        if(o.Activity==R.Fish&&o.Winner>0)mood+=2;
        Change(p,mood);
        p.Stress=Math.Max(0,p.Stress-(quiet?3:o.Activity is R.Guard or R.Cultivate?2:1));
        if(quiet||o.Activity==R.Splash)p.Fatigue=Math.Max(0,p.Fatigue-.08*months);
        if(o.Activity is R.Race or R.Chase&&!o.SkyRace)p.Fatigue=Math.Min(1,p.Fatigue+.035);
        if(o.Activity==R.Talk){
            if(Converse(p,next)){
                TellFriendship(p,next);TellFriendship(next,p);
                ShareLoss(p,next);ShareLoss(next,p);
                ShareField(p,next,true);LearnTrade(p,next,CraftEntry.Meeting);ShareEvidence(p,next);
            }
        }
        if(o.Activity is R.Sense or R.View or R.Paint or R.Stars){
            int cell=Cell(p.Site),map=Area[p.Site];
            Remember(p,new(map,cell,Maps[map].Qi(cell,Tick),Tick));
            if(o.Activity==R.Sense)ShareField(p,next,true);
        }
        double share=o.Activity switch{
            R.Cultivate=>1,R.Guard=>p==lead?1:.25,R.Spell or R.Arts=>.60,
            R.Sense or R.Chase or R.Race=>.25,_=>0
        };
        if(share>0)Practice(p,Rate(p)*months*share/12,months);
        if(o.Activity==R.Spell&&p==lead)p.Spirit=Math.Max(0,p.Spirit-1);
        if(o.Activity==R.Talk||o.Activity==R.Picnic||o.Activity==R.Wine){
            var l=Link(p,next);l.Like=Math.Min(100,l.Like+1);
        }
        if(p!=lead&&o.Activity is R.Arts or R.Guard){
            var l=o.Activity==R.Guard?Link(lead,p):Link(p,lead);
            l.Trust=Math.Min(100,l.Trust+2);
        }
    }
    void AfterContest(Outing o){
        var winner=Get(o.Winner)!;
        int second=o.Members[(o.Members.IndexOf(o.Showman)+1)%o.Members.Count];
        foreach(int id in o.Members){
            if(id==winner.Id||o.Activity==R.Chess&&id!=second&&id!=o.Showman)continue;
            var p=Get(id)!;
            if(HasBehaviorNature(p,"好胜")&&Chance(20))
                Shape(p,Experience.Contest,"进取","游山时"+o.ActivityText+"输给"+winner.Name+"，决心再练",other:winner.Id);
            if(BehaviorNature(p).Drive<65||p.Affinity(winner.Id)>30||BehaviorNature(winner).Authority<65||
                !Chance(PersonalChance(12,p,Work.Revenge)))continue;
            var bond=Link(p,winner);bond.Like=Math.Max(-100,bond.Like-10);bond.Trust=Math.Max(-100,bond.Trust-7);
            Change(p,-6);
            string dispute=p.Name+"与"+winner.Name+"为胜负起了争执";
            o.Memories![^1]+="，"+dispute;
            Shape(p,Experience.Contest,"好胜",dispute,other:winner.Id);
            if(bond.Like<0){Disband(o,dispute+"，不欢而散");return;}
            break;
        }
    }
    void RecallWalk(Outing o,Actor p,bool complete){
        if(o.Memories is not {Count:>0} notes||o.Members.Count<2)return;
        int other=p.Id==o.Leader?o.Members[1]:o.Leader;
        string title="与"+Companions(o,p.Id)+"结伴游山";
        FactOf(p,Deed.Meet,title+"，"+string.Join("、",notes)+(complete?"":"，中途散去"),other,personal:true,companions:o.Members);
        if(complete){
            if(o.Activity==R.Guard&&o.Showman!=p.Id)
                Shape(p,Experience.Bond,"重情","结伴游山时为"+Who(o.Showman)+"护法",other:o.Showman);
            Passing(p,"这一路最难忘的，还是"+notes[^1]+"。");
        }
    }
    void TryGuardedRetreat(Outing o){
        var p=Get(o.Showman)!;
        if(IsPossessed(p)||!CanPrepare(p)||p.Mind.Interrupted||p.Alert!=null||p.Encounter!=null)return;
        Observe(p,response);
        if(!response.Available(Work.Retreat))return;
        var f=p.Mind.Accept(ref response);
        f.Guided=p.Mind.Guided=false;f.Choice=Work.Retreat;
        f.Motive="同伴在旁护法，调息已毕，趁势闭关";
        ActOn(p,f);f.Reason=p.Why;
    }
}
