using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    (Sect Court,int Corner)? ArrayCornerAt(V point){
        var m=world.Maps[current];
        float z=Math.Clamp(zoom,.34f,2.25f);
        float nearest=Math.Max(11,22*z);
        (Sect,int)? result=null;
        foreach(var s in world.Sects.Values){
            if(world.Area[s.Site]!=current||!world.ArrayActive(s))continue;
            for(int i=0;i<4;i++){
                if(s.Formation!.Hp[i]<=0)continue;
                float distance=point.DistanceTo(CellScreen(m,s.Formation.Nodes[i])+new V(0,-12*z));
                if(distance>=nearest)continue;
                nearest=distance;result=(s,i);
            }
        }
        return result;
    }
    // Draw in the same isometric axes as the survey. The book and the simulation
    // own all state; time and zoom below affect only light, never damage or motion.
    void DrawArray(Region m,Sect s,bool devices=false){
        if(s.Formation is not {Grade:>0,Nodes.Length:4} f)return;
        V center=CellScreen(m,world.Cell(s.Site));
        float reach=(s.SquareRadius+.5f)*64*zoom;
        if(center.X+reach< -50||center.X-reach>1490||center.Y+reach/2< -80||center.Y-reach/2>980)return;
        bool active=world.ArrayActive(s);
        float time=world.Tick%3600*.1f;
        float pulse=ArrayPulse(time);
        var jadeLight=new Color("91fff1");var brass=new Color("f5d593");
        if(!devices&&f.Alive>0){
            V[] tips=[center+new V(0,-reach/2),center+new V(reach,0),center+new V(0,reach/2),center+new V(-reach,0)];
            DrawColoredPolygon(tips,new Color("42ddce",active?.10f:.038f));
            for(int i=0;i<4;i++){
                V a=tips[i],b=tips[(i+1)%4];
                var c=new Color(jadeLight,active?.84f:.37f);
                float h=Math.Clamp(24*zoom,3,52);
                if(active){
                    V rise=new(0,-h);
                    DrawColoredPolygon([a,b,b+rise,a+rise],new Color("65e7d8",.115f+.055f*pulse));
                    DrawLine(a+rise,b+rise,new Color(jadeLight,.62f),1.25f,true);
                    for(int n=0;n<20;n++){
                        var at=a.Lerp(b,(n+1)/21f);
                        float u=(time*.38f+n*.37f)%1;
                        DrawLine(at+rise*u,at+rise*(u+.14f),new Color(jadeLight,.35f*(1-u)),1,true);
                    }
                }
                DrawLine(a,b,new Color("61f9d9",active?.14f:.055f),active?8:4,true);
                DrawLine(a,b,c,active?2:1,true);
                for(int n=0;n<4;n++){
                    float t=((time*.12f+n)*.25f)%1;
                    DrawLine(a.Lerp(b,t),a.Lerp(b,Math.Min(1,t+.036f)),new Color(brass,.77f),1.6f,true);
                }
            }
        }
        if(!devices)return;
        for(int i=0;i<4;i++){
            V v=CellScreen(m,f.Nodes[i]);
            if(v.X< -84||v.X>1524||v.Y< -44||v.Y>1000)continue;
            bool live=f.Hp[i]>0;
            float z=Math.Clamp(zoom,.34f,2.25f);
            V At(float x,float y)=>v+new V(x,y)*z;
            bool hit=live&&world.Tick-f.HitAt[i]<4;
            if(reuseDevices)deviceIcons!.Draw(v,live,hit);
            else Device(DrawingCanvas,v,z,pulse,live,hit);
            if(live&&active){
                if(reuseDevices)deviceIcons!.Flush();
                V left=At(0,-37)-new V(21,0);
                DrawRect(new Rect2(left-new V(1,1),new V(44,6)),new Color("12222f"));
                DrawRect(new Rect2(left,new V(42f*f.Hp[i]/f.MaxHp,4)),hit?new Color("ff8957"):jadeLight);
                if(world.ArrayAimed(s,i))GroundRing(v,24*z,new Color("ffb86b"),2*z);
            }
            if(view==Page.Game&&OverMap&&pointer.DistanceTo(At(0,-12))<Math.Max(11,22*z)){
                if(reuseDevices)deviceIcons!.Flush();
                string line=World.ArrayCompass[i]+" · "+f.Grade+"阶聚灵装置    "+(live?f.Hp[i]+"/"+f.MaxHp:"已毁");
                if(live&&active&&world.Get(world.PossessedId) is {} p&&world.InCampaign(p))
                    line+=world.ArrayAimed(s,i)?" · 已锁定":" · 左键攻阵";
                float x=Math.Clamp(v.X,147,1293),y=Math.Clamp(v.Y-43*z,108,849);
                Fill(x-159,y-25,318,32,new Color("102832ed"));
                T(x,y-3,line,16,live?jadeLight:brass,310,1);
            }
        }
    }
    static void Device(CanvasItem canvas,V v,float z,float pulse,bool live,bool hit){
        V At(float x,float y)=>v+new V(x,y)*z;
        var jadeLight=new Color("91fff1");var brass=new Color("f5d593");
        Color trim=live?brass:new Color("8a7963");
        GroundRing(canvas,v,18*z,new Color("102e36b0"),4*z);
        GroundRing(canvas,v,18*z,trim,1*z);
        if(live)GroundRing(canvas,v,(20+pulse*4)*z,new Color(jadeLight,.55f),1);
        canvas.DrawColoredPolygon([At(-12,-3),At(0,-9),At(12,-3),At(12,1),At(0,7),At(-12,1)],new Color("193942"));
        canvas.DrawPolyline([At(-12,-3),At(0,3),At(12,-3)],trim,1.6f*z,true);
        if(live){
            for(int k=-1;k<=1;k+=2){
                canvas.DrawColoredPolygon([At(k*5,0),At(k*11,-15),At(k*8,-23),At(k*6,-14),At(k*2,-6)],new Color("845930"));
                canvas.DrawPolyline([At(k*5,-1),At(k*10,-14),At(k*8,-22)],brass,1.7f*z,true);
            }
            V point=At(0,-18-2*pulse);
            Color glow=hit?new Color("ff8957"):jadeLight;
            for(int n=3;n>=1;n--)canvas.DrawCircle(point,(6+n*3)*z,new Color(glow,.10f));
            canvas.DrawColoredPolygon([point+new V(0,-12)*z,point+new V(6,0)*z,point+new V(0,9)*z,point+new V(-6,0)*z],glow);
            canvas.DrawColoredPolygon([point+new V(0,-12)*z,point+new V(6,0)*z,point+new V(0,9)*z],new Color(hit?"ce593e":"228c91"));
            canvas.DrawLine(point+new V(0,-10)*z,point+new V(0,7)*z,Colors.White,1.1f*z,true);
        }
    }
    // Below the minimum device scale, all formations use the same three
    // drawings at the same pulse. Rasterize those once per map update.
    // Four phases per axis keep the original subpixel placement to 1/8 px.
    sealed class DeviceIcons {
        const int Phases=4;
        readonly SubViewport view=new(){
            Size=new(2,2),Disable3D=true,TransparentBg=true,GuiDisableInput=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
        };
        readonly Node2D layer=new();
        readonly ViewportTexture texture;
        readonly SpriteBatch sprites=new(512);
        float pulse=-1,scale;
        int half;
        ulong cells;
        bool ready;
        Transform2D screen;
        public DeviceIcons(Main owner){
            owner.AddChild(view);view.AddChild(layer);
            layer.Draw+=Paint;
            texture=view.GetTexture();
            owner.TreeExiting+=texture.Dispose;
        }
        public bool Prepare(Main owner){
            screen=owner.GetWindow().GetStretchTransform()*owner.DrawingCanvas.GetGlobalTransformWithCanvas();
            float size=screen.X.X;
            if(size<.25f||size>4||size!=screen.Y.Y||screen.X.Y!=0||screen.Y.X!=0)return false;
            if(scale!=size){
                scale=size;ready=false;
                half=Mathf.CeilToInt(14*size)+2;
                view.Size=new(Phases*2*half*3,Phases*2*half);
                layer.Scale=new V(scale,scale);
            }
            return true;
        }
        int Cell(V point,bool live,bool hit){
            var p=screen*point;
            int i=Mathf.RoundToInt(p.X*Phases)&(Phases-1),j=Mathf.RoundToInt(p.Y*Phases)&(Phases-1);
            int kind=!live?0:hit?2:1;
            return (kind*Phases+j)*Phases+i;
        }
        public ulong Bit(V point,bool live,bool hit)=>1UL<<Cell(point,live,hit);
        public bool Begin(Main owner,float phase,ulong required){
            // The first frame at a new scale or with a new damage state
            // uses the original vector art until the matching cells exist.
            if((required&~cells)!=0)ready=false;
            if(!ready||pulse!=phase||cells!=required){
                cells=required;
                pulse=phase;
                layer.QueueRedraw();
                view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
            }
            if(ready)sprites.Begin(owner.GetCanvasItem(),owner.art.Atlas);
            return ready;
        }
        void Paint(){
            if(scale<=0)return; // The layer can enter the tree before a map exists.
            for(ulong remaining=cells;remaining!=0;remaining&=remaining-1){
                int id=System.Numerics.BitOperations.TrailingZeroCount(remaining);
                int kind=id/(Phases*Phases),j=id/Phases%Phases,i=id%Phases;
                V center=new((2*(kind*Phases+i)+1)*half+i/(float)Phases,(2*j+1)*half+j/(float)Phases);
                Device(layer,center/scale,.34f,pulse,kind!=0,kind==2);
            }
            ready=true;
        }
        public void Draw(V point,bool live,bool hit){
            int id=Cell(point,live,hit);
            int kind=id/(Phases*Phases),j=id/Phases%Phases,i=id%Phases;
            V offset=new(half+i/(float)Phases,half+j/(float)Phases);
            var area=new Rect2(point-offset/scale,V.One*(2*half/scale));
            const float u=1f/(3*Phases),v=1f/Phases;
            var uv=new Rect2(-32-(kind*Phases+i)*u,j*v,-u,v);
            sprites.TextureRegion(texture.GetRid(),area,uv,Colors.White);
        }
        public void Flush()=>sprites.Flush();
    }
    DeviceIcons? deviceIcons;
    bool reuseDevices;
    void ArrayDevices(Region region){
        // The atlas contains no state or hitboxes. Damage bars, targeting
        // and tooltips are still drawn separately in the usual order.
        reuseDevices=zoom<=.10f&&world.Sects.Count>=12&&mapWardrobe!=null&&deviceIcons!=null&&
            PrepareDevices(region,deviceIcons);
        foreach(var s in world.Sects.Values)
            if(s.Formation!=null&&world.Area[s.Site]==current)DrawArray(region,s,true);
        if(reuseDevices)deviceIcons!.Flush();
    }
    bool PrepareDevices(Region region,DeviceIcons icons){
        if(!icons.Prepare(this))return false;
        int visible=0;
        ulong cells=0;
        foreach(var s in world.Sects.Values){
            if(s.Formation is not {Grade:>0,Nodes.Length:4} f||world.Area[s.Site]!=current)continue;
            for(int i=0;i<4;i++){
                V v=CellScreen(region,f.Nodes[i]);
                if(v.X< -84||v.X>1524||v.Y< -44||v.Y>1000)continue;
                visible++;
                cells|=icons.Bit(v,f.Hp[i]>0,world.Tick-f.HitAt[i]<4);
            }
        }
        // While streaming, even a small array is presented many times
        // between map submissions. Rasterize only the subpixel cells used.
        int minimum=scheduledSteps>=4?4:48;
        return visible>=minimum&&icons.Begin(this,ArrayPulse(world.Tick%3600*.1f),cells);
    }
    static float ArrayPulse(float t)=>.5f+.5f*MathF.Cos(t*2.1f);
}
