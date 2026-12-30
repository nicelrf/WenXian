using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using static WenXian.Sim.Work;
namespace WenXian.Game;

// A single cached ink layer for the inspected person. Geometry and glints use no simulation rolls.
internal sealed class MindWeave {
    public const int Width=896,Height=556;
    readonly byte[] pixels=new byte[Width*Height*4],sky=new byte[Width*Height*4];
    public readonly V[] Spot=new V[Mind.Size];
    public readonly V[][] Paths=new V[Mind.Links.Length][];
    public readonly V[][] Dashes=new V[Mind.Links.Length][];
    public readonly float[] Size=new float[Mind.Size];
    public ImageTexture? Texture;
    static readonly Color jade=new("55eed9"),brass=new("ffbb55"),red=new("ff8666"),dim=new("69929d");
    uint seed;
    float Rand(){seed=unchecked(seed*1664525+1013904223);return (seed>>8)/16777216f;}
    int key,skyKey;
    static V Anchor(Work k)=>k switch{
        Stroll=>new(80,86),Calm=>new(225,53),Meditate=>new(373,77),Retreat=>new(527,60),Seek=>new(675,87),Summon=>new(815,56),
        Away=>new(70,211),Heal=>new(196,186),Plea=>new(322,211),Malice=>new(448,189),Aid=>new(574,204),Learn=>new(700,217),Teach=>new(826,190),
        Wander=>new(69,339),Work.Return=>new(204,310),Visit=>new(354,356),Talk=>new(513,315),Keep=>new(669,349),Court=>new(801,318),
        Explore=>new(72,475),Invite=>new(201,442),Hoard=>new(326,477),Revenge=>new(452,458),
        Reconcile=>new(576,482),Share=>new(702,452),Raise=>new(826,474),_=>V.Zero
    };
    public static Color ColorOf(MindFrame f,Work k)=>f.Choice==k?brass:k==Malice?red:
        f.Block(k)==Inhibit.Muted?new Color("b78078"):(k==Keep&&f.Plan!=null||k==Plea&&f.Request!=null)?new Color("9bdcff"):f.Available(k)?jade:dim;
    void Ink(int i,Color c,float a){
        pixels[i]=(byte)Math.Min(255,pixels[i]+c.R*a);
        pixels[i+1]=(byte)Math.Min(255,pixels[i+1]+c.G*a);
        pixels[i+2]=(byte)Math.Min(255,pixels[i+2]+c.B*a);
    }
    void Glow(V p,float radius,Color c,float light){
        int x0=Math.Max(0,(int)(p.X-radius)),y0=Math.Max(0,(int)(p.Y-radius)),
            x1=Math.Min(Width-1,(int)(p.X+radius)),y1=Math.Min(Height-1,(int)(p.Y+radius));
        float scale=1/(radius*radius);
        for(int y=y0;y<=y1;y++){
            float dy=(y-p.Y)*(y-p.Y);
            for(int x=x0;x<=x1;x++){
                float u=1-(dy+(x-p.X)*(x-p.X))*scale;
                if(u>0)Ink((y*Width+x)*4,c,u*u*u*light);
            }
        }
    }
    void Thread(V a,V b,float thick,Color c,float light){
        V d=b-a;float length=d.Length();
        if(length<.01f)return;
        int steps=(int)Math.Ceiling(length);
        float radius=Math.Max(1.16f,thick);
        float strength=light*Math.Min(1,thick)/radius*length/steps;
        for(int k=0;k<steps;k++)Glow(a+d*((k+.5f)/steps),radius,c,strength);
    }
    void Twig(V root,float angle,float len,float r,Color c,float energy,int depth){
        int n=depth>0?8:5;
        float bend=(Rand()-.5f)*1.1f;
        for(int i=0;i<n;i++){
            angle+=bend/n+(Rand()-.5f)*.65f;
            var next=root+V.FromAngle(angle)*(len/n);
            Thread(root,next,r*(1-.82f*i/n),c,energy);
            if(depth>0&&i is 2 or 6)Twig(next,angle+(i==2?1:-1)*(.4f+Rand()*.65f),len*(.36f+.4f*Rand()),r*.5f,c,energy*.68f,depth-1);
            if(Rand()<.1f)Glow(next,1.6f,c,energy*.88f);
            root=next;
        }
        if(Rand()<.62f){Glow(root,2,c,energy);Glow(root,4,c,energy*.21f);}
    }
    // The night sky, mist, compass and resting fibres stay still through every decision.
    void Mist(int rank){
        for(int i=0;i<pixels.Length;i+=4){pixels[i]=5;pixels[i+1]=18;pixels[i+2]=30;pixels[i+3]=255;}
        Color haze=rank switch{0=>new("237e82"),1=>new("428acd"),2=>new("c69258"),3=>new("806ac2"),_=>new("cf799c")};
        V mid=new(Width/2,Height/2);
        for(int i=0;i<35;i++)Glow(new(Width*Rand(),Height*Rand()),64+Rand()*180,haze,5+Rand()*10);
        // A curved band of luminous dust, with broad strokes under the finest specks.
        float phase=Rand()*Mathf.Tau;
        for(int j=0;j<680;j++){
            float x=Width*Rand(),y=Height*(.5f+.29f*Mathf.Sin(x*.0065f+phase))+(Rand()+Rand()-1)*202;
            var at=new V(x,y);
            Color c=j%3==0?haze:jade;
            if(j%4==0)Glow(at,25+Rand()*68,c,3+Rand()*8);
            Glow(at,.8f+Rand()*1.55f,c,20+Rand()*64);
        }
        Horizon(pixels,Width,Height,false);
        Color bronze=new("cfa975");
        for(int ring=0;ring<3+rank;ring++){
            float r=ring switch{0=>208,1=>214,2=>263,_=>188-(ring-3)*22};
            V last=mid+new V(r,0);
            for(int j=1;j<=480;j++){
                float t=Mathf.Tau*j/480;V v=V.FromAngle(t),p=mid+v*r;
                if(ring<3||j%24<17)Thread(last,p,1.25f,ring<3?bronze:haze,23+12*Mathf.Sin(t*4));
                if(ring==1&&j%4==0)Thread(p,p+v*(j%20==0?11:4),1.25f,bronze,j%20==0?58:29);
                if(j%60==0&&ring==2){Glow(p,8,brass,45);Glow(p,2.6f,brass,142);}
                last=p;
            }
        }
        for(int i=0;i<1240;i++){
            V v=new(Width*Rand(),Height*Rand());
            var col=i%4==0?brass:jade;
            Glow(v,.85f+Rand()*1.18f,col,25+Rand()*112);
            if(i%28==0){
                Glow(v,8,col,30);Glow(v,2,col,160);
                Thread(v-V.Up*4,v+V.Up*4,1,col,70);Thread(v-V.Left*3,v+V.Left*3,1,col,70);
            }
        }
    }
    // An ink-wash horizon across the foot of the sky and the side scroll.
    // All layers are generated once, outside the glint/hover pass.
    static void Horizon(byte[] data,int w,int h,bool scroll){
        Color fog=scroll?new("467c80"):new("21525f");
        Color aura=new("efd7a5"),moon=new("ffe4ac"),ridge=new("173b49"),crest=new("a5c0a8"),
            cliff=new("0c2c39"),edge=new("91b9a5"),foot=new("081e2b");
        static float Ridge(float x,float freq,float phase){
            float t=x*freq+phase;
            return (.52f*Mathf.Sin(t)+.25f*Mathf.Sin(2.3f*t+1.2f)+.14f*Mathf.Sin(5.2f*t)+
                .06f*Mathf.Sin(12.8f*t+2)+.03f*Mathf.Sin(26*t))*.58f+.55f;
        }
        int density=scroll?2:1;
        for(int px=0;px<w;px++){
            float x=px/(float)density;
            float position=px/(float)w;
            float side=Mathf.Pow(Math.Abs(2*position-1),2);
            float far=Ridge(x,.036f,.6f)*(42+side*56)+21;
            float mid=Ridge(x,.046f,1.7f)*(36+side*43)+12;
            float near=Ridge(x,.055f,4.3f)*(16+side*49)+5;
            for(int y=Math.Max(0,h-124*density);y<h;y++){
                int i=(y*w+px)*4;float dy=(h-y)/(float)density;
                Color c=Color.Color8(data[i],data[i+1],data[i+2]);
                float light=Math.Clamp((107-dy)*.012f,0,1)*(.7f+.3f*Mathf.Sin(x*.01f));
                c=c.Lerp(fog,light*.64f);
                if(scroll){
                    float d=new V(x-w*.73f/density,dy-64).Length();
                    c=c.Lerp(aura,.3f*MathF.Exp(-d*d/1800));
                    if(d<16)c=c.Lerp(moon,.75f);
                }
                if(dy<far)c=c.Lerp(ridge,.76f);
                if(dy<far&&dy>far-1)c=c.Lerp(crest,.25f);
                c=c.Lerp(fog,Math.Max(0,1-Math.Abs(dy-32)/22)*.47f);
                if(dy<mid)c=c.Lerp(cliff,.92f);
                if(dy<mid&&dy>mid-1)c=c.Lerp(edge,.21f);
                if(scroll){
                    // A distant three-storey pavilion and three wild geese in the moonlight.
                    float dx=Math.Abs(x-100),up=dy-40;
                    if(up>=0&&up<41&&dx<14){
                        int tier=(int)(up/10);
                        float local=up%10,edgeX=13-tier*2;
                        float brim=5.5f+Mathf.Pow(dx/edgeX,4)*2;
                        bool eave=tier<3&&dx<edgeX&&local>=brim&&
                            (local<=brim+1.4f||dx<edgeX-(local-brim-1)*2);
                        if(eave||tier<3&&dx<=6-tier||dx<=.5f)c=cliff;
                        if(eave&&local<brim+.6f)c=ridge;
                        if(tier<3&&dx is >=1.5f and <=2.5f&&local is >=2.5f and <=4.5f)c=aura;
                        if(tier<3&&dx<6-tier&&local==1)c=ridge;
                    }
                    if(x>248&&x<300){
                        float u=x<265?x-257:x<283?x-274:x-292;
                        int line=x<265?78:x<283?72:81;
                        float wing=2.5f*Mathf.Sin(Math.Abs(u)*.46f);
                        if(Math.Abs(u)<=5&&Math.Abs(dy-line-wing)<.68f)c=foot;
                    }
                }
                if(dy<near)c=foot;
                data[i]=(byte)c.R8;data[i+1]=(byte)c.G8;data[i+2]=(byte)c.B8;
            }
        }
    }
    // Try both sides of each arc. Check the actual curved path against nuclei AND labels.
    // This layout is cached per person, never recalculated on mouse motion.
    void Axon(int id){
        var e=Mind.Links[id];V a=Spot[(int)e.From],b=Spot[(int)e.To],d=b-a;
        float length=d.Length();
        V normal=d.Orthogonal()/length;
        float bend=Math.Clamp(length*.13f,20,44);
        float best=float.MaxValue,curve=bend;
        ReadOnlySpan<float> offsets=[bend,-bend,61,-61,88,-88,119,-119,153,-153,0];
        int reverse=Array.FindIndex(Mind.Links,other=>other.From==e.To&&other.To==e.From);
        int count=(int)(length/5)+2;
        foreach(float offset in offsets){
            float loss=Math.Abs(offset-bend)*.06f;
            if(reverse>=0&&reverse<id){
                var other=Paths[reverse];
                if(other[other.Length/2].DistanceTo((a+b)*.5f+normal*offset)<32)loss+=90;
            }
            for(int j=1;j<count&&loss<best;j++){
                float t=j/(count-1f);
                V p=a+d*t+normal*(4*t*(1-t)*offset);
                if(p.X<12||p.X>Width-12||p.Y<12||p.Y>Height-12){loss+=200;break;}
                foreach(var node in Mind.Nodes){
                    V v=p-Spot[(int)node];
                    if(node!=e.From&&node!=e.To&&v.LengthSquared()<30*30)loss+=4;
                    if(Math.Abs(v.X)<29&&v.Y>17&&v.Y<47)loss+=2;
                }
            }
            if(loss<best){best=loss;curve=offset;if(best==0)break;}
        }
        // Retain the subtle waviness of a living fibre without noisy sharp corners.
        count=(int)((length+Math.Abs(curve)*.65f)/3)+2;
        var path=Paths[id]=new V[count];
        List<V>? dashes=e.Brake?new():null;
        for(int j=0;j<count;j++){
            float t=j/(count-1f);
            float wave=Mathf.Sin(t*14+id)*2.5f+Mathf.Sin(t*28-id)*1.1f;
            path[j]=a+d*t+normal*(4*t*(1-t)*(curve+wave));
            if(j==0)continue;
            Thread(path[j-1],path[j],1.6f,dim,31);
            if(j%19==10)Twig(path[j],(path[j]-path[j-1]).Angle()+(Rand()<.5f?1:-1)*.8f,12+Rand()*18,1.5f,dim,47,1);
            if(dashes!=null&&j%5<3){dashes.Add(path[j-1]);dashes.Add(path[j]);}
        }
        Dashes[id]=dashes?.ToArray()??[];
    }
    void Cell(Work k,Actor a,MindFrame f){
        int i=(int)k;V v=Spot[i];
        bool chosen=f.Choice==k;
        float power=f.Available(k)?Math.Clamp(Mathf.Sqrt(f.Weight[i])/13,.36f,1):.15f;
        Color c=ColorOf(f,k);
        float radius=Size[i]=(chosen?14:5+power*4.6f)+Math.Min(2,f.Practice[i]*.16f);
        float light=chosen?201:51+power*120;
        Glow(v,radius*7,c,light*.23f);Glow(v,radius*2.6f,c,light*.37f);
        int n=7+f.Rank+Math.Min(5,(int)f.Practice[i])+a.Values[World.Axis(k)]/32;
        for(int t=0;t<n;t++){
            float ang=(t+.65f*Rand())*Mathf.Tau/n;
            float len=(28+32*Rand())*(chosen?1.45f:1)+f.Rank*2;
            Twig(v,ang,len,radius*(.25f+Rand()*.27f),c,light*.9f,2);
        }
        for(int t=0;t<14;t++)Glow(v+V.FromAngle(Mathf.Tau*t/14)*radius*.87f,radius*(.4f+.29f*Rand()),c,light*.34f);
    }
    static uint Soul(Actor a,int worldSeed)=>unchecked((uint)(a.Id*7831+worldSeed*317+a.Type*100039));
    internal void PositionNodes(Actor a,int worldSeed)=>PositionNodes(Soul(a,worldSeed),a.Type,a.Values);
    void PositionNodes(uint soul,int type,int[] values){
        seed=soul;
        int axis=Lore.Stacks[type][0]-'0';
        foreach(var k in Mind.Nodes){
            int i=(int)k;V p=Anchor(k);
            if((axis&1)!=0)p.X=Width-p.X;
            if((axis&2)!=0)p.Y=535-p.Y;
            if((axis&4)!=0)p.X+=Mathf.Sin(p.Y/95)*15;
            V tilt=(p-new V(448,268)).Normalized();
            Spot[i]=(p+new V((Rand()-.5f)*21,(Rand()-.5f)*14)+tilt*(values[World.Axis(k)]-45)*.12f)
                .Round().Clamp(new V(51,49),new V(Width-51,Height-68));
        }
    }
    void Layout(uint soul,int type,int[] values,int rank,bool haunted){
        PositionNodes(soul,type,values);
        Mist(rank);
        for(int n=0;n<Mind.Links.Length;n++)if(haunted||Mind.Links[n].To!=Malice)Axon(n);else Paths[n]=Dashes[n]=[];
    }
    MindWeave? spare;
    Task<int>? preparing;
    static HashCode LayoutKey(uint soul,int type,int[] values,int rank,bool haunted){
        var hash=new HashCode();
        hash.Add(soul);hash.Add(type);hash.Add(rank);hash.Add(haunted);
        foreach(int v in values)hash.Add(v);
        return hash;
    }
    // Only the static background is speculative. Use a private buffer and a
    // snapshot of the layout inputs. Live decisions and GPU uploads stay here.
    public void Prepare(Actor a,int worldSeed){
        if(preparing is {IsCompleted:false})return;
        uint soul=Soul(a,worldSeed);
        int type=a.Type,rank=a.Rank;
        bool haunted=a.Demon>0;
        int layout=LayoutKey(soul,type,a.Values,rank,haunted).ToHashCode();
        if(Texture!=null&&skyKey==layout||preparing is {IsCompletedSuccessfully:true}&&preparing.Result==layout)return;
        var buffer=spare??=new MindWeave();
        int[] values=(int[])a.Values.Clone();
        preparing=Task.Run(()=>{buffer.Layout(soul,type,values,rank,haunted);return layout;});
    }
    public void Update(Actor a,MindFrame f,int worldSeed){
        uint soul=Soul(a,worldSeed);
        var hash=LayoutKey(soul,a.Type,a.Values,f.Rank,f.Demon>0);
        int layout=hash.ToHashCode();
        if(Texture==null||skyKey!=layout){
            if(preparing is {IsCompletedSuccessfully:true}&&preparing.Result==layout&&spare is {} ready){
                ready.Spot.CopyTo(Spot,0);
                ready.Paths.CopyTo(Paths,0);
                ready.Dashes.CopyTo(Dashes,0);
                ready.pixels.CopyTo(sky,0);
            }else{
                Layout(soul,a.Type,a.Values,f.Rank,f.Demon>0);
                pixels.CopyTo(sky,0);
            }
            skyKey=layout;
        }
        hash.Add(f.Choice);hash.Add(f.Plan!=null);hash.Add(f.Request!=null);
        foreach(var k in Mind.Nodes){
            int i=(int)k;hash.Add(f.Practice[i]);hash.Add(f.Stops[i]);hash.Add((int)Math.Min(13,Math.Sqrt(f.Weight[i])));
        }
        int current=hash.ToHashCode();if(Texture!=null&&current==key)return;
        key=current;
        sky.CopyTo(pixels,0);
        foreach(var k in Mind.Nodes){if(k==Malice&&f.Demon==0)continue;seed=soul+(uint)k*137;Cell(k,a,f);}
        using var im=Image.CreateFromData(Width,Height,false,Image.Format.Rgba8,pixels);
        if(Texture==null)Texture=ImageTexture.CreateFromImage(im);else Texture.Update(im);
    }
}
