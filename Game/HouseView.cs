using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Combat, a hover, and a roster click must not change a wall's opacity.
    // Cave gardens, set dressing, mines and the brush keep their own rules.
    static bool SolidHouse(Prop p)=>p.Site>=0||p.Mark!=null||p.Retreat>=0&&p.Shadow>=1;
    bool WatchedHouse(Prop p)=>watchedRoom is {} place&&(place.Room is {} room
        ?p.Site==place.Site&&ReferenceEquals(p.House,room)
        :p.Retreat==place.Site&&p.Shadow>=1);
    void DrawRoomFloor(Interior place){
        if(zoom<.6f)return;
        // The roof is translucent, but the grass and road beneath the house
        // should not show through the floor. Use the actual rotated footprint.
        var wall=world.InteriorBase(place);
        V At(double x,double y){
            var pt=wall.Inside(x,y);
            return Screen(pt.X,pt.Y);
        }
        void PanelAt(double r,Color tone)=>DrawColoredPolygon([At(-r,-r),At(r,-r),At(r,r),At(-r,r)],tone);
        PanelAt(.96,new Color("3e322b"));
        PanelAt(.91,new Color("bd925f"));
        PanelAt(.87,new Color("836149"));
        int boards=place.Room?.Kind==Hall.Main||place.Room==null?10:6;
        for(int i=1;i<boards;i++){
            double y=1.74*i/boards-.87;
            DrawLine(At(-.87,y),At(.87,y),new Color("4634288c"),Math.Max(1,.45f*zoom),true);
            DrawLine(At(-.87,y+.025),At(.87,y+.025),new Color("efc6974d"),Math.Max(1,.38f*zoom),true);
        }
    }
    readonly record struct Roof(Prop Item,HouseBase? Base){
        // A building's artwork is anchored at the stairs. The near edge of
        // a rotated wall can sit behind or ahead of that anchor.
        public float Front(V foot,float zoom){
            if(Base is not {} wall)return Item.Foot.Y;
            double x=(foot.X-Item.Foot.X)/zoom;
            // Outside the side wall the painted plinth can still overlap a
            // visitor. Only someone past the rear corner belongs behind it.
            double y=wall.Front(x)??wall.Inside(x<wall.X?-1:1,-1).Y;
            return Item.Foot.Y+(float)y*zoom;
        }
    }
    readonly List<Roof> solidRoofs=[];
    readonly List<(float Depth,int Index)> houseOrder=[];
    void OrderHouses(bool dense){
        solidRoofs.Clear();houseOrder.Clear();
        foreach(var p in scenery){
            if(!SolidHouse(p))continue;
            HouseBase? wall=null;
            if(p.House is {} hall&&world.Sects.TryGetValue(p.Site,out var sect)){
                var (x,y)=hall.Anchor;
                wall=new HouseBase(sect.Appearance,hall,-x,-y);
            }else if(p.Retreat>=0&&world.Caves.TryGetValue(p.Retreat,out var cave))
                wall=World.CaveBase(cave.Level,0,0);
            solidRoofs.Add(new(p,wall));
        }
        if(solidRoofs.Count==0||zoom<.34f)return;
        // Start in foot order. Reorder only if a wall and its stair anchor
        // disagree. The depth key is private to drawing and picking.
        int first=0;
        float margin=zoom*56;
        bool adjusted=false;
        for(int n=0;n<agents.Count;n++){
            var (foot,_,_,flying)=dense?orderedAgents[n]:agents[n];
            float depth=foot.Y;
            while(first<solidRoofs.Count&&solidRoofs[first].Item.Foot.Y<foot.Y-margin-1)first++;
            if(!flying)for(int k=first;k<solidRoofs.Count;k++){
                var roof=solidRoofs[k];
                var origin=roof.Item.Foot;
                if(origin.Y>foot.Y+margin)break;
                if(roof.Base==null)continue;
                var p=roof.Item;
                float x=(foot.X-origin.X)/p.Scale+p.Sprite.Pivot.X;
                if(x<0||x>=p.Sprite.Size.X)continue;
                if(foot.Y>=roof.Front(foot,zoom))depth=Math.Max(depth,origin.Y);
                else depth=Math.Min(depth,MathF.BitDecrement(origin.Y));
            }
            if(depth!=foot.Y)adjusted=true;
            houseOrder.Add((depth,n));
        }
        if(!adjusted)houseOrder.Clear();
        else houseOrder.Sort();
    }
    readonly Dictionary<int,V> roofPins=[];
    bool BehindWall(V ground,V point){
        foreach(var roof in solidRoofs)
            if(!WatchedHouse(roof.Item)&&SolidProp(roof.Item,point)&&roof.Front(ground,zoom)>ground.Y)return true;
        return false;
    }
    void GatherRoofCover(){
        roofPins.Clear();
        if(view!=Page.Game||terrainBrush!=null||placing||formation.Count==0&&marchers.Count==0&&selected==0)return;
        if(solidRoofs.Count==0||zoom<.56f)return;
        // The name roll still locates a hidden fighter. Put a small, separate
        // pick target above the eaves. Never punch a hole through the doors.
        foreach(var (foot,a,_,flying) in agents){
            if(flying||a.Encounter?.Unit is {Escaped:true})continue;
            if(a.Id!=selected&&(roofPins.Count>=20||!marchers.ContainsKey(a.Id)&&
                (!formation.ContainsKey(a.Id)||formation.Count>=160&&a.Encounter?.CampaignId==0)))continue;
            var eye=foot-V.Down*(PersonHeight(a)*PersonSize*.78f);
            if(!BehindWall(foot,eye)||!BehindWall(foot,foot-V.Down*(16*PersonSize)))continue;
            float y=eye.Y;
            foreach(var roof in solidRoofs){
                var p=roof.Item;
                if(!WatchedHouse(p)&&SolidProp(p,eye)&&roof.Front(foot,zoom)>foot.Y)
                    y=Math.Min(y,p.Foot.Y-(p.Mark==null?p.Sprite.Pivot.Y:120)*p.Scale);
            }
            var at=new V(foot.X,y-10);
            for(int attempt=0;attempt<(a.Id==selected?roofPins.Count+1:4);attempt++){
                bool busy=false;
                foreach(var other in roofPins.Values)if((at-other).LengthSquared()<19*19){busy=true;break;}
                if(!busy){roofPins[a.Id]=at;break;}
                at.Y-=19;
            }
        }
    }
    void DrawRoofPins(){
        foreach(var (id,at) in roofPins){
            if(at.X is <10 or >1430||at.Y is <100 or >805)continue;
            bool mine=id==selected;
            bool red=formation.TryGetValue(id,out var unit)?unit.Red:marchers.GetValueOrDefault(id).Red;
            bool hot=!GuidingDodge&&Hit(at.X-9,at.Y-9,18,18,()=>Select(id));
            Color accent=mine?gold:red?new Color("ffa698"):new Color("99efd3");
            DrawColoredPolygon([at+new V(-6,1),at+new V(6,1),at+new V(0,9)],warPaper);
            DrawCircle(at,7,warPaper);
            DrawCircle(at,hot||mine?5:3.6f,accent);
            DrawCircle(at,1.6f,warShade);
            if(!hot&&!mine)continue;
            string note=Short(world.Who(id),5)+" · 屋后";
            float w=Measure(note,15)+16;
            float left=Math.Clamp(at.X-w*.5f,5,1435-w);
            Fill(left,at.Y-37,w,24,warPaper);
            T(left+w*.5f,at.Y-19,note,15,accent,w-8,1);
        }
    }
}
