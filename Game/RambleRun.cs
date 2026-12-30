using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    readonly record struct RunStep(V Aim,float Distance,float Speed,bool Air);
    readonly Dictionary<int,RunStep> rambleFeet=[];

    // These are short demonstrations in a clearing. Reserve a complete
    // out-and-back lane, including room to pass the person in the next lane.
    // No route, destination or standing order in the world is ever changed.
    void PlaceRambleRunners(){
        rambleFeet.Clear();
        if(agents.Count is <2 or >=160||zoom<.55f||world.Outings.Count==0)return;
        for(int i=0;i<agents.Count;i++){
            var p=agents[i].a;
            if(p.Party is {Stage:OutingStage.Pause,Activity:RambleAct.Race or RambleAct.Chase} o&&p.Id==o.Leader)
                RambleLanes(o);
        }
    }
    void RambleLanes(Outing o){
        if(o.Members.Count is <2 or >8)return;
        Span<int> lanes=stackalloc int[8];
        Span<V> feet=stackalloc V[8];
        int count=0;
        for(int i=0;i<agents.Count;i++){
            var (v,p,_,air)=agents[i];
            if(p.Party!=o)continue;
            if(air||p.Moving||p.BusyField||p.Encounter!=null||p.Wards is {Count:>0}||count>=8)return;
            feet[count]=(v-new V(720,450))/zoom+camera;
            lanes[count++]=i;
        }
        if(count!=o.Members.Count)return;
        bool race=o.Activity==RambleAct.Race;
        float length=race?42:27;
        // Use the same course throughout the run. Never reroll the heading
        // because a bystander changed position at a later frame.
        V offset=V.Zero;
        int initial=(int)(World.IdentityRoll(world.Seed,o.Leader,o.Stop)%8);
        for(int attempt=0;attempt<8;attempt++){
            var step=FieldAxis[(initial+attempt*3)%8]*new V(length,length*.5f);
            bool free=true;
            for(int n=0;n<count&&free;n++){
                var start=feet[n];
                if(!OpenExchange(start,start+step)){free=false;break;}
                var runner=agents[lanes[n]].a;
                for(int i=1;i<=4;i++){
                    var foot=start+step*(i*.25f);
                    if(!world.AllowsLeisure(runner,current,foot.X,foot.Y)){free=false;break;}
                }
                for(int j=0;j<count;j++)if(n!=j&&EntersRun(start,step,feet[j])){free=false;break;}
            }
            if(free){offset=step;break;}
        }
        if(offset==V.Zero)return;
        foreach(var (foot,p,_,air) in agents){
            if(air||p.Party==o||WatchingInside(p))continue;
            V spot=(foot-new V(720,450))/zoom+camera;
            for(int k=0;k<count;k++)if(EntersRun(feet[k],offset,spot))return;
        }
        float t=(float)RamblePhase(o);
        for(int k=0;k<count;k++){
            int i=lanes[k];var old=agents[i];var p=old.a;
            bool winner=p.Id==o.Winner;
            float delay=race?.05f:.02f+.18f*k/count;
            float duration=race?(winner?.68f:.74f+.06f*k/count):.64f;
            float progress=(t-delay)/duration;
            if(progress is <=0 or >=1)continue;
            float fraction=RestBeat(progress);
            V aim=progress<.5f?offset:-offset;
            float distance=length*(progress<.5f?fraction:2-fraction);
            float speed=EaseSeat(Math.Abs(MathF.Sin(Mathf.Tau*progress))*3);
            rambleFeet[p.Id]=new(aim,distance,speed,race&&o.SkyRace);
            agents[i]=(old.v+offset*(fraction*zoom),p,Motion.Direction(aim.X,aim.Y),false);
        }
    }
    static bool EntersRun(V a,V step,V spot){
        V d=(spot-a)*new V(1,2),s=step*new V(1,2);
        float part=Math.Clamp(d.Dot(s)/s.LengthSquared(),0,1);
        return (d-s*part).LengthSquared()<21*21;
    }
}
