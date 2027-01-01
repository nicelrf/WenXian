using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed class Distress {
    public double Stamina,Health;
    public int Shore=-1,Swam;
    public List<Rescuer> Help=[];
}
public record Rescuer(int Person,long Due,int Bank,bool Arriving=false);
public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("water")]
    [JsonIgnore,JsonPropertyName(nameof(Water))] public Distress? Water {get;set{field=value;ChangedActivity();}}
    public int RescueBank=-1;
    public List<Rescuer>? CaveHelp;
    public List<int>? Biographies;
}
public sealed partial class World {
    public SortedDictionary<int,List<int>> LostBooks=[];
    internal void RestoreField(){
        CheckRescues();
        ValidateSurveys();
        ValidateFoundingPartners();
        foreach(var a in People)if(a.Act==Work.Construct&&!a.Moving&&MemberOf(a)?.SiteWork?.Builder!=a.Id)
            throw new InvalidDataException("修士没有对应的营建差事");
        foreach(var a in People)foreach(int id in a.Pierced.Keys)Get(id)?.Observers.Add(a.Id);
        foreach(var c in Caves.Values){
            if(c.Level is <1 or >4||!ValidSite(c.Site)||c.Owner>0&&Get(c.Owner)?.Cave!=c.Site||
                !Maps[Area[c.Site]].OccupiedPlots.Add(Cell(c.Site)))throw new InvalidDataException("洞府归属异常");
            if(c.Ask<0||c.Ask>0&&(Get(c.Owner) is not {} owner||owner.Child||c.Donated>=0))
                throw new InvalidDataException("洞府挂单异常");
            if(c.Ask>0)IndexCaveListing(c);
        }
        foreach(var v in Mines.Values){
            if(v.Grade is <0 or >3||v.Size is <0 or >2||v.Remaining<0||v.Remaining>v.Full||v.Workers.Count>v.Capacity||
                v.Workers.Any(id=>Get(id)?.InMine!=v.Site)||v.Queue.Any(id=>Get(id)?.QueueMine!=v.Site)||
                v.Flags.Any(id=>!Sects.ContainsKey(id))||v.Manager>=0&&!v.Flags.Contains(v.Manager))throw new InvalidDataException("矿脉记录异常");
        }
        // Verify all reserved balances in a single pass over the pledges.
        Dictionary<int,int> reserved=[];
        foreach(var f in Funds)foreach(var x in f.Promises)
            reserved[x.Person]=checked(reserved.GetValueOrDefault(x.Person)+(x.Fee+x.Extra));
        foreach(var p in People)if(!Enum.IsDefined(p.Errand)||p.LastSurvey<0||p.LastSurvey>Tick||p.MineRetryAt<0||p.MineRetryAt>Tick+Year+Year/2||p.Reserved<0||p.Available<0||p.Reserved!=reserved.GetValueOrDefault(p.Id)||
            p.CaveDelays>MaxCaveDelays||p.CaveDelays!=0&&(p.BuildingUntil<=Tick||p.BuildingUntil>Tick+Month)||
            p.CaveRetryAfter<0||p.CaveRetryAfter>Tick+Year||p.CaveRetryAfter>Tick&&p.BuildingUntil>0||
            p.InMine>=0&&(!Mines.TryGetValue(p.InMine,out var v)||!v.Workers.Contains(p.Id))||p.Cave>=0&&Caves.GetValueOrDefault(p.Cave)?.Owner!=p.Id)
            throw new InvalidDataException("修士财产或所在矿洞异常");
    }
    internal void RebuildPaths(int map,bool bridge=false,Sect? target=null,bool changingTerrain=false){
        var m=Maps[map];
        var previous=m.Steps.Count==0?null:new HashSet<int>(m.Steps);
        m.Steps.Clear();
        // Parent chains are consumed before surveying the next court.
        // Reuse the scratch space, never the connectivity verdict.
        Dictionary<int,int> seen=[];
        Queue<int> dry=[];
        HashSet<int> required=[];
        foreach(var s in Sects.Values.Where(s=>Area[s.Site]==map)){
            var old=s.Trail;s.Trail=[];s.Broken=false;
            if(s.WorkSteps is {} access){
                access.RemoveWhere(k=>!s.Land.Contains(k)||m.OpenGround(k));
                foreach(int k in access){
                    old.Add(k);s.Trail.Add(k);m.Steps.Add(k);
                    if(m.Cells[k]==0)m.Bridges.Add(k);
                }
                if(access.Count==0)s.WorkSteps=null;
            }
            var root=s.Buildings.Find(b=>b.Kind==Hall.Main)??s.Buildings.FirstOrDefault()??s.SiteWork?.Plot;if(root==null)continue;
            int start=root.Cell(m,s.Site);
            required.Clear();
            foreach(var house in s.Footprints)required.Add(house.Cell(m,s.Site));
            CourtRoutes(m,s,start,required,old,bridge&&target==s,out int foot,seen,dry);
            if(foot>=0)required.Add(foot);else s.Broken=true;
            foreach(int k in required){
                if(!seen.ContainsKey(k)){s.Broken=true;continue;}
                for(int c=k;c>=0;c=seen[c]){
                    s.Trail.Add(c);
                    if(m.Cells[c] is 0 or 3)m.Steps.Add(c);
                    if(m.Cells[c]==0)m.Bridges.Add(c);
                }
            }
        }
        m.Bridges.IntersectWith(m.Steps);
        if(previous==null?m.Steps.Count!=0:!previous.SetEquals(m.Steps))m.ResetLand();
        if(bridge)ConstructionRevision++;
        // Territory changes can retire a bridge without a terrain edit. The
        // flood pass already handles edited terrain from its pre-edit snapshot.
        if(!changingTerrain&&previous!=null&&!previous.IsSubsetOf(m.Steps))
            RetireLostRoutes(map,m,previous);
    }
    void StopBrokenChase(int map,Region m,Actor p){
        if(p.Pilot!=null||p.Encounter is not {Chase:{} chase} d)return;
        var now=chase.At(p,d.Winner,Tick);var end=chase.At(p,d.Winner,chase.End);
        if(!m.LandSegment(now.X,now.Y,end.X,end.Y)||!GroundClear(map,now.X,now.Y,end.X,end.Y))
            InterruptDuel(d,p,terrain:true);
    }
    void CheckEditedStep(Region m,Actor p){
        if(p.Step is not {} step||!step.Matches(p,Tick)||m.LandSegment(step.X,step.Y,step.NextX,step.NextY))return;
        // The route can still be legal when a step around another walker
        // has just lost its shoulder. Keep this tick's foot on dry ground.
        step.NextX=step.X;step.NextY=step.Y;step.Wait=p.OwnJourney;
        step.ClearRoad=step.Recoiling=step.KeepRight=false;
        if(step.Wait)walking.MayWait=true;
    }
    void RetireLostRoutes(int map,Region m,HashSet<int> previous){
        foreach(var p in People)if(OnMap(p)==map)StopBrokenChase(map,m,p);
        foreach(var p in People){
            if(p.Guardian!=0||p.Water!=null||OnMap(p)!=map)continue;
            var foot=MotionAt(p);
            int cell=m.CellAt(foot.X,foot.Y);
            if(cell<0)continue;
            bool washed=!foot.Airborne&&previous.Contains(cell)&&!m.Land(cell)&&m.Cells[cell]==0;
            if(!washed&&(!p.OwnJourney||p.Footpath==null||ValidFootpath(m,p))){CheckEditedStep(m,p);continue;}
            if(p.Encounter is {} duel)InterruptDuel(duel,p,terrain:true);
            bool wounded=p.RestAfterEscape>0;
            if(p.TaskMine>=0||p.Cargo.Count>0)RestMineRoute(p);
            if(p.Act==Work.Wander)p.ReconsiderRoad=true;
            LeaveDesk(p);p.Step=null;p.Route=null;p.Footpath=null;p.Leg=null;
            p.Mode=Way.Road;p.AirStep=-1;p.AirRatio=p.Entry=p.Exit=0;
            p.Site=Locate(map,cell);
            p.X=p.FromX=p.ToX=foot.X;p.Y=p.FromY=p.ToY=foot.Y;p.Facing=foot.Facing;
            if(!p.Settled)p.Home=p.Site;
            if(wounded){p.Focus=0;p.Target=p.Pending=-1;}
            else Blocked(p,"桥道或石阶已断，停下重新择路");
            if(m.Cells[cell]==0&&!m.Land(cell))Fall(p);
            if(wounded&&p.Water==null)ResumeCare(p,"退路受阻，就近包扎养伤");
            if(p.Wards!=null)Accompany(p,false);
        }
    }
    // Release claims attached to this address before it can be used by a new sect.
    // During relocation, in-flight remittances still belong to the original court.
    void Vacate(Sect s,int destination=-1){
        if(destination>=0)RecallGifts(s,"山门迁址");
        CancelSite(s);s.WorkSteps=null;
        ruinedHalls.Remove(s.Id);
        foreach(var v in Mines.Values){
            RemoveFlag(s,v);
            v.Replies.RemoveAll(r=>r.Applicant==s.Site||r.Respondent==s.Site);
        }
        foreach(var c in Caves.Values)if(c.Donated==s.Site)c.Donated=destination;
        foreach(var f in Funds.Where(f=>f.Purchases.Any(d=>!d.Cave&&d.Seller==s.Site)).ToArray())CloseFund(f,false);
        for(int i=FieldMail.Count-1;i>=0;i--)if(FieldMail[i].Report==s.Site){
            if(destination>=0)FieldMail[i]=FieldMail[i] with{Report=destination};
            else FieldMail.RemoveAt(i);
        }
        foreach(var p in People){
            if(p.Employer==s.Site){
                p.Employer=destination;
                if(destination<0)p.Percent=0;
            }
            for(int i=p.Cargo.Count-1;i>=0;i--){
                var load=p.Cargo[i];
                if(load.Recipient!=s.Site)continue;
                if(destination>=0)p.Cargo[i]=load with{Recipient=destination};
                else{
                    CreditOre(p,(long)load.Amount+load.Wage);p.Cargo.RemoveAt(i);
                    FactOf(p,Deed.Craft,s.Name+"消亡，所运矿款归己");
                }
            }
        }
        var m=Maps[Area[s.Site]];
        if(destination<0&&s.InTransit.Count>0){
            if(m.Cells[Cell(s.Site)]==0){foreach(var e in s.InTransit)SinkRelics(e.Bag);}
            else{
                if(!Estates.TryGetValue(s.Site,out var left))Estates[s.Site]=left=[];
                foreach(var e in s.InTransit)left.Add(e with{Owner=0,Site=s.Site});
            }
            s.InTransit.Clear();
        }
        foreach(var b in s.Buildings.ToArray())Destroy(s,b,m,true);
        Sects.Remove(s.Site);courtsById.Remove(s.Id);courtLand.Courts=-1;RebuildPaths(Area[s.Site]);
    }
    void Dissolve(Sect s,string why){
        if(!Exists(s))return;
        EndForeignTies(s);
        CourtEvent(s,s.Name+"因"+why+"而灭宗",s.Leader,category:"灭宗");
        Borders.RemoveAll(v=>v.A==s.Site||v.B==s.Site);
        foreach(int id in s.Roster)if(Get(id) is {} p){
            members.Remove(id);p.Belonging=0;p.WarReturn=0;p.CaveHome=p.Cave>=0;SyncHome(p);
            p.TaskMine=-1;p.Seize=p.Guard=false;
            FactOf(p,Deed.Membership,s.Name+"解散，重归散修",personal:true);
        }
        Vacate(s);
    }
    internal bool RepairRoad(Sect s){
        var m=Maps[Area[s.Site]];
        var root=s.Buildings.Find(b=>b.Kind==Hall.Main)??s.Buildings.FirstOrDefault()??s.SiteWork?.Plot;
        if(root==null||!s.Broken)return false;
        int start=root.Cell(m,s.Site);
        var plots=s.Footprints.Select(b=>b.Cell(m,s.Site)).ToHashSet();
        bool exit=s.Trail.Any(m.OpenGround);
        var missing=plots.Where(k=>!s.Trail.Contains(k)).ToArray();
        if(exit&&missing.All(k=>IsolatedPlot(m,s,start,k,true,s.Trail,true)))return false;
        // Do not draw on the vault or the leader's purse for an impossible
        // crossing. A partial repair must reopen at least one actual route.
        Dictionary<int,int> preview=[];
        CourtRoutes(m,s,start,plots,s.Trail,true,out int foot,preview,[]);
        if((exit||foot<0)&&!missing.Any(preview.ContainsKey))return false;
        if(!Pay(s,I("expandCost")))return false;
        RebuildPaths(Area[s.Site],true,s);
        return true;
    }
    void RepairAccess(Sect s,Actor p){
        bool repaired=s.Broken&&Chance(40)&&RepairRoad(s);
        if(!repaired&&s.Broken&&Chance(30)){
            foreach(int id in s.Roster)if(Get(id) is {} q&&!LocalFlight(q)&&Pay(s,I("expandCost"),"配发飞剑"))GiveSword(q);
        }
        if((s.Declining||s.Broken)&&Chance(15)&&FoundingRoom(Area[p.Site],Cell(p.Site),moving:s)&&
            FreeCourtSquare(Area[p.Site],Cell(p.Site),s))Resettle(s,p);
    }
    internal bool Resettle(Sect s,Actor p){
        if(!s.WildCourt||!Exists(s)||s.Leader!=p.Id||Get(p.Id)!=p||!s.Declining&&!s.Broken||
            p.Site==s.Site||WarOf(s)!=null||!CanBuild(p,p.Site)||!Free(p)||p.Plan!=null||Sects.ContainsKey(p.Site))return false;
        var surveyed=new Sect{WildCourt=true,Site=p.Site,Appearance=s.Appearance};
        LayClaim(surveyed,10,-1);
        if(!surveyed.Land.Contains(Cell(p.Site))||!PlotFree(surveyed,new(Hall.Main,1,0,0)))return false;
        var survey=s.Formation==null?null:new SectArray();
        if(survey!=null&&!SiteArray(surveyed,surveyed.SquareRadius,survey))return false;
        if(!Pay(s,I("hallCost"),"迁宗建殿"))return false;
        if(survey!=null){s.Formation!.Nodes=survey.Nodes;s.Formation.Outer=survey.Outer;}
        int old=s.Site;
        if(Area[old]!=Area[p.Site]){
            EndCharters(s,true);
            RemoveAlly(s);
            s.Debate=null;
            foreach(var peer in Sects.Values)if(peer.Debate?.Target==s.Id)peer.Debate=null;
        }
        bool rebuild=s.Declining;
        Vacate(s,p.Site);
        foreach(var b in Borders){
            if(b.A==old)b.A=p.Site;
            if(b.B==old)b.B=p.Site;
            if(b.A==p.Site||b.B==p.Site)b.Shared=false;
        }
        s.Site=p.Site;s.DeclinedAt=-1;s.Started=Tick;s.Progress=0;
        s.SquareRadius=surveyed.SquareRadius;s.Land=surveyed.Land;s.Claims=surveyed.Claims;s.Trail.Clear();s.Neighbors.Clear();s.Permits.Clear();
        s.Buildings.Add(new(Hall.Main,1,0,0));Sects.Add(s.Site,s);courtsById.Add(s.Id,s);courtLand.Courts=-1;
        Maps[Area[s.Site]].OccupiedPlots.Add(Cell(s.Site));RebuildPaths(Area[s.Site]);
        ConstructionRevision++;
        foreach(int id in s.Roster){
            var member=Get(id)!;members[id]=(s,null);member.CaveHome=member!=p&&member.Cave>=0;SyncHome(member);
        }
        string text=s.Name+"自"+Place(old)+"迁宗至"+Place(s.Site)+(rebuild?"，重立大殿，复宗开门":"，重立大殿");
        CourtEvent(s,text,p.Id,category:rebuild?"复宗":"迁宗");FactOf(p,Deed.Move,text,personal:true);
        CheckMeetCalendar(Area[s.Site]);
        return true;
    }
    void Destroy(Sect s,Building b,Region m,bool dismantle=false){
        if(!s.Buildings.Remove(b))return;
        if(!dismantle&&b.Kind is Hall.Store or Hall.Main)RecallGifts(s,"库房或大殿被毁");
        int cell=b.Cell(m,s.Site),site=Locate(Area[s.Site],cell);
        m.OccupiedPlots.Remove(cell);ConstructionRevision++;
        if(b.Kind is Hall.Store or Hall.Library){
            var bag=new Satchel();long coins=0;
            if(b.Kind==Hall.Store){
                bag=s.Stock;bag.Pills=s.Pills;coins=s.Stones;
                s.Stock=new(){Copies=bag.Copies};bag.Copies=[];s.Stones=0;s.Pills=0;
                PostVault(s,-coins,m.Cells[cell]==0?"水毁库藏":"旧址遗存");
            }else{
                bag.Copies=s.Stock.Copies;s.Stock.Copies=[];bag.Drawings=s.Drawings;s.Drawings=new long[Formula.All.Length];
                foreach(var entry in s.Scrolls)bag.Copies.Add(new(){Law=entry.Key,Source=entry.Value});
                s.Scrolls.Clear();
                if(m.Cells[cell]!=0&&s.Biographies.Count>0){
                    if(!LostBooks.TryGetValue(site,out var books))LostBooks[site]=books=[];
                    books.AddRange(s.Biographies.Except(books).ToList());
                }
                s.Biographies=[];
            }
            if(m.Cells[cell]!=0){
                if(!Estates.TryGetValue(site,out var drops))Estates[site]=drops=[];
                while(coins>int.MaxValue){drops.Add(new(0,site,int.MaxValue,new()));coins-=int.MaxValue;}
                drops.Add(new(0,site,(int)coins,bag));
            }else SinkRelics(bag);
        }
        if(dismantle)return;
        foreach(int id in b.Residents)if(Get(id) is {} a&&MemberOf(a)==s){
            members[id]=(s,null);a.CaveHome=a.Cave>=0;SyncHome(a);
        }
        if(b.Kind==Hall.Main){
            CancelSite(s);
            s.DeclinedAt=Tick;ruinedHalls.Add(s.Id,s);
            s.Started=Tick;s.Progress=0;
            if(Get(s.Leader) is {} p&&MemberOf(p)==s){p.CaveHome=p.Cave>=0;SyncHome(p);}
            CourtEvent(s,s.Name+"大殿损毁，陷入衰败，暂缓招募与拓土",s.Leader,category:"衰败");
        }
    }
    Action PrepareFlood(int map,Region old,Region m,List<Deposit>? additions){
        m.PrepareTerrain();m.Harvest=Math.Min(m.Harvest,m.Habitable);m.Bridges.RemoveWhere(k=>old.Cells[k]!=m.Cells[k]);
        // Trace new valley floors on the private draft before surveying its
        // forests. Only commit addresses and worker changes on the main thread.
        m.OccupiedPlots=[..old.OccupiedPlots];
        var local=Mines.Values.Where(v=>Area[v.Site]==map).ToArray();
        var mouths=local.Where(v=>m.Cells[Cell(v.Site)]==3&&v.Mouth>=0&&m.OpenGround(Cell(v.Mouth))).Select(v=>Cell(v.Mouth)).ToHashSet();
        Dictionary<int,int> replacements=[];
        foreach(var v in local){
            int peak=Cell(v.Site);
            if(m.Cells[peak]!=3||v.Mouth>=0&&m.OpenGround(Cell(v.Mouth)))continue;
            int entry=m.MineValley(peak,mouths,true,rescue:true);
            replacements[peak]=entry;
            if(entry>=0)mouths.Add(entry);
        }
        var planned=additions is {Count:>0}
            ?m.PlaceMines(additions,local.Select(v=>Cell(v.Site)).ToHashSet(),mouths).ToArray():[];
        var updateNames=Resurvey(map,m);
        return ()=>{
            var positions=People.Where(p=>p.CrossingId==0&&OnMap(p)==map&&p.Guardian==0).ToDictionary(a=>a,ActualCell);
            // A repaint outside the flight must not restart a rescue or duplicate a passenger.
            foreach(var p in positions.Keys.Where(a=>a.Rescue!=null).ToArray()){
                var flight=p.Rescue!;var helper=Get(flight.Helper)!;
                int at=RescueCell(p);
                if((flight.Store is {} door?m.Cells[m.CellAt(door.X,door.Y)]==old.Cells[m.CellAt(door.X,door.Y)]:
                    m.OpenGround(Cell(flight.Bank)))&&m.Cells[at]==old.Cells[at]&&!p.Trapped){
                    positions.Remove(p);positions.Remove(helper);
                    if(p.Water is {} wet)wet.Shore=Cell(flight.Bank);
                }else{
                    ReleaseFlight(p,"地形变化，接应中止",true);
                    if(p.Water!=null){
                        int cell=positions[p];PlaceAt(p,Locate(map,cell));p.Water.Swam=0;
                    }
                }
            }
            MarkHabitatChange(map,old,m);
            if(m.FelledTrees is {} felled){
                foreach(int cell in felled.Keys.Where(k=>m.Cells[k]!=(byte)Ground.Wood).ToArray())felled.Remove(cell);
                if(felled.Count==0)m.FelledTrees=null;
            }
            Maps[map]=m;
            foreach(var pair in old.Coordinates){m.Coordinates.Add(pair.Key,pair.Value);m.Addresses.Add(pair.Value,pair.Key);}
            updateNames();
            m.MeetReserve=old.MeetReserve;
            MeetTerrainChanged(map,m);
            foreach(var f in Funds)if(f.Assembly is {} a&&Area[a.Site]==map&&!m.OpenGround(Cell(a.Site)))EndAssembly(f,false);
            RealmTerrainChanged(map);
            CampaignTerrainChanged(map);
            foreach(var s in Sects.Values.Where(s=>Area[s.Site]==map))
                {
                    s.WorkSteps?.RemoveWhere(k=>m.Cells[k]!=old.Cells[k]);
                    if(s.SiteWork is {} job&&m.Cells[job.Plot.Cell(m,s.Site)]==0)CancelSite(s);
                    foreach(var b in s.Buildings.ToArray())if(m.Cells[b.Cell(m,s.Site)]==0)Destroy(s,b,m);
                }
            foreach(var c in Caves.Values.Where(c=>Area[c.Site]==map&&m.Cells[Cell(c.Site)]==0).ToArray()){
                WithdrawCaveListing(c);
                if(Get(c.Owner) is {} p){
                    p.Cave=-1;p.CaveHome=false;SyncHome(p);
                    FactOf(p,Deed.Move,Place(c.Site)+"的洞府遭水淹毁",tag:FactTag.Flooded);
                    React(p,"旧洞府已经被水淹毁，修行和起居都得另作安排。",ThoughtKind.TurningPoint);
                }
                Caves.Remove(c.Site);m.OccupiedPlots.Remove(Cell(c.Site));vacantAt=-1;
            }
            foreach(int k in LostBooks.Keys.Where(i=>Area[i]==map&&m.Cells[Cell(i)]==0).ToArray())LostBooks.Remove(k);
            foreach(int k in Estates.Keys.Where(i=>Area[i]==map&&m.Cells[Cell(i)]==0).ToArray()){
                foreach(var drop in Estates[k])SinkRelics(drop.Bag);
                Estates.Remove(k);
            }
            RebuildPaths(map,changingTerrain:true);
            foreach(var s in Sects.Values)if(Area[s.Site]==map&&s.Formation is {} array)
                SiteArray(s,s.SquareRadius,array,terrainChanged:true);
            foreach(var v in local){
                int peak=Cell(v.Site);bool gone=m.Cells[peak]!=3;
                if(!gone&&v.Mouth>=0&&m.OpenGround(Cell(v.Mouth)))continue;
                int entry=gone?-1:replacements[peak];
                foreach(int id in v.Queue)Get(id)!.QueueMine=-1;v.Queue.Clear();
                v.Mouth=entry<0?-1:Locate(map,entry);
                foreach(int id in v.Workers.ToArray()){
                    var p=Get(id)!;positions.Remove(p);p.CaveHelp=null;
                    if(gone){CompleteMineShift(p,v);PlaceAt(p,v.Site);if(m.Cells[peak]==0)Fall(p);continue;}
                    if(entry>=0){p.Trapped=false;PlaceAt(p,v.Mouth);continue;}
                    int landing=Shore(m,peak);
                    if(TryEscapeFlight(p,m,peak,landing)){
                        CompleteMineShift(p,v);PlaceAt(p,Locate(map,landing));FactOf(p,Deed.Reach,"矿口被淹，飞离矿山");
                    }else{
                        p.Trapped=true;p.CaveHelp=CallHelp(p,landing,true);p.Why=Solitary(p)?"洞口淹没，独自寻找出路":"洞口淹没，留在洞中呼救";
                    }
                }
                if(gone){Mines.Remove(v.Site);visibleOres=null;}
            }
            foreach(var d in planned)AddOre(map,d);
            m.Manual.Clear();
            // An edit may raise a ridge halfway along a committed chase.
            // Stop both bodies at the current instant, before either advances.
            ProtectFeet(map);
            foreach(var p in positions.Keys)StopBrokenChase(map,m,p);
            foreach(var (p,cell) in positions){
                if(cell<0||p.InMine>=0||p.Pilot!=null)continue;
                bool openWater=m.Cells[cell]==0&&!m.Land(cell)&&!(p.MeetWaiting&&OnMeetDeck(p,cell));
                if(p.Water!=null){
                    if(!openWater){
                        p.Water=null;
                        if(p.RestAfterEscape>0)ResumeCare(p,"水退脱险，继续养伤");
                        else if(p.Child)p.Why="水退脱险";
                        else Halt(p,"水退脱险");
                    }
                    else {p.Water.Shore=Shore(m,cell);p.Water.Help=CallHelp(p,p.Water.Shore,false);}
                    continue;
                }
                if(p.Moving&&p.Footpath!=null&&ValidFootpath(m,p)&&(!openWater||MotionAt(p).Airborne)||
                   !p.Moving&&!openWater&&!(p.BuildingUntil>0&&m.Cells[cell]==3&&!LocalFlight(p))){
                    CheckEditedStep(m,p);continue;
                }
                if(p.Encounter is {} duel)InterruptDuel(duel,p,terrain:true);
                if(p.Plan is {} plan)BreakPromise(plan,p,"地形突变");
                if(p.BuildingUntil>0)ReturnCaveFee(p);
                if(p.Act==Work.Heal&&!p.Child){
                    // A washed-out path must never cure a wound, snap feet
                    // to the cell centre or leave a rescuer chasing a route.
                    if(p.RestAfterEscape==0){
                        Dismiss(p,false);
                        p.RestAfterEscape=(int)Math.Max(1,p.Until-Tick);
                    }
                    var at=MotionAt(p);
                    p.Route=null;p.Footpath=null;p.AirStep=-1;p.AirRatio=p.Entry=p.Exit=0;p.Mode=Way.Road;
                    p.Focus=0;p.Target=p.Pending=-1;
                    p.Site=Locate(map,cell);
                    p.X=p.FromX=p.ToX=at.X;p.Y=p.FromY=p.ToY=at.Y;p.Facing=at.Facing;
                    if(openWater)Fall(p);
                    if(p.Water==null)ResumeCare(p,"退路受阻，就近包扎养伤");
                    continue;
                }
                p.Refining=false;p.Route=null;p.Footpath=null;p.AirStep=-1;p.AirRatio=0;p.Mode=Way.Road;
                PlaceAt(p,Locate(map,cell));
                if(!p.Child)Halt(p,"地形突变，停步重择路线");
                if(openWater)Fall(p);
            }
            ConstructionRevision++;ProtectFeet(map);Groups();PruneFairs();
        };
    }
    void PlaceAt(Actor p,int site){
        p.Leg=null;p.Step=null;
        LeaveDesk(p);p.Site=site;(p.X,p.Y)=Outside(site);
        p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
        if(!p.Settled)p.Home=site;
        if(p.Wards!=null)Accompany(p,false);
    }
    static int Shore(Region m,int c,Func<int,bool>? permitted=null){
        if(m.Habitable==0)return -1;
        int best=-1,distance=int.MaxValue,cx=c%m.Width,cy=c/m.Width;
        for(int r=1;r<=Math.Max(m.Width,m.Height)&&r*r<=distance;r++){
            void Try(int x,int y){
                if((uint)x>=m.Width||(uint)y>=m.Height)return;
                int k=x+m.Width*y,d=m.DistanceSquared(c,k);
                if(m.OpenGround(k)&&d<distance&&(permitted==null||permitted(k))){best=k;distance=d;}
            }
            for(int x=-r;x<=r;x++){Try(cx+x,cy-r);Try(cx+x,cy+r);}
            for(int y=1-r;y<r;y++){Try(cx-r,cy+y);Try(cx+r,cy+y);}
        }
        return best;
    }
    bool TryEscapeFlight(Actor p,Region m,int c,int landing){
        if(landing<0)return false;
        double distance=SpanLength(c,landing,m.Width);
        Way way=FlightForDistance(p,distance);
        if(way==Way.Road)return false;
        SpendFlight(p,way,distance,FlightCapacity(p,way));
        return true;
    }
    List<Rescuer> CallHelp(Actor p,int shore,bool trapped){
        List<Rescuer> result=[];if(shore<0||Solitary(p))return result;
        int map=Area[p.Site],bank=Locate(map,shore);var m=Maps[map];
        foreach(var a in People){
            if(a==p||IsPossessed(a)||Solitary(a)||!Free(a)||a.Plan!=null||OnMap(a)<0)continue;
            int d=Distance(a.Site,p.Site);
            bool near=Area[a.Site]==map&&d<=Sense(a);
            if(!near&&(!Friendly(p,a)||!CanMessage(p,a.Site)))continue;
            if(FlightForDistance(a,2*RescueSpan(p,m,bank))==Way.Road)continue;
            if(Next(a,bank)<0)continue;
            double intent=50+a.Affinity(p.Id)*.35
                +(ImmediateKin(a,p.Id)||p.Teacher==a.Id||a.Teacher==p.Id?15:0)-(near?0:10);
            if(!Chance(PersonalChance(Math.Clamp(intent,2,98),a,Work.Aid)))continue;
            result.Add(new(a.Id,Tick+(near?1:HelpDelay(p,a)),bank));
        }
        return result;
    }
    bool OverOpenWater(Actor p){
        var m=Maps[Area[p.Site]];int cell=m.CellAt(p.X,p.Y);
        return cell>=0&&m.Cells[cell]==0&&!m.Land(cell);
    }
    void Fall(Actor p){
        if(p.Stranded)StopDistress(p);
        int map=Area[p.Site];var m=Maps[map];int c=Cell(p.Site),shore=Shore(m,c);
        if(TryEscapeFlight(p,m,c,shore)){
            PlaceAt(p,Locate(map,shore));FactOf(p,Deed.Reach,"紧急起飞，脱离水面");return;
        }
        var stats=Stats(p);p.Water=new(){Stamina=Stamina(p),Health=stats.Health,Shore=shore,Help=CallHelp(p,shore,false)};
        EndPastime(p);
        if(p.Wards!=null)foreach(var ward in p.Wards)EndPastime(ward);
        LeaveDesk(p);p.Why=Solitary(p)?"落水，独自向岸边游去":"落水，向四周呼救";
    }
    void RescueTick(){
        for(int i=People.Count-1;i>=0;i--){
            var p=People[i];
            if(p.Rescue?.Store!=null){AdvanceFlight(p);continue;}
            if(p.Stranded){
                IslandRescue(p,Maps[Area[p.Site]]);
                continue;
            }
            if(p.Water==null&&!p.Trapped)continue;
            var m=Maps[Area[p.Site]];var calls=p.Water?.Help??p.CaveHelp;
            if(p.Trapped&&LocalFlight(p)&&(p.Rescue==null||Tick<p.Rescue.Grip)){
                int k=Shore(m,Cell(Mines[p.InMine].Site));
                if(TryEscapeFlight(p,m,Cell(Mines[p.InMine].Site),k)){
                    bool hadRescue=p.Rescue!=null;
                    ReleaseFlight(p,"受困者已自行飞离矿洞",true,true);CompleteMineShift(p,Mines[p.InMine]);PlaceAt(p,Locate(Area[p.Site],k));p.CaveHelp=null;
                    if(!hadRescue)LifeEvent(p,Deed.Reach,"困在矿洞后，自行飞离险地","终于找到了能飞出去的路，眼下已经脱困。");
                    FactOf(p,Deed.Reach,"取得飞行手段，飞离封闭矿洞");continue;
                }
            }
            if(p.Rescue==null&&p.Trapped&&Tick%Month==p.Id%Month&&calls is not {Count:>0})
                calls=p.CaveHelp=CallHelp(p,Shore(m,Cell(Mines[p.InMine].Site)),true);
            if(p.Rescue==null)Respond(p,m,calls);
            if(AdvanceFlight(p)||p.Water is not {} w)continue;
            bool swimming=w.Stamina>0&&(p.Rescue==null||Tick<p.Rescue.Reach);
            if(w.Stamina>0)w.Stamina=Math.Max(0,Math.Round(w.Stamina-C("swimCost")/TickRate,8));
            else if((w.Health-=10)<=0){Die(p,"溺亡");continue;}
            p.Fatigue=Math.Clamp(1-w.Stamina/FightingStats(p).Stamina,0,1);
            if(!swimming||w.Shore<0||++w.Swam%TickRate!=0)continue;
            int here=Cell(p.Site);
            int next=SwimStep(m,here,w.Shore);
            PlaceAt(p,Locate(Area[p.Site],next));
            if(m.Land(next)){
                bool hadRescue=p.Rescue!=null;
                ReleaseFlight(p,"落水者已自行游上岸",true,true);p.Water=null;p.Why="奋力游上岸";
                if(!hadRescue)FactOf(p,Deed.Reach,p.Why);
                if(p.RestAfterEscape>0)ResumeCare(p,"游上岸，继续包扎养伤");}
        }
    }
}
public sealed partial class Region {
    public SortedSet<int> Bridges=[];
}
