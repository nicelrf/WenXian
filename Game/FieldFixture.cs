namespace WenXian.Sim;

// Scenarios place actors through the same terrain and coordinate index as play.
internal static class FieldFixture
{
    internal static int LandSpot(this World world,int map=0){
        var m=world.Maps[map];
        int cell=m.FindLand(m.Width/2+m.Height/2*m.Width);
        if(!m.Wild||cell<0)throw new InvalidOperationException("场景需要可落脚的山野地形");
        return world.Locate(map,cell);
    }

    // Scatter only when the case requires separate people. Never assume that a
    // numeric site ID denotes land: mines and other world features are indexed first.
    internal static Actor SpawnOnLand(this World world,int offset=0,BirthPlan? plan=null){
        int map=world.StartMap;
        var m=world.Maps[map];
        int center=m.FindLand(m.Width/2+m.Height/2*m.Width);
        if(center<0)throw new InvalidOperationException("找不到可投放的草地或林地");
        int cell=center;
        if(offset>0){
            int start=(center+offset*Math.Max(4,m.Width/7))%m.Cells.Length;
            for(int i=0;i<m.Cells.Length;i++){
                int k=(start+i)%m.Cells.Length;
                if(k!=center&&m.OpenGround(k)&&m.Connected(center,k)){cell=k;break;}
            }
            if(cell==center)throw new InvalidOperationException("找不到第二个相通的落脚点");
        }
        return world.SpawnAt(map,cell,plan);
    }
}

public sealed partial class World {
    // The guide displays a real choice about a shared find. Start at the
    // invitation so unrelated day-to-day priorities cannot preempt the trip.
    internal void WarningForPanel(Actor listener,Actor source,Actor subject){
        HearWarning(listener,source.Id,new Dispute{Target=subject.Id,Cause=Offense.Robbery,Site=source.Site,Origin=Tick});
    }
    internal void InviteForPanel(Actor lead,Actor companion,Law scroll){
        StartJoint(lead,new MindFrame{Companion=companion.Id,Relic=scroll.Id,Ruin=scroll.Shrine,Choice=Work.Invite},
            Work.Invite,Terms.Together);
    }
}
