using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    // Compass slots are on a square grid. Motion.Direction expects projected
    // screen space. Compare relative headings even when neither map is central.
    public Facing HeadingBetween(int from,int to){
        var a=Compass.At(Bearings[from]);var b=Compass.At(Bearings[to]);
        return Motion.Direction(b.X-a.X,(b.Y-a.Y)*.5);
    }
    public int BorderNeighbor(int from,Facing heading){
        int bearing=(int)heading+1;
        if(!Compass.Cardinal(bearing))return -1;
        int result=-1,nearest=int.MaxValue;
        var a=Compass.At(Bearings[from]);
        var (x,y,_)=Compass.At(bearing);
        for(int i=0;i<Maps.Length;i++){
            var b=Compass.At(Bearings[i]);
            int dx=b.X-a.X,dy=b.Y-a.Y;
            int distance=dx*x+dy*y;
            if(dx*y==dy*x&&distance>0&&distance<nearest){nearest=distance;result=i;}
        }
        return result;
    }
    // Intersect the actual last stride with the two axes of the diamond.
    // Reflect across the perpendicular bisector of the course. This keeps
    // the lateral offset, including when the two maps have different sizes.
    static (double Fraction,int Exit,int Entry) BorderPoints(Region m,Region other,double x,double y,double dx,double dy){
        double u=x/64+y/32+m.Width*.5,v=y/32-x/64+m.Height*.5;
        double du=dx/64+dy/32,dv=dy/32-dx/64;
        static double Bound(double at,double delta,int size)=>Math.Abs(delta)<1e-10?
            double.PositiveInfinity:((delta>0?size:0)-at)/delta;
        double t=Math.Clamp(Math.Min(Bound(u,du,m.Width),Bound(v,dv,m.Height)),0,1);
        u=Math.Clamp((u+du*t)/m.Width,0,1);v=Math.Clamp((v+dv*t)/m.Height,0,1);
        static int At(Region r,double a,double b)=>Math.Min(r.Width-1,(int)(a*r.Width))+
            r.Width*Math.Min(r.Height-1,(int)(b*r.Height));
        int exit=At(m,u,v);
        if(dy==0)(u,v)=(v,u);                  // east / west
        else if(dx==0)(u,v)=(1-v,1-u);         // north / south
        else if(Math.Abs(du)>Math.Abs(dv))u=1-u;
        else v=1-v;
        return (t,exit,At(other,u,v));
    }

    // Feedback and camera notifications never take part in simulation or saves.
    long lastBorderHint=-100;
    string borderHint="";
    internal Crossing? BorderCameraTrip;
    void BorderDenied(string reason){
        if(reason==borderHint&&Tick-lastBorderHint<30)return;
        borderHint=flightNotice=reason;lastBorderHint=Tick;
    }
    void TryBorderFlight(Actor p,PilotFlight f,double dx,double dy,WaterPass? water,double share){
        int origin=Area[p.Site];
        var heading=Motion.Direction(dx,dy);
        if(!Compass.Cardinal((int)heading+1)){BorderDenied("跨界只能朝正东、正南、正西或正北，斜向须经别界中转");return;}
        int map=BorderNeighbor(origin,heading);
        string toward=Compass.At((int)heading+1).Label;
        if(map<0){BorderDenied(toward+"方没有其他世界");return;}
        if(p.Mode!=Way.Escape||p.Rank<2){BorderDenied("跨界须以结丹以上遁术飞行，飞剑与飞舟仅限本界");return;}
        if(InCampaign(p)){BorderDenied("出征中不能离开本界");return;}
        if(IsGreatWild(map)&&p.Wards is {Count:>0}){BorderDenied("监护幼年修士时不能携其入山");return;}
        var m=Maps[origin];var other=Maps[map];
        var (t,exit,entry)=BorderPoints(m,other,f.X,f.Y,dx,dy);
        int distance=FlightDistance(origin,exit,map,entry);
        double needed=CellsApart(dx,dy)*t+distance;
        if(needed>f.Remaining+1e-8){
            BorderDenied($"前往{other.Name}需 {needed:0.0} 里，遁术余程 {f.Remaining:0.0} 里");return;
        }
        if(BlockArrayTrip(p,map,entry)){BorderDenied("宗门大阵封锁，无法跨界");return;}
        var at=other.Point(entry);
        var next=new PilotFlight{Launch=f.Launch,Speed=f.Speed,Limit=f.Limit,Capacity=f.Capacity,Swift=f.Swift,WaterCost=f.WaterCost,
            Care=f.Care,Severe=f.Severe,
            Distance=Math.Min(f.Limit,f.Distance+needed),X=at.X,Y=at.Y,SafeX=at.X,SafeY=at.Y};
        // Enter over the actual edge, even over sea. Reserve a reachable safe
        // foot before committing. No address or trip is created on refusal.
        if(other.Habitable==0||!ReserveLanding(p,next,at.X,at.Y,next.Remaining,dx,dy,map)){
            BorderDenied(other.Name+"入界处的余程内没有安全落点");return;
        }
        // A rejected crossing never clears the pursuer. Only settle once
        // the crossing and a reachable landing in the other world are certain.
        if(p.Encounter is {Chase.Airborne:true} hunt){
            int index=ActiveDuels.IndexOf(hunt);
            if(index<0||hunt.Winner==p.Id)return;
            FinishAirPursuit(index,hunt,"跨界后追兵失去踪迹");
            next.Care=f.Care;next.Severe=f.Severe;
        }
        if(water!=null)p.Spirit=Math.Max(0,p.Spirit-water.Wet(share*t)*water.Distance*f.WaterCost);
        SpendFlight(p,Way.Escape,needed,f.Capacity);
        p.Pilot=null;p.AirStep=-1;p.AirRatio=0;p.Facing=heading;
        p.FromX=p.X;p.FromY=p.Y;p.ToX=next.SafeX;p.ToY=next.SafeY;
        p.Target=p.Focus=Locate(map,other.CellAt(p.ToX,p.ToY));p.Journey=1;p.Depth=0;
        Control!.Order="赶路";Control.Trip=SoloTrip.Travel;Control.Subject=0;
        string why="向"+toward+"遁空，前往"+other.Name;
        BeginCrossing(p,Away,why,true,0,distance,false,next);
        BorderCameraTrip=Passage(p);
        FactOf(p,Deed.Leave,why,personal:true);
        DirectX=DirectY=0;
        flightNotice=borderHint="";
    }
    bool ValidBorderFlight(Actor p,Crossing trip,PilotFlight f){
        var m=Maps[Area[trip.To]];
        return Wild&&p.Act==Away&&!p.Child&&trip.GateId==0&&!f.Destination&&!f.Returning&&f.Launch<=trip.Start&&
            trip.Distance>0&&f.Distance>=trip.Distance&&ValidPilotPath(m,f)&&
            EdgeDistance(m,m.CellAt(f.X,f.Y))==0&&m.CellAt(f.SafeX,f.SafeY)==Cell(trip.To)&&
            p.ToX==f.SafeX&&p.ToY==f.SafeY;
    }
    void ResumeBorderFlight(Actor p,PilotFlight f){
        p.Act=Rest;CountTrip(p);
        // A traveller or a terrain edit may have displaced the reserved foot.
        var (dx,dy,_)=Compass.At(1+(int)p.Facing);
        StartPilot(p,Way.Escape,f);
        if(!ReserveLanding(p,f,f.X,f.Y,f.Remaining,dx,dy*.5)){
            SafeReturn(p,f);return;
        }
        if(f.Remaining<=1e-8){
            TouchDown(p,f);flightNotice="遁术航程已尽，已在入界处降落";
        }else flightNotice="已进入"+Maps[Area[p.Site]].Name+"，可继续遁空";
    }
}
