namespace WenXian.Sim;

public sealed partial class Sect {
    // Keep the agreement tied to the person, not to a replacement owner.
    public Dictionary<int,int> Neighbors=[];
}
public sealed partial class World {
    bool AskForPlot(Actor p){
        if(CanBuild(p,p.Site))return true;
        var m=Maps[Area[p.Site]];int k=Cell(p.Site);
        if(m.Cells[k]==0||m.OccupiedPlots.Contains(k))return false;
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=Area[p.Site]||!s.Land.Contains(k)||MemberOf(p)==s||s.Permits.Contains(p.Id))continue;
            if(Get(s.Leader) is not {} head||!CanMessage(p,head.Site)||
                !Chance(15+head.Affinity(p.Id)/2+(Friendly(head,p)?40:0)-Ambition(head)/3))return false;
            s.Permits.Add(p.Id);
        }
        return CanBuild(p,p.Site);
    }
    Cave? NeighboringOwner(Region m,int center,Fund f){
        // Every cell has at most one address. Look up existing addresses
        // only, without interning hundreds of sites at every annual review.
        // Caves is ordered by site: the lowest eligible site must still win.
        Cave? first=null;
        int x=center%m.Width,y=center/m.Width;
        int left=Math.Max(0,x-10),right=Math.Min(m.Width-1,x+10);
        for(int v=Math.Max(0,y-10);v<=Math.Min(m.Height-1,y+10);v++){
            int remaining=100-(v-y)*(v-y);
            for(int u=left;u<=right;u++){
                if((u-x)*(u-x)>remaining||!m.Addresses.TryGetValue(v*m.Width+u,out int site)||
                    first!=null&&site>=first.Site||!Caves.TryGetValue(site,out var c)||
                    c.Owner<=0||f.Founders.Contains(c.Owner)||MemberOf(Get(c.Owner)!)!=null)continue;
                first=c;
            }
        }
        return first;
    }
    // The elected leader may wait for a settlement. No property changes hands here.
    bool BeforeOpening(Fund f,Actor p){
        if(f.Purchases.Count>0)return true;
        int map=Area[f.Site];var m=Maps[map];int center=Cell(f.Site);
        // A cave cannot double as the main hall's foundation. Keep the plan
        // unsigned for the annual resurvey.
        if(m.OccupiedPlots.Contains(center))return true;
        var cave=NeighboringOwner(m,center,f);
        if(cave!=null&&Get(cave.Owner) is {} owner&&Chance(Ambition(p))&&Might(owner)>Might(p)&&
            CanBuild(p,p.Site)&&p.Site!=f.Site&&
            (!f.Autonomous||Area[p.Site]==map&&FoundingRoom(map,Cell(p.Site),f)&&FreeCourtSquare(map,Cell(p.Site)))&&Chance(40)){
            if(f.RecheckPlot>0)f.RecheckPlot=0;
            f.Site=p.Site;FactOf(p,Deed.FoundSect,"不愿与洞主争地，改择山门");return false;
        }
        foreach(var other in Sects.Values){
            if(Area[other.Site]!=map||Get(other.Leader) is not {} q||!other.Has(Hall.Store))continue;
            int reach=10*(m.Width+1);
            if(other.Land.Count==0||other.Land.Min>center+reach||other.Land.Max<center-reach)continue;
            var plots=TerrainBrush.Rows(m,center,10).SelectMany(span=>Enumerable.Range(span.left,span.right-span.left+1))
                .Where(k=>m.DistanceSquared(center,k)<=100&&SalePlot(other,m,k)).ToArray();
            if(plots.Length==0||!Chance(25+Ambition(p)/2))continue;
            if(!Chance(55+q.Affinity(p.Id)/2-Ambition(q)/2)){
                if(Chance(30))return false;
                continue;
            }
            foreach(int k in plots)Negotiate(f,Locate(map,k),other.Site,Math.Max(1,(int)Math.Ceiling(m.Qi(k,Tick))),false);
            FactOf(p,Deed.FoundSect,"与"+other.Name+"谈妥地价，另筹购地款");
            Shape(p,Experience.Interest,"圆滑","与"+other.Name+"谈妥山门用地价格",other:other.Leader);
        }
        return true;
    }
    void MeetOwners(Sect s,Actor leader){
        int map=Area[s.Site];
        for(int i=0;i<Caves.Count;i++){
            var at=Locations[Caves.GetKeyAtIndex(i)];
            if(at.Map!=map||!s.Land.Contains(at.Cell))continue;
            var c=Caves.GetValueAtIndex(i);
            int k=at.Cell;
            if(Get(c.Owner) is not {} owner||
                MemberOf(owner)!=null||s.Neighbors.GetValueOrDefault(c.Site)==owner.Id)continue;
            s.Neighbors[c.Site]=owner.Id;
            double ratio=(SectPower(s)+1)/(Power(owner)+1);
            var n=leader.Temper;
            double pressure=PersonalChance(21+Calling(leader)+Math.Clamp(Math.Log(ratio)*10,-35,35)-leader.Affinity(owner.Id)/3,
                50+.12*(leader.Values[5]-50),.40*(100-n.Mercy)+.30*n.Authority+.30*(100-n.Fairness));
            if(!owner.Child&&AtSect(owner,s)&&Chance(35+leader.Affinity(owner.Id)/3)&&
                Chance(JoinWill(owner,40+owner.Affinity(leader.Id)/2))&&Recruit(s,owner)&&Admit(s,owner))continue;
            if(!owner.Child&&Chance(pressure)){
                bool yield=Chance(25+Math.Log(ratio)*12-Ambition(owner)/3);
                if(yield||Chance(pressure/2)&&Might(leader)*(80+Pick(41))>Might(owner)*(80+Pick(41))){
                    Relinquish(owner);c.Donated=s.Site;Change(owner,-15);
                }else s.Land.Remove(k);
            }else s.Permits.Add(owner.Id);
        }
    }
    bool DisposeSpareHome(Actor p){
        var s=MemberOf(p);
        if(p.Cave<0||p.CaveHome||s==null||Residence(p)==null||Caves[p.Cave].Ask>0||!Chance(9))return false;
        foreach(int id in p.Links.Keys){
            if(Get(id) is not {} q||q.Cave>=0||!Friendly(p,q)||!CanMessage(p,q.Site))continue;
            if((q.Child||p.Affinity(id)>80)&&Chance(30+q.Affinity(p.Id)/2)&&Relinquish(p,q))return true;
        }
        if(!Chance(PersonalChance(30,50,
            .65*p.Temper.Giving+.35*p.Temper.Loyalty))||!Relinquish(p,donation:s))
            return !p.Withhold&&SetCaveListing(p,p.Cave,Caves[p.Cave].Level*100);
        Shape(p,Experience.Interest,"无私","将私人洞府捐给"+s.Name,2,s.Leader);return true;
    }
    void Rehouse(Sect s){
        foreach(int id in s.Roster){
            if(s.Leader==id||Get(id) is not {} p||p.CaveHome||Residence(p)!=null)continue;
            var b=(s.Elders.Contains(id)?s.Vacancy(Hall.Elder):null)??s.Vacancy(Hall.Dorm);
            if(b==null)continue;
            b.Residents.Add(id);members[id]=(s,b);SyncHome(p);
        }
    }
}
