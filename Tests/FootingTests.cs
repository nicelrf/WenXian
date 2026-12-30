using WenXian.Sim;
using static WenXian.Sim.World;

static class FootingTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int width=96,start=width*48+20;
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        (World w,Actor a) Take(JourneyPurpose purpose,int steps=8,double tired=0,Way gear=Way.Road,int range=100){
            var map=Region.Generate(315,0,width,width,pixels:Enumerable.Repeat((byte)1,width*width).ToArray());
            var w=new World(418,0,rules,new(rules.Default){["risk"]=0,["swordRange"]=range},[map]);
            var a=w.SpawnAt(0,start);
            if(gear==Way.Sword)w.GiveSword(a);
            if(gear==Way.Boat)w.GiveBoat(a);
            if(gear==Way.Escape){w.Promote(a,true);w.Promote(a,true);}
            a.Journey=2;a.Focus=w.Locate(0,start+steps);a.Fatigue=tired;
            var pt=map.Point(start+steps);
            w.FollowField(a,a.Focus,pt.X,pt.Y,Enumerable.Range(start,steps+1).ToArray(),Work.Wander,"行路测试",purpose:purpose);
            return(w,a);
        }
        var stroll=Take(JourneyPurpose.Patrol);
        var travel=Take(JourneyPurpose.Routine);
        var run=Take(JourneyPurpose.Support);
        check(stroll.a.Until>travel.a.Until&&travel.a.Until>run.a.Until&&stroll.a.Leg!.Style==Gait.Stroll&&
              travel.a.Leg!.Style==Gait.Travel&&run.a.Leg!.Style==Gait.Run,"three speeds over the same route");
        foreach(var (w,a) in new[]{stroll,travel,run}){
            double length=a.Leg!.Length;
            double Step(double t)=>w.Footwork(a,t).Pixels/Math.Sqrt(2048);
            double d=Step(.25),cruise=Step(a.Until/2d+.25)-Step(a.Until/2d);
            check(d>0&&d<cruise&&length-Step(a.Until-.25)<cruise&&Math.Abs(Step(a.Until)-length)<1e-8,
                  "soft takeoff and stop, exact ground stride "+a.Leg.Style);
            var before=Storage.Hash(w);
            for(int i=0;i<100;i++){w.MotionAt(a,i*.01);w.Footwork(a,i*.01);}
            check(before==Storage.Hash(w),"foot and camera samples are read-only "+a.Leg.Style);
            w.Advance(a.Until/2);
            check(Math.Abs(a.Fatigue-Step(0)*a.Leg.Cost)<1e-8,"spend by actual distance "+a.Leg.Style);
        }
        check(stroll.a.Fatigue==0&&travel.a.Fatigue>0&&run.a.Fatigue>travel.a.Fatigue,"running costs more per cell");
        var tired=Take(JourneyPurpose.Support,tired:.9);
        int destination=tired.a.Focus;
        tired.w.Advance(tired.a.Until/2);
        check(tired.a.Fatigue==1&&tired.w.Stamina(tired.a)==0&&tired.w.Footwork(tired.a).Style==Gait.Stroll&&
            tired.a.Until>run.a.Until&&tired.a.Until<stroll.a.Until,"run until exhausted then slow down on the same route");
        var resumed=Round(tired.w);
        long left=tired.a.Until-tired.w.Tick;
        tired.w.Advance(left);for(int i=0;i<left;i++)resumed.Advance(1);
        check(Storage.Hash(tired.w)==Storage.Hash(resumed)&&tired.a.Site==destination,"exhausted arrival and reload are deterministic");
        var calm=Take(JourneyPurpose.Patrol,tired:.5);calm.w.Advance(TickRate);
        check(Math.Abs(calm.a.Fatigue-.475)<1e-8,"strolling regains half resting stamina");
        var rest=calm.w.SpawnAt(0,start-1);rest.Fatigue=.5;calm.w.Advance(TickRate);
        check(Math.Abs(rest.Fatigue-.45)<1e-8,"rest regenerates stamina");
        rest.Fatigue=1.1;
        bool rejected=false;
        try{Round(calm.w);}catch(InvalidDataException){rejected=true;}
        check(rejected,"reject invalid saved stamina");
        var plain=Take(JourneyPurpose.Routine,gear:Way.Sword);
        var noGear=Take(JourneyPurpose.Urgent);
        check(plain.a.AirStep<0&&noGear.a.AirStep<0&&noGear.a.Leg!.Style==Gait.Travel,"ordinary travel stays grounded, no free emergency flight");
        foreach(var way in new[]{Way.Sword,Way.Boat,Way.Escape}){
            var (w,a)=Take(JourneyPurpose.Urgent,gear:way);
            check(a.Mode==way&&a.AirStep==1&&a.Leg!.Style==Gait.Travel&&a.Until<plain.a.Until,
                  "urgent travel combines walking and flight "+way);
            w.Advance(a.Until/2);
            var copy=Round(w);double spent=a.Fatigue;
            w.Advance(1);copy.Advance(1);
            check(w.MotionAt(a).Airborne&&spent>0&&Math.Abs(a.Fatigue-spent)<1e-8&&Storage.Hash(copy)==Storage.Hash(w),
                  "no footsteps charged in flight, survives load "+way);
            w.Advance(a.Until-w.Tick-1);
            check(!w.MotionAt(a).Airborne&&a.Fatigue>spent,"land and approach on foot "+way);
        }
        foreach(int steps in new[]{8,3}){
            var (w,a)=Take(JourneyPurpose.Urgent,steps:steps,gear:Way.Sword);
            var leg=a.Leg!;
            var pass=leg.Passage(a);
            bool idle=steps==3;
            check((pass.Start<pass.LiftOff)==idle&&(pass.Touchdown<pass.End)==idle&&pass.LiftOff<pass.Touchdown,
                  "reserve stationary boarding only at a bare bank "+steps);
            check(a.Until-a.Since==(long)Math.Ceiling(leg.DurationWeight*TickRate/w.WalkingPace(a)),
                  "boarding preserves arrival "+steps);
            Motion Phase(double u)=>w.MotionAt(a,pass.LiftOff+u*(pass.Touchdown-pass.LiftOff)-w.Tick);
            var first=Phase(0);var last=Phase(1);var mid=Phase(.5);
            check(first.Lift<1e-6&&last.Lift<1e-6&&mid.Lift==1&&mid.Airborne&&
                Math.Abs(mid.X-(first.X+last.X)*.5)<1e-6&&last.X>first.X,"level landing and midpoint "+steps);
            double cruise=Phase(.51).X-mid.X;
            check(Phase(.01).X-first.X<cruise&&last.X-Phase(.99).X<cruise,"accelerate and brake "+steps);
            bool steady=true;
            for(int i=1;i<=60;i++){
                double u=i/60d;
                var here=Phase(u);
                double pixels=w.Footwork(a,pass.Start+(pass.End-pass.Start)*u-w.Tick).Pixels;
                steady&=here.X>=first.X&&here.Y>=first.Y&&here.Lift is >=0 and <=1&&
                    Math.Abs(pixels-leg.FlyFrom*Math.Sqrt(2048))<1e-6;
                first=here;
            }
            check(steady,"never reverse or charge a mid-air footstep "+steps);
            w.Advance(a.Until);
            check(Math.Abs(a.X-last.X-(idle?0:32))<1e-6&&Math.Abs(a.Fatigue-leg.Spent(leg.Length-leg.Flight))<1e-6,
                  "exact final dismount and fatigue "+steps);
        }
        {
            var (w,a)=Take(JourneyPurpose.Urgent,gear:Way.Sword);
            var patient=w.SpawnAt(0,start+9);
            patient.Until=2000;
            var pass=a.Leg!.Passage(a);
            long due=a.Until;
            bool straight=true;
            for(int i=0;i<due;i++){
                if(i>pass.End){
                    var foot=w.MotionAt(a,.5);
                    straight&=Math.Abs(foot.X-a.ToX-2*(foot.Y-a.ToY))<1e-5;
                }
                w.Advance(1);
            }
            check(straight&&a.Site==w.Locate(0,start+8),
                  "no swerve or jump when dismounting short of a bystander");
        }
        var shortHop=Take(JourneyPurpose.Urgent,gear:Way.Sword,range:3);
        check(shortHop.a.AirStep==1&&shortHop.a.Footpath![2]-shortHop.a.Footpath[1]==3,"respect emergency flight range");
        var bend=new Trail(0,1,Way.Field,[start,start+1,start+1+width],width);
        check(bend.Corner(.95)>.95&&bend.Corner(1)==1&&bend.Corner(1.05)<1.05,"slow and turn without cutting the corner");
        foreach(int prior in new[]{-1,0,1,2,int.MaxValue}){
            foreach(double position in new[]{-.01,0,.15,.95,Math.BitDecrement(1d),1,Math.BitIncrement(1d),1.05,2,2.01}){
                int hint=prior;
                double curved=bend.Corner(position,ref hint);
                if(curved!=bend.Corner(position)||bend.Segment(curved,hint)!=bend.Segment(curved))
                    throw new Exception($"route sample changed at {position} after {prior}");
            }
        }
        check(true,"route hints preserve the exact segment on both sides of a turn and after changing paths");

        // Respond to an actual water alarm from inland, then pick up the swimmer.
        var land=Enumerable.Repeat((byte)1,width*width).ToArray();
        var rescue=new World(418,0,rules,maps:[Region.Generate(315,0,width,width,pixels:(byte[])land.Clone())]);
        var swimmer=rescue.SpawnAt(0,start);swimmer.Fatigue=.5;
        var helper=rescue.SpawnAt(0,start+12);rescue.GiveSword(helper);
        foreach(var (lo,hi) in TerrainBrush.Rows(rescue.Maps[0],start,3))Array.Fill(land,(byte)0,lo,hi-lo+1);
        rescue.Reshape(0,land);
        check(swimmer.Water is {Stamina:.5},"walking and swimming draw on the same remaining stamina");
        int shore=rescue.Locate(0,start+4);
        swimmer.Water!.Help=[new(helper.Id,1,shore)];swimmer.Water.Health=5000;
        rescue.Advance(1);
        check(helper.RescueBank==shore&&helper.Mode==Way.Sword&&helper.AirStep>=0&&helper.Leg?.Style==Gait.Travel,
              "water distress dispatches a real helper with walking and emergency flight");
        var washed=Round(rescue);
        var flooded=(byte[])land.Clone();flooded[start+4]=0;
        washed.Reshape(0,flooded);
        check(washed.Get(helper.Id) is {Moving:false,RescueBank:-1}&&Round(washed).Get(helper.Id)!.RescueBank==-1,
              "flooding the intended bank releases the responder on cancellation and reload");
        var replay=Round(rescue);
        for(int i=0;i<180&&swimmer.Water!=null;i++){rescue.Advance(1);replay.Advance(1);}
        check(swimmer.Water==null&&helper.Site==shore&&helper.RescueBank==-1&&swimmer.Site==shore&&helper.Fatigue>0&&Storage.Hash(replay)==Storage.Hash(rescue),
              "flight to the bank, rescue, return and replay retain spent stamina");
    }
}
