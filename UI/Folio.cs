using Godot;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;
namespace WenXian.Game;

// The folio uses the centred layout coordinates shared with map picking.
// Do not scale the map's pixel art filter to smooth the UI.
public partial class Main
{
    ImageTexture sunrise=null!,ricePaper=null!;
    const string Folio="res://Art/Folio/";
    void LoadFolio(){
        var fallback=new SystemFont{FontNames=["Microsoft YaHei UI","Noto Sans SC","SimSun","Segoe UI Symbol"]};
        void LoadFace(FontFile face,string name){
            face.Data=GFile.GetFileAsBytes(Folio+name);
            face.Antialiasing=TextServer.FontAntialiasing.Gray;
            face.Hinting=TextServer.Hinting.Light;
            face.KeepRoundingRemainders=true;
            face.Fallbacks=[fallback];
        }
        LoadFace(body,"SourceHanSansCN-Regular.otf");
        LoadFace(serif,"SourceHanSerifCN-SemiBold.otf");
        LoadFace(brushScript,"MaShanZheng-Regular.ttf");
        brushScript.Fallbacks=[serif];
        using var artFile=new Image();
        if(artFile.LoadPngFromBuffer(GFile.GetFileAsBytes(Folio+"CloudRiver.png"))!=Error.Ok)
            throw new IOException("无法读取封面");
        sunrise=ImageTexture.CreateFromImage(artFile);
        // A subtle, tileable fibre wash. Its random source never advances the world.
        var rng=new Random(226);
        byte[] pixels=new byte[256*256*4];
        for(int i=0;i<pixels.Length;i+=4){
            byte v=(byte)(rng.Next(2)*255);
            pixels[i]=pixels[i+1]=pixels[i+2]=v;
            pixels[i+3]=(byte)rng.Next(0,7);
        }
        using var weave=Image.CreateFromData(256,256,false,Image.Format.Rgba8,pixels);
        ricePaper=ImageTexture.CreateFromImage(weave);
        PrepareEmblems();
        // LineEdit nodes render after the main canvas. Keep the overlay above
        // them, but leave pointer events with the actual controls below it.
        hintLayer=new Node2D{ZIndex=100};
        hintLayer.Draw+=PaintHint;
        AddChild(hintLayer);
        TreeExiting+=()=>{foreach(var style in softBoxes.Values)style.Dispose();
            sunrise.Dispose();ricePaper.Dispose();foreach(var t in emblems.Values)t.Dispose();};
    }
    void DrawCover(V drift=default){
        V source=sunrise.GetSize(),margin=drift.Abs()*2;
        V needed=(displayBounds.Size+margin)/source;
        V size=source*Math.Max(needed.X,needed.Y);
        DrawTextureRect(sunrise,new(LayoutCenter-size*.5f-drift,size),false);
    }
    void SealText(float x,float y,string s,int size,Color color,float width=-1,int align=0)
        =>Typeset(brushScript,x,y,s,size,color,width,align);
    static float TextWidth(Font f,string s,int size)=>f.GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
    void Typeset(Font f,float x,float y,string s,int size,Color color,float width,int align){
        if(string.IsNullOrEmpty(s)||width==0)return;
        if(width<0&&align>0)width=TextWidth(f,s,size)+3;
        if(align==1)x-=width*.5f;else if(align==2)x-=width;
        if(width>0&&s.Length*size*1.03f>width&&TextWidth(f,s,size)>width){
            int minimum=s.Length is >=6 and <=8&&width>=14*s.Length?14:Math.Max(14,size-2);
            while(size>minimum&&TextWidth(f,s,size)>width)size--;
            if(TextWidth(f,s,size)>width){
                if(new Rect2(x,y-size,width,size+6).HasPoint(pointer)&&view!=Page.Game)
                    Hint("全文",s);
                int lo=0,hi=s.Length;
                while(hi>lo+1){
                    int n=(lo+hi)/2;
                    if(TextWidth(f,s[..n]+"…",size)<=width)lo=n;else hi=n;
                }
                if(lo>0&&char.IsHighSurrogate(s[lo-1]))lo--;
                s=s[..lo]+"…";
            }
        }
        DrawString(f,new V(Mathf.Round(x),Mathf.Round(y)),s,(HorizontalAlignment)align,width,size,color);
    }
    void Rhombus(float x,float y,float radius,Color color){
        SolidPolygon([new(x-radius,y),new(x,y-radius),new(x+radius,y),new(x,y+radius)],color);
    }
    // Share immutable shapes across the immediate-mode HUD. Hover uses a fixed
    // palette, so the cache doesn't grow with animation time or text width.
    readonly Dictionary<(Color,int),StyleBoxFlat> softBoxes=new();
    void SoftBox(float x,float y,float w,float h,Color tint,int radius=12){
        if(w<=0||h<=0)return;
        radius=Math.Min(radius,(int)(Math.Min(w,h)*.5f));
        if(!softBoxes.TryGetValue((tint,radius),out var shape)){
            shape=new StyleBoxFlat{BgColor=tint,AntiAliasing=true,CornerDetail=7};
            shape.SetCornerRadiusAll(radius);
            softBoxes.Add((tint,radius),shape);
        }
        DrawStyleBox(shape,new Rect2(x,y,w,h));
    }
    void ShadowBox(float x,float y,float w,float h){
        SoftBox(x-2,y+1,w+4,h+4,new Color("14251f19"),18);
        SoftBox(x,y+3,w,h,new Color("14251f28"),16);
    }
    void Frame(float x,float y,float w,float h,bool compact=false){
        ShadowBox(x,y,w,h);
        SoftBox(x,y,w,h,new Color(line,.75f),16);
        SoftBox(x+1,y+1,w-2,h-2,page,15);
        if(h>110)DrawTextureRect(ricePaper,new Rect2(x+5,y+5,w-10,h-10),true,new Color(1,1,1,.45f));
    }
    // Tiny glyph buttons keep their full target. Adjacent actions have a neutral gutter.
    (Page page,float x,float y)? hoveredControl;
    ulong hoverStarted;
    bool hasHover;
    // Feedback is time-based, never sampled from the simulation. It changes
    // only the ink line, so rapidly switching pages never moves a hit area.
    float InkSpread(float x,float y){
        hasHover=true;
        var mark=(view,x,y);
        ulong now=Time.GetTicksMsec();
        if(mark!=hoveredControl){hoveredControl=mark;hoverStarted=now;}
        float t=Math.Min(1f,(now-hoverStarted)/155f);
        return 1-(1-t)*(1-t);
    }
    void FolioButton(float x,float y,float w,float h,string label,Action cb,int look,int fs){
        float inset=w>=52&&h>=30?2:0;
        bool hot=Hit(x+inset,y+inset,w-2*inset,h-2*inset,cb);
        bool pressed=hot&&Input.IsMouseButtonPressed(MouseButton.Left);
        bool primary=look==1, warning=look==2;
        Color bg=primary?jade:warning?red:look==4?celadon:look is 3 or 5?paperInset:paperField;
        Color fg=primary||warning?white:look==4?jade:ink;
        if(hot)bg=primary||warning?bg.Lightened(.075f):celadon;
        if(pressed)bg=bg.Darkened(.06f);
        float gap=w<49?2:4,ay=h<32?1.5f:2;
        int radius=(int)Math.Min(h*.45f,21);
        if(hot&&!primary&&!warning)SoftBox(x+gap-1,y+ay-1,w-2*gap+2,h-2*ay+2,jade,radius+1);
        SoftBox(x+gap,y+ay,w-2*gap,h-2*ay,bg,radius);
        if(hot||look==4){
            float span=Math.Min(w*.53f,86)*(hot?InkSpread(x,y):.55f);
            SoftBox(x+(w-span)/2,y+h-ay-3,span,2,primary||warning?white:jade,1);
        }
        T(x+w*.5f,y+h*.5f+fs*.35f,label,fs,fg,w-6,1,fs>=16);
    }
    void PanelHeading(string title,string subtitle,float x,float y,float w,float h){
        Frame(x,y,w,h);
        string icon=PageSymbol(view);
        if(icon!="")Emblem(icon,x+48,y+42,33,jade);
        T(x+(icon==""?34:76),y+53,title,29,ink,-1,0,true);
        T(x+35,y+86,subtitle,16,mute,w-72);
        CloseMark(x+w-94,y+25,67,36,Back);
        Line(x+30,y+107,w-60,line);
    }
    void CloseMark(float x,float y,float w,float h,Action action){
        bool hot=Hit(x,y,w,h,action);
        var center=new V(x+w*.5f,y+h*.5f);
        var a=new V(8,8);var b=new V(8,-8);
        if(hot){SoftBox(center.X-17,center.Y-17,34,34,celadon,17);Hint("返回","Esc");}
        DrawLine(center-a,center+a,hot?jade:ink,2,true);
        DrawLine(center-b,center+b,hot?jade:ink,2,true);
    }
    Node2D hintLayer=null!;
    string hintTitle="",hintText="",lastHint="";
    ulong hintSince;
    void BeginFolioFrame(){
        if(!hasHover)hoveredControl=null;
        hasHover=false;
        hintTitle=hintText="";
        hintLayer.Visible=false;
    }
    void Hint(string title,string text){hintTitle=title;hintText=text;}
    void DrawHint(){
        if(hintTitle!=lastHint){lastHint=hintTitle;hintSince=Time.GetTicksMsec();}
        if(lastHint==""||Time.GetTicksMsec()-hintSince<270)return;
        hintLayer.Visible=true;
        hintLayer.QueueRedraw();
    }
    void PaintHint(){
        var rows=hintText.Split('\n').SelectMany(text=>Wrap(text,23)).ToArray();
        float width=Math.Clamp(Math.Max(TextWidth(serif,hintTitle,18),Measure(hintText,16))+38,170,410);
        float height=rows.Length*24+52;
        float x=Math.Clamp(pointer.X+15,ViewLeft+14,ViewRight-14-width);
        float y=pointer.Y+height>ViewBottom-42?pointer.Y-height-17:pointer.Y+24;
        y=Math.Clamp(y,ViewTop+8,Math.Max(ViewTop+8,ViewBottom-8-height));
        hintLayer.DrawRect(new(x+2,y+3,width,height),new Color("16261f33"));
        hintLayer.DrawRect(new(x,y,width,height),paperField);
        hintLayer.DrawRect(new(x,y,width,3),jade);
        hintLayer.DrawString(serif,new(x+16,y+28),hintTitle,HorizontalAlignment.Left,width-30,18,jade);
        for(int i=0;i<rows.Length;i++)hintLayer.DrawString(body,new(x+16,y+55+i*24),rows[i],HorizontalAlignment.Left,width-30,16,ink);
    }
    void ToastStrip(){
        float cx=Inspecting?ProfileLeft/2:720;
        float width=Math.Clamp(Measure(toast,17)+66,265,Inspecting?ProfileLeft-46:1240);
        float y=view==Page.Brush?100:Arena?743:view==Page.Game?(placing?190:760):822;
        if(view==Page.Game&&world.Get(selected)?.Encounter!=null)y=520;
        if(view==Page.Game&&world.PossessedId!=0)y=controlPicker==0?CompactControl?748:562:151;
        float x=cx-width/2;
        Frame(x,y,width,43);
        Fill(x,y,3,43,jade);
        T(cx,y+28,toast,17,ink,width-36,1,true);
    }
}
