namespace WenXian.Sim;

public enum FieldErrand { None, Prospect, Home, Sell, Salvage }
public sealed partial class Actor {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public FieldErrand Errand;
}

// All three are current shortfalls (0..100). They are independent of
// strain from conflicting arts. Re-evaluate from the live world on demand.
public readonly record struct CultivationPressure(int Housing,int Stones,int Time,int Target){
    public int Total=>(Housing+Stones+Time+1)/3;
}

public sealed partial class World {
    // Saving for the next real purchase is a preference, never a second
    // reservation. Only money committed to an actual charter is locked.
    Fund? FoundingProject(Actor p){
        foreach(var f in Funds)if(f.Founders.Contains(p.Id))return f;
        return null;
    }
    int HousingBill(Actor p){
        if(!Wild||p.Rank==0||p.BuildingUntil>Tick||Residence(p)!=null)return 0;
        if(FoundingProject(p) is {} project)return project.Short+Math.Max(0,project.LandShort);
        if(p.Cave<0)return MemberOf(p)==null&&C("settle")>0?100:0;
        var cave=Caves[p.Cave];
        return cave.Level<4&&cave.Ask==0?(cave.Level+1)*100:0;
    }
    int TrainingBill(Actor p){
        if(p.Rank>0)return HousingBill(p);
        if(p.Refining||p.End<=Tick+RefiningTicks)return 0;
        int missing=MissingPills(p);
        if(missing==0)return 0;
        var offer=PillOffer;
        // When the treasury has no complete dose, budget for local trade.
        return missing*(offer.Available(missing)?offer.Price:I("pillCost"));
    }
    int StoneTarget(Actor p)=>Math.Max(I("stoneFloor"),TrainingBill(p));
    bool NeedsLivelihood(Actor p)=>Wild&&!p.Child&&(p.Available<StoneTarget(p)||
        p.Rank>0&&!p.Settled&&C("settle")>0);
    static int StonePressure(Actor p,int target)=>p.Available>=target?0:
        (int)Math.Ceiling(100d*(target-p.Available)/target);
    int HousingPressure(Actor p){
        // A bed or personal cave gives lasting shelter. Borrowing a room
        // protects the visitor now but leaves the need for a home of their own.
        if(Residence(p)!=null)return 0;
        if(p.Cave>=0&&Caves.TryGetValue(p.Cave,out var own))return 10*(4-own.Level);
        if(p.BuildingUntil>Tick)return 50;
        if(!p.Moving&&Caves.TryGetValue(p.Site,out var host)&&CaveAccess(p,host))return 50+10*(4-host.Level);
        return 100;
    }
    public CultivationPressure CultivationNeeds(Actor p){
        if(!Wild||p.Child)return default;
        int target=StoneTarget(p);
        return new(HousingPressure(p),StonePressure(p,target),(int)Math.Round(100*TrainingPressure(p)),target);
    }
    string SavingsPurpose(Actor p)=>TrainingBill(p)<=I("stoneFloor")?"日用":p.Rank==0?"筑基丹":
        FoundingProject(p)!=null?"开宗":p.Cave<0?"开府":"扩建洞府";
    public string SavingFor(Actor p){
        if(!Wild||p.Child)return "";
        int target=StoneTarget(p);
        return $"{SavingsPurpose(p)}目标 {target:N0} · 可用 {p.Available:N0} 灵石";
    }
    // Compare the remaining work at this site's rate with the time left
    // before seclusion. Avoid rolling or looking up another actor's plans.
    double TrainingPressure(Actor p){
        if(!Wild||p.Rank>=4||p.Child||p.Refining||p.Xp>=Need(p))return 0;
        double years=Math.Max(1,(p.End-Tick-RetreatTicks(p))/(double)Year);
        return Math.Clamp((Need(p)-p.Xp)/Math.Max(1,Rate(p)*years),0,1);
    }
    double LeisureCost(Actor p)=>CultivationNeeds(p).Total/100d;
    // A field survey looks at landforms, not the mine list. Only a later
    // observation or a letter can put a vein into the prospector's memory.
    int SurveyGround(Actor p,bool rock,bool building=false){
        int map=Area[p.Site],here=ActualCell(p);
        var m=Maps[map];
        if(here<0)return -1;
        int sight=Math.Min(16,Sense(p)),r=rock?2*sight:sight,best=-1,score=int.MinValue;
        uint salt=IdentityRoll(Seed,p.Id,unchecked((int)Tick));
        double heading=IdentityRoll(Seed,p.Id,(int)(Tick/(5*Year)))*Math.Tau/uint.MaxValue;
        var (north,east)=Math.SinCos(heading);
        for(int i=0;i<48;i++){
            uint draw=IdentityRoll((int)salt,i,here);
            int dx=(int)(draw%(2*r+1))-r,dy=(int)((draw>>16)%(2*r+1))-r;
            int distance=dx*dx+dy*dy;
            if(distance<r*r/3||distance>r*r||(uint)(here%m.Width+dx)>=m.Width||(uint)(here/m.Width+dy)>=m.Height)continue;
            int cell=here+dx+dy*m.Width;
            if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell)||m.Steps.Contains(cell)||distance<=sight*sight&&AtMineMouth(map,cell)||
               NearHumanGate(map,cell)||!m.Connected(here,cell))continue;
            int value=distance*25/(r*r)+(int)(draw%23);
            if(rock){
                for(int j=0;j<8;j++){
                    int mid=here+dx/2+dy/2*m.Width;
                    int k=m.Adjacent(mid,j);
                    if(k>=0&&m.DistanceSquared(here,k)<=sight*sight&&m.Cells[k]==(byte)Ground.Peak){value+=45;break;}
                }
                value+=(int)(20*(east*dx+north*dy)/r);
                if(!p.Sights.TryGetValue(((long)map<<32)+m.Zone(cell),out var seen)||seen.Seen<Tick-Year)value+=20;
            }else value+=(int)(Absorption(m.Qi(cell,Tick))*40);
            if(value<=score)continue;
            var at=m.Point(cell);
            // Crossing a mountain pass while scouting is legal. Requiring a
            // campsite here excluded almost the entire sight radius of a mine.
            if(!rock&&!AllowsLeisure(p,map,at.X,at.Y)||!GroundClear(map,at.X,at.Y,at.X,at.Y))continue;
            if(building&&!PlotFree(map,CaveBase(1,at.X,at.Y)))continue;
            best=cell;score=value;
        }
        return best<0?-1:Locate(map,best);
    }
    bool NearHumanGate(int map,int cell){
        foreach(int g in HumanMountainGates)
            if(Area[g]==map&&Maps[map].DistanceSquared(cell,Cell(g))<=9)return true;
        return false;
    }
    bool ErrandTrip(Actor p,int site,FieldErrand purpose,string reason){
        if(site<0||!Go(p,site,reason,purpose==FieldErrand.Prospect?JourneyPurpose.Mining:JourneyPurpose.Routine))return false;
        p.Errand=purpose;return true;
    }
    // Ask acquaintances, not the world index. A reply travels through the
    // same message network and carries only what the sender actually knows.
    void AskMiner(Actor p){
        if(Solitary(p)||p.Links.Count==0)return;
        int seen=0;
        foreach(int id in p.Links.Keys){
            if(++seen>16)break;
            if(Get(id) is not {} peer||peer.Child||Solitary(peer)||IsPossessed(peer)||!KnownGuest(p,peer)||
               !CanMessage(p,peer.Site)||!CanMessage(peer,p.Site)||Shuns(p,id)||Shuns(peer,p.Id))continue;
            foreach(var news in peer.Prospects.Values){
                if(news.Mouth<0||p.Prospects.ContainsKey(news.Site)||!SameLand(p.Site,news.Mouth))continue;
                if(!WillTell(peer,p))break;
                FieldMail.Add(new(p.Id,Tick+HelpDelay(p,peer)+HelpDelay(peer,p),Mine:news,From:id));
                return;
            }
        }
    }
    bool SeekOre(Actor p){
        if(C("mineWill")==0||Mines.Count==0||p.LastSurvey>0&&Tick-p.LastSurvey<Year||p.Wards is {Count:>0}||InCampaign(p)||
           IsGreatWild(Area[p.Site])||p.Worked>0||Tick==0||NeedsRestoring(p)||
           C("yield0")+C("yield1")+C("yield2")+C("yield3")==0)return false;
        // A survey is just one possible way to earn money. Do not send a
        // whole cohort on the same day, even when they all start penniless.
        uint roll=IdentityRoll(Seed,p.Id,unchecked(81721+(int)(Tick/Month)));
        bool local=p.Prospects.Values.Any(v=>v.Mouth>=0&&SameLand(p.Site,v.Mouth));
        if(roll%100>=(local?7:p.Rank>0?66:38)*C("mineWill")/76)return false;
        p.LastSurvey=Tick;
        if(!local)AskMiner(p);
        int site=SurveyGround(p,true);
        return ErrandTrip(p,site,FieldErrand.Prospect,"为"+SavingsPurpose(p)+"筹资，沿山势探寻灵石矿");
    }
    // A seller can visit a familiar craftsperson. A sale is possible only
    // at the same counter and the buyer still makes their normal decision.
    bool SeekCustomer(Actor p){
        if(!HasFairGoods(p)||Solitary(p)||p.Links.Count==0||p.Party!=null||p.Wards is {Count:>0})return false;
        int map=Area[p.Site],radius=Sense(p),seen=0;
        foreach(int id in p.Links.Keys){
            if(++seen>16)break;
            if(Get(id) is not {} q||p.Site==q.Site||!KnownGuest(p,q)||q.Child||q.Moving||IsPossessed(q)||
               Shuns(p,id)||Shuns(q,p.Id)||!Within(p,q,radius)||!Detect(p,q)||IndoorAt(q)!=null||
               OnPassage(q)||!AllowsLeisure(p,map,q.X,q.Y)||FairInterest(q,p,Month)==0)continue;
            if(ErrandTrip(p,q.Site,FieldErrand.Sell,"携余货前往"+q.Name+"处交易，筹措"+SavingsPurpose(p)+"所需灵石")){
                p.CallingOn=id;return true;
            }
        }
        return false;
    }
    void FinishErrand(Actor p){
        var trip=p.Errand;
        int contact=p.CallingOn;
        if(trip==FieldErrand.Prospect){
            int known=p.Prospects.Count;
            ObserveField(p);
            Set(p,Work.Rest,1,p.Prospects.Count>known?"发现矿脉，查看矿口":"已勘察附近山势，另作打算");
        }else if(trip==FieldErrand.Salvage){
            bool safe=IsGreatWild(Area[p.Site])&&WildThreat(p)==null&&Mountains!.Fighters.GetValueOrDefault(p.Id)?.Loss is not >.4;
            Set(p,Work.Rest,8,safe&&GatherWild(p)==""?"收好兽巢旁的遗材，准备带回出售":"未能拾取遗材，准备回界");
        }else if(trip==FieldErrand.Home){
            Set(p,Work.Rest,1,"已到预选之地，查看能否安家");
        }else{
            Set(p,Work.Rest,Month,"到达约见处，等候交易");
            RefreshOffers(p);
            // Use the same local counter as an ordinary purchase. Both
            // parties must still be present and willing to trade.
            if(Get(contact) is {} buyer&&buyer.Site==p.Site&&OpenShop(buyer)&&IndoorAt(buyer)==null&&
               !Shuns(p,contact)&&!Shuns(buyer,p.Id)&&HasFairGoods(p))
                SeekGoods(buyer);
        }
    }
    bool ClearPassage(Actor p){
        if(p.TaskMine>=0||p.Cargo.Count>0||OutdoorPost(p)||LodgingAt(p)!=null||
           IsGreatWild(Area[p.Site])||!OnPassage(p))return false;
        if(p.Settled&&Willing(p,Work.Return)&&Go(p,p.Home,"离开通道，回住处修行"))return true;
        int site=SurveyGround(p,false);
        if(site<0){
            int map=Area[p.Site];
            int cell=FindLeisureClearing(map,ActualCell(p),(x,y)=>AllowsLeisure(p,map,x,y));
            if(cell>=0)site=Locate(map,cell);
        }
        return site>=0&&Go(p,site,"让开通路，另寻清静处修行");
    }
}
