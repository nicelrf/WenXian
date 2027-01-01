using Godot;
using V=Godot.Vector2;
using Sprite=WenXian.Game.PixelArt.Sprite;

namespace WenXian.Game;

// Keep one ordered stream, including dense crowds. This avoids a draw call or
// a separate mesh for each gap between trees. Reuse all four vertex buffers.
internal sealed partial class SpriteBatch(int capacity=2048)
{
    readonly int[] indices=QuadIndices(capacity);
    readonly V[] points=new V[4*capacity],uv=new V[4*capacity];
    readonly Color[] colors=new Color[4*capacity];
    int count,people;
    public int MotionSlot;
    public V Stride {get;set{field=value;MotionSlot=0;}}
    Color SlotColor(float alpha=1)=>new((MotionSlot&255)/255f,(MotionSlot>>8&255)/255f,
        (MotionSlot>>16&255)/255f,alpha);
    void BindStride(int n){
        if(Stride==V.Zero)return;
        var packed=MotionSlot!=0?SlotColor():new Color((128+MathF.Round(Stride.X*4))/255f,(128+MathF.Round(Stride.Y*4))/255f,1);
        for(int i=n;i<n+4;i++){uv[i].Y+=MotionSlot==0?4:10;colors[i]=packed;}
    }
    Rid item,atlas,source;
    public int PeopleSubmitted { get; private set; }
    static int[] QuadIndices(int capacity){
        var indices=new int[6*capacity];
        for(int i=0;i<capacity;i++){
            int n=i*4,j=i*6;
            indices[j]=n;indices[j+1]=n+1;indices[j+2]=n+2;
            indices[j+3]=n;indices[j+4]=n+2;indices[j+5]=n+3;
        }
        return indices;
    }
    public void Begin(Rid canvas,ImageTexture texture){
        count=people=PeopleSubmitted=0;item=canvas;source=atlas=texture.GetRid();
    }
    // The diagonal is known. In particular, subpixel debris near a screen
    // edge must not rely on the signed area of four large float coordinates.
    public void SolidQuad(V a,V b,V c,V d,Color tint)=>SolidQuad(a,b,c,d,tint,tint);
    public void SolidQuad(V a,V b,V c,V d,Color inner,Color outer){
        if(count==capacity||source!=default){Flush();source=default;}
        int n=count++*4;
        points[n]=a;points[n+1]=b;points[n+2]=c;points[n+3]=d;
        uv[n]=uv[n+1]=uv[n+2]=uv[n+3]=V.Zero;
        colors[n]=colors[n+1]=inner;
        colors[n+2]=colors[n+3]=outer;
    }
    public void Draw(Sprite s,V foot,float scale,Color color,bool person=false){
        if(count==capacity||source!=atlas){Flush();source=atlas;}
        s=s.AtScale(scale);
        // Positive bands select the shared roof/timber or ore palette. Only
        // offset the submitted UVs so picking always addresses the source.
        if(s.Dye>0){
            var band=new V(2*s.Dye,0);
            s=s with{Uv=s.Uv+band,End=s.End+band};
        }
        if(person)people++;
        Quad(s,foot,scale,color,person&&color==Colors.White);
    }
    // The same white, unpaletted map marker can occur thousands of times
    // in one depth stream. Resolve its atlas coordinates once per draw.
    public void Marker(in Sprite sprite,V foot){
        if(count==capacity||source!=atlas){Flush();source=atlas;}
        people++;
        Quad(sprite,foot,1,Colors.White,true);
    }
    public void ContactShade(in Sprite sprite,V foot,float scale,float opacity,bool clipToLand){
        if(count==capacity||source!=atlas){Flush();source=atlas;}
        var band=new V(0,(clipToLand?8:6)+(MotionSlot!=0?6:0));
        var tint=MotionSlot!=0?SlotColor(opacity):new Color((128+MathF.Round(Stride.X*4))/255f,(128+MathF.Round(Stride.Y*4))/255f,0,opacity);
        Quad(sprite with{Uv=sprite.Uv+band,End=sprite.End+band},foot,scale,tint,false);
    }
    void Quad(in Sprite s,V foot,float scale,Color color,bool stride){
        int n=count++*4;
        V start=foot-s.Pivot*scale,end=start+s.Size*scale;
        points[n]=start;points[n+1]=new(end.X,start.Y);points[n+2]=end;points[n+3]=new(start.X,end.Y);
        uv[n]=s.Uv;uv[n+1]=new(s.End.X,s.Uv.Y);uv[n+2]=s.End;uv[n+3]=new(s.Uv.X,s.End.Y);
        colors[n]=colors[n+1]=colors[n+2]=colors[n+3]=color;
        if(stride)BindStride(n);
    }
    // Pass local coordinates in the unused tint channels. The water shader
    // can now fade the far tip and taper ripples at the edge of its own frame.
    public void Reflection(Sprite hd,V foot,float scale,float opacity){
        var s=hd with{Pivot=new(hd.Pivot.X,(hd.Size.Y-hd.Pivot.Y)*.8f),
            Size=new(hd.Size.X,hd.Size.Y*.8f),Uv=new(-8-hd.Uv.X,hd.End.Y),End=new(-8-hd.End.X,hd.Uv.Y)};
        Draw(s,foot,scale,new Color(0,0,0,opacity));
        int n=(count-1)*4;
        colors[n+1].R=colors[n+2].R=1;
        colors[n+2].G=colors[n+3].G=1;
    }
    public void TreeShade(Sprite hd,V foot,float scale,float opacity){
        var s=hd with{Uv=new(-10-hd.Uv.X,hd.Uv.Y),End=new(-10-hd.End.X,hd.End.Y)};
        Draw(s,foot,scale,new Color(1,1,1,opacity));
        int n=(count-1)*4;
        for(int i=n;i<n+4;i++){
            float height=foot.Y-points[i].Y;
            points[i]=new V(points[i].X+.54f*height,foot.Y-.29f*height);
        }
    }
    public void GroundFigure(Rid page,Rect2 rect,Rect2 region){
        TextureRegion(page,rect,region,Colors.White);
        people++;
        BindStride((count-1)*4);
    }
    public void TextureRegion(Rid page,Rect2 rect,Rect2 region,Color tint){
        if(count==capacity||source!=page){Flush();source=page;}
        int n=count++*4;
        var start=rect.Position;var end=rect.End;
        points[n]=start;points[n+1]=new(end.X,start.Y);points[n+2]=end;points[n+3]=new(start.X,end.Y);
        start=region.Position;end=region.End;
        uv[n]=start;uv[n+1]=new(end.X,start.Y);uv[n+2]=end;uv[n+3]=new(start.X,end.Y);
        colors[n]=colors[n+1]=colors[n+2]=colors[n+3]=tint;
    }
    public void SceneTexture(Rid texture,Rect2 rect,bool flip,Color tint){
        TextureRegion(texture,rect,flip?new(1,0,-1,1):new(0,0,1,1),tint);
    }
    public void SubmitFlight(int peopleInView){Flush();PeopleSubmitted+=peopleInView;}
    public void Flush(){
        if(count==0)return;
        RenderingServer.CanvasItemAddTriangleArray(item,indices.AsSpan(0,count*6),points.AsSpan(0,count*4),
            colors.AsSpan(0,count*4),uv.AsSpan(0,count*4),default,default,source,count*2);
        PeopleSubmitted+=people;count=people=0;
    }
}
