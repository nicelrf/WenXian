namespace WenXian.Sim;
public sealed partial class Campaign {
    internal Sect? HomeArray,TargetArray;
}
public sealed partial class World {
    Sect? BattleArray(Campaign c,bool target){
        Sect? s=target?(c.TargetArray??=CourtById(c.Defender)):(c.HomeArray??=CourtById(c.Attacker));
        return s?.Formation is {Alive:>0,Nodes.Length:4}?s:null;
    }
    // Clip a continuous segment in map axes. An outside-to-outside flight
    // crossing two sides must be rejected even if neither endpoint is inside.
    bool CutsSquare(Sect s,double x,double y,double tx,double ty){
        var origin=Sites[s.Site];
        double ax=(x-origin.X)/64+(y-origin.Y)/32,ay=(y-origin.Y)/32-(x-origin.X)/64;
        double bx=(tx-origin.X)/64+(ty-origin.Y)/32,by=(ty-origin.Y)/32-(tx-origin.X)/64;
        double r=s.SquareRadius+.5;
        bool inside=Math.Abs(ax)<=r&&Math.Abs(ay)<=r,other=Math.Abs(bx)<=r&&Math.Abs(by)<=r;
        if(inside||other)return inside!=other;
        double lo=0,hi=1;
        bool Clip(double a,double b){
            if(Math.Abs(a-b)<1e-10)return Math.Abs(a)<=r;
            double enter=(-r-a)/(b-a),exit=(r-a)/(b-a);
            lo=Math.Max(lo,Math.Min(enter,exit));hi=Math.Min(hi,Math.Max(enter,exit));
            return lo<hi;
        }
        return Clip(ax,bx)&&Clip(ay,by);
    }
    bool ArrayWall(int map,double x,double y,double tx,double ty,Actor? walker=null){
        if(Campaigns.Count==0)return false;
        var owner=walker==null?null:MemberOf(walker);
        foreach(var c in Campaigns){
            if(Area[c.Site]!=map)continue;
            if(BattleArray(c,true) is {} b&&owner!=b&&CutsSquare(b,x,y,tx,ty))return true;
            if(BattleArray(c,false) is {} a&&owner!=a&&CutsSquare(a,x,y,tx,ty))return true;
        }
        return false;
    }
    bool BlockArrayTrip(Actor p,int dest)=>Campaigns.Count!=0&&BlockArrayTrip(p,Area[dest],Cell(dest));
    bool BlockArrayTrip(Actor p,int map,int cell){
        if(Campaigns.Count==0)return false;
        var home=MemberOf(p);
        bool Blocks(Sect? s)=>s!=null&&s!=home&&
            (Area[s.Site]==Area[p.Site]&&InSquare(s,ActualCell(p)))!=(Area[s.Site]==map&&InSquare(s,cell));
        foreach(var c in Campaigns)if(Blocks(BattleArray(c,true))||Blocks(BattleArray(c,false)))return true;
        return false;
    }
    LandWards? ArrayPath(Actor p,int start){
        if(Campaigns.Count==0)return null;
        int map=Area[p.Site],width=Maps[map].Width;
        var home=MemberOf(p);
        List<LandWard>? barriers=null;
        void Add(Sect? s){
            if(s==null||s==home||Area[s.Site]!=map)return;
            int center=Cell(s.Site);
            var ward=new LandWard(center%width,center/width,s.SquareRadius,false);
            (barriers??=[]).Add(ward with{Inside=start>=0&&ward.Contains(start%width,start/width)});
        }
        foreach(var c in Campaigns){Add(BattleArray(c,true));Add(BattleArray(c,false));}
        return barriers==null?null:new(width,barriers);
    }
    bool HasArrayWalls(){
        foreach(var c in Campaigns)if(BattleArray(c,true)!=null||BattleArray(c,false)!=null)return true;
        return false;
    }
    // The square in map axes projects to a diamond. Reject only segments
    // entirely beyond its padded bounding box. Retain the original clip
    // (including outside-to-outside crossings) and live sect membership.
    readonly record struct WardBounds(Sect Court,double Left,double Top,double Right,double Bottom);
    List<WardBounds>?[] stepWards=[];
    bool IndexStepWards(){
        if(stepWards.Length<Maps.Length)stepWards=new List<WardBounds>[Maps.Length];
        else foreach(var row in stepWards)row?.Clear();
        bool any=false;
        foreach(var c in Campaigns){
            int map=Area[c.Site];
            Add(BattleArray(c,true),map);
            Add(BattleArray(c,false),map);
        }
        return any;
        void Add(Sect? s,int map){
            if(s==null)return;
            var origin=Sites[s.Site];double span=(s.SquareRadius+1d)*64;
            (stepWards[map]??=[]).Add(new(s,origin.X-span,origin.Y-span*.5,origin.X+span,origin.Y+span*.5));
            any=true;
        }
    }
    bool StepHitsWard(List<WardBounds> wards,Actor p,double x,double y,double tx,double ty){
        foreach(var ward in wards){
            if(x<ward.Left&&tx<ward.Left||x>ward.Right&&tx>ward.Right||
               y<ward.Top&&ty<ward.Top||y>ward.Bottom&&ty>ward.Bottom)continue;
            if(CutsSquare(ward.Court,x,y,tx,ty)&&MemberOf(p)!=ward.Court)return true;
        }
        return false;
    }
    // Enforce previously planned and crowd-adjusted steps as well as new orders.
    void CheckArraySteps(){
        if(Campaigns.Count==0||!IndexStepWards())return;
        foreach(var p in People){
            if(p.Encounter!=null||p.CrossingId!=0||p.Passenger||!p.Moving&&p.Step?.ClearRoad!=true)continue;
            int map=Area[p.Site];
            if(stepWards[map] is not {Count:>0} wards)continue;
            Motion now;
            if(p.Step is {} step&&step.Matches(p,Tick)){
                if(!StepHitsWard(wards,p,step.X,step.Y,step.NextX,step.NextY))continue;
                now=MotionAt(p);
            }else{
                now=MotionAt(p);var next=MotionAt(p,1);
                if(!StepHitsWard(wards,p,now.X,now.Y,next.X,next.Y))continue;
            }
            if(!p.Moving){p.Step=null;continue;}
            var m=Maps[map];int cell=m.CellAt(now.X,now.Y);
            if(!m.Land(cell)){
                // Flights intercepted above water land on the same side of the ward.
                bool safe=false;
                for(int r=1;!safe&&r<=Math.Max(m.Width,m.Height);r++){
                    for(int dx=-r;dx<=r&&!safe;dx++)for(int dy=-r;dy<=r;dy++){
                        if(Math.Abs(dx)!=r&&Math.Abs(dy)!=r)continue;
                        int xx=cell%m.Width+dx,yy=cell/m.Width+dy;
                        if((uint)xx>=m.Width||(uint)yy>=m.Height)continue;
                        int k=yy*m.Width+xx;
                        if(!m.OpenGround(k))continue;
                        var q=m.Point(k);
                        if(ArrayWall(map,now.X,now.Y,q.X,q.Y,p))continue;
                        cell=k;now=new(q.X,q.Y,now.Facing);safe=true;break;
                    }
                }
                if(!safe){DelayFootClock(p);continue;}
            }
            LeaveDesk(p);p.Site=Locate(map,cell);p.Step=null;
            p.X=p.FromX=p.ToX=now.X;p.Y=p.FromY=p.ToY=now.Y;
            p.Leg=null;p.Route=null;p.Footpath=null;p.Entry=p.Exit=p.AirRatio=0;p.FourWayLeg=false;p.Mode=Way.Road;p.AirStep=-1;
            Blocked(p,"宗门大阵封锁，暂时止步");KeepFoot(p);
            if(p.Wards!=null)Accompany(p,false);
        }
        foreach(var row in stepWards)row?.Clear();
    }
    // Allow the party to walk between surviving corners even after a long sprint.
    // Keep combat time and the uninterrupted occupation requirement independent.
    long ArrayTravel(double cells)=>(long)Math.Ceiling(cells*TickRate*100/(C("pace")*C("strollSpeed")));
    long SiegeAllowance(Sect s){
        if(s.Formation is not {Alive:>0} f)return 0;
        int edges=f.Alive switch{
            1=>0,
            2=>f.Hp[0]>0&&f.Hp[2]>0||f.Hp[1]>0&&f.Hp[3]>0?2:1,
            _=>3
        };
        return I("arraySiege")*Month+ArrayTravel((2*s.SquareRadius+2)*edges);
    }
    int CornerOf(Sect s,int cell,int skip=0){
        var f=s.Formation!;var m=Maps[Area[s.Site]];
        int best=-1,distance=int.MaxValue;
        for(int i=0;i<4;i++){
            if(f.Hp[i]<=0||(skip&(1<<i))!=0)continue;
            int d=m.DistanceSquared(cell,f.Nodes[i]);
            if(d<distance){best=i;distance=d;}
        }
        return best;
    }
    int WarPost(Campaign c,Actor p){
        if(BattleArray(c,true) is not {} s||Area[p.Site]!=Area[s.Site])return c.Site;
        int cell=ActualCell(p);var f=s.Formation!;
        int i=CornerOf(s,cell);
        return Locate(Area[s.Site],InSquare(s,cell)?f.Nodes[i]:f.Outer[i]);
    }
    static bool ReachesArray(Region m,Scout row,int cell){
        var q=m.Point(cell);
        return LengthOf(row.X-q.X,row.Y-q.Y)<=72&&m.ClearPatch(row.Cell,cell);
    }
    bool ArrayBeset(Campaign c,Scout row,List<Scout> scouts)=>scouts.Any(enemy=>!enemy.Red&&
        enemy.Gap(row)<=C("warContact")&&Sight(Area[c.Site],row.X,row.Y,enemy.X,enemy.Y));
    public string ControlArray(Sect target,int corner){
        if(Get(PossessedId) is not {Child:false} p)return "请先附身参战修士";
        if(p.Encounter!=null||p.Moving)return "须先脱战并停步";
        var c=Campaigns.Find(c=>c.Defender==target.Id&&c.SideA.Contains(p.Id)&&c.Marching(p.Id)&&Tick<c.End);
        if(c==null||CourtById(target.Id)!=target||!ArrayActive(target))return "只能攻击本场战事的守方阵角";
        if((uint)corner>=4||target.Formation!.Hp[corner]<=0)return "这座装置已毁或不可用";
        var scouts=ObserveMarch(c);
        int index=scouts.FindIndex(s=>s.Red&&s.Person==p);
        if(index<0)return "须已到战场，且有可用的战斗手段";
        var row=scouts[index];
        if(!ReachesArray(Maps[Area[c.Site]],row,target.Formation.Nodes[corner]))return "请靠近这座阵角，确认去路无遮挡";
        if(ArrayBeset(c,row,scouts))return "附近有敌人，须先迎敌";
        Control!.ArrayCampaign=c.Id;
        Control.ArrayCorner=corner;
        return "";
    }
    public bool ArrayAimed(Sect court,int corner)=>Control is {ArrayCampaign:>0} order&&
        order.ArrayCorner==corner&&Campaigns.Exists(c=>c.Id==order.ArrayCampaign&&c.Defender==court.Id);
    void MarchArray(Campaign c,Sect s,List<Scout> scouts){
        var f=s.Formation!;int map=Area[s.Site];var m=Maps[map];
        foreach(var row in scouts){
            if(f.Alive==0)break;
            var p=row.Person;
            if(p.Encounter!=null)continue;
            var order=row.Red&&IsPossessed(p)&&Control!.ArrayCampaign==c.Id?Control:null;
            if(order!=null&&f.Hp[order.ArrayCorner]<=0){order.ArrayCampaign=order.ArrayCorner=0;order=null;}
            bool inside=InSquare(s,row.Cell);
            int mask=0;
            // Defenders can sortie. A trapped raider must approach from inside.
            int objective=row.Cell;
            if(!row.Red){
                double closest=double.MaxValue;
                foreach(var foe in scouts)if(foe.Red&&foe.Gap(row)<closest){
                    if(MemberOf(p)!=s&&inside!=InSquare(s,foe.Cell))continue;
                    objective=foe.Cell;closest=foe.Gap(row);
                }
                if(MemberOf(p)==s)inside=InSquare(s,objective);
            }
            for(int k=0;k<4;k++){
                int i=order?.ArrayCorner??CornerOf(s,objective,mask);
                if(i<0)break;
                mask|=1<<i;
                int goal=inside?f.Nodes[i]:f.Outer[i];
                if(row.Red&&ReachesArray(m,row,f.Nodes[i])){
                    if(p.Moving&&(IsPossessed(p)||!HaltOnRoad(p)))break;
                    if(ArrayBeset(c,row,scouts))break;
                    if((Tick-c.Start)%TickRate==0){
                        int damage=Math.Max(1,(int)Math.Ceiling(Stats(p).Damage));
                        f.Hp[i]=Math.Max(0,f.Hp[i]-damage);f.HitAt[i]=Tick;
                        p.Why="攻打"+ArrayCompass[i]+"聚灵装置";
                        if(f.Hp[i]==0){
                            if(order!=null)order.ArrayCampaign=order.ArrayCorner=0;
                            WarEntry(c,p.Name+"攻破"+s.Name+ArrayCompass[i]+"聚灵装置"+(f.Alive==0?"，大阵消散，可争夺据点":"，余"+f.Alive+"座"),p.Id);
                            LifeEvent(p,Deed.Duel,$"攻破{s.Name}{ArrayCompass[i]}阵角的聚灵装置"+
                                (f.Alive==0?"，击破最后一座阵角，山门大阵消散":$"，尚余{f.Alive}座"),
                                f.Alive==0?"最后一座聚灵装置也倒了，前面便是据点。":"这一角已经破了，大阵其余各处还在运转。");
                            if(f.Alive==0){
                                c.End=Math.Max(c.CallUntil,Tick)+Month*I("warDuration")+ArrayTravel(Math.Sqrt(m.DistanceSquared(row.Cell,Cell(c.Site))));
                                if(CourtById(c.Attacker) is {} a&&Treaty(a,s) is {} treaty)treaty.Next=c.End;
                            }
                        }
                    }
                    break;
                }
                if(IsPossessed(p))break;
                int dest=Locate(map,goal);
                if(p.Moving){
                    if(p.Target==dest||p.AirStep>=0||Tick-p.Since<10||!HaltOnRoad(p))break;
                }
                if(row.Cell==goal)break;
                if(p.Why=="阵前另寻去路"&&p.Until>Tick)break;
                if(Go(p,dest,(row.Red?"奔袭":"守卫")+ArrayCompass[i]+"聚灵装置",JourneyPurpose.Support))break;
                if(k==3||CornerOf(s,objective,mask)<0)Set(p,Work.Rest,Month,"阵前另寻去路");
            }
        }
    }
}
