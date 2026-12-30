using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using System.Runtime.CompilerServices;
namespace WenXian.Game;

public partial class Main {
    readonly ConditionalWeakTable<GeoFeature,Action> geoClicks=new();
    FontVariation? wideGeoFont;
    int geoVisible;
    void GeoLabels(Region map,List<Rect2> taken){
        geoVisible=0;

        if(geoPinMap==map&&geoPin>=0&&Time.GetTicksMsec()<geoPinUntil){
            V target=CellScreen(map,geoPin);
            float radius=15+(float)Math.Sin(Time.GetTicksMsec()*.004)*3;
            DrawArc(target,radius,0,Mathf.Tau,40,dark,4,true);
            DrawArc(target,radius,0,Mathf.Tau,40,gold,2,true);
            Rhombus(target.X,target.Y,5,red);Rhombus(target.X,target.Y,2,white);
        }else geoPinMap=null;
        if(!labels||compassOpen||GuidingDodge)return;
        float scale=zoom/Fit(map);
        int budget=scale<1.6f?6:scale<4?10:14;
        int minimumArea=GeoFeature.MinimumNamedArea(map);
        // Field labels, selected people and the UI have first refusal. The
        // geographic layer shares their screen rectangles and never pushes
        // buildings, miners or routes away from the real feature.
        var features=world.Landmarks(current);
        // A central landmark and the public court often share one map anchor.
        // Leave the whole stage, including its double-click area, visible.
        Rect2 court=MeetInView(out var center)?new Rect2(center-new V(174,172)*zoom,new V(348,270)*zoom):default;
        for(int i=0;i<features.Count&&geoVisible<budget;i++){
            var feature=features[i];
            bool water=feature.Kind is GeoKind.Sea or GeoKind.River or GeoKind.Lake;
            bool detail=feature.Kind is GeoKind.Forest or GeoKind.Ridge or GeoKind.River;
            bool major=feature.Area>=map.Cells.Length*.035f&&!detail;
            bool target=geoPinMap==map&&feature.Anchor==geoPin;
            float size=Mathf.Sqrt(feature.Area)*zoom*32;
            if(!target){
                if(!feature.Custom&&(feature.Area<minimumArea||detail&&scale<1.6f))continue;
                if(size<(feature.Custom?30:major?50:detail?90:55))continue;
                if(scale>=1.6f&&(major&&zoom>=.5f||!detail&&zoom>1.15f))continue;
            }
            V spot=CellScreen(map,feature.Anchor);
            float mid=spot.Y-(zoom>=.36f||target?43:0);
            bool wide=major&&scale<4;
            int fs=wide?Math.Clamp((int)(size*.11f),24,38):major?22:detail?16:18;
            Font face=wide?(wideGeoFont??=new FontVariation{BaseFont=serif,SpacingGlyph=12}):serif;
            float span=feature.Name.Length*(fs+(wide?12:0));
            Rect2 box=new(spot.X-span/2-9,mid-fs/2f-7,span+18,fs+14);
            if(court.HasArea()&&box.Intersects(court)){
                if(!major&&!target)continue;
                float shift=court.End.Y-box.Position.Y+5;
                mid+=shift;box.Position+=V.Down*shift;
            }
            if(wide&&pinCount>0&&!target&&OverlapsLabel(taken,box)){
                // A band of ore may cross the middle of an island. Keep the
                // name on that same landmass or sea, clear of the crystal signs.
                ReadOnlySpan<V> offsets=[new(0,-40),new(0,40),new(-62,0),new(62,0),
                    new(0,-74),new(0,74),new(-60,-60),new(60,-60),new(-60,60),new(60,60)];
                foreach(var offset in offsets){
                    var trial=new Rect2(box.Position+offset,box.Size);
                    if(trial.Position.X<6||trial.End.X>1434||trial.Position.Y<95||trial.End.Y>800||
                        court.HasArea()&&trial.Intersects(court)||OverlapsLabel(taken,trial))continue;
                    V at=camera+(trial.GetCenter()-new V(720,450))/zoom;
                    if(world.GeoAt(current,map.CellAt(at.X,at.Y),true)!=feature)continue;
                    box=trial;mid=box.GetCenter().Y;break;
                }
            }
            if(box.Position.X<6||box.End.X>1434||box.Position.Y<95||box.End.Y>800||OverlapsLabel(taken,box))continue;
            if(zoom>.45f){
                bool obscures=false;
                foreach(var item in rendered)if(box.Grow(12).HasPoint(item.v-new V(0,PersonSize*14))){obscures=true;break;}
                if(obscures)continue;
            }
            taken.Add(box);
            var click=geoClicks.GetOrAdd(feature,static(f,game)=>()=>game.OpenGeo(f.Id),this);
            bool hot=Hit(box.Position.X,box.Position.Y,box.Size.X,box.Size.Y,click);
            Color text=hot?gold:water?new("d5fcff"):major?new("ffe9b9"):new("f8f2ce");
            var origin=new V(Mathf.Round(box.Position.X),Mathf.Round(mid+fs*.34f));
            DrawStringOutline(face,origin,feature.Name,HorizontalAlignment.Center,box.Size.X,fs,wide?7:4,new Color("142d2bea"));
            DrawString(face,origin,feature.Name,HorizontalAlignment.Center,box.Size.X,fs,text);
            if(hot)Hint(feature.Name+"  ·  "+feature.TypeName(),$"共 {feature.Area:N0} 格。双击查看范围、沿革或改名。");
            geoVisible++;
        }
    }
}
