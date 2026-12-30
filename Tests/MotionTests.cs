using WenXian.Sim;

static class MotionTests
{
    const int Width=48,Center=Width*24+24;
    static Region Grid(int target,bool flight){
        var cells=new byte[Width*Width];
        if(!flight)Array.Fill(cells,(byte)Ground.Grass);
        cells[Center]=cells[target]=(byte)Ground.Grass;
        return new Region{Width=Width,Height=Width,Cells=cells,Wild=true};
    }
    public static void Run(Rules rules,Action<bool,string> check){
        World Round(World world)=>Storage.Decode(Storage.Encode(world),rules);
        // Grid offsets in screen compass order. An isometric grid diagonal
        // is a horizontal or vertical line on the screen.
        int[] steps=[-Width-1,-Width,1-Width,1,Width+1,Width,Width-1,-1];
        for(int i=0;i<8;i++){
            int step=steps[i],target=Center+step*8;
            var face=(Facing)i;
            var opposite=(Facing)((i+4)%8);
            var sim=new World(1,0,rules,maps:[Grid(target,false)]);
            var walker=sim.SpawnAt(0,Center);
            double unit=i%2==0?Math.Sqrt(2):1;
            if(sim.GuideWalk(walker,0,target)!=""||sim.MotionAt(walker).Facing!=face)
                throw new Exception("wrong initial direction "+face);
            sim.Advance(walker.Until/2);
            var still=Round(sim);
            check(walker.Moving&&sim.MotionAt(walker).Facing==face&&still.MotionAt(still.People[0])==sim.MotionAt(walker),
                $"{face} directed field walk and restored orientation");
            foreach(bool flight in new[]{false,true}){
                var w=new World(3,0,rules,maps:[Grid(target,flight)]);
                var a=w.SpawnAt(0,Center);
                var b=w.SpawnAt(0,target);
                if(flight){
                    check(!w.Maps[0].Connected(Center,target)&&!w.Send(a,b.Site,false),"no free transport across water "+face);
                    w.GiveSword(a);w.GiveSword(b);
                    if(!w.Send(a,b.Site,false)||!w.Send(b,a.Site,true))throw new Exception("sword unavailable");
                    w.Advance(a.Until/2);
                    var resume=Round(w);
                    check(w.MotionAt(a).Airborne&&w.MotionAt(a).Facing==face&&w.MotionAt(b).Facing==opposite&&
                        w.MotionAt(a)==resume.MotionAt(resume.Get(a.Id)!),"airborne directions and restore "+face);
                    continue;
                }
                if(!w.Send(a,b.Site,false)||!w.Send(b,a.Site,true))throw new Exception("route unavailable");
                var route=a.Route!;
                var p=w.MotionAt(a,a.Until*.5*route.Length/(route.Length+a.Exit));
                var q=w.MotionAt(b,b.Until*.5*route.Length/(route.Length+b.Exit));
                var pt=w.Maps[0].Point(Center+step*4);
                w.Advance(a.Until/2);
                var replay=Round(w);
                check(route.Cells.Length==9&&Math.Abs(route.Length-unit*8)<1e-8&&p.Facing==face&&q.Facing==opposite&&
                    !p.Airborne&&!q.Airborne&&Math.Abs(p.X-pt.X)+Math.Abs(p.Y-pt.Y)<1e-7&&
                    replay.MotionAt(replay.People[0],.5)==w.MotionAt(a,.5)&&replay.MotionAt(replay.People[1])==w.MotionAt(b),
                    $"{face} {route.Mode} in both directions, midpoint and mid-journey restore");
            }
        }
        var bend=Grid(Center+Width+1,false);
        bend.Cells[Center+1]=(byte)Ground.Peak;
        var detour=new World(1,0,rules,maps:[bend]);
        var actor=detour.SpawnAt(0,Center);detour.Send(actor,detour.Locate(0,Center+Width+1),false);
        double turn=actor.Until/(2+actor.Exit);
        check(actor.Route!.Cells.SequenceEqual(new[]{Center,Center+Width,Center+Width+1})&&
            detour.MotionAt(actor,turn-.001).Facing==Facing.SouthWest&&
            detour.MotionAt(actor,turn+.001).Facing==Facing.SouthEast,"turn exactly at waypoint, no clipping peak");
        bend.Cells[Center+Width]=bend.Cells[Center-Width]=bend.Cells[Center-1]=0;
        check(!bend.Connected(Center,Center+Width+1),"no passage through a blocked land corner");
        var channel=Grid(Center+Width+1,true);
        channel.Cells[Center+1]=(byte)Ground.Peak;
        check(!channel.Connected(Center,Center+Width+1),"no free route between islands");
    }
}
