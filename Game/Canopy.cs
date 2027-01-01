using Godot;
using System.Runtime.InteropServices;
using V=Godot.Vector2;

namespace WenXian.Game;

// A prop gets an immutable slice of the figures already drawn behind it.
// The screen texture counts overlapping layers only. It never decides which
// person can affect a given tree, or the priority of the inspected person.
internal sealed class FigureMask {
    const int Width=1024;
    internal const string Query="""
        uniform sampler2D figure_list : filter_nearest, repeat_disable;
        uniform sampler2D motion_frames : filter_nearest, repeat_disable;
        uniform float motion_phase;
        varying flat ivec2 figure_range;
        vec2 motion_offset(int slot){
            int i=slot-1;
            vec4 pos=texelFetch(motion_frames,ivec2(i%512,i/512),0);
            return pos.xy+pos.zw*motion_phase;
        }
        vec4 figure_entry(int i){
            return texelFetch(figure_list,ivec2(i%1024,i/1024),0);
        }
        int figure_index(vec3 packed_id){
            ivec3 b=ivec3(round(packed_id*255.));
            return b.x+256*b.y+65536*b.z;
        }
        // R and G hold the center. A negative height denotes the focus.
        // Match the quarter-pixel motion used by walking quads.
        float figure_distance(vec4 entry,vec2 point,float clock){
            vec2 step_xy=vec2(mod(entry.w,256.),floor(entry.w/256.))-vec2(128.);
            vec2 radius=(entry.z<0.?vec2(.71,.95):vec2(.45,.68))*abs(entry.z);
            vec2 shift=entry.w<0.?motion_offset(int(-entry.w)):clock*step_xy*.25;
            vec2 delta=(point-entry.xy-shift)/radius;
            return dot(delta,delta);
        }
        """;
    const string Code="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform float stride_clock;
        uniform sampler2D greenery : filter_linear, repeat_disable;
        uniform sampler2D alpine : filter_linear_mipmap, repeat_disable;
        uniform vec2 cliff_origin;
        // FIGURE_QUERY
        varying flat float kind;
        varying vec2 point;
        void vertex(){
            int start=figure_index(COLOR.rgb);
            figure_range=ivec2(start+2,start+2+int(figure_entry(start).x));
            point=VERTEX;
            UV.y=(UV.y>=-5.?-4.:-9.)-UV.y;
            kind=1.;
            if(UV.x<=-28.){
                kind=UV.x<=-30.?2.:1.;
                UV.x=-26.-kind*2.-UV.x;
            }else if(UV.x<=-18.)UV.x=-18.-UV.x;
            else if(UV.x<=-12.){
                kind=3.;
                UV=vec2(-12.-UV.x,mod(UV.y,2.));
            }else if(UV.x<=-6.){
                kind=2.;
                UV.x=-6.-UV.x;
            }else if(UV.x<=-2.){
                kind=3.;
                UV=cliff_origin+(-UV-vec2(2.))*vec2(312.,408.)/vec2(textureSize(alpine,0));
            }else if(UV.x>=2.)UV.x=mod(UV.x,2.);
        }
        void fragment(){
            float coverage=texture(TEXTURE,UV).a;
            if(kind==2.)coverage=texture(greenery,UV).a;
            if(kind==3.)coverage=texture(alpine,UV).a;
            if(coverage<=0.)discard;
            bool hit=false;
            for(int i=figure_range.x;i<figure_range.y;i++){
                if(figure_distance(figure_entry(i),point,stride_clock)<1.){hit=true;break;}
            }
            if(!hit)discard;
            COLOR=vec4(1.,0.,0.,1.-pow(.75,coverage));
        }
        """;
    readonly SubViewport view=new(){
        Size=new(2,2),Disable3D=true,TransparentBg=true,GuiDisableInput=true,
        RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
    };
    readonly ShaderMaterial material=new(){Shader=new Shader{Code=Code.Replace("// FIGURE_QUERY",Query)}};
    readonly SpriteBatch copies=new();
    readonly Rid canvas;
    readonly ViewportTexture picture;
    readonly ImageTexture entries=new();
    byte[] data=new byte[Width*16];
    int used;
    bool active;
    public FigureMask(Main owner,PixelArt art){
        var layer=new Node2D{Material=material,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        owner.AddChild(view);view.AddChild(layer);
        picture=view.GetTexture();canvas=layer.GetCanvasItem();
        material.SetShaderParameter("greenery",art.Riparian);
        material.SetShaderParameter("alpine",art.Alpine);
        material.SetShaderParameter("cliff_origin",art.CascadeOrigin);
        Upload();
        material.SetShaderParameter("figure_list",entries);
        owner.TreeExiting+=picture.Dispose;
        owner.TreeExiting+=entries.Dispose;
    }
    public void Bind(ShaderMaterial scenery){
        scenery.SetShaderParameter("figure_mask",picture);
        scenery.SetShaderParameter("figure_list",entries);
    }
    int uploadedRows;
    void Upload(){
        int height=data.Length/(Width*16);
        using var image=Image.CreateFromData(Width,height,false,Image.Format.Rgbaf,data);
        if(height!=uploadedRows)entries.SetImage(image);
        else entries.Update(image);
        uploadedRows=height;
    }
    public void Clear(){
        RenderingServer.CanvasItemClear(canvas);
        active=false;used=0;reach=V.Zero;
        if(figures.Count!=0){figures.Clear();Array.Clear(buckets);}
    }
    public void Begin(Viewport window,Rect2 bounds,ImageTexture atlas,bool markers){
        // At overview scale a roof is only a few pixels wide. A 64 px bin
        // would revisit hundreds of unrelated markers for each such roof.
        pitch=markers?8:64;
        origin=bounds.Position;
        across=Math.Clamp(Mathf.CeilToInt(bounds.Size.X/pitch),1,512);
        down=Math.Clamp(Mathf.CeilToInt(bounds.Size.Y/pitch),1,512);
        if(buckets.Length<across*down)buckets=new int[across*down];
        V scale=window.GetStretchTransform().Scale;
        var size=(Vector2I)(bounds.Size*scale).Round();
        if(view.Size!=size)view.Size=size;
        V ratio=(V)size/bounds.Size;
        view.CanvasTransform=new(new V(ratio.X,0),new V(0,ratio.Y),-bounds.Position*ratio);
        copies.Begin(canvas,atlas);
    }
    internal void SetFrames(ImageTexture image)=>material.SetShaderParameter(Main.MotionTable,image);
    internal void SetPhase(float t)=>material.SetShaderParameter(Main.MotionPhase,t);
    public void Present(float stride){
        if(!active)return;
        material.SetShaderParameter(Main.StrideClock,stride);
        view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }

    // Each figure is indexed once. Expand the query by the largest submitted
    // footprint, then reject individual swept bounds, including stride.
    int across=23,down=15,pitch=64;
    V origin;
    int[] buckets=new int[23*15];
    struct Figure {
        public V Center,Extent;
        public float Height,Wash;
        public int Next;
        public bool Hidden;
        public Vector4 Entry;
    }
    readonly List<Figure> figures=[];
    V reach;
    int Column(float x)=>Math.Clamp((int)((x-origin.X)/pitch),0,across-1);
    int Row(float y)=>Math.Clamp((int)((y-origin.Y)/pitch),0,down-1);
    public void Stamp(V foot,float height,bool focus,V delta,int slot=0,float margin=0){
        if(height<=0)return;
        V center=foot-V.Down*(height*.45f);
        V extent=(focus?new V(.71f,.95f):new V(.45f,.68f))*height+delta.Abs();
        if(slot>0)extent+=V.One*margin;
        reach=reach.Max(extent);
        int tile=Row(center.Y)*across+Column(center.X);
        var stride=(delta*4).Round()+new V(128,128);
        figures.Add(new Figure{
            Center=center,Height=height,Extent=extent,Next=buckets[tile],
            Wash=(focus?.15f:.08f)*Mathf.SmoothStep(20,50,height),
            Entry=new(center.X,center.Y,focus?-height:height,slot>0?-slot:stride.X+stride.Y*256)
        });
        buckets[tile]=figures.Count;
    }
    // A solid roof hides earlier figures from subsequent scenery as well as
    // from picking. A visible head or torso still warrants a cutaway.
    public void Block<T>(V lo,V hi,T item,Func<T,V,bool> solid){
        var list=CollectionsMarshal.AsSpan(figures);
        int last=Column(hi.X),bottom=Row(hi.Y);
        for(int y=Row(lo.Y);y<=bottom;y++)
        for(int x=Column(lo.X);x<=last;x++){
            int link=buckets[y*across+x];
            while(link!=0){
                ref var f=ref list[link-1];link=f.Next;
                V c=f.Center;
                if(f.Hidden||c.X<lo.X||c.X>hi.X||c.Y<lo.Y||c.Y>hi.Y)continue;
                if(solid(item,c)&&solid(item,c-V.Down*(f.Height*.26f)))f.Hidden=true;
            }
        }
    }
    public bool HasFigures=>figures.Count>0;
    void Append(Vector4 record){
        if(used>=data.Length/16)Array.Resize(ref data,data.Length*2);
        MemoryMarshal.Cast<byte,Vector4>(data.AsSpan())[used++]=record;
    }
    // Vertex RGB passes a 24-bit table offset. The two header texels restore
    // the original tint and linear coordinates (including spirit cutaways).
    public bool Slice(V lo,V hi,bool tree,Color start,Color end,out Color key){
        key=default;
        if(figures.Count==0)return false;
        int index=used;
        var list=CollectionsMarshal.AsSpan(figures);
        V size=hi-lo,mid=lo+size*new V(.5f,.4f);
        V crown=size*new V(.48f,.42f);
        float wash=0;
        int last=Column(hi.X+reach.X),bottom=Row(hi.Y+reach.Y);
        for(int y=Row(lo.Y-reach.Y);y<=bottom;y++)
        for(int x=Column(lo.X-reach.X);x<=last;x++){
            int link=buckets[y*across+x];
            while(link!=0){
                ref readonly var f=ref list[link-1];link=f.Next;
                if(f.Hidden||f.Center.X+f.Extent.X<=lo.X||f.Center.Y+f.Extent.Y<=lo.Y||
                   f.Center.X-f.Extent.X>=hi.X||f.Center.Y-f.Extent.Y>=hi.Y)continue;
                if(used==index){Append(default);Append(default);}
                Append(f.Entry);
                if(tree&&f.Wash>0){
                    float distance=((f.Center-mid)/crown).LengthSquared();
                    wash=Math.Max(wash,f.Wash*(1-Mathf.SmoothStep(.20f,1f,distance)));
                }
            }
        }
        if(index==used)return false;
        V scale=new V(end.R-start.R,end.G-start.G)/size;
        V origin=new V(start.R,start.G)-lo*scale;
        var table=MemoryMarshal.Cast<byte,Vector4>(data.AsSpan());
        table[index]=new(used-index-2,wash,start.B,0);
        table[index+1]=new(origin.X,origin.Y,scale.X,scale.Y);
        key=new Color((index&255)/255f,(index>>8&255)/255f,(index>>16&255)/255f,start.A);
        return true;
    }
    public void Cover(Rid texture,Rect2 rect,Rect2 region,Color key)=>copies.TextureRegion(texture,rect,region,key);
    public void Finish(){
        if(used==0)return;
        copies.Flush();
        Upload();
        active=true;Present(0);
    }
}

internal sealed partial class SpriteBatch {
    public FigureMask? Mask;
    public void Canopy(bool tree,V root){
        if(Mask==null)return;
        int start=(count-1)*4;
        V lo=points[start],hi=points[start+2];
        Color a=colors[start],b=colors[start+2];
        if(tree&&uv[start].X>-28){
            // Tree base coordinates follow the real pivot, not the image center.
            a.R=.5f+.5f*(lo.X-root.X)/(hi.X-lo.X);b.R=a.R+.5f;
            a.G=0;b.G=Math.Min(1,.8f*(hi.Y-lo.Y)/Math.Max(1,root.Y-lo.Y));
        }
        if(!Mask.Slice(lo,hi,tree,a,b,out var key))return;
        for(int i=start;i<start+4;i++){
            uv[i].Y=(tree?-4:-9)-uv[i].Y;
            colors[i]=key;
        }
        Mask.Cover(source,new(lo,hi-lo),new(uv[start],uv[start+2]-uv[start]),key);
    }
}
