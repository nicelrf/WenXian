using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // A map pass may be presented several times during the same simulation
    // tick. Keep the candidates in original population order, not draw order.
    // Special actors retain their full per-frame projection, including flight,
    // indoor seats and formations. Never read any of this on the worker.
    readonly record struct MapCandidate(Actor Person, WalkingStep? Segment);
    readonly List<MapCandidate> mapCandidates=new();
    readonly List<int> activeBuildingSites=new();
    long candidateTick=-1;
    int candidateScene,candidateMap,candidateSelection,candidateFollow,candidatePopulation,candidateRevision;
    float candidateZoom;
    bool candidateFringe;
    V candidateCamera;
    World? candidateWorld;

    void ForgetCandidates(){
        candidateWorld=null;
        mapCandidates.Clear();
        activeBuildingSites.Clear();
    }

    bool ReuseCandidates(){
        if(candidateWorld!=world||candidateTick!=world.Tick||candidateScene!=sceneFrame||candidateFringe!=prepareFringe||
           candidateMap!=current||candidateZoom!=zoom||candidateCamera!=camera||
           candidatePopulation!=world.People.Count||candidateSelection!=selected||candidateFollow!=following||
           candidateRevision!=world.Maps[current].Revision)return false;
        candidateScene++;
        foreach(int site in activeBuildingSites)busySites.Add(site);
        double t=Math.Min(carry,1);
        foreach(var entry in mapCandidates){
            if(entry.Segment is {} step)ProjectWalker(entry.Person,step,t);
            else GatherOne(entry.Person);
        }
        return true;
    }
    void RememberCandidates(){
        candidateTick=world.Tick;candidateWorld=world;candidateScene=sceneFrame+1;
        candidateMap=current;candidateSelection=selected;candidateFollow=following;
        candidateRevision=world.Maps[current].Revision;candidatePopulation=world.People.Count;
        candidateZoom=zoom;candidateCamera=camera;candidateFringe=prepareFringe;
    }

    // The full segment must miss one edge to reject it. Keep the projection
    // and the t==1 endpoint identical to World.MotionAt even at a pixel boundary.
    bool MayEnter(WalkingStep s){
        V a=Screen(s.X,s.Y),b=Screen(s.NextX,s.NextY);
        if(prepareFringe)return !(Math.Max(a.X,b.X)<ViewLeft-205||Math.Min(a.X,b.X)>ViewRight+205||
                                  Math.Max(a.Y,b.Y)<ViewTop-130||Math.Min(a.Y,b.Y)>ViewBottom+220);
        return !(Math.Max(a.X,b.X)<ViewLeft-100||Math.Min(a.X,b.X)>ViewRight+100||
                 Math.Max(a.Y,b.Y)<ViewTop-40||Math.Min(a.Y,b.Y)>ViewBottom+200);
    }
    V WalkerFoot(WalkingStep s,double t){
        double x=t==1?s.NextX:s.X+(s.NextX-s.X)*t;
        double y=t==1?s.NextY:s.Y+(s.NextY-s.Y)*t;
        return Screen(x,y);
    }
    void ProjectWalker(Actor a,WalkingStep s,double t){
        var foot=WalkerFoot(s,t);
        if(!VisibleFigure(foot)){
            RememberFringe(a,foot);return;
        }
        agents.Add((foot,a,s.Facing,false));
    }
}
