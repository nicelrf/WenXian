using Godot;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main
{
    void JadeFrame(int x,int y,int w,int h,bool large=false)=>Frame(x,y,w,h);
    void JadeDivider(float x,float y,float w)=>Line(x,y,w,line);

    // The inventory and travel illustrations share their UVs and textures with the world.
    void JadeScene(PixelArt.Sprite sprite,float x,float bottom,float width,float height,float alpha=1){
        var size=sprite.Size*Math.Min(width/sprite.Size.X,height/sprite.Size.Y);
        DrawTextureRectRegion(art.Atlas,new(new V(x-size.X*.5f,bottom-size.Y),size),sprite.Region,new Color(1,1,1,alpha));
    }
}
