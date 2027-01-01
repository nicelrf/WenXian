namespace WenXian.Sim;

public record MarchState(double Loss,int LastHit);
public sealed partial class Campaign {
    public int HallTarget=-1;
    public bool Breached;
    public long LootCoins,LootGoods;
    public int Front=-1,Hold,Reentries,ReliefLimit;
    public WarAlarm AlarmA=new(),AlarmB=new();
    public long CallUntil;
    public SortedDictionary<int,MarchState> Vanguard=[];
    [System.Text.Json.Serialization.JsonIgnore] public int FocusSite=>Front>=0?Front:Site;
    public bool Marching(int id)=>Contains(id)&&(!Spent.Contains(id)||Vanguard.ContainsKey(id));
    public int Mine=-1;
    public int Id,Site,Attacker,Defender,Limit,PresentA,PresentB,WinsA,WinsB,Bouts,Deaths,LostA;
    public long Start,Clash,End;
    public bool Shared;
    public double LossA,LossB;
    public string Cause="";
    public List<int> SideA=[],SideB=[];
    public HashSet<int> Spent=[];
    public bool Contains(int who)=>SideA.Contains(who)||SideB.Contains(who);
}
public sealed partial class World {
    public int CampaignSeq;
    public long WarDuels;
    public List<Campaign> Campaigns=[];
    public bool InCampaign(Actor p){
        foreach(var c in Campaigns)if(c.Marching(p.Id))return true;
        return false;
    }
    bool ResumingMarch(int id){
        foreach(var c in Campaigns)if(c.Vanguard.ContainsKey(id))return true;
        return false;
    }
    public Campaign? WarOf(Sect a)=>Campaigns.Find(c=>c.Participates(a.Id));
    public bool AtWar(Sect a,Sect b)=>a!=b&&AtWar(a,b,Treaty(a,b));
    bool AtWar(Sect a,Sect b,Border? edge)=>edge?.War==true||
        WarOf(a) is {} war&&war.Participates(b.Id)&&war.Attacks(a.Id)!=war.Attacks(b.Id);
    public string WarBlock(Sect a,Sect b){
        var block=TreatyBlock(a,b);
        if(block!="")return block;
        if(Bound(a,b))return "护宗契约未解";
        if(a.Charter!=null)return "附庸须先独立才能出征";
        if(a.Declining)return "大殿未复，暂不能出征";
        if(WarOf(a)!=null||WarOf(b)!=null)return "一方已有战事";
        var r=Treaty(a,b);
        if(r?.Allied==true)return "须先解除盟约";
        if(r?.PeaceUntil>Tick)return "休兵期尚余 "+MonthsLeft(r.PeaceUntil,Tick);
        return "";
    }
    int WarObjective(Sect a,Sect b,int requested,out int hall){
        hall=-1;
        int map=Area[a.Site];var m=Maps[map];
        if(requested>=0)return ValidSite(requested)&&Area[requested]==map&&m.OpenGround(Cell(requested))?requested:-1;
        int home=Cell(a.Site),gate=Cell(b.Site);
        bool Suitable(int k)=>m.OpenGround(k)&&!m.OccupiedPlots.Contains(k);
        bool Exposed(int cell){
            foreach(var (l,h) in TerrainBrush.Rows(m,cell,3))for(int k=l;k<=h;k++)
                if(m.OccupiedPlots.Contains(k))return false;
            return true;
        }
        int claim=a.Claims.Intersection(b.Land).Where(k=>Suitable(k)&&Exposed(k)).OrderBy(k=>m.DistanceSquared(k,home)).FirstOrDefault(-1);
        if(claim>=0)return Locate(map,claim);
        // Choose open ground in front of the hall, outside the roof and plots.
        int best=-1,score=int.MaxValue;
        var town=m.Point(gate);
        foreach(var (first,last) in TerrainBrush.Rows(m,gate,6))for(int cell=first;cell<=last;cell++){
            if(!Suitable(cell)||cell==gate||!m.Connected(cell,gate))continue;
            var xy=m.Point(cell);
            int value=Math.Abs(xy.Y-town.Y-96)*3+Math.Abs(xy.X-town.X+64);
            if(m.DistanceSquared(home,cell)>m.DistanceSquared(home,gate))value+=20;
            if(!Exposed(cell))value+=1000;
            if(value<score){best=cell;score=value;}
        }
        if(best>=0&&b.Has(Hall.Main))hall=b.Site;
        return best<0?-1:Locate(map,best);
    }
    public bool DeclareWar(Sect a,Sect b,string cause="两宗争衡",int site=-1){
        if(WarBlock(a,b)!="")return false;
        int field=WarObjective(a,b,site,out int hall);
        if(field<0)return false;
        var r=Relations(a.Site,b.Site);
        var c=new Campaign{Id=++CampaignSeq,Site=field,HallTarget=hall,Attacker=a.Id,Defender=b.Id,Start=Tick,
            Mine=site<0?-1:Mines.Values.FirstOrDefault(m=>m.Mouth==site)?.Site??-1,Cause=cause,Limit=I("warParty"),
            ReliefLimit=Math.Min(24-I("warParty"),I("warRelief")),CallUntil=Tick+Month*I("warMuster")};
        c.End=c.CallUntil+Month*I("warDuration")+SiegeAllowance(b);
        PlanSiege(c,a,b);
        CancelPair(a,b);
        if(cause==OldGrudge)r.GrudgeSpent=true;
        r.War=true;r.Event=cause;r.Next=c.End;AdjustTrust(r,-40);Campaigns.Add(c);
        RecallGifts(a,"宗门出征");RecallGifts(b,"山门遇袭");
        bool former=Annals.Exists(e=>e.Category is "结盟" or "入盟"&&
            (e.Court==a.Id&&(e.Peer==b.Id||e.OtherCourts?.Contains(b.Id)==true)||
             e.Court==b.Id&&(e.Peer==a.Id||e.OtherCourts?.Contains(a.Id)==true)));
        string objective=c.Mine>=0?"，争夺"+Mines[c.Mine].Name:"";
        WarEntry(c,$"{a.Name}因{cause}向{(former?"昔日盟友":"")}{b.Name}宣战"+objective,a.Leader);
        return true;
    }
    public string WarPhase(Campaign c)=>BattleArray(c,true) is {Formation:{} f}?"破阵中 · 余"+f.Alive+"座":c.Hold>0?"夺取据点":ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.Chase!=null)?"追击":
        c.AlarmA.Pending||c.AlarmB.Pending?"传警":c.AlarmA.Relief.Concat(c.AlarmB.Relief).Any(c.Marching)?"驰援":c.Front>=0?"遭遇战":
        c.PresentA>0&&c.PresentB>0?"争夺中":c.Bouts>0?(c.Vanguard.Keys.Any(c.SideA.Contains)?"继续推进":"回防"):c.SideA.Count==0?"征召":"进军";
    // Re-sending the same order every ten ticks is not a new decision. A
    // change in loyalty or in the facts can still move someone past the line.
    bool AnswersCall(Campaign c,Sect s,Actor p,bool ally=false,bool offensive=false){
        bool attack=offensive||s.Id==c.Attacker;
        var n=p.Temper;
        double motive=attack
            ?.30*n.Courage+.25*n.Drive+.25*(100-n.Mercy)+.20*n.Loyalty
            :.25*n.Courage+.40*n.Loyalty+.20*n.Giving+.15*(ally?n.Honesty:n.Family);
        double basis=ally?65+(p.Belonging-60)*.8+Regard(p,s.Leader)*.25:
            68+(p.Belonging-60)*.65+p.Affinity(s.Leader)/3;
        double rate=PersonalChance(basis+(!attack&&p.Aim==Aspiration.GuardCourt?16:0),50+.15*(p.Values[attack?3:7]-50),motive);
        return IdentityRoll(Seed,p.Id,unchecked(87261+31*c.Id))%10000<100*rate;
    }
    void Muster(Campaign c,Sect s,List<int> force){
        if(force.Count>=c.Limit+(force==c.SideB?c.AlliedCount()+c.AlarmB.Relief.Count:c.WingCount()+c.AlarmA.Relief.Count))return;
        bool attack=s.Id==c.Attacker;
        var available=s.Roster.Select(Get).OfType<Actor>().Where(p=>!IsPossessed(p)&&p.End>Tick&&OpenShop(p)&&
            p.DuelReady<=Tick&&!p.Mind.Interrupted&&!p.Guard&&p.Cargo.Count==0&&!InCampaign(p)&&
            !c.Contains(p.Id)&&p.Wards is not {Count:>0}&&Area[p.Site]==Area[c.Site]&&Armed(p))
            .OrderBy(p=>attack?0:Maps[Area[p.Site]].DistanceSquared(Cell(p.Site),Cell(s.Site))/25)
            .ThenByDescending(Might).ThenBy(p=>p.Id);
        foreach(var p in available){
            if(p.Id!=s.Leader&&!s.Elders.Contains(p.Id)&&!AnswersCall(c,s,p))continue;
            int post=WarPost(c,p);
            if(p.Site!=post&&Next(p,post)<0)continue;
            force.Add(p.Id);
            FactOf(p,Deed.Membership,"应"+s.Name+"征召，"+(attack?"奔袭":"驰援")+Place(c.Site),personal:true);
            if(force.Count>=c.Limit+(force==c.SideB?c.AlliedCount()+c.AlarmB.Relief.Count:c.WingCount()+c.AlarmA.Relief.Count))break;
        }
    }
    void AdvanceDiplomacy(){
        if(Campaigns.Count==0)return;
        foreach(var c in Campaigns.ToArray()){
            if(!Campaigns.Contains(c))continue;
            var a=CourtById(c.Attacker)!;var b=CourtById(c.Defender)!;
            if(Tick<c.CallUntil&&(Tick==c.Start+1||(Tick-c.Start)%10==0)){
                Muster(c,a,c.SideA);Muster(c,b,c.SideB);
            }
            if(Tick>=c.End){
                if(!ActiveDuels.Any(d=>d.CampaignId==c.Id))CloseWar(c);
                continue;
            }
            if(Tick==c.Start+1||(Tick-c.Start)%10==0){
                CallLeague(c,b);
                if(Tick>c.Start)SeekWings(c,a,b);
            }
            Relay(c,a,c.AlarmA,c.SideA);Relay(c,b,c.AlarmB,c.SideB);
            AdvanceMarch(c,a,b);
        }
    }
    void CountWarDuel(Duel d){
        if(Campaigns.Find(w=>w.Id==d.CampaignId) is not {} c)return;
        c.Bouts++;
        if(c.Aid.Count+c.Wings.Count>0){
            foreach(var unitAid in c.Aid.Values.Concat(c.Wings.Values))
                if(unitAid.Fighters.Contains(d.First)||unitAid.Fighters.Contains(d.Second))unitAid.Fought=true;
        }
        if(d.Fallen>0){c.Deaths++;if(c.SideA.Contains(d.Fallen))c.LostA++;
            if(c.Column(c.HomeCourt(d.Fallen)) is {} unitLost)unitLost.Fallen++;}
        if(d.Unit is {} unit){
            if(unit.Red)c.LossA+=unit.Loss-unit.PriorLoss;else c.LossB+=unit.Loss-unit.PriorLoss;
            if(d.Winner!=0){if(unit.Red)c.WinsB++;else c.WinsA++;}
            return;
        }
        if(c.SideA.Contains(d.Winner))c.WinsA++;
        if(c.SideB.Contains(d.Winner))c.WinsB++;
    }
    public bool EndWar(Campaign c){
        if(!Campaigns.Contains(c))return false;
        CloseWar(c,"天道调停，双方撤军");return true;
    }
    void CampaignTerrainChanged(int map){
        foreach(var c in Campaigns.Where(c=>Area[c.Site]==map&&(!Maps[map].OpenGround(Cell(c.Site))||ActiveDuels.Any(d=>d.CampaignId==c.Id&&!Maps[map].OpenGround(Cell(d.Site))))).ToArray())
            CloseWar(c,"地形突变，战场不复存在");
    }
    void CloseWar(Campaign c,string reason="",bool taken=false){
        if(!Campaigns.Contains(c))return;
        if(Control is {} orders&&orders.ArrayCampaign==c.Id)orders.ArrayCampaign=orders.ArrayCorner=0;
        bool negotiated=reason!="";
        var atPost=ObserveMarch(c).Where(s=>s.Goal<=105&&(s.Fighting||c.Vanguard.ContainsKey(s.Person.Id)||
            taken&&s.Red||!s.Red&&c.Bouts>0)).Select(s=>s.Person.Id).ToHashSet();
        if(taken){
            int map=Area[c.Site];
            var post=Sites[c.Site];
            foreach(int id in c.SideB){
                if(!c.Spent.Contains(id)||Get(id) is not {} defender||defender.End<=Tick||OnMap(defender)!=map)continue;
                var foot=MotionAt(defender);
                if(!foot.Airborne&&LengthOf(foot.X-post.X,foot.Y-post.Y)<=150&&Sight(map,foot.X,foot.Y,post.X,post.Y))
                    atPost.Add(id);
            }
        }
        EndField(c,true,atPost:atPost);
        foreach(var d in ActiveDuels.Where(d=>d.CampaignId==c.Id).ToArray())Disengage(d,true);
        var a=CourtById(c.Attacker)!;var b=CourtById(c.Defender)!;
        var r=Relations(a.Site,b.Site);
        int gained=0;
        if(reason==""){
            Sect? winner=taken?a:c.SideA.Count>0?b:null;
            if(winner!=null){
                var loser=winner==a?b:a;
                foreach(int id in taken?c.SideA:c.SideB)if(Get(id) is {} hero&&MemberOf(hero)?.Id==c.HomeCourt(id))Attach(hero,4);
                if(taken&&c.Mine<0&&Area[a.Site]==Area[b.Site]&&Area[a.Site]==Area[c.Site]&&!winner.Declining){
                    var m=Maps[Area[a.Site]];
                    foreach(int k in winner.Claims.Intersection(loser.Land)){
                        if(!m.OccupiedPlots.Contains(k)&&k!=Cell(loser.Site)){
                            loser.Land.Remove(k);winner.Land.Add(k);gained++;
                        }
                        winner.Claims.Remove(k);
                    }
                    loser.Claims.ExceptWith(winner.Land);
                    if(gained>0){ConstructionRevision++;RebuildPaths(Area[a.Site]);}
                }
                int defending=c.SideB.Count,fallen=c.Deaths-c.LostA;
                bool repelled=!taken&&defending>fallen&&c.WinsB>0&&
                    !c.SideA.Any(id=>c.Marching(id)&&Get(id) is {} p&&MemberOf(p)?.Id==c.HomeCourt(id));
                reason=taken?winner.Name+(defending==0?"占下无人驻防的据点":"夺下据点"):
                    defending==fallen?NoSurvivingDefense(defending):
                    repelled?winner.Name+"守住据点，击退来敌":a.Name+"未能占住"+b.Name+"的据点";
                reason+=gained>0?$"，接收{gained}格争地":"，疆界未变";
                int victors=taken?c.SideA.Count:c.SideB.Count,opponents=taken?c.SideB.Count:c.SideA.Count;
                if((taken&&c.WinsA>0||repelled)&&victors>0&&victors<opponents)reason+=$"，以{victors}人胜{opponents}人";
                if(!taken&&c.Aid.Values.Any(f=>f.Fought))
                    reason+="，"+string.Join("、",c.Aid.Where(k=>k.Value.Fought).Select(k=>Dynasties[k.Key].Name))+"援军曾参战助守";
                if(taken)reason+=ResolveBreach(c,winner,loser);
                if(taken&&c.Mine>=0&&Mines.TryGetValue(c.Mine,out var mine)&&mine.Mouth==c.Site&&mine.Flags.Contains(loser.Site)){
                    RemoveFlag(loser,mine);
                    // Victory enforces withdrawal only. The winner must still post its own flag in person.
                    reason+="，"+loser.Name+"撤去"+mine.Name+"的矿旗";
                    var note=MineObservation(mine);
                    Broadcast(a,note);Broadcast(b,note);
                }
            }else reason=c.Bouts==0?"无人接战，撤军":"胜负未分，维持原界";
        }
        foreach(int id in c.SideA.Concat(c.SideB)){
            if(!atPost.Contains(id)||Get(id) is not {} witness||witness.End<=Tick)continue;
            bool attacker=c.SideA.Contains(id);
            string result=negotiated?"在阵前得知撤兵，战事告一段落":taken?(attacker?"随军占住据点":"亲见据点失守"):
                attacker?"随军撤离，未能占住据点":"留守至收兵，据点仍在守军手中";
            string role=c.Spent.Contains(id)?"在"+Place(c.Site)+"一带参战":"到"+Place(c.Site)+(attacker?"随军进驻":"驻守");
            LifeEvent(witness,Deed.Duel,role+"，"+result,
                negotiated?"阵前总算传来撤兵的消息。":taken&&attacker?"这处据点总算站住了，回想一路的交锋，手心还是发紧。":
                taken?"据点已经失守，先找安全的地方重整。":attacker?"这回得撤。先和身边的人一道退回去。":"打到收兵，脚下这处据点还在。");
        }
        SettleColumns(c,b);
        reason+=SiegeResult(c);
        if(c.LootCoins>0||c.LootGoods>0)reason+=$"。两军缴获 {c.LootCoins}灵石、实物{c.LootGoods}";
        if(a.Debate is {Action:Policy.Peace} peace&&peace.Target==b.Id)a.Debate=null;
        r.War=false;r.Event=reason;r.PeaceUntil=r.Next=Tick+Year*I("warTruce");
        WarEntry(c,$"{a.Name}与{b.Name}停战。{reason}。"+(c.Deaths==0?"无人阵亡":$"共 {c.Deaths} 人阵亡"),
            totals:new(c.SideA.Count,c.SideB.Count,c.LostA,c.Deaths-c.LostA,c.Cause,reason){Aid=c.Allies(),Wings=c.OffensiveRoll()});
        Campaigns.Remove(c);
        foreach(int id in c.SideA.Concat(c.SideB)){
            if(Get(id) is not {} p||p.End<=Tick||MemberOf(p)?.Id!=c.HomeCourt(id))continue;
            if(IsPossessed(p)){
                if(c.Vanguard.TryGetValue(id,out var prior)&&prior.Loss>0&&p.Encounter==null){
                    p.DuelReady=Tick+Month*I("duelWait");
                    Wound(p,prior.LastHit,prior.Loss);WoundAlert(p);
                }
                continue;
            }
            p.WarReturn=c.HomeCourt(id);
            // Only change the routes of fighters still under orders. Wounded
            // and pursuit participants have their own recovery schedules.
            if(!c.Marching(id)||p.Encounter!=null)continue;
            if(IsMarcher(p)){
                if(!HaltOnRoad(p)){
                    p.Act=Work.Return;p.Focus=p.Home;p.Why="战事已了，落地后归宗";continue;
                }
            }else if(!OpenShop(p))continue;
            if(c.Vanguard.TryGetValue(id,out var veteran)){
                p.DuelReady=Tick+Month*I("duelWait");
                if(veteran.Loss>0){
                    Wound(p,veteran.LastHit,veteran.Loss);WoundAlert(p);continue;
                }
            }
            p.WarReturn=0;
            if(p.Home==p.Site||!Go(p,p.Home,"战事已了，归宗"))Set(p,Work.Rest,Month,"战事已了，歇息调养");
        }
    }
}
