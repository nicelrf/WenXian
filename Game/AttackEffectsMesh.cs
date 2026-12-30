using Godot;
using static System.MathF;
using V=Godot.Vector2;

namespace WenXian.Game;

// One atlas and one canvas submission for the whole move. Rows 0..2 are
// different brush loads; the bottom strip carries bloom, dust and grit.
internal sealed partial class AttackEffects {
    const int Dry=0,Smoke=1,Silk=2;
    const int Haze=0,Dust=1,Fleck=2,White=3;
    static readonly V Flat=new(.875f,.875f);
    ImageTexture? paper;
    int vertices,indices;
    V[] points=new V[3072],uv=new V[3072];
    Color[] colors=new Color[3072];
    int[] triangles=new int[9216];

    // Stable value noise, independent of simulation state and presentation ticks.
    static float R(int key){
        uint x=unchecked((uint)key*0x9e3779b9u+0x7f4a7c15u);
        x=(x^(x>>16))*0x7feb352du;
        x=(x^(x>>15))*0x846ca68bu;
        return ((x^(x>>16))&65535)/65535f;
    }
    static float Noise(float x,float y){
        int i=(int)Floor(x),j=(int)Floor(y),k=i+j*371;
        float u=Ease(x-i),v=Ease(y-j);
        return Mathf.Lerp(Mathf.Lerp(R(k),R(k+1),u),Mathf.Lerp(R(k+371),R(k+372),u),v);
    }
    static ImageTexture MakePaper(){
        var bytes=new byte[256*256*4];
        for(int y=0;y<256;y++)for(int x=0;x<256;x++){
            float t=x/255f,h=(y%64-31.5f)/31.5f;
            float grain=R(x+y*256);
            float a;
            if(y<128){
                // Long dry fibres break away from the wet edge. The broad
                // channel gets a second, more turbulent distortion for smoke.
                float longWave=Noise(x*.022f,y*.076f)-.5f;
                float bend=h+longWave*(y<64?.24f:.71f)+.086f*(Noise(x*.05f,y*.18f)-.5f);
                float s=bend*32;
                float fibre=Noise(x*.019f,s*1.31f);
                float rough=Noise(x*.075f,s*.46f);
                float edge=Ease(Sat((1-Abs(h))*4));
                float body=1-Abs(bend);
                a=y<64
                    ?Sat((body+.57f*fibre+.33f*rough+.17f*grain-1.05f)*2.55f)*(.61f+.39f*fibre)
                    :Sat((body+rough*.59f+fibre*.24f+grain*.16f-1.03f)*1.8f);
                a*=edge*Ease(Sat((t+fibre*.16f-.09f)*5))*Sat((1-t)*22);
            }else if(y<192){
                a=Sat(1-Abs(h));a=a*a*(.7f+.3f*a);
            }else{
                float u=(x%64-31.5f)/31.5f;
                float r=Sqrt(u*u+h*h);
                float cloud=Noise(u*3.1f,h*3.1f)+Noise(u*8,h*8)*.52f+grain*.18f;
                a=(x/64) switch {
                    Haze=>Pow(Sat(1-r),2.46f),
                    Dust=>Sat((1-r)*1.6f+cloud*.66f-.9f)*Sat((1-r)*3),
                    Fleck=>Sat((1-r+cloud*.41f-.54f)*8),
                    _=>1
                };
            }
            int o=(x+256*y)*4;
            bytes[o]=bytes[o+1]=bytes[o+2]=255;bytes[o+3]=(byte)(Sat(a)*255);
        }
        using var im=Image.CreateFromData(256,256,false,Image.Format.Rgba8,bytes);
        return ImageTexture.CreateFromImage(im);
    }
    // Both passes sample exactly the same read-only brush atlas. Prepare it
    // once during resource loading, not at the first visible combat effect.
    internal void PreparePaper(AttackEffects distant){
        paper??=MakePaper();
        distant.paper=paper;
    }
    internal void Submit(Rid canvas){
        if(indices>0)SubmitBrushes(canvas);
        if(castModels.Count>0)SubmitRelics(canvas);
    }
    void SubmitBrushes(Rid canvas){
        paper??=MakePaper();
        RenderingServer.CanvasItemAddTriangleArray(canvas,triangles.AsSpan(0,indices),
            points.AsSpan(0,vertices),colors.AsSpan(0,vertices),uv.AsSpan(0,vertices),
            default,default,paper.GetRid(),indices/3);
    }
    int Point(V p,Color c,float alpha)=>Point(p,c,alpha,Flat);
    int Point(V p,Color c,float alpha,V tex){
        int i=vertices++;
        if(i==points.Length){
            Array.Resize(ref points,i*2);Array.Resize(ref colors,i*2);Array.Resize(ref uv,i*2);
        }
        points[i]=basePoint+p*scale;
        colors[i]=new Color(c,Sat(alpha));uv[i]=tex;
        return i;
    }
    void Tri(int a,int b,int c){
        if(indices==triangles.Length)Array.Resize(ref triangles,indices*2);
        triangles[indices++]=a;triangles[indices++]=b;triangles[indices++]=c;
    }
    void Pair(int i){
        Tri(i-2,i-1,i);Tri(i,i-1,i+1);
    }
    void Line(V p,V q,float width,Color c,float a){
        var n=Across(Unit(q-p))*(width*.5f);
        int i=Point(p-n,c,a);
        Point(p+n,c,a);Point(q-n,c,a);Point(q+n,c,a);
        Pair(i+2);
    }
    void Shard(V p,V d,float length,float half,Color c,float a){
        V f=d*length,n=Across(d)*half;
        int i=Point(p-f,c,a*.47f);Point(p+n,c,a);Point(p-n,c,a);Point(p+f,c,a);
        Tri(i,i+1,i+2);Tri(i+2,i+1,i+3);
    }
    void Stamp(V p,V axis,float x,float y,Color c,float a,int tile){
        if(a<=.003f)return;
        V d=axis*x,n=Across(axis)*y;
        float u=tile*.25f+.003f;
        int i=Point(p-d-n,c,a,new(u,.753f));
        Point(p-d+n,c,a,new(u,.997f));
        Point(p+d-n,c,a,new(u+.244f,.753f));
        Point(p+d+n,c,a,new(u+.244f,.997f));Pair(i+2);
    }
    void Glow(V p,V r,Color c,float a)=>Stamp(p,V.Right,r.X,r.Y,c,a,Haze);
    // Quadratic stroke, using a narrow, opaque leading edge on a soft, broken wash.
    // Width is measured perpendicular to the instantaneous tangent.
    void Stroke(V p,V b,V q,float width,Color c,float a,int load=Dry,float bias=0){
        if(a<.006f||width<.015f)return;
        int n=small?6:14;
        V ab=b-p,bc=q-b;
        for(int i=0;i<=n;i++){
            float t=(float)i/n;
            V at=p+ab*(2*t-t*t)+bc*(t*t);
            float pressure=4*t*(1-t);
            float r=width*Sqrt(pressure)*(1+bias*(2*t-1));
            V side=Across(Unit(ab.Lerp(bc,t)))*r;
            float alpha=a*Sat(pressure*3)*(1-bias*(1-t));
            float u=.003f+t*.994f,v=.003f+.25f*load;
            int j=Point(at-side,c,alpha,new(u,v));Point(at+side,c,alpha,new(u,v+.244f));
            if(i>0)Pair(j);
        }
    }
    void Brush(V p,V b,V q,float w,Color c,float a,float bias=0)=>Stroke(p,b,q,w,c,a,Silk,bias);
    // Live combat calls these separately from weapon flight for ground
    // targeting, spell bolts and the short trail behind moving projectiles.
    void Arc(V hub,float rx,float ry,float start,float sweep,float width,Color c,float a){
        int steps=Math.Max(5,(int)(Abs(sweep)*(small?3.5f:6)));
        var size=new V(rx,ry);
        for(int i=0;i<=steps;i++){
            float t=i/(float)steps;
            V d=Dir(start+sweep*t),p=hub+d*size;
            V w=d*width*.5f;
            float alpha=Abs(sweep)>=Tau-.01f?a:a*Sat(6*Min(t,1-t));
            int j=Point(p-w,c,alpha);
            Point(p+w,c,alpha);
            if(i>0)Pair(j);
        }
    }
    void Flare(V p,float r,float a)=>Glint(p,V.Right,r,ink.Light,a);
    void Wake()=>Debris(travel);
    void Glint(V p,V axis,float r,Color c,float a){
        Glow(p,new(2.5f*r,2*r),c,a*.79f);
        Stamp(p,axis,r*2.2f,r*.31f,Pearl,a,Haze);
        Glow(p,new(r*.61f,r*.61f),Pearl,a);
    }
    void Spark(V p,V axis,float l,float w,Color c,float a){
        if(a<=.006f)return;
        Stamp(p,axis,l*1.3f,w*2.2f,c,a*.62f,Haze);
        Shard(p,axis,l,Max(w*.55f,small?.4f:.095f),Pearl,a);
    }
}
