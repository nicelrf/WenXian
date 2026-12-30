using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    CanvasTexture? spiritInk,cliffInk;
    void LoadBossInk(){
        if(spiritInk!=null)return;
        static CanvasTexture Sheet(string file){
            using var img=new Image();
            if(img.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes(WildRig.BasePath+file))!=Error.Ok)
                throw new InvalidDataException(file);
            img.GenerateMipmaps();
            return new(){DiffuseTexture=ImageTexture.CreateFromImage(img),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                TextureRepeat=CanvasItem.TextureRepeatEnum.Disabled};
        }
        spiritInk=Sheet("ink.png");cliffInk=Sheet("cliff.png");
    }
    void DisposeBossInk(){
        foreach(var tex in new[]{spiritInk,cliffInk}){
            tex?.DiffuseTexture?.Dispose();tex?.Dispose();
        }
        spiritInk=cliffInk=null;
    }
    // Both sheets have transparent margins. Stamp() consumes screen coordinates.
    void Stamp(int id,V center,float width,float height,Color color,float rotation=0){
        if(width<.35f||height<.35f||color.A<.004f)return;
        bool stone=id>=16;
        int n=stone?3:4,index=stone?id-16:id;
        float tile=stone?320:256;
        var extent=new V(width,height);
        var src=new Rect2(new V(index%n,index/n)*tile+V.One*2,V.One*(tile-4));
        DrawSetTransform(center,rotation,V.One);
        DrawTextureRectRegion(stone?cliffInk!:spiritInk!,new(-extent*.5f,extent),src,color);
        DrawSetTransformMatrix(Transform2D.Identity);
    }
    void Gleam(V center,float radius,Color hue,float power,float flare=0){
        if(power<=0)return;
        Stamp(0,center,radius*2.4f,radius*2.4f,new Color(hue,.88f*power));
        if(flare>0)Stamp(1,center,radius*2.18f*flare,radius*.84f,new Color("ffeed1",.97f*power),-.16f);
    }
    void InkCloud(V point,int seed,float r,float t,Color hue,float power,float lift=1){
        if(power<=0||t<0||t>1)return;
        float f=RiftRand(seed),drift=(.5f-f)*r*.53f;
        var pos=point+new V(drift,-lift*r*.31f)*t;
        float size=r*(.59f+.79f*t);
        Stamp(4+(seed&255)%3,pos,1.25f*size,size,new Color(hue,power*(1-t*t)),drift*.012f+t*(.5f-f));
    }
    // Reuse buffers for UV-mapped strips. Godot copies each primitive to its draw list.
    readonly V[] strokePts=new V[4],strokeUvs=new V[4];
    readonly Color[] strokeColors=new Color[4];
    void Strip(int tile,int count,Func<float,V> path,float width,Color tint){
        if(tint.A<.008f||width<=0)return;
        V last=path(0),delta=path(1f/count)-last;
        V normal=delta.Normalized().Orthogonal();
        V edge=normal*width*.14f;
        float x=(tile%4+.02f)*.25f,y=(tile/4+.025f)*.25f;
        Array.Fill(strokeColors,tint);
        for(int j=1;j<=count;j++){
            float u=(float)j/count;
            V p=path(u),next=j<count?path((j+1f)/count):p;
            V side=(next-last).Normalized().Orthogonal();
            if(side.Dot(normal)<0)side=-side;
            V rim=side*width*(.14f+.86f*Mathf.Sin(u*Mathf.Pi));
            float lo=x+.24f*(j-1)/count,hi=x+.24f*u;
            strokePts[0]=last-edge;strokePts[1]=p-rim;strokePts[2]=p+rim;strokePts[3]=last+edge;
            strokeUvs[0]=new(lo,y);strokeUvs[1]=new(hi,y);strokeUvs[2]=new(hi,y+.2375f);strokeUvs[3]=new(lo,y+.2375f);
            DrawPrimitive(strokePts,strokeColors,strokeUvs,spiritInk);
            last=p;edge=rim;normal=side;
        }
    }
    void Sparks(V center,int seed,int count,float size,float t,Color core,Color rim,float lift=1){
        if(t<0||t>=1)return;
        for(int j=0;j<count;j++){
            float a=2.39996f*j+seed,u=RiftRand(seed+j),f=RiftRand(137*j+seed);
            float life=Math.Clamp(t*(.92f+.48f*f),0,1),dim=1-life;
            var dir=GroundDir(a)*size*(.26f+f*.94f);
            float h=size*lift*(.1f+.83f*u);
            var q=center+dir*(1.11f-dim*dim)-V.Down*(h*4*life*dim);
            V v=dir*2*dim-V.Down*(h*4*(1-2*life));
            var hue=core.Lerp(rim,f);
            float radius=zoom*(.61f+1.24f*u);
            if(j%4==0)Stamp(0,q,radius*11,radius*11,new Color(hue,dim*.86f));
            Stamp(2,q,radius*(2.8f+7*dim),radius*2.05f,new Color(hue,dim*.86f),v.Angle());
        }
    }
    void InkRing(V center,float r,Color color,float power,float squash=.5f){
        Stamp(7,center,r*2.88f,r*2.88f*squash,new Color(color,power));
    }
    // A fracture is a temporary decal. Normal map cells and the player's paths
    // are untouched. Seed and impact time belong to simulation, including saves.
    static float RiftRand(int index){
        uint v=unchecked((uint)index*0x85ebca6bu+0xc2b2ae35u);
        v^=v>>16;v*=0x7feb352du;v^=v>>15;return (v&65535)/65535f;
    }
    static V Radial(float a)=>new V(Mathf.Cos(a),Mathf.Sin(a));
    static V GroundDir(float a)=>Radial(a)*new V(1,.5f);
    void Dust(V p,float amount,float weight,int key){
        if(weight<=0||amount>=1)return;
        for(int i=0;i<9;i++){
            float a=i*2.4f+key;
            V q=p+GroundDir(a)*zoom*(18+50*amount)*(.52f+RiftRand(key+i));
            InkCloud(q,key+i,zoom*(26+RiftRand(key+i+31)*49),amount,new("e6caa0"),.43f*weight,.81f);
        }
    }
    void Swell(V p,float r,float dt,Color shade){
        if(dt<0||dt>=1)return;
        float expand=1-(1-dt)*(1-dt);
        float q=r*(.27f+.8f*expand);
        InkRing(p,q,shade,(1-dt)*.76f);
        for(int i=0;i<5;i++){
            float a=i*Mathf.Tau/5+dt*.26f;
            Strip(15,14,f=>p+GroundDir(a+1.23f*f)*q,13*zoom*(1-dt),new Color(shade,(1-dt)*.76f));
        }
    }

    void DrawBossScars(){
        if(zoom<.41f||view!=Page.Game)return;
        foreach(var s in world.Mountains!.Scars){
            float age=(float)(WildTime-s.At),alpha=Mathf.SmoothStep(0,1,(65-age)/19);
            V p=Screen(s.X,s.Y);
            if(p.X< -220||p.Y< -180||p.X>1660||p.Y>1120||alpha<=.001f)continue;
            float span=(float)s.Radius*zoom;
            bool hot=s.Move is BeastMove.Cinder or BeastMove.Bristle or BeastMove.Tusk;
            bool wet=s.Move is BeastMove.Fang or BeastMove.Scythe or BeastMove.Miasma;
            var coal=new Color(wet?"13282a":"201a18",alpha*.91f);
            var light=new Color(wet?"82a9a5":hot?"d3965a":"bba987",alpha*.89f);
            var lip=new Color(wet?"304848":hot?"68402e":"656158",alpha);
            var glow=new Color(wet?"ef4975":hot?"ff7020":"eeb853",alpha*Mathf.Clamp(1-age/25,0,1));
            if(s.Move is BeastMove.Bristle or BeastMove.Scythe){
                float cutAlpha=alpha*(1-Mathf.SmoothStep(3,wet?24:42,age));
                if(cutAlpha<=.01f)continue;
                for(int j=-1;j<=1;j++){
                    var axis=GroundDir((float)s.Angle);
                    var tangent=GroundDir((float)s.Angle+Mathf.Pi*.5f);
                    var pt=p+axis*span*(j*.36f+age*.006f);
                    float length=span*(1.36f-.24f*j*j);
                    V old=pt-tangent*length-axis*span*.46f;
                    for(int i=1;i<=12;i++){
                        float t=i/6f-1;
                        V next=pt+tangent*(t*length)-axis*span*(.46f*t*t);
                        float width=.36f+1.72f*(1-t*t);
                        DrawLine(old,next,new Color(coal,cutAlpha*.72f),width*zoom,true);
                        DrawLine(old-axis*zoom,next-axis*zoom,new Color(wet?light:glow,cutAlpha*.77f),width*zoom*.53f,true);
                        old=next;
                    }
                }
                continue;
            }
            // Keep the pressure wave under feet, especially when the target is pushed back.
            if(age<7&&World.Ram(s.Move)){
                float r=age/7;
                if(!wet)Dust(p,r,.9f,s.Seed);
                Swell(p,zoom*(wet?48:hot?81:92),r,new Color(wet?"a4ffed":hot?"ff6022":"ffc466"));
            }
            if(wet){
                float tide=Mathf.SmoothStep(0,2,age)*alpha;
                Stamp(0,p,span*3.6f,span*1.6f,new Color("182235",.81f*tide));
                Stamp(4,p,span*2.6f,span*1.1f,new Color("401c48",.79f*tide));
                InkRing(p,span*(.76f+age*.018f),new("c0eddf"),.61f*tide*(1-age/65));
                InkRing(p,span*(.59f+age*.016f),new("d7839b"),.56f*tide*(1-age/65));
                continue;
            }
            Stamp(0,p,span*4.85f,span*2.43f,new Color("2c1b0d",alpha*.8f));
            Stamp(3,p,span*3.19f,span*1.62f,new Color("3a291d",alpha*.72f));
            // Depression with a near wall, inward shadow, stepped far edge and
            // loose chips. Each ring keeps the local stone colour visible.
            const int n=23;
            V Edge(int i)=>GroundDir(i*Mathf.Tau/n)*span*(.77f+.31f*RiftRand(s.Seed+i%n));
            V bed=p+V.Down*span*.083f;
            var baseTone=coal.Lerp(lip,.37f);
            for(int j=0;j<n;j++){
                V a=Edge(j),b=Edge(j+1);
                float u=RiftRand(s.Seed*13+j);
                var stone=lip.Lerp(light,.52f*u);
                var face=stone.Lerp(coal,.18f+.34f*u);
                V fa=bed+a*.62f,fb=bed+b*.62f;
                DrawColoredPolygon([p,p+a*1.25f,p+b*1.25f],new Color(coal,alpha*.16f));
                DrawColoredPolygon([bed,fa,fb],new Color(baseTone.Lerp(coal,.26f*u),alpha*.74f));
                DrawColoredPolygon([fa,fb,p+b,p+a],new Color(a.Y<0?face:coal,alpha*.81f));
                if(u>.21f){
                    V high=p+(a+b)*(.41f+.05f*u);
                    DrawColoredPolygon([p+a*.98f,high,p+b*.97f,p+(a+b)*.56f],new Color(stone,alpha*.83f));
                    DrawLine(high,p+(a.Y<0?b:a),new Color(light,.46f*alpha),zoom*.78f,true);
                }
                if(j%3==0){
                    V tip=p+a*(1.28f+.49f*RiftRand(s.Seed*23+j));
                    V mid=p+a*1.12f+(a-b)*.39f,elbow=mid.Lerp(tip,.43f)+(b-a)*.42f;
                    DrawPolyline([fa,mid,elbow,tip],new Color(coal,alpha*.84f),1.36f*zoom,true);
                    DrawLine(elbow,elbow+(a-b)*.83f,new Color(coal,alpha*.72f),.78f*zoom,true);
                    DrawPolyline([fa,mid,elbow],glow,.89f*zoom,true);
                }
                var q=p+a*(1.03f+.54f*u);
                float r=span*(.02f+.095f*RiftRand(s.Seed*2+j));
                V top=q-V.Down*r*.86f,x=V.Right*r;
                DrawColoredPolygon([q-x,top,q+x,q+V.Down*r*.55f],new Color(face,alpha*.89f));
                DrawColoredPolygon([q-x,top,q+x*.25f],new Color(light,alpha*.69f));
            }
            if(age<24&&hot){
                Stamp(3,p,span*1.67f,span*.8f,new Color("ff541b",.77f*(1-age/24)));
                InkCloud(p,s.Seed,span*1.45f,age/24,new("bbaa9a"),.4f);
            }
            if(age<24)for(int j=0;j<9;j++){
                var d=GroundDir(j*2.39f+s.Seed%7)*span*(.2f+RiftRand(s.Seed+j)*.54f);
                DrawLine(p+d,p+d*.65f,glow,zoom*(.74f+j%3*.47f),true);
            }
        }
    }

    void DrawBossMagic(Region m,WildBeast b,V foot){
        if(b.Cast is not {} cast||b.Dead>=0)return;
        var art=World.BossArt(b);bool winding=b.Strike>0;
        float since=(float)(WildTime-cast.Impact);
        if(!winding&&since>=9)return;
        float t=winding?(float)Math.Clamp((WildTime-b.Charge)/(b.Strike-b.Charge),0,1):1;
        float burst=Mathf.Clamp(since/7,0,1),fade=1-burst;
        float flinch=1-Mathf.SmoothStep(0,2.2f,since);
        int last=Math.Max(0,cast.Wave-(winding?1:0));
        var area=World.BossZone(m,b,cast.Wave);
        V muzzle=LiveWilds.Muzzle(b,foot);
        var c=m.Point(cast.Focus);V goal=Screen(c.X,c.Y);
        var origin=m.Point(cast.Origin);V start=Screen(origin.X,origin.Y);
        float angle=(float)Math.Atan2(2*(c.Y-origin.Y),c.X-origin.X);
        V fwd=GroundDir(angle),side=GroundDir(angle+Mathf.Pi*.5f);
        float unit=(float)(World.BossUnit(b.Kind,b.Size)*zoom);
        float radius=(float)area.Radius*zoom;
        Color ember=new("ff6022"),gold=new("ffc466"),pearl=new("fff5cf"),red=new("ff2556"),frost=new("a4ffed");
        V impact=start+fwd*(zoom*(float)(World.BossFront(b)+cast.Drive));
        float rush=winding?Mathf.SmoothStep(.57f,.98f,t):0;
        int seed=b.Id*13;
        float clock=(float)(WildTime%1000);
        float z=zoom;
        V Joint(string n,float d=0)=>LiveWilds.Joint(b,n,foot,d);
        void Flame(V p,float h,float w,float power,float lean,int key){
            if(power<.01f)return;
            float frame=clock*1.14f+key;
            int id=(int)frame%4;
            float turn=(Mathf.Sin(frame*1.26f)*.08f+lean);
            V center=p+V.Up.Rotated(turn)*h*.32f;
            Stamp(8+id,center,w,h,new Color(Colors.White,power*(1-(frame%1)*.6f)),turn);
            Stamp(8+((id+1)%4),center,w,h,new Color(Colors.White,power*(frame%1)),turn);
        }
        void Cut(float u,int sign,bool fire){
            if(u<=0||u>=1)return;
            float swing=Mathf.SmoothStep(0,fire?.72f:.65f,u);
            float power=Mathf.SmoothStep(0,.31f,u)*(1-Mathf.SmoothStep(.49f,1,u));
            float wide=fire?2.64f:1.66f;
            float center=angle+(fire?0:-.45f*sign);
            float ahead=center+sign*wide*(swing-.5f);
            float sweep=sign*wide*(.19f+.55f*power);
            V edge=foot-V.Down*(fire?unit*.88f:unit*1.08f);
            V Path(float f,float offset=0){
                float a=ahead-(1-f)*sweep;
                float reach=radius*((fire?.56f:.46f)+.398f*swing-.17f*(1-f)*(1-f)+.008f*Mathf.Sin(8*f));
                V point=edge+GroundDir(a)*(reach+offset*z)+V.Down*unit*(.83f*swing+.068f*Mathf.Sin(5*f));
                return muzzle.Lerp(point,Mathf.SmoothStep(.025f,.407f,u));
            }
            var hue=fire?ember:red;
            Strip(15,39,f=>Path(f,-7),64*z,new Color(hue,power*.5f));
            Strip(fire?13:12,39,f=>Path(f),28*z,new Color(fire?Colors.White:new Color("fa6c98"),power));
            Strip(12,39,f=>Path(f),11*z,new Color(fire?pearl:Colors.White,power*.96f));
            Strip(fire?12:14,25,f=>Path(.13f+.71f*f,-20-15*f),10*z,new Color(fire?gold:frost,power*.74f));
            Gleam(Path(.85f),23*z,hue,power);
            for(int i=0;i<22;i++){
                float f=RiftRand(seed+i*13);
                var q=Path(f,-18+RiftRand(seed+i*47)*33);
                var d=Path(f+.02f)-q;
                Stamp(2,q,z*(5+f*17),2.3f*z,new Color(i%3==0?pearl:hue,power),d.Angle());
            }
        }
        bool connected=false;
        V chest=impact-V.Down*17*PersonSize;
        if(fade>0&&World.Ram(art.Move)){
            foreach(var (id,f) in world.WildCombat){
                if(f.Struck!=cast.Impact||f.Impactor!=b.Id||world.Get(id) is not {} p)continue;
                connected=true;
                var at=world.MotionAt(p,Math.Min(carry,1));
                chest=Screen(at.X,at.Y)-V.Down*(14*PersonSize);
                var hit=b.Kind==1?gold:b.Kind==4?pearl:red;
                Gleam(chest-fwd*8*z,30*z,hit,flinch*.89f,1.3f);
                Sparks(chest-fwd*8*z,seed+5,12,52*z,burst,pearl,hit,.46f);
            }
        }
        switch(art.Move){
            case BeastMove.Tusk:{
                if(winding){
                    Gleam(muzzle,25*z,ember,t);
                    foreach(var leg in new[]{"hind.L_paw","hind.R_paw"}){
                        V hoof=Joint(leg,.28f);
                        for(int i=0;i<5;i++){
                            float age=(clock*.17f+i*.2f)%1;
                            InkCloud(hoof-fwd*unit*age*(1+2*rush),seed+i,47*z,age,new("d2ac82"),.96f*t);
                        }
                    }
                    for(int j=-1;j<=1;j+=2){
                        V tusk=muzzle+side*j*.38f*unit;
                        Strip(13,12,f=>tusk-fwd*unit*(1-f)*(.78f+rush*.72f)+V.Down*unit*.086f*Mathf.Sin(f*3),11*z,new Color(Colors.White,rush*.78f));
                    }
                }
                if(fade>0){

                    Sparks(impact,seed,35,113*z,burst,pearl,ember,1.22f);
                    Gleam(impact,45*z,ember,fade*.71f,flinch);
                }
                break;
            }
            case BeastMove.Bristle:{
                Cut(winding?(t-.66f)*1.56f:.53f+since*.114f,-1,true);
                if(fade>0)Sparks(goal,seed,39,82*z,burst,pearl,ember,.87f);
                break;
            }
            case BeastMove.Cinder:{
                if(winding){
                    float light=Mathf.SmoothStep(.22f,.87f,t);
                    foreach(var leg in new[]{"fore.L_paw","fore.R_paw"}){
                        V toe=Joint(leg,.28f);Gleam(toe,29*z,ember,light);
                        Flame(toe,32*z,19*z,light*.82f,0,seed);
                    }
                    if(t>.79f){
                        float speed=Mathf.SmoothStep(.79f,1,t);
                        V source=foot+fwd*unit;
                        Strip(13,18,f=>source.Lerp(goal,f*speed)+side*Mathf.Sin(18*f)*4*z,18*z,new Color(Colors.White,speed));
                    }
                }
                if(fade>0){
                    float growth=Mathf.SmoothStep(-.076f,.23f,burst);
                    float height=108*z*growth*(1-.33f*burst)*(1+.22f*last);
                    InkCloud(goal,seed,145*z,burst,new("665548"),.93f,1.9f);
                    Gleam(goal,96*z,ember,fade,flinch);
                    Swell(goal,(65+26*last)*z,burst,ember);
                    for(int i=-1;i<=1;i++){
                        V p=goal+new V(i*17,Math.Abs(i)*3)*z;
                        Flame(p,height*(1-.36f*Math.Abs(i)),height*(i==0?.69f:.51f),1-burst*burst,.27f*i,seed+i+last);
                    }
                    Sparks(goal,seed+last,47,74*z,burst,pearl,ember,1.74f);
                }
                break;
            }
            case BeastMove.Stone:{
                for(int j=0;j<3;j++){
                    var zone=World.BossZone(m,b,0,j);
                    V p=Screen(zone.X,zone.Y);
                    if(winding&&t>.41f){
                        float k=Mathf.SmoothStep(.41f,1,t);
                        V Arc(float u)=>muzzle.Lerp(p,u)-V.Down*(z*(95+10*j)*4*u*(1-u));
                        V rock=Arc(k);
                        Strip(15,14,f=>Arc(k*f),21*z,new Color(gold,.45f));
                        Stamp(0,p,84*z,36*z,new Color("231807",k));
                        Gleam(rock,29*z,gold,.75f);
                        Stamp(19+j,rock,46*z,46*z,Colors.White,k*6+j*2);
                        Sparks(rock,seed+j,9,26*z,(k*2)%1,pearl,gold,.22f);
                    }
                    if(fade<=0)continue;
                    float rise=Mathf.SmoothStep(-.1f,.19f,burst);
                    float fall=1-Mathf.SmoothStep(.52f,1,burst);
                    Gleam(p,78*z,gold,flinch,1);
                    Stamp(0,p,112*z,52*z,new Color("392311",.9f*fade));
                    for(int i=0;i<3;i++){
                        int n=(i+j)%3;
                        float h=z*(i==1?114:71+13*n)*(.87f+.11f*Mathf.Sin(j))*rise*fall;
                        V rock=p+V.Right*(i-1)*18*z-V.Down*(.35f*h);
                        Stamp(16+n,rock,h,h,new Color(Colors.White,fall),.33f*(i-1));
                    }
                    for(int i=0;i<6;i++){
                        float u=Mathf.Tau*i/6;
                        V debris=p+GroundDir(u)*z*(13+45*burst)-V.Down*4*burst*fade*z*(32+38*RiftRand(seed+i));
                        Stamp(19+i%3,debris,16*z,16*z,new Color(Colors.White,fade),i+7*burst);
                    }
                    Dust(p,burst,fade,seed+j);
                    Sparks(p,seed+j,29,74*z,burst,pearl,gold);
                }
                break;
            }
            case BeastMove.Bell:{
                V basePoint=Joint("spine",1.06f);
                if(winding){
                    for(int i=0;i<3;i++){
                        float q=(clock*.19f+i*.3333f)%1;
                        var p=foot-V.Down*(q*1.7f*unit);
                        InkRing(p,unit*(1.86f-q*.92f),gold,t*Mathf.Sin(Mathf.Pi*q));
                    }
                    Gleam(basePoint,unit*1.3f,gold,t*.62f);
                }
                if(fade>0){
                    Gleam(basePoint,unit*2.1f,pearl,flinch,.93f);
                    for(int i=0;i<3;i++)Swell(start,radius*(1-i*.09f),burst*1.18f-i*.139f,i==1?pearl:gold);
                    for(int i=0;i<22;i++){
                        float a=seed+2.4f*i;
                        V p=start+GroundDir(a)*radius*(.33f+.72f*(1-fade*fade));
                        InkCloud(p,seed+i,z*71,burst,new("ddc287"),.95f*fade,.42f);
                        Stamp(2,p,27*z,3*z,new Color(pearl,fade),GroundDir(a+Mathf.Pi*.5f).Angle());
                    }
                }
                break;
            }
            case BeastMove.Carapace:{
                float power=winding?Mathf.SmoothStep(.09f,.71f,t):fade;
                var shoulder=Joint("fore.R_upper");
                var back=Joint("spine",.35f);
                for(int i=0;i<4;i++){
                    float q=(clock*.165f+.25f*i)%1;
                    V target=back.Lerp(muzzle,q)-V.Down*unit*.46f;
                    Gleam(target,unit*.51f,gold,power*Mathf.Sin(Mathf.Pi*q)*.71f);
                }
                if(winding){
                    Gleam(shoulder,unit*.85f,gold,.71f*t);
                    for(int j=-1;j<=1;j+=2){
                        V keel=foot+side*j*unit*.81f;
                        Strip(12,18,f=>keel+fwd*unit*(3.5f*f-2.15f)-V.Down*unit*(.32f+.46f*Mathf.Sin(Mathf.Pi*f)),11*z,new Color(gold,rush*.76f));
                        InkCloud(keel-fwd*unit,seed+j,89*z,(clock*.22f)%1,new("c5b89a"),power);
                    }
                }
                if(fade>0){

                    Sparks(impact,seed+3,38,95*z,burst,pearl,gold);
                    Gleam(impact,42*z,gold,fade*.62f,flinch);
                }
                break;
            }
            case BeastMove.Fang:{
                if(winding){
                    foreach(string tooth in new[]{"fang.L","fang.R"}){
                        V p=Joint(tooth,.32f);
                        Gleam(p,17*z,red,t,.47f);
                        Strip(12,9,f=>p-fwd*unit*1.49f*(1-f)-V.Down*(1-f)*unit*.77f,9*z,new Color("ff587b",rush));
                    }
                }
                if(fade>0){

                    Sparks(impact,seed,17,44*z,burst,pearl,red);
                    if(connected){
                        for(int i=0;i<2;i++){
                            float k=Mathf.SmoothStep(-.11f,.72f,burst);
                            float from=Mathf.SmoothStep(.34f,1,burst);
                            V Drain(float f){
                                float q=from+(k-from)*f;
                                var v=chest.Lerp(muzzle,q);
                                return v+V.Down*(z*Mathf.Sin(q*Mathf.Pi)*(i==1?16:-28))+side*(z*6*Mathf.Sin(6*q+clock));
                            }
                            Strip(15,19,Drain,16*z,new Color(red,1-burst*burst));
                            Strip(12,19,Drain,5*z,new Color(i==0?pearl:red,1-burst*burst));
                            Gleam(Drain(1),15*z,red,fade,.54f);
                        }
                        Gleam(muzzle,26*z,red,Mathf.Sin(burst*Mathf.Pi));
                    }
                }
                break;
            }
            case BeastMove.Scythe:{
                if(winding)Cut((t-.64f)*1.51f,cast.Wave==0?1:-1,false);
                if(fade>0){
                    Cut(.544f+.105f*since,last==0?1:-1,false);
                    Swell(goal,41*z,burst,frost);
                    Sparks(goal,seed+last,19,58*z,burst,frost,pearl,.62f);
                }
                break;
            }
            case BeastMove.Miasma:{
                if(winding&&t>.414f){
                    float u=Mathf.SmoothStep(.414f,1,t);
                    float end=Mathf.SmoothStep(.81f,1,t)*.83f;
                    V Path(float f){
                        float q=end+(u-end)*f;
                        return muzzle.Lerp(goal,q)-V.Down*z*(39*4*q*(1-q));
                    }
                    for(int i=0;i<13;i++){
                        float k=i/12f;
                        float age=1-k;
                        InkCloud(Path(k),seed+i,32*z,.6f*age,new("79dbbb"),.69f*u,0);
                    }
                    Strip(15,17,Path,17*z,new Color("94fdb7",.92f*u));
                    Gleam(muzzle,21*z,frost,.87f*u);
                    Gleam(Path(1),18*z,frost,u,.51f);
                }
                float mist=cast.Wave>0&&winding?.96f:fade;
                if(mist>0){
                    InkRing(goal,radius,new("b9e69d"),.83f*mist);
                    for(int i=0;i<16;i++){
                        float q=(i*.38f+clock*.087f)%1;
                        V p=goal+GroundDir(i*2.4f+.087f*clock)*(radius*(.39f+.54f*RiftRand(i)))-V.Down*q*35*z;
                        Color hue=i%3==0?new("643959"):i%2==1?new("87cc8c"):new("b1efe0");
                        InkCloud(p,seed+i,z*(44+22*RiftRand(i)),q,hue,mist*Mathf.Sin(Mathf.Pi*q),.81f);
                        Gleam(p+V.Up*q*16*z,7*z,frost,mist*(1-q));
                    }
                }
                break;
            }
        }
    }
}
