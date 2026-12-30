using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Route samples stay separate from combat bodies so walking, sword flight,
    // boats and the depth pass continue to use the actual map locomotion.
    readonly Dictionary<int,(V Foot,bool Red)> marchers=[];
    readonly HashSet<int> isRelief=[];
    Duel? Chasing(Campaign c,int id)=>world.Get(id)?.Encounter is {Chase:{}} d&&d.CampaignId==c.Id?d:null;
    V SitePoint(int site)=>new(world.Sites[site].X,world.Sites[site].Y);
    V? OnMarch(Campaign c,int id){
        if(world.Get(id) is not {InRealm:false} p||p.InMine>=0||world.OnMap(p)!=current||
            (p.Encounter==null?!c.Marching(id)&&!(c.Contains(id)&&Withdrawing(p)):Chasing(c,id)==null))return null;
        var loc=world.MotionAt(p,Math.Min(carry,1));
        return new V((float)loc.X,(float)loc.Y);
    }
    void GatherMarchers(){
        marchers.Clear();isRelief.Clear();
        foreach(var c in world.Campaigns){
            if(world.Area[c.Site]!=current)continue;
            Add(c.SideA,true);Add(c.SideB,false);
            isRelief.UnionWith(c.AlarmA.Relief);
            isRelief.UnionWith(c.AlarmB.Relief);
            void Add(List<int> side,bool red){
                foreach(int id in side){
                    if(OnMarch(c,id) is not {} pos)continue;
                    var foot=Screen(pos.X,pos.Y);
                    marchers[id]=(foot,red);
                    if(zoom>=.6f&&foot.X>=-60&&foot.Y>=-10&&foot.X<1500&&foot.Y<1080){
                        visibleFighters.Add(foot);
                        duelClearings.Add(new Rect2(foot,V.Zero));
                    }
                }
            }
        }
    }
    float HoldShare(Campaign c)=>Math.Clamp((float)c.Hold/Math.Max(1,world.HoldRequired(c)),0,1);
    string WarGoal(Campaign c){
        if(c.Mine>=0)return "矿口";
        if(world.CourtById(c.Defender) is not {} defending)return "争地";
        int cell=world.Cell(c.Site);
        if(world.CourtById(c.Attacker)?.Claims.Contains(cell)==true)return "争地";
        return world.Maps[world.Area[c.Site]].DistanceSquared(cell,world.Cell(defending.Site))<=72?"山门":"争地";
    }
    string ObjectivePlace(Campaign c)=>WarGoal(c) switch{"山门"=>"山门外据点","矿口"=>"矿口据点",_=>"争地"};
    int Occupier(Campaign c){
        if(c.Hold<=0)return 0;
        int id=0;double best=double.MaxValue;
        var goal=world.Sites[c.Site];
        foreach(int candidate in c.SideA){
            if(!c.Marching(candidate)||world.Get(candidate) is not {Moving:false,Encounter:null} p||
                world.OnMap(p)!=world.Area[c.Site])continue;
            var pos=world.MotionAt(p);
            double dx=pos.X-goal.X,dy=(pos.Y-goal.Y)/.6;
            double distance=dx*dx+dy*dy;
            var map=world.Maps[world.Area[c.Site]];
            if(distance>34*34||distance>=best||!map.ClearPatch(map.CellAt(pos.X,pos.Y),world.Cell(c.Site)))continue;
            best=distance;id=candidate;
        }
        return id;
    }
    int Vanguard(Campaign c,List<int> side,V goal){
        int first=0;float distance=float.MaxValue;
        foreach(int id in side){
            if(!c.Marching(id)||Chasing(c,id)!=null||OnMarch(c,id) is not {} point)continue;
            float dist=(point-goal).LengthSquared();
            if(dist>=distance)continue;
            first=id;distance=dist;
        }
        return first;
    }
}
