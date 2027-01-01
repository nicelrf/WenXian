using Godot;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    // Record where props were painted relative to the people, including
    // attached flags and counters that are not independent scenery entries.
    readonly List<(Prop Item,int Below,bool Faded)> painted=[];
    void MarkProp(in Prop p,bool faded=false){
        painted.Add((p,rendered.Count,faded));
        if(!faded&&!p.Canopy&&batch.Mask is {HasFigures:true} mask)BlockCanopy(mask,p);
    }
    Func<Prop,V,bool>? canopySolid;
    void BlockCanopy(FigureMask mask,Prop p){
        V corner=p.Foot-p.Sprite.Pivot*p.Scale,size=p.Sprite.Size*p.Scale;
        if(p.Mark!=null){
            var (source,pivot)=DynastyTile();
            corner=p.Foot-pivot*p.Scale;size=source.Size*(.5f*p.Scale);
        }else if(p.FlagCourt>=0||p.MeetProp!=0){
            // FlagSolid uses the (possibly mirrored) flag rectangle. Enclose
            // every MeetPropHit mesh, then keep the original screen clip.
            var bounds=p.MeetProp==0?new Rect2(corner,size):
                new Rect2(p.Foot-new V(100,103)*p.Scale,new V(200,113)*p.Scale);
            var visible=bounds.Grow(1).Intersection(displayBounds);
            if(!visible.HasArea())return;
            corner=visible.Position;size=visible.Size;
        }
        mask.Block(corner,corner+size,p,canopySolid??=SolidProp);
    }
    Prop? MapPropAt(V point,out int firstActor){
        firstActor=0;
        Prop? faded=null;
        bool throughCanopy=false;
        for(int i=painted.Count-1;i>=0;i--){
            var (p,below,dim)=painted[i];
            if(p.Mark==null&&p.MeetProp==0){
                var corner=p.Foot-p.Sprite.Pivot*p.Scale;
                var delta=point-corner;
                if(delta.X< -1||delta.Y< -1||delta.X>p.Sprite.Size.X*p.Scale+1||delta.Y>p.Sprite.Size.Y*p.Scale+1)continue;
            }
            if(!SolidProp(p,point))continue;
            bool active=p.Mark!=null||p.Ore!=null||p.Retreat>=0||p.Market>=0||p.Site>=0||p.MeetProp!=0;
            if(dim){
                if(!throughCanopy&&active)faded??=p;
                continue;
            }
            // Look beyond a crown only for people. Keep the original prop
            // target (e.g. a mine) and stop the search at the next solid roof.
            if(p.Canopy){
                if(!throughCanopy&&active)faded=p;
                throughCanopy=true;
                continue;
            }
            firstActor=below;
            return !throughCanopy&&active?p:faded;
        }
        return faded;
    }
    Prop? MapPropAt(V point)=>MapPropAt(point,out _);
    Prop? CompoundAt(V point)=>MapPropAt(point) is {Site:>=0} p?p:null;
    void InspectMapObject(){
        for(int i=Math.Min(terrainHitCount,hits.Count)-1;i>=0;i--)if(hits[i].r.HasPoint(pointer)){
            hits[i].action();hits.Clear();QueueRedraw();return;
        }
        int chosen=ActorAt(pointer);
        if(chosen!=0){
            Select(chosen,visibleResidents.Contains(chosen)||zoom<.34f||formation.TryGetValue(chosen,out var p)&&p.Body!=null);
            return;
        }
        if(world.Wild&&InspectField())return;
        if(CompoundAt(pointer) is {} prop&&world.Sects.TryGetValue(prop.Site,out var sect))OpenSect(sect,prop.House);
    }
    bool InspectField(){
        if(MapPropAt(pointer) is not {} p){
            // MeetInView projects from the current camera, unlike the
            // submitted prop and actor lists used for other hit tests.
            if(!OverMeetGround(previewMoved?mapLayer.Transform*pointer:pointer))return false;
            OpenMeet(current);return true;
        }
        if(p.MeetProp==3){
            if(world.Funds.Find(f=>f.Assembly?.Site==p.AssemblySite) is {} fund)OpenFoundingDetail(fund);
            return true;
        }
        if(p.MeetProp!=0){OpenMeet(current);return true;}
        if(p.Mark is {} mark){
            if(mark.War==0)OpenRealm();
            else OpenCampaign(mark.War);
        }
        else if(p.Ore is {} v)OpenField(2,v.Site);
        else if(p.Retreat>=0)OpenField(1,p.Retreat);
        else if(p.Market>=0)OpenField(3,p.Market);
        else return false;
        return true;
    }
}
