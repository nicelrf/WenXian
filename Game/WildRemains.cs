using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;
using RFile=Godot.FileAccess;

namespace WenXian.Game;

public partial class Main {
    static readonly V[] MistUv=[new(-16,0),new(-17,0),new(-17,1),new(-16,1)];
    void DrawMountainAir()=>DrawColoredPolygon(
        [displayBounds.Position,new(ViewRight,ViewTop),displayBounds.End,new(ViewLeft,ViewBottom)],Colors.White,MistUv);
    // Ordinary atlas sprites have no shader tag. Only tag the distant terrain
    // crops after LOD selection, leaving figures and the HUD at full contrast.
    PixelArt.Sprite MountainSprite(PixelArt.Sprite sprite,float scale){
        if(!world.IsGreatWild(current)||sprite.Uv.X<0||sprite.Dye!=0)return sprite;
        var s=sprite.AtScale(scale);
        return s with{Uv=new(-18-s.Uv.X,s.Uv.Y),End=new(-18-s.End.X,s.End.Y),Reduced=default};
    }
    // Blender's orthographic plate is 320 x 144, centred 24 units above the ground.
    // Human studies are 72 x 48, centred 6 units above it. Frame and ground pivot
    // are invariant across poses. Nothing here adds an actor, drops or a collider.
    const int Skeletons=5;
    const string RemainsBase="res://Art/GreatWildLand/Relics/";
    static readonly string[] RemainKeys=["wyrm","aurochs","roc","arches","viper","blade","bow","monk","veil","spear","scroll"];
    readonly record struct Remain(int Cell,int Art,float Size);
    Region? remainsMap;
    List<Remain> remains=[];
    readonly WildPiece?[] remainsArt=new WildPiece?[RemainKeys.Length];
    Dictionary<string,int[]>? remainCrops;
    WildPiece RemainsArt(int index){
        if(remainsArt[index] is {} cached)return cached;
        var part=DescribeRemains(index);
        using var pixels=ReadWildTile(RemainsBase+RemainKeys[index]+".png",part,.8f);
        return InstallRemains(index,part,pixels);
    }
    WildPiece DescribeRemains(int index){
        var name=RemainKeys[index];
        bool giant=index<Skeletons;
        remainCrops??=JsonSerializer.Deserialize<Dictionary<string,int[]>>(RFile.GetFileAsString(RemainsBase+"crops.json"))!;
        var crop=remainCrops[name];
        var origin=new Vector2I(crop[0],crop[1]);
        var size=new Vector2I(crop[2],crop[3]);
        var frame=giant?new Rect2I(0,0,1600,720):new Rect2I(0,0,576,384);
        var anchor=(giant?new V(800,480):new V(288,240))-(V)origin;
        if(size.X<=0||size.Y<=0||!frame.Encloses(new Rect2I(origin,size)))
            throw new InvalidDataException("十万大山遗骸图尺寸错误 "+name);
        return new(new(V.Zero,size),anchor,giant?.2f:.125f,giant?.2f:.72f,name,Group:"remains");
    }
    WildPiece InstallRemains(int index,WildPiece part,WildImagePixels pixels){
        var texture=ImageTexture.CreateFromImage(pixels.Image);
        return remainsArt[index]=part with{Texture=texture,Mask=pixels.TakeMask()};
    }
    void DisposeRemains(){
        foreach(var p in remainsArt){p?.Texture?.Dispose();p?.Mask?.Dispose();}
        Array.Clear(remainsArt);remainsMap=null;remains.Clear();
    }
    // Generate once per mountain, independently of camera, time, beast RNG and
    // harvest state. The herb pegs include dormant plants, also after a reload.
    List<Remain> ScatterRemains(World state){
        var placed=new List<Remain>();
        if(state.Mountains is not {} country)return placed;
        int map=state.GreatWildMap;
        var land=state.Maps[map];
        int w=land.Width,h=land.Height;
        var occupied=new bool[land.Cells.Length];
        var plots=new List<HerbSpot>();
        foreach(int x in new[]{w/4,3*w/4})foreach(int y in new[]{h/4,3*h/4}){
            state.NearbyHerbs(map,y*w+x,60,plots,false);
            foreach(var spot in plots)occupied[spot.Cell]=true;
        }
        var trees=state.Trees(map);
        // A den's canopy or waterfall may overhang several cells beyond its
        // collision footprint. Use the shipped Blender pivots for those facades.
        LoadWildLand();
        var facades=new List<Rect2>();
        foreach(var den in country.Dens){
            void Protect(int cell,string layer){
                var p=wildPieces[HabitatKey(layer,den.Kind)];
                var (x,y)=land.Point(cell);
                facades.Add(new Rect2(new V(x,y)+p.Offset-p.Pivot*p.Scale,p.Rect.Size*p.Scale));
            }
            if(World.LesserBoss(den.Kind)){
                foreach(var layer in SiteLayers)Protect(den.Cell,layer);
            }else{
                Protect(den.View,"land");Protect(den.Cell,"den");Protect(den.Detail,"detail");
            }
        }
        bool Clear(int c,bool large,float size){
            int cx=c%w,cy=c/w;
            if(cx<7||cy<7||cx>=w-7||cy>=h-7||land.Cells[c]!=1||occupied[c])return false;
            var (px,py)=land.Point(c);
            foreach(var den in country.Dens){
                int gap=World.LesserBoss(den.Kind)?(den.Kind==6?19:13):4;
                if(large)gap+=3;
                if(land.DistanceSquared(c,den.Cell)<gap*gap)return false;
            }
            float rx=large?134*size:30,ry=large?31*size:12;
            float above=large?67*size:24;
            var extent=new Rect2(px-rx,py-above,2*rx,above+ry);
            foreach(var facade in facades)if(facade.Intersects(extent))return false;
            foreach(var prior in placed){
                var (x,y)=land.Point(prior.Cell);
                int dx=Math.Abs(x-px),dy=Math.Abs(y-py);
                if(large){
                    if(dx<610&&dy<330)return false;
                }else if(prior.Art<Skeletons?dx<147*prior.Size+24&&dy<57*prior.Size+22:dx<83&&dy<47)return false;
            }
            // Test a projected footprint plus the foreground where a high pine
            // or peak could bury the head. Never remove a tree to make room.
            int radius=6;
            for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                int tile=c+i+j*w;
                int dx=Math.Abs(32*(i-j)),dy=16*(i+j);
                if(dx>rx+52||dy< -ry-50||dy>ry+125)continue;
                if(dx<=rx+24&&Math.Abs(dy)<=ry+12&&!land.OpenGround(tile))return false;
                if(occupied[tile]&&dx<=rx+14&&dy>=-(large?64*size:23)&&dy<ry+24)return false;
                if(land.Cells[tile]==3&&dx<=rx+42&&dy>0&&dy<=ry+(large?71:115)&&Mix(tile,land.Seed)%7<=1)return false;
                if(trees.TryGet(tile,out var tree)&&Math.Abs(tree.X-px)<=rx+19&&
                   tree.Y-py>=-ry-6&&tree.Y-py<=ry+46*tree.Scale)return false;
            }
            return true;
        }
        // Local search radii are in grid cells. A miss leaves an empty patch.
        bool Place(int art,int anchor,int radius,int salt,int attempts){
            bool large=art<Skeletons;
            int span=radius*2+1;
            for(int n=0;n<attempts;n++){
                uint roll=Mix(n+salt*65537,land.Seed^0x3f719a);
                int x=anchor%w+(int)(roll%span)-radius;
                int y=anchor/w+(int)((roll>>12)%span)-radius;
                if((uint)x>=w||(uint)y>=h)continue;
                int c=x+y*w;
                float size=large?(n<1500?.84f:.73f)+(roll>>26)*.0036f:.91f+(roll>>26)*.0017f;
                if(!Clear(c,large,size))continue;
                // Avoid repeating the same fallen figure in a single clearing.
                if(!large){
                    for(int j=0;j<5&&placed.Exists(p=>p.Art==art&&land.DistanceSquared(c,p.Cell)<75);j++)
                        art=Skeletons+(art-Skeletons+1)%6;
                }
                placed.Add(new(c,art,size));return true;
            }
            return false;
        }
        int first=(int)(Mix(713,land.Seed)%Skeletons);
        for(int j=0;j<Skeletons;j++){
            int art=(j+first)%Skeletons;
            int x=35+(int)(Mix(91+j,land.Seed)%75);
            int anchor=x+(22+j*24)*w;
            if(!Place(art,anchor,27,j,700))
                Place(art,w/2+h/2*w,68,j+31,9200);
        }
        int count=placed.Count;
        for(int i=0;i<count;i++)Place(Skeletons+(i+first)%6,placed[i].Cell+3*w+3,3,i+61,40);
        for(int j=0;j<country.Dens.Count;j++){
            var den=country.Dens[j];
            int radius=World.LesserBoss(den.Kind)?(den.Kind==6?20:15):6;
            int number=den.Depth+1;
            for(int i=0;i<number;i++){
                int salt=100+j*8+i;
                int art=Skeletons+(int)(Mix(salt,land.Seed)%6);
                Place(art,den.Cell,radius,salt,60);
            }
        }
        return placed;
    }
    void EnsureRemains(Region map){
        if(remainsMap!=map){
            remains=ScatterRemains(world);
            remainsMap=map;
        }
    }
    void QueueRemains(Region map){
        if(zoom<.2f)return;
        EnsureRemains(map);
        foreach(var r in remains){
            bool giant=r.Art<Skeletons;
            if(!giant&&zoom<.72f)continue;
            var foot=CellScreen(map,r.Cell);
            float scale=zoom*r.Size;
            var bounds=new Rect2(foot-(giant?new V(160,96):new V(36,30))*scale,
                (giant?new V(320,144):new V(72,48))*scale);
            if(!bounds.Intersects(displayBounds))continue;
            wildStack.Add(new(foot,RemainsArt(r.Art),null,r.Size));
        }
    }
}
