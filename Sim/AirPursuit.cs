namespace WenXian.Sim;

public sealed partial class World {
    // Only a pursuit already approved by the original fight can enter the air.
    // The pair remains one encounter until a catch, a loss of contact or a stop.
    bool HuntLaunch(Actor p,out Way mode,out PilotFlight flight){
        mode=Way.Road;flight=null!;
        if(!CombatFlightRank(p)||!FreeToSteer(p,true)||!LocalFlight(p))return false;
        mode=FlightInRange(p,1e-6);
        if(mode==Way.Road)return false;
        var at=MotionAt(p);
        if(!CanTouchDown(p,at.X,at.Y))return false;
        flight=FlightAt(p,mode,at);
        return true;
    }
    void FlyAfterDefeat(Duel d,Actor runner){
        if(!HuntLaunch(runner,out var mode,out var f)||Get(d.Winner) is not {} hunter)return;
        if(BeginAirPursuit(d,runner,hunter,mode,f))return;
        // The hunter couldn't launch. Give the unopposed runner an actual
        // landing, so even a short remaining range is charged as flown.
        var foe=MotionAt(hunter);
        double angle=Math.Atan2(2*(f.Y-foe.Y),f.X-foe.X);
        double far=Math.Min(f.Remaining,Math.Ceiling(DisengageGap/CellSpan)+1);
        for(double distance=far;distance>1e-6;distance-=1){
            if(!RetreatLanding(runner,f,angle,distance))continue;
            FlyOutOfFight(runner,mode,f);
            return;
        }
    }
    bool RetreatLanding(Actor p,PilotFlight f,double away,double distance){
        for(int i=0;i<=6;i++){
            double angle=away+(i%2==0?1:-1)*((i+1)/2)*Math.PI/8;
            double x=f.X+Math.Cos(angle)*distance*CellSpan,y=f.Y+Math.Sin(angle)*distance*CellSpan*.5;
            if(!CanTouchDown(p,x,y)||ArrayWall(Area[p.Site],f.X,f.Y,x,y,p))continue;
            f.Destination=true;f.ToX=x;f.ToY=y;
            return true;
        }
        return false;
    }
    bool BeginAirPursuit(Duel d,Actor runner,Actor hunter,Way mode,PilotFlight f){
        if(!CombatFlightRank(runner)||!CombatFlightRank(hunter)||d.Chase==null||
           !ReferenceEquals(hunter.Encounter,d)||!ReferenceEquals(runner.Encounter,d))return false;
        int index=ActiveDuels.IndexOf(d);
        if(index<0)return false;
        var pursuit=hunter.Pilot;Way vehicle=hunter.Mode;
        if(pursuit==null&&!HuntLaunch(hunter,out vehicle,out pursuit))return false;
        if(CellsApart(f.X-pursuit.X,f.Y-pursuit.Y)>=C("airChaseGap"))return false;
        void Lift(Actor p,Way way,PilotFlight flight){
            ClearPursuitWolves(p);
            p.X=p.FromX=p.ToX=flight.X;p.Y=p.FromY=p.ToY=flight.Y;
            p.Leg=null;
            StartPilot(p,way,flight);
        }
        Lift(runner,mode,f);
        if(hunter.Pilot==null)Lift(hunter,vehicle,pursuit);
        runner.Why=WayName(mode)+"逃离"+hunter.Name+"的追杀";
        hunter.Why=WayName(vehicle)+"追杀"+runner.Name;
        var path=new Pursuit(Tick,Tick+1,pursuit.X,pursuit.Y,f.X,f.Y,false){Airborne=true};
        BindAirPursuit(index,d,hunter,runner,path,hunter.Name+WayName(vehicle)+"追击"+runner.Name);
        return true;
    }
    void BindAirPursuit(int index,Duel d,Actor hunter,Actor runner,Pursuit path,string note){
        hunter.Until=runner.Until=path.End;
        ActiveDuels[index]=hunter.Encounter=runner.Encounter=d with{Chase=path,Tick=Tick,Next=path.End,Result=note};
    }
    static void EndHuntFlight(Actor p){
        var f=p.Pilot!;
        p.X=p.FromX=p.ToX=f.X;p.Y=p.FromY=p.ToY=f.Y;
        p.Pilot=null;p.Mode=Way.Road;p.AirStep=-1;p.AirRatio=0;
    }
    string? LandInPursuit(Duel d,Actor p){
        int index=ActiveDuels.IndexOf(d);
        if(index<0)return "追击已结束";
        if(p.Id==d.Winner){
            FinishAirPursuit(index,d,"追兵落地收手");
            return null;
        }
        PursueOnFoot(index,d,Get(d.Winner)!,p);
        return null;
    }
    void PursueOnFoot(int index,Duel d,Actor hunter,Actor runner){
        EndHuntFlight(runner);
        if(IsPossessed(runner))Control!.Order="";
        // Only the runner changes gait. No new roll for the hunt, no fresh
        // flight budget for the hunter, and no teleport to the old battle site.
        var route=PlanPursuit(hunter,runner,true);
        if(route==null){
            FinishAirPursuit(index,d,"落地后追击受阻");return;
        }
        var path=route with{Airborne=true};
        runner.Leg=PlanLeg(runner,Gait.Run,CellsApart(path.RunnerX-runner.X,path.RunnerY-runner.Y))
            with{GiantTicks=GiantTime(runner)};
        runner.Why="落地奔逃，躲避"+hunter.Name;
        BindAirPursuit(index,d,hunter,runner,path,runner.Name+"落地奔逃，"+hunter.Name+"继续追击");
    }
    public double PursuitGap(Duel d){
        var a=MotionAt(Get(d.First)!);var b=MotionAt(Get(d.Second)!);
        return CellsApart(a.X-b.X,a.Y-b.Y);
    }
    // Follow the moving target once per world tick. In particular the hunter
    // never gets to move before a lower-ID runner merely due to list order.
    void StepAirPursuit(int index,Duel d){
        var hunter=Get(d.Winner)!;var runner=Get(d.First==d.Winner?d.Second:d.First)!;
        var h=hunter.Pilot!;
        var path=d.Chase!;
        const double reach=.55;
        bool Touching(Motion pos)=>CellsApart(pos.X-h.X,pos.Y-h.Y)<=reach+1e-8&&
            !ArrayWall(Area[d.Site],h.X,h.Y,pos.X,pos.Y,hunter);
        if(h.Remaining<=1e-8){FinishAirPursuit(index,d,"追兵航程已尽");return;}
        if(PursuitGap(d)>=C("airChaseGap")){FinishAirPursuit(index,d,"相距过远，追兵失去踪迹");return;}
        if(runner.Pilot is {} f){
            if(Touching(MotionAt(runner))){FinishAirPursuit(index,d,"空中追上击杀",true);return;}
            bool player=IsPossessed(runner);
            bool held=player&&(DirectX|DirectY)!=0&&!f.Returning;
            if(held)f.Destination=false;
            double dx=f.X-h.X,dy=f.Y-h.Y;
            if(held)(dx,dy)=Heading(DirectX,DirectY,1);
            else if(f.Destination)(dx,dy)=(f.ToX-f.X,f.ToY-f.Y);
            double limit=f.Destination?CellsApart(dx,dy):double.MaxValue;
            var step=player&&!held&&!f.Destination?FlyStep.Moving:FlyStride(runner,f,dx,dy,limit,held);
            if(runner.Encounter!=d)return; // A successful border crossing ended the local pursuit.
            if(held&&step==FlyStep.Blocked)step=FlyStep.Moving;
            if(step!=FlyStep.Moving||f.Remaining<=1e-8){
                if(CanTouchDown(runner,f.X,f.Y)){
                    PursueOnFoot(index,d,hunter,runner);
                    if(runner.Encounter==null)return;
                    d=runner.Encounter;path=d.Chase!;
                }else if(f.Returning&&step!=FlyStep.Arrived||!ReserveLanding(runner,f,f.X,f.Y,f.Remaining,0,0)){
                    FinishAirPursuit(index,d,"地形阻断追击");return;
                }else{
                    f.ToX=f.SafeX;f.ToY=f.SafeY;f.Returning=f.Destination=true;
                }
            }
        }else if(d.CampaignId!=0&&d.Unit!=null&&CoveredRetreat(d,runner,hunter,path,out bool allied)){
            if(!allied&&MemberOf(runner) is {WildCourt:true})Attach(runner,5);
            FinishAirPursuit(index,d,allied?"盟友掩护脱身":"同门掩护脱身");return;
        }
        var mark=MotionAt(runner);
        double vx=mark.X-h.X,vy=mark.Y-h.Y;
        double gap=CellsApart(vx,vy);
        var move=FlyStride(hunter,h,vx,vy,Math.Max(0,gap-reach));
        if(Touching(mark)){FinishAirPursuit(index,d,runner.Pilot==null?"落地后被追上击杀":"空中追上击杀",true);return;}
        if(h.Remaining<=1e-8){FinishAirPursuit(index,d,"追兵航程已尽");return;}
        if(move!=FlyStep.Moving){FinishAirPursuit(index,d,"追兵前路受阻");return;}
        if(PursuitGap(d)>=C("airChaseGap")){FinishAirPursuit(index,d,"相距过远，追兵失去踪迹");return;}
        if(runner.Pilot==null){
            if(Tick>=path.End)FinishAirPursuit(index,d,"落地后甩开追兵");
            return;
        }
        BindAirPursuit(index,d,hunter,runner,path with{End=Tick+1,HunterX=h.X,HunterY=h.Y,RunnerX=mark.X,RunnerY=mark.Y},d.Result);
    }
    void FinishAirPursuit(int index,Duel d,string reason,bool caught=false){
        var a=Get(d.First)!;var b=Get(d.Second)!;
        var hunter=d.Winner==a.Id?a:b;var runner=hunter==a?b:a;
        var h=MotionAt(hunter);var r=MotionAt(runner);
        var final=d.Chase! with{End=Tick,Caught=caught,HunterX=h.X,HunterY=h.Y,RunnerX=r.X,RunnerY=r.Y};
        ActiveDuels.RemoveAt(index);
        string note=d.Result+"，"+reason+(caught?"":"，"+runner.Name+"脱身");
        Settle(d with{Chase=final},a,b,note,caught);
        if(IsPossessed(hunter)||IsPossessed(runner))flightNotice=reason;
    }
    bool ValidAirPursuit(Duel d,Actor hunter,Actor runner,Region map){
        var c=d.Chase!;
        if(!Wild||c.Caught||!CombatFlightRank(hunter)||!CombatFlightRank(runner)||
           hunter.Pilot is not {Care:0,Remaining:>0,Destination:false} h||hunter.Leg!=null||h.Launch>c.Start)return false;
        if(runner.Pilot is not {} f)
            return runner.Leg is {Style:Gait.Run}&&ClearRun(map,runner,c.RunnerX,c.RunnerY);
        return f.Care==0&&runner.Leg==null&&f.Launch==c.Start&&c.End==Tick+1&&
            c.HunterX==h.X&&c.HunterY==h.Y&&c.RunnerX==f.X&&c.RunnerY==f.Y;
    }
}
