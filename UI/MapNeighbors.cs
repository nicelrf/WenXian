using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    readonly Action?[] mapNeighborClicks=new Action?[Region.Titles.Length+1];

    static V MapEdgePoint(Region map,int dx,int dy){
        // Intersect the compass ray with the two cell axes of the isometric map.
        float extent=Math.Min(32f*map.Width/Math.Abs(dx+dy),32f*map.Height/Math.Abs(dy-dx));
        return new V(dx,dy*.5f)*extent;
    }

    void DrawMapNeighbors(){
        if(placing||compassOpen||GuidingDodge||world.Maps.Length<2)return;
        var region=world.Maps[current];
        var origin=Compass.At(world.Bearings[current]);
        var viewport=displayBounds.Grow(-8);

        for(int map=0;map<world.Maps.Length;map++){
            if(map==current)continue;
            var neighbor=Compass.At(world.Bearings[map]);
            int dx=neighbor.X-origin.X,dy=neighbor.Y-origin.Y;
            if(Math.Abs(dx)>1||Math.Abs(dy)>1)continue;
            var edgePoint=MapEdgePoint(region,dx,dy);
            V edge=Screen(edgePoint.X,edgePoint.Y);
            if(!displayBounds.HasPoint(edge))continue;

            string name=world.Maps[map].Name;
            var size=new V(Math.Clamp(TextWidth(serif,name,18)+44,78,200),34);
            V half=size*.5f;
            V offset=new(dx*(half.X+7),dy*(half.Y+7));
            Rect2 At(V center)=>new((center-half).Clamp(viewport.Position,viewport.End-size),size);
            bool Covered(Rect2 box){
                if(OverlapsLabel(mapLabelBounds,box))return true;
                for(int i=terrainHitCount;i<hits.Count;i++)
                    if(hits[i].r.Intersects(box))return true;
                return false;
            }

            var bounds=At(edge+offset);
            if(Covered(bounds)){
                bounds=At(edge-offset);
                if(Covered(bounds))continue;
            }

            int destination=map;
            float x=bounds.Position.X,y=bounds.Position.Y;
            bool hot=Hit(x,y,size.X,size.Y,mapNeighborClicks[map]??=()=>SwitchMap(destination));
            SoftBox(x,y+2,size.X,size.Y,new Color(dark,.24f),12);
            SoftBox(x,y,size.X,size.Y,jade,12);
            SoftBox(x+1,y+1,size.X-2,size.Y-2,hot?celadon:page,11);

            V center=bounds.GetCenter();
            int side=dx<0?-1:1;
            T(center.X-9*side,center.Y+6,name,18,ink,size.X-40,1,true);
            V arrow=center+V.Right*(half.X-15)*side;
            V direction=new V(dx,dy).Normalized(),normal=direction.Orthogonal();
            V tip=arrow+direction*4;
            DrawLine(arrow-direction*3+normal*5,tip,jade,1.7f,true);
            DrawLine(arrow-direction*3-normal*5,tip,jade,1.7f,true);
            if(hot)Hint(name,"点击切换地图");
        }
    }
}
