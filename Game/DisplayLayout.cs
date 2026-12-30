using Godot;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    static readonly V LayoutSize=new(1440,900);
    static readonly V LayoutCenter=LayoutSize*.5f;
    Rect2 displayBounds=new(V.Zero,LayoutSize);
    float ViewLeft=>displayBounds.Position.X;
    float ViewTop=>displayBounds.Position.Y;
    float ViewRight=>displayBounds.End.X;
    float ViewBottom=>displayBounds.End.Y;

    // Keep the folio and HUD in their original coordinates. The map and
    // full-window backgrounds also draw into the extra area around them.
    void ResizeDisplay(){
        V size=GetViewport().GetVisibleRect().Size;
        V offset=(size-LayoutSize)*.5f;
        Position=offset;
        displayBounds=new(-offset,size);
        floor.Position=displayBounds.Position;
        floor.Size=size;
        surface.SetShaderParameter("view_size",size);
        UpdateSceneryDisplay();
        pointer=GetLocalMousePosition();
        panning=inspectOnRelease=false;
        slide=null;
        ForgetCandidates();
        QueueRedraw();
    }
    void UpdateSceneryDisplay(){
        if(mapWardrobe is not {} wardrobe)return;
        wardrobe.Material.SetShaderParameter("view_origin",displayBounds.Position);
        wardrobe.Material.SetShaderParameter("view_size",displayBounds.Size);
    }
    void FillDisplay(Color color)=>DrawRect(displayBounds,color);
}
