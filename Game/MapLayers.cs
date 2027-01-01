using Godot;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Godot retains these draw commands until their owner queues another
    // redraw. Only the map can be transformed during a simulation tick.
    // Buttons, the inspector and all other controls stay in screen space.
    Node2D mapLayer=null!,controlsLayer=null!;
    Node2D? drawingLayer;
    bool drawMapPending,drawControlsPending,mapSubmitted;
    void InitMapLayers(){
        mapLayer=new(){Visible=false,UseParentMaterial=true};
        controlsLayer=new(){Visible=false,UseParentMaterial=true};
        mapLayer.Draw+=PaintMapLayer;
        controlsLayer.Draw+=PaintControlsLayer;
        AddChild(mapLayer);AddChild(controlsLayer);
    }
    void HideMapLayers(){
        drawMapPending=drawControlsPending=mapSubmitted=false;
        if(!mapLayer.Visible)return;
        mapLayer.Visible=controlsLayer.Visible=false;
        ResetMapPreview();
    }
    void QueueMapLayers(){
        drawMapPending=true;
        mapLayer.Visible=true;
        mapLayer.QueueRedraw();
    }
    void PaintMapLayer(){
        if(!drawMapPending||advanceJob!=null)return;
        drawMapPending=mapSubmitted=false;
        StartMapBudget();
        ResetMapPreview();
        drawingLayer=mapLayer;
        try{
            DrawFrame();
            controlsLayer.Visible=true;
            controlsLayer.QueueRedraw();
            drawControlsPending=true;
        }finally{
            drawingLayer=null;
            if(!drawControlsPending)FinishDrawing();
        }
    }
    void PaintControlsLayer(){
        if(!drawControlsPending||advanceJob!=null)return;
        drawControlsPending=false;
        drawingLayer=controlsLayer;
        try{
            if(mapSubmitted){
                MapAir();
                if(pendingLegend is bool mountain)ResourceKey(mountain,null);
                if(view==Page.Game&&!placing&&terrainBrush==null&&!Arena)MapHover(world.Wild);
                DrawControls();CaptureMapView();
            }
            DrawFrameRate();
        }finally{drawingLayer=null;FinishDrawing();}
    }

    // Shared drawing helpers must submit to the CanvasItem whose Draw signal
    // is running. Ordinary menus and non-threaded scenes still use Main.
    internal CanvasItem DrawingCanvas=>drawingLayer??(CanvasItem)this;
    new Rid GetCanvasItem()=>DrawingCanvas.GetCanvasItem();
    new void DrawSetTransform(V p,float rotation=0,V? scale=null)=>DrawingCanvas.DrawSetTransform(p,rotation,scale);
    new void DrawSetTransformMatrix(Transform2D transform)=>DrawingCanvas.DrawSetTransformMatrix(transform);
    new void DrawLine(V a,V b,Color c,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawLine(a,b,c,width,antialiased);
    new void DrawDashedLine(V a,V b,Color c,float width=-1,float dash=2,bool aligned=true,bool antialiased=false)=>
        DrawingCanvas.DrawDashedLine(a,b,c,width,dash,aligned,antialiased);
    new void DrawPolyline(ReadOnlySpan<V> p,Color c,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawPolyline(p,c,width,antialiased);
    new void DrawMultiline(ReadOnlySpan<V> p,Color c,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawMultiline(p,c,width,antialiased);
    new void DrawRect(Rect2 r,Color c,bool filled=true,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawRect(r,c,filled,width,antialiased);
    new void DrawCircle(V p,float r,Color c,bool filled=true,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawCircle(p,r,c,filled,width,antialiased);
    new void DrawArc(V p,float r,float a,float b,int n,Color c,float width=-1,bool antialiased=false)=>DrawingCanvas.DrawArc(p,r,a,b,n,c,width,antialiased);
    new void DrawColoredPolygon(ReadOnlySpan<V> p,Color c,ReadOnlySpan<V> uv=default,Texture2D? texture=null)=>DrawingCanvas.DrawColoredPolygon(p,c,uv,texture);
    new void DrawPrimitive(ReadOnlySpan<V> p,ReadOnlySpan<Color> c,ReadOnlySpan<V> uv,Texture2D? texture=null)=>DrawingCanvas.DrawPrimitive(p,c,uv,texture);
    new void DrawMesh(Mesh mesh,Texture2D? texture,Transform2D? t=null,Color? tint=null)=>DrawingCanvas.DrawMesh(mesh,texture,t,tint);
    new void DrawStyleBox(StyleBox box,Rect2 r)=>DrawingCanvas.DrawStyleBox(box,r);
    new void DrawTexture(Texture2D texture,V p,Color? tint=null)=>DrawingCanvas.DrawTexture(texture,p,tint);
    new void DrawTextureRect(Texture2D texture,Rect2 r,bool tile,Color? tint=null,bool transpose=false)=>DrawingCanvas.DrawTextureRect(texture,r,tile,tint,transpose);
    new void DrawTextureRectRegion(Texture2D texture,Rect2 r,Rect2 src,Color? tint=null,bool transpose=false,bool clipUv=true)=>
        DrawingCanvas.DrawTextureRectRegion(texture,r,src,tint,transpose,clipUv);
    void DrawString(Font f,V p,string s,HorizontalAlignment align,float width,int size,Color? color)=>DrawingCanvas.DrawString(f,p,s,align,width,size,color);
    void DrawStringOutline(Font f,V p,string s,HorizontalAlignment align,float width,int size,int outline,Color? color)=>DrawingCanvas.DrawStringOutline(f,p,s,align,width,size,outline,color);
}
