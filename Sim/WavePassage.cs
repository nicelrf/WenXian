namespace WenXian.Sim;

// Pairs of fractions on the original straight segment, not a single multiplier
// on the entire journey. A shoreline can be crossed many times in one flight.
public sealed record WaterPass(double[] Runs,double Distance,double Cost,bool Swift){
    internal bool Valid(){
        if(Runs==null||Runs.Length<2||Runs.Length%2!=0||!double.IsFinite(Distance+Cost)||Distance<=0||Cost<0)return false;
        double last=-1;
        foreach(double t in Runs){
            if(!double.IsFinite(t)||t<0||t>1||t<=last)return false;
            last=t;
        }
        return true;
    }
    public double Wet(double position){
        double length=0;
        for(int i=0;i<Runs.Length&&Runs[i]<position;i+=2)length+=Math.Min(position,Runs[i+1])-Runs[i];
        return length;
    }
    public double TimeShare()=>Swift?1-Wet(1)/6:1;
    public double Position(double clock){
        if(!Swift)return clock;
        double at=clock*TimeShare();
        for(int i=0;i<Runs.Length&&Runs[i]<at;i+=2)
            at+=Math.Min((at-Runs[i])*.2,(Runs[i+1]-Runs[i])/6);
        return Math.Min(1,at);
    }
}
public sealed partial class World {
    internal WaterPass? TraceWater(Actor p,Region m,double x,double y,double tx,double ty){
        if(p.Rank<2)return null;
        double dx=tx-x,dy=ty-y;
        double u=x/64+y/32+m.Width*.5,v=y/32-x/64+m.Height*.5;
        double du=dx/64+dy/32,dv=dy/32-dx/64;
        double distance=Math.Sqrt(du*du+dv*dv);
        if(distance<1e-8)return null;
        static double First(double u,double d)=>d==0?double.PositiveInfinity:
            ((d>0?Math.Floor(u)+1:Math.Ceiling(u)-1)-u)/d;
        double a=First(u,du),b=First(v,dv);
        List<double>? runs=null;
        for(double t=0;t<1;){
            double end=Math.Min(1,Math.Min(a,b));
            double mid=(t+end)*.5;
            int cell=m.CellAt(x+dx*mid,y+dy*mid);
            if(end-t>1e-10&&cell>=0&&m.Cells[cell]==0&&!m.Land(cell)){
                runs??=[];
                if(runs.Count>0&&t-runs[^1]<1e-10)runs[^1]=end;
                else{runs.Add(t);runs.Add(end);}
            }
            if(end==a)a+=1/Math.Abs(du);
            if(end==b)b+=1/Math.Abs(dv);
            t=end;
        }
        if(runs==null)return null;
        bool swift=p.Knows(SecretArt.Waves)&&FitsBook(p,SecretArt.Waves);
        return new([..runs],distance,C("waterMana")*(swift?.5:1),swift);
    }
    void SpendWater(Actor p,FootLeg leg,WaterPass water){
        if(p.Step is {Wait:true} held&&held.Matches(p,Tick-1))return;
        var pass=leg.Passage(p);
        if(Tick<=pass.LiftOff||Tick-1>=pass.Touchdown)return;
        double At(long time)=>water.Wet(water.Position(pass.Sample(time,p.AirRatio).Along));
        double spent=(At(Tick)-At(Tick-1))*water.Distance*water.Cost;
        p.Spirit=Math.Max(0,p.Spirit-spent);
    }
    public bool RidingWave(Actor p){
        if(p.Pilot is not {Swift:true}&&p.Leg?.Water is not {Swift:true}&&(p.Rescuing==0||FlightFor(p) is not {} f||
            (Tick<f.Reach?f.OutWater:f.BackWater) is not {Swift:true}))return false;
        var pos=MotionAt(p);var m=Maps[Area[p.Site]];
        int k=m.CellAt(pos.X,pos.Y);
        return pos.Airborne&&k>=0&&m.Cells[k]==0&&!m.Land(k);
    }
}
