using Godot;
using WenXian.Sim;
using P=Godot.Vector3;
using V=Godot.Vector2;
namespace WenXian.Game;

internal sealed partial class FlightStage {
    // Only the equipped-piece detail view requests a live turntable. Thumbnails use the atlas.
    internal void InspectWeapon(Rid canvas,Pattern item,V center,float angle,float diameter,bool large){
        var bank=heldModels??=new ArmedModels();
        var piece=bank.Weapon(item);
        var bounds=piece.Mesh.GetAabb();
        float yaw=angle+(item.Style==Armory.Gloves?1.2f:.32f);
        var front=new Basis(new P(-MathF.Sin(yaw),0,MathF.Cos(yaw)),new P(MathF.Cos(yaw),0,MathF.Sin(yaw)),P.Up);
        var spin=new Basis(P.Back,item.Style==Armory.Gloves?2.76f:-.68f)*new Basis(P.Right,-.13f)*front;
        var basis=spin.Scaled(P.One*(111/bounds.Size.Length()));
        Begin(center,large?4:1.6f,large);
        var pose=new Transform3D(basis,origin+P.Up*(Waterline-H/2)-basis*bounds.GetCenter());
        bank.Equip(page.Place(piece.Mesh,pose),piece,-1,0);
        var size=new V(W,H)*(diameter/111);
        RenderingServer.CanvasItemAddTextureRectRegion(canvas,new Rect2(center-size*.5f,size),page.Picture.GetRid(),
            source,Colors.White);
    }
}
