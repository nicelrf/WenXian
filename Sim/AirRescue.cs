using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum RescueStep { Approach, Reach, Lift, Return }

// A miner boards at their own feet and stays with the load. The receiving
// court's pilot can be closer than the warehouse, so the two legs may differ.
public sealed record StoreLanding(double X,double Y,double Distance,int Ticks);

// The helper needs enough remaining range to cover both legs at takeoff.
public sealed record RescueFlight(int Helper,int Passenger,int Bank,Way Mode,double Range,double Span,long Start,int Travel) {
    public int Capacity {get;init;}
    public StoreLanding? Store {get;init;}
    public WaterPass? OutWater {get;init;}
    public WaterPass? BackWater {get;init;}
    public double ReturnSpan=>Store?.Distance??Span;
    public long Reach=>Start+Travel;
    public long Grip=>Reach+4;
    public long Aboard=>Grip+7;
    public long Land=>Aboard+(Store?.Ticks??Travel);
    public RescueStep Step(double time)=>time<Reach?RescueStep.Approach:time<Grip?RescueStep.Reach:time<Aboard?RescueStep.Lift:RescueStep.Return;
    static double Progress(double t,WaterPass? water){
        t=Math.Clamp(t,0,1);return water?.Position(t)??t;
    }
    public double Out(double time)=>Progress((time-Start)/Travel,OutWater);
    public double Back(double time)=>Progress((time-Aboard)/(Store?.Ticks??Travel),BackWater);
    public double Left(double time)=>Math.Max(0,Range-Span*Out(time)-ReturnSpan*Back(time));
    public bool Equipped(Actor a)=>Mode switch{ Way.Escape=>a.Rank>=2,Way.Boat=>a.Boat>0,Way.Sword=>a.Sword>0,_=>false };
}

public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("rescue")]
    [JsonIgnore,JsonPropertyName(nameof(Rescue))] public RescueFlight? Rescue {get;set{field=value;ChangedActivity();}}
    [field:JsonInclude,JsonPropertyName("rescuing")]
    [JsonIgnore,JsonPropertyName(nameof(Rescuing))] public int Rescuing {get;set{field=value;ChangedActivity();}}
}
public sealed partial class World {
    public RescueFlight? FlightFor(Actor a)=>a.Rescue??(a.Rescuing>0?Get(a.Rescuing)?.Rescue:null);
    int RescueCell(Actor p)=>p.Trapped?Cell(Mines[p.InMine].Site):Cell(p.Site);
    double RescueSpan(Actor p,Region m,int bank)=>SpanLength(RescueCell(p),Cell(bank),m.Width);
    void CheckRescues(){
        foreach(var p in People){
            if(p.Rescuing!=0&&Get(p.Rescuing)?.Rescue?.Helper!=p.Id)throw new InvalidDataException("失去施救对象");
            if(p.Rescue is not {} f)continue;
            if(f.Passenger!=p.Id||p.Rescuing!=0||f.Helper==p.Id||Get(f.Helper) is not {} a||a.Rescuing!=p.Id||
               !f.Equipped(a)||a.Moving||a.Water!=null||Area[a.Site]!=Area[p.Site]||
               !ValidSite(f.Bank)||Area[f.Bank]!=Area[a.Site]||!double.IsFinite(f.Span+f.ReturnSpan)||
               !double.IsFinite(f.Range)||f.Range>f.Capacity||f.OutWater?.Valid()==false||f.BackWater?.Valid()==false||
               f.Span<=0||f.Span+f.ReturnSpan>f.Range+1e-8||f.Travel<1||f.Start>Tick||f.Land<=Tick||
               (f.Store is {} dest
                 ? p.Water!=null||p.Trapped||p.Moving||dest.Ticks<1||dest.Distance<=0||!double.IsFinite(dest.X+dest.Y)||
                   Maps[Area[f.Bank]].CellAt(dest.X,dest.Y)<0
                 : a.Site!=f.Bank||!Maps[Area[a.Site]].OpenGround(Cell(f.Bank))||p.Water==null&&!p.Trapped&&!p.Stranded))
                throw new InvalidDataException("飞行接应记录异常");
        }
    }
    bool TryOreRide(Actor p,Sect s,int site){
        int map=Area[site];
        if(Solitary(p)||Area[p.Site]!=map||p.Wards is {Count:>0}||p.Alert!=null||InCampaign(p)||p.Refining)return false;
        var m=Maps[map];var pickup=MotionAt(p);var door=Outside(site);
        bool Open(double x,double y)=>m.Land(m.CellAt(x,y))&&GroundClear(map,x,y,x,y);
        static double DistanceTo(double x,double y)=>Math.Sqrt((x*x+4*y*y)/2048);
        double back=DistanceTo(pickup.X-door.x,pickup.Y-door.y);
        if(back<1||FlightForDistance(p,back)!=Way.Road||!Open(pickup.X,pickup.Y)||!Open(door.x,door.y))return false;
        // Only after an unsuccessful trip, with no reservation or waiting list.
        // A pilot needs a real means of contact and enough range for both legs.
        foreach(int id in s.Roster){
            if(Get(id) is not {} a||IsPossessed(a)||a==p||Solitary(a)||Area[a.Site]!=map||!LocalFlight(a)||!Free(a)||
                a.Act is not (Work.Rest or Work.Meditate)||a.Plan!=null||a.Wards is {Count:>0}||a.Refining||
                a.TaskMine>=0||a.Cargo.Count>0||a.Alert!=null||InCampaign(a)||OutdoorPost(a)||AtBench(a)||
                a.Affinity(p.Id)<0||p.Affinity(a.Id)<0||!(KnownGuest(p,a)&&CanMessage(p,a.Site))&&!CanJudgeRank(a,p))continue;
            var start=MotionAt(a);
            double outbound=DistanceTo(start.X-pickup.X,start.Y-pickup.Y);
            var mode=FlightForDistance(a,outbound+back);
            if(mode==Way.Road||outbound<=0||!Open(start.X,start.Y)||
                !Chance(PersonalChance(50+a.Affinity(p.Id)*.35,a,Work.Aid)))continue;
            var outward=mode==Way.Escape?TraceWater(a,m,start.X,start.Y,pickup.X,pickup.Y):null;
            var inward=mode==Way.Escape?TraceWater(a,m,pickup.X,pickup.Y,door.x,door.y):null;
            int Ticks(double d,WaterPass? water)=>Math.Max(1,(int)Math.Ceiling(d*(water?.TimeShare()??1)*TickRate/AirSpeed(a,mode)));
            var f=new RescueFlight(a.Id,p.Id,site,mode,FlightLeft(a,mode),outbound,Tick,Ticks(outbound,outward)){
                Capacity=FlightCapacity(a,mode),
                OutWater=outward,BackWater=inward,Store=new(door.x,door.y,back,Ticks(back,inward))};
            p.X=p.FromX=p.ToX=pickup.X;p.Y=p.FromY=p.ToY=pickup.Y;
            a.X=a.FromX=a.ToX=start.X;a.Y=a.FromY=a.ToY=start.Y;
            a.Step=p.Step=null;a.Rescuing=p.Id;p.Rescue=f;
            Set(a,Work.Rest,f.Land-Tick,WayName(mode)+"去接运矿受阻的"+p.Name);
            Set(p,Work.Rest,f.Land-Tick,"携矿款等候"+a.Name+"前来接应");
            return true;
        }
        return false;
    }
    void Respond(Actor p,Region m,List<Rescuer>? calls){
        if(calls==null)return;
        for(int i=calls.Count-1;i>=0;i--){
            var c=calls[i];if(Tick<c.Due)continue;
            if(Get(c.Person) is not {} a||Solitary(p)||Solitary(a)||!m.OpenGround(Cell(c.Bank))){calls.RemoveAt(i);continue;}
            if(p.Stranded&&!RestingGround(p,Area[p.Site],Cell(c.Bank))){calls.RemoveAt(i);continue;}
            if(c.Arriving&&a.Moving&&a.Focus==c.Bank)continue;
            double span=RescueSpan(p,m,c.Bank);
            var mode=FlightForDistance(a,2*span);
            if(IsPossessed(a)||!Free(a)||a.Plan!=null||mode==Way.Road||span<=0){calls.RemoveAt(i);continue;}
            if(a.Site!=c.Bank){
                if(!c.Arriving&&Go(a,c.Bank,"接到"+p.Name+"的呼救，赶往岸边",JourneyPurpose.Urgent)){a.RescueBank=c.Bank;calls[i]=c with{Arriving=true};}
                else calls.RemoveAt(i);
                continue;
            }
            var cell=m.Point(RescueCell(p));
            var outward=mode==Way.Escape?TraceWater(a,m,a.X,a.Y,cell.X,cell.Y):null;
            var inward=mode==Way.Escape?TraceWater(a,m,cell.X,cell.Y,a.X,a.Y):null;
            int ticks=Math.Max(1,(int)Math.Ceiling(span*(outward?.TimeShare()??1)*TickRate/AirSpeed(a,mode)));
            var flight=new RescueFlight(a.Id,p.Id,c.Bank,mode,FlightLeft(a,mode),span,Tick,ticks){
                Capacity=FlightCapacity(a,mode),OutWater=outward,BackWater=inward};
            a.Rescuing=p.Id;a.RescueBank=-1;p.Rescue=flight;
            calls.Clear();
            Set(a,Work.Rest,flight.Land-Tick+1,WayName(mode)+"飞往"+p.Name+"身边");
            p.Why=a.Name+"正"+WayName(mode)+"前来接应";
            return;
        }
    }
    void ReleaseFlight(Actor passenger,string reason,bool interrupted=false,bool selfEscape=false){
        if(passenger.Rescue is not {} f)return;
        passenger.Rescue=null;
        if(Get(f.Helper) is {} a&&a.Rescuing==passenger.Id){
            a.Rescuing=0;a.Why=reason;a.Until=Tick+1;
            if(interrupted&&f.Store==null&&a.End>Tick)
                LifeEvent(a,Deed.Aid,$"飞往接应{passenger.Name}，{reason}","这一趟接应没有按原先的打算收场。",passenger.Id);
        }
        if(interrupted&&f.Store==null&&passenger.End>Tick&&Get(passenger.Id)==passenger)
            LifeEvent(passenger,Deed.Aid,$"受困时获{Who(f.Helper)}飞来接应，{reason}",
                selfEscape?"总算自己脱了险，有机会得向前来接应的人报一声平安。":
                "接应中途变了，我得照眼下的情形设法脱困。",f.Helper);
    }
    void LostRescuer(Actor a){
        if(a.Rescue!=null)ReleaseFlight(a,"未能救下"+a.Name,true);
        if(a.Rescuing>0&&Get(a.Rescuing) is {} p){
            var pos=MotionAt(p);
            bool ore=p.Rescue?.Store!=null;
            bool held=p.Rescue is {} f&&Tick>=f.Grip;
            ReleaseFlight(p,"接应中断",true);
            if(ore){p.Why="接应中断，保管矿款";p.Until=Tick+1;}
            var map=Area[p.Site];var m=Maps[map];
            if(held&&!p.Trapped){
                bool island=p.Stranded;
                if(island)StopDistress(p);
                int cell=m.CellAt(pos.X,pos.Y);
                PlaceAt(p,Locate(map,cell));if(p.Water!=null)p.Water.Swam=0;
                if(m.Land(cell)){
                    p.Water=null;
                    if(island&&StrandedOnIslet(p,map,cell)){StartDistress(p);return;}
                    if(p.RestAfterEscape>0)ResumeCare(p,"落到岸边，继续养伤");else Halt(p,"落到岸边");
                    return;
                }
                if((ore||island)&&m.Cells[cell]==0){Fall(p);return;}
            }
            if(p.Water is {} w){
                w.Shore=Shore(m,Cell(p.Site));w.Help=CallHelp(p,w.Shore,false);
                p.Why=Solitary(p)?"接应中断，独自求生":"接应中断，继续呼救";
            }
        }
    }
    bool AdvanceFlight(Actor p){
        if(p.Rescue is not {} f)return false;
        if(Get(f.Helper) is not {} a||!f.Equipped(a)){
            ReleaseFlight(p,"施救者失去飞行手段，接应中断",true);return false;
        }
        SpendFlight(a,f.Mode,f.Left(Tick-1)-f.Left(Tick),f.Capacity);
        if(Tick<=f.Reach&&f.OutWater is {} outward)
            a.Spirit=Math.Max(0,a.Spirit-outward.Cost*outward.Distance*(outward.Wet(f.Out(Tick))-outward.Wet(f.Out(Tick-1))));
        if(Tick>f.Aboard&&f.BackWater is {} inward)
            a.Spirit=Math.Max(0,a.Spirit-inward.Cost*inward.Distance*(inward.Wet(f.Back(Tick))-inward.Wet(f.Back(Tick-1))));
        if(f.Store is {} landing){
            if(Tick>=f.Land){
                ReleaseFlight(p,"带"+p.Name+"抵达库房");
                PlaceAt(a,f.Bank);PlaceAt(p,f.Bank);
                a.X=a.FromX=a.ToX=p.X=p.FromX=p.ToX=landing.X;
                a.Y=a.FromY=a.ToY=p.Y=p.FromY=p.ToY=landing.Y;
                LeaveStore(a,(landing.X,landing.Y),(p.Id&1)==0?-1:1);
                p.Until=a.Until=Tick;
                foreach(var load in p.Cargo.ToArray())
                    if(VaultSite(load)==p.Site&&DeliverCargo(p,load)&&p.Moving)break;
            }else if(Tick==f.Aboard){
                a.Why=WayName(f.Mode)+"带"+p.Name+"回库房";p.Why="携矿款与"+a.Name+"同乘回库房";
            }
            return true;
        }
        if(Tick>=f.Land){
            bool trapped=p.Trapped;
            if(trapped)CompleteMineShift(p,Mines[p.InMine]);
            // Set down side by side inside the same walkable cell.
            var (bx,by)=Maps[Area[f.Bank]].Point(Cell(f.Bank));
            int shift=MotionAt(a).Facing is Facing.East or Facing.NorthEast or Facing.SouthEast?-9:9;
            PlaceAt(p,f.Bank);
            a.X=a.FromX=a.ToX=bx-shift;a.Y=a.FromY=a.ToY=by;
            p.X=p.FromX=p.ToX=bx+shift;
            p.Water=null;p.CaveHelp=null;
            if(p.Stranded)StopDistress(p);
            ReleaseFlight(p,"带"+p.Name+"同乘返岸");
            p.Why="获"+a.Name+"救助，同乘平安返岸";
            if(MemberOf(p) is {WildCourt:true} sect&&MemberOf(a)==sect)Attach(p,5);
            FactOf(p,Deed.Aid,trapped?$"困在矿洞时获{a.Name}飞行接应，平安脱险":p.Why,a.Id,tag:FactTag.Saved);
            FactOf(a,Deed.Aid,trapped?$"飞行接出矿洞里受困的{p.Name}":"救下"+p.Name+"，同乘平安返岸",p.Id,tag:FactTag.Airlift);
            RescueOutcome(a,p,true,KnownBeforeRescue(a,p));
            React(p,trapped?$"{a.Name}赶来把我接出了矿洞，这下总算能喘口气。":
                $"脚下终于踩到了岸。多亏{a.Name}赶来接应。",ThoughtKind.TurningPoint);
            React(a,trapped?$"已经把{p.Name}带出了矿洞。":$"终于把{p.Name}带回岸上，两个人都落了地。",ThoughtKind.TurningPoint);
            if(p.RestAfterEscape>0)ResumeCare(p,"获救上岸，继续养伤");
            ShowMoment(Gesture.Rescue,a,p);
            return true;
        }
        if(Tick==f.Reach){a.Why="俯身向"+p.Name+"伸手";p.Why="伸手求援，等待救起";}
        if(Tick==f.Grip){a.Why="拉起"+p.Name;p.Why="抓住"+a.Name+"的手，正被拉起";}
        if(Tick==f.Aboard){a.Why=WayName(f.Mode)+"带"+p.Name+"返岸";p.Why="与"+a.Name+"同乘返岸";}
        return Tick>=f.Grip;
    }
    // Simulation, camera, picking and draw order all follow the same flight.
    Motion RescueMotion(Actor a,RescueFlight f,double time){
        var passenger=Get(f.Passenger)!;var helper=Get(f.Helper)!;
        var m=Maps[Area[passenger.Site]];
        var (x,y)=m.Point(RescueCell(passenger));
        double tx=f.Store!=null?passenger.X:x,ty=f.Store!=null?passenger.Y:y;
        if(passenger.Water is {Shore:>=0} w){
            int from=Cell(passenger.Site);
            int next=SwimStep(m,from,w.Shore);
            var (nx,ny)=m.Point(next);
            double u=(w.Swam%TickRate+(time<f.Reach&&w.Stamina>0?time-Tick:0))/TickRate;
            tx+=(nx-x)*u;ty+=(ny-y)*u;
        }
        var facing=Motion.Direction(tx-helper.X,ty-helper.Y,helper.Facing);
        if(a==passenger&&time<f.Grip)return new(tx,ty,(Facing)(((int)facing+4)%8));
        double outbound=f.Out(time),back=f.Back(time),ratio=outbound-back;
        float lift=(float)(Math.Min(1,4*ratio)*(.16+.84*Math.Min(1,4*(1-ratio))));
        if(time>=f.Aboard&&f.Store is {} door)
            return new(tx+(door.X-tx)*back,ty+(door.Y-ty)*back,Motion.Direction(door.X-tx,door.Y-ty,facing),true,0,lift);
        if(time>=f.Aboard)facing=(Facing)(((int)facing+4)%8);
        return new(helper.X+(tx-helper.X)*ratio,helper.Y+(ty-helper.Y)*ratio,facing,true,0,lift);
    }
    public static int SwimStep(Region m,int from,int shore)=>from+Math.Sign(shore%m.Width-from%m.Width)+Math.Sign(shore/m.Width-from/m.Width)*m.Width;
}
