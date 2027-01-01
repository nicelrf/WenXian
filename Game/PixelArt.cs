using Godot;
using V=Godot.Vector2;

namespace WenXian.Game;

// Map distances stay in design units. Y=0 is the contact point,
// not the bottom of a transparent rectangle. No simulation random numbers.
internal sealed partial class PixelArt
{
    const int Sheet=4096, W=384, H=416, X=192, Y=318;
    internal const float MapTexelsPerUnit=2f;
    const int Rows=4096;
    static readonly V atlasSize=new(Sheet,Rows);
    // Keep one upload buffer, including while painting and making the distant views.
    byte[] bytes=new byte[Sheet*Rows*4];
    Span<uint> Page=>System.Runtime.InteropServices.MemoryMarshal.Cast<byte,uint>(bytes.AsSpan());
    readonly uint[] tile=new uint[W*H];
    int leftBound=W,topBound=H,rightBound,bottomBound;
    void Include(int a,int b,int x,int y){
        leftBound=Math.Min(leftBound,a);topBound=Math.Min(topBound,b);
        rightBound=Math.Max(rightBound,x);bottomBound=Math.Max(bottomBound,y);
    }
    readonly System.Collections.BitArray opaque=new(Sheet*Rows);
    readonly Random random=new(4337);
    readonly int[] skyline=new int[Sheet-1];
    int R(int n)=>random.Next(n);
    static uint Pixel(uint c,int a=255)=>(uint)a<<24|((c&255)<<16)|(c&0xff00)|(c>>16);
    // Box and Dot lay in the large shapes. Fine primitives address the two
    // independent samples per axis, including on diagonal runs and curved edges.
    void Fine(int x,int y,uint c,int alpha=255){
        x+=X;y+=Y;
        if((uint)x>=W||(uint)y>=H)return;
        Include(x,y,x+1,y+1);
        tile[x+y*W]=Pixel(c,alpha);
    }
    void Patch(int x,int y,int w,int h,uint c,int alpha=255){
        int a=Math.Max(0,x+X),b=Math.Min(W,x+X+w);
        int top=Math.Max(0,Y+y),bottom=Math.Min(H,Y+y+h);
        if(a>=b||top>=bottom)return;
        Include(a,top,b,bottom);
        uint pixel=Pixel(c,alpha);
        for(int v=top;v<bottom;v++)Array.Fill(tile,pixel,v*W+a,b-a);
    }
    void Dot(int x,int y,uint c,int alpha=255)=>Patch(x*2,y*2,2,2,c,alpha);
    void Box(int x,int y,int w,int h,uint c)=>Patch(x*2,y*2,w*2,h*2,c);
    void Thread(int x,int y,int a,int b,uint c,int width=1){
        int n=Math.Max(1,Math.Max(Math.Abs(a-x),Math.Abs(b-y)));
        for(int i=0;i<=n;i++){
            int u=x+((a-x)*i+Math.Sign(a-x)*n/2)/n;
            int v=y+((b-y)*i+Math.Sign(b-y)*n/2)/n;
            if(width==1)Fine(u,v,c);else Patch(u,v,width,width,c);
        }
    }
    void Stroke(int x,int y,int a,int b,uint c)=>Thread(x*2,y*2,a*2,b*2,c,2);
    void Oval(int x,int y,int r,int h,uint c){
        int a=2*r+1,b=2*h+1;
        for(int j=0;j<b;j++){
            int span=Math.Max(1,(int)Math.Round(a*Math.Sqrt(1-Math.Pow((j+.5)/b,2))));
            Patch(x*2+1-span,2*y-j,2*span,1,c);
            Patch(x*2+1-span,2*y+1+j,2*span,1,c);
        }
    }
    internal readonly record struct Sprite(V Uv,V End,V Pivot,V Size,V Reduced=default,int Dye=0){
        // Mid-distance sprites have the same logical footprint, including when
        // reflected. Filter once while painting instead of sampling moving specks.
        public Sprite AtScale(float scale){
            if(scale>=1.32f||Reduced==default)return this;
            var small=new Sprite(Reduced,Reduced+Size/atlasSize,Pivot,Size,Dye:Dye);
            return Uv.X<End.X?small:small with{Uv=new(small.End.X,small.Uv.Y),End=new(small.Uv.X,small.End.Y)};
        }
        public V Texels=>((End-Uv)*atlasSize).Abs();
        public Rect2 Region=>new(Uv.Min(End)*atlasSize,Texels);
        public Sprite Mirrored()=>new(new(End.X,Uv.Y),new(Uv.X,End.Y),new(Size.X-Pivot.X,Pivot.Y),Size,Reduced,Dye);
    }
    // Crop before packing. Keep logical dimensions and foot offsets independent
    // of the actual number of pixels in the atlas, including mirrored houses.
    Sprite Pack(bool medium=false){
        int l=leftBound,t=topBound,r=rightBound-1,b=bottomBound-1;
        leftBound=W;topBound=H;rightBound=bottomBound=0;
        if(medium){l&=~1;t&=~1;r|=1;b|=1;}
        var full=Store(l,t,r-l+1,b-t+1,new V(X-l+1,Y-t+1)/2,2);
        return medium?full with{Reduced=Mini(full,1).Uv}:full;
    }
    Sprite Store(int l,int t,int w,int h,V pivot,int density){
        if(w<1||h<1)throw new InvalidOperationException("Empty sprite");
        int span=w+1,slot=0,best=int.MaxValue;
        for(int x=0;x<=skyline.Length-span;x++){
            // A lower placement can only start where a taller preceding
            // column just dropped out. Adjacent sprites share one clear texel.
            if(x>0&&skyline[x-1]<=skyline[x])continue;
            int z=skyline[x];
            for(int i=x+1;i<x+span&&z<best;i++)z=Math.Max(z,skyline[i]);
            if(z>=best)continue;
            slot=x;best=z;
            if(z==0)break;
        }
        int left=slot+1,top=best+1;
        if(top+h>=Rows)throw new InvalidOperationException($"Invalid sprite {w}x{h} at {left},{top}");
        Array.Fill(skyline,top+h,slot,span);
        var page=Page;
        for(int j=0;j<h;j++){
            var row=tile.AsSpan((t+j)*W+l,w);
            int at=(top+j)*Sheet+left;
            row.CopyTo(page.Slice(at,w));
            for(int i=0;i<w;i++)if(row[i]>=0x80000000)opaque[at+i]=true;
            row.Clear();
        }
        return new(new V(left,top)/atlasSize,new V(left+w,top+h)/atlasSize,pivot,new V(w,h)/density);
    }
    // Box filter in premultiplied colour, retaining partial coverage of eaves
    // and leaves. Keep the last row/column even when the source is not divisible.
    Sprite Mini(Sprite source,int step){
        int w=(int)source.Texels.X,h=(int)source.Texels.Y;
        int origin=(int)(source.Uv.Y*Rows)*Sheet+(int)(source.Uv.X*Sheet),stride=step*2;
        var page=Page;
        for(int y=0;y<h;y+=stride)for(int x=0;x<w;x+=stride){
            int r=0,g=0,b=0,n=0;
            for(int j=y;j<Math.Min(h,y+stride);j++)for(int i=x;i<Math.Min(w,x+stride);i++){
                uint c=page[origin+j*Sheet+i];int a=(int)(c>>24);
                r+=(int)(c&255)*a;g+=(int)(c>>8&255)*a;b+=(int)(c>>16&255)*a;n+=a;
            }
            if(n>0)tile[y/stride*W+x/stride]=Pixel((uint)((r/n<<16)+(g/n<<8)+b/n),n/(stride*stride));
        }
        return Store(0,0,(w+stride-1)/stride,(h+stride-1)/stride,source.Pivot/step,1);
    }
    public bool Solid(Sprite s,V local){
        V p=local+s.Pivot;
        if(p.X<0||p.Y<0||p.X>=s.Size.X||p.Y>=s.Size.Y)return false;
        p*=s.Texels/s.Size;
        int x=(int)(s.Uv.X*Sheet)+(s.Uv.X>s.End.X?-1-(int)p.X:(int)p.X);
        return opaque[((int)(s.Uv.Y*Rows)+(int)p.Y)*Sheet+x];
    }
    public readonly ImageTexture Atlas,Air;
    public readonly Sprite[] Trees=new Sprite[36],Peaks=new Sprite[18],Grass=new Sprite[18];
    public readonly Sprite[] FarTrees=new Sprite[36],FarPeaks=new Sprite[18];
    public readonly Sprite Shade,Glow,Marker;
    public Sprite Post;
    public PixelArt(){
        Oval(0,0,3,3,0x193440);Oval(0,0,2,2,0xffce67);Dot(0,-1,0xfffee2);
        Marker=Pack();
        for(int i=0;i<2;i++){
            int w=i==0?48:60,h=i==0?20:60;
            for(int u=-w;u<=w;u++)for(int v=-h;v<=h;v++){
                double d=1-Math.Sqrt(u*u/(double)(w*w)+v*v/(double)(h*h));
                if(d>0)Fine(u,v,0xffffff,(int)(255*(i==0?Math.Min(1,1.65*d):d*d*d)));
            }
            if(i==0)Shade=Pack();else Glow=Pack();
        }
        Songling();
        LoadConstruction();
        PaintManuals();
        PackMapQuartz();
        DyeOrigin=PackSceneDyes();
        Godot.GD.Print("COURT ATLAS ",Courts.Length," ",skyline.Max(),"/",Rows);
        using var image=Image.CreateFromData(Sheet,Rows,false,Image.Format.Rgba8,bytes);
        Atlas=ImageTexture.CreateFromImage(image);
        bytes=[];
        // A static colour wash, generated once. Only the world
        // receives it, keeping all captions and menu text crisp.
        const int width=480,height=300;
        var air=new byte[width*height*4];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int k=4*(x+width*y);
            float u=x/(float)width,v=y/(float)height;
            float haze=Math.Max(0,1-v*2.15f);
            float edge=Math.Clamp((u-.5f)*(u-.5f)*2+(v-.5f)*(v-.5f)*2-.34f,0,1);
            float warm=Math.Max(0,1-(u-.29f)*(u-.29f)*6-v*v*2);
            float a=haze*haze*.29f,b=edge*.42f,c=warm*.13f;
            float sum=Math.Max(.001f,a+b+c);
            air[k]=(byte)((a*171+b*11+c*255)/sum);
            air[k+1]=(byte)((a*224+b*36+c*214)/sum);
            air[k+2]=(byte)((a*238+b*62+c*132)/sum);
            air[k+3]=(byte)(255*sum);
        }
        using var wash=Image.CreateFromData(width,height,false,Image.Format.Rgba8,air);
        Air=ImageTexture.CreateFromImage(wash);
    }

}
