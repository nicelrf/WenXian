using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;
using D=Godot.Vector3;
using Env=Godot.Environment;

namespace WenXian.Game;

// Each live skeleton has a private cell in a depth-buffered orthographic viewport.
// Compositing into the existing draw order keeps map actors and the forest interleaved.
internal sealed class WildStage(Main owner) {
    public static bool Rigged(int kind)=>kind is 1 or 4 or 6;
    const int MaxGrid=3,Padding=16;
    static readonly Basis Pitch=new(D.Right,Mathf.Pi/6);
    sealed class Page {
        public readonly SubViewport View;
        public readonly CanvasTexture Picture;
        public readonly int Cell,Span,Grid;
        public int Filled;
        public Page(Main owner,int cell,int grid){
            Cell=cell;Grid=grid;Span=Cell*Grid;
            View=new SubViewport{
                Size=new(Span,Span),TransparentBg=true,OwnWorld3D=true,
                RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled,Msaa3D=Viewport.Msaa.Msaa2X
            };
            owner.AddChild(View);
            View.AddChild(new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,
                Size=Span,Near=.1f,Far=1600,Position=new(0,0,800),Current=true});
            View.AddChild(new WorldEnvironment{Environment=new Env{
                BackgroundMode=Env.BGMode.Color,AmbientLightSource=Env.AmbientSource.Color,
                AmbientLightColor=new("ddddeb"),AmbientLightEnergy=cell<640?.54f:.29f}});
            void Light(D origin,float energy,string color){
                var l=new DirectionalLight3D{Position=Pitch*origin,LightEnergy=energy,LightColor=new(color)};
                View.AddChild(l);l.LookAt(D.Zero);
            }
            Light(new(-4,7,4),cell<640?.93f:.74f,"ffefdb");
            Light(new(6,2,3),cell<640?.28f:.16f,"d1ddf3");
            Light(new(3,5,-5),.32f,"fff1e4");
            Picture=new(){DiffuseTexture=View.GetTexture(),TextureFilter=CanvasItem.TextureFilterEnum.Nearest,TextureRepeat=CanvasItem.TextureRepeatEnum.Disabled};
        }
        public void Free(){
            Picture.DiffuseTexture?.Dispose();
            Picture.Dispose();View.QueueFree();
        }
    }
    // Samples from the Blender rest mesh are assigned to the strongest deform bone.
    // Project the actual blended pose, including the tail and moving head, every draw.
    sealed record Patch(int Bone,Transform3D Inverse,D[] Points);
    static Patch[] Support(WildRig rig){
        string path=WildRig.BasePath+WildRig.Key(rig.Kind)+".hull.json";
        using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(path));
        var list=new List<Patch>();
        foreach(var part in doc.RootElement.EnumerateObject()){
            int i=rig.Skeleton.FindBone(part.Name);
            if(i<0)throw new InvalidDataException("缺少骨骼 "+part.Name);
            var pts=part.Value.EnumerateArray().Select(q=>new D(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle())).ToArray();
            list.Add(new(i,rig.Skeleton.GetBoneGlobalRest(i).AffineInverse(),pts));
        }
        return list.ToArray();
    }
    sealed class Slot {
        public readonly Page Page;
        public readonly Rect2 Source;
        public readonly Node3D Holder=new();
        public readonly WildRig Rig;
        // Directional lacquer catches across actual facets, never across the transparent backdrop.
        readonly ShaderMaterial heat;
        const string HaloShader="""
        shader_type spatial;
        render_mode unshaded,blend_add,depth_draw_never,fog_disabled;
        uniform vec3 inner:source_color;
        uniform vec3 edge:source_color;
        uniform float charge;
        uniform float phase;
        uniform float species;
        varying vec3 local;
        void vertex(){local=VERTEX;}
        void fragment(){
            float rim=pow(1.0-abs(dot(normalize(NORMAL),normalize(VIEW))),2.3);
            float band=sin(4.2*local.x+1.7*local.y+2.5*local.z-6.283*phase);
            float grain=0.5+0.5*sin(12.0*local.x+5.8*local.y+2.1*band);
            float up=smoothstep(0.2,1.55,local.y);
            float wave=pow(max(0.0,band),5.0);
            float crown=smoothstep(1.7,2.4,local.y);
            float weight=species<2.0?max(crown,smoothstep(1.35,2.4,local.x)):(species<5.0?up:smoothstep(1.12,2.2,local.y));
            float flash=(0.1+rim*.8+wave*.27)*(.26+.74*weight)+weight*grain*.18;
            ALBEDO=mix(inner,edge,clamp(rim+wave*.46,0.0,1.0));
            ALPHA=charge*flash*(species<2.0?.56:(species<5.0?.69:.39));
        }
        """;
        public void Glow(float intensity,float phase){
            heat.SetShaderParameter("charge",intensity);
            heat.SetShaderParameter("phase",phase);
        }
        public readonly Patch[] Surface;
        public readonly V[] Coil;
        public readonly int[] Tail;
        public readonly int[] Paws;
        public readonly (int Bone,D Point)[] Soles;
        public readonly Rect2[] Parts;
        public V Foot;
        public float Scale;
        public WildBeast? Subject;
        public bool Taken;
        public int Action=-1;
        public float Heading;
        public double Start,Seen=-100;
        public int Frame=-1;
        public Slot(int kind,Page page,int at,Slot? original){
            Page=page;
            Source=new(new V(at%page.Grid,at/page.Grid)*page.Cell,V.One*page.Cell);
            Page.View.AddChild(Holder);
            Rig=new(Holder,kind,original?.Rig);
            heat=new(){Shader=original?.heat.Shader??new Shader{Code=HaloShader}};
            heat.SetShaderParameter("inner",new Color(kind==1?"ff4110":kind==4?"d48a39":"ab1447"));
            heat.SetShaderParameter("edge",new Color(kind==1?"ffcb75":kind==4?"fff1ac":"ffae9b"));
            heat.SetShaderParameter("species",(float)kind);
            foreach(var mesh in Rig.Model.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())mesh.MaterialOverlay=heat;
            Surface=original?.Surface??Support(Rig);
            Parts=new Rect2[Surface.Length];
            Tail=kind==6?Enumerable.Range(0,20).Select(i=>Rig.Skeleton.FindBone($"coil_{i:00}")).ToArray():[];
            Coil=new V[Tail.Length];
            Paws=Surface.Select(part=>part.Bone).Where(i=>Rig.Skeleton.GetBoneName(i).ToString().EndsWith("_paw",StringComparison.Ordinal)).ToArray();
            Soles=original?.Soles??(World.TravelCycle(kind)>0?Surface
                .Where(p=>{
                    var name=Rig.Skeleton.GetBoneName(p.Bone).ToString();
                    return name.Contains("Foot.",StringComparison.Ordinal)||kind==14&&name.StartsWith("hand.",StringComparison.Ordinal);
                })
                .Select(p=>{
                    float floor=p.Points.Min(pt=>pt.Y);
                    D sum=D.Zero;
                    int count=0;
                    foreach(var pt in p.Points){
                        if(pt.Y>floor+.04f)continue;
                        sum+=pt;
                        count++;
                    }
                    return (p.Bone,p.Inverse*(sum/count));
                }).ToArray():[]);
        }
        public Rect2 Project(){
            var basis=Pitch*Rig.Model.Basis;
            V lo=V.One*1000,hi=-lo;
            int index=0;
            foreach(var p in Surface){
                V a=V.One*1000,b=-a;
                var pose=Rig.Skeleton.GetBoneGlobalPose(p.Bone)*p.Inverse;
                var transform=new Transform3D(basis*pose.Basis,basis*pose.Origin);
                foreach(var v in p.Points){
                    var q=transform*v;
                    V pixel=new(q.X,-q.Y);
                    a=a.Min(pixel);b=b.Max(pixel);
                }
                lo=lo.Min(a);hi=hi.Max(b);Parts[index++]=new Rect2(a,b-a);
            }
            for(int i=0;i<Tail.Length;i++){
                var pt=Rig.Model.Basis*Rig.Skeleton.GetBoneGlobalPose(Tail[i]).Origin;
                Coil[i]=new V(pt.X,pt.Z*.5f);
            }
            var box=new Rect2(lo,hi-lo);
            if(!box.HasArea()||!box.IsFinite())throw new InvalidDataException("兽形越界");
            return box;
        }
        public (Rect2 Source,Rect2 Destination) Raster(Rect2 box,V foot,float scale,float zoom){
            float fit=(Page.Cell-2*Padding)/Math.Max(box.Size.X,box.Size.Y);
            float density=Math.Min(fit,scale*PixelArt.MapTexelsPerUnit/Math.Max(zoom,1f));
            // Keep the sampling grid anchored to the model origin while its pose moves.
            // Compensate for the rounded viewport origin in the canvas copy.
            var pixel=Source.GetCenter()-box.GetCenter()*density;
            pixel=pixel.Round();
            var offset=pixel-V.One*Page.Span*.5f;
            Holder.Transform=new(Pitch.Scaled(D.One*density),new(offset.X,-offset.Y,0));
            Page.View.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
            var lo=(pixel+box.Position*density-V.One*Padding).Floor().Max(Source.Position);
            var hi=(pixel+box.End*density+V.One*Padding).Ceil().Min(Source.End);
            float screen=scale/density;
            return (new(lo,hi-lo),new(foot+(lo-pixel)*screen,(hi-lo)*screen));
        }
    }
    readonly List<Slot> slots=[];
    readonly List<Page> pages=[],patrolPages=[];
    Page? primer;
    int expectedBosses,expectedPatrols;
    int frame;
    internal void Prime(){
        // Use the real skinned draw path once before a sudden close-up can
        // first initialize the viewport, skeleton and animation bindings.
        primer=new Page(owner,320,1);
        var slot=new Slot(13,primer,0,null);
        slot.Rig.Pose(0,0,0);
        slot.Glow(.05f,0);
        slot.Raster(slot.Project(),V.Zero,slot.Rig.Units,1);
    }
    internal void ExpectVisible(int patrols,int bosses){
        expectedPatrols=patrols;expectedBosses=bosses;
    }
    internal void PrepareKind(int kind,int expected){
        if(slots.Any(slot=>slot.Rig.Kind==kind))return;
        var slot=CreateSlot(kind,expected,null);
        slot.Taken=true;
        slot.Rig.Pose(0,0,0);
        slot.Glow(.05f,0);
        slot.Raster(slot.Project(),V.Zero,slot.Rig.Units,1);
    }
    public int Active=>slots.Count(s=>s.Taken);
    public int ClipCount=>slots.Where(s=>s.Rig.Kind<8).DistinctBy(s=>s.Rig.Kind).Sum(s=>s.Rig.ClipCount);
    public bool NearBody(WildBeast beast,V at){
        foreach(var slot in slots)if(slot.Taken&&slot.Subject==beast){
            var local=(at-slot.Foot)/slot.Scale;
            foreach(var part in slot.Parts)if(part.Grow(.17f+6/slot.Scale).HasPoint(local))return true;
        }
        return false;
    }
    // Diagnostics sample the deformed 3D surface in the same unprojected map
    // space as the movement solver. Orthographic screen overlap is not collision.
    public IEnumerable<V> GroundSamples(WildBeast b,float zoom){
        var slot=slots.Single(s=>s.Subject==b&&s.Taken);
        foreach(var part in slot.Surface){
            var transform=slot.Rig.Skeleton.GetBoneGlobalPose(part.Bone)*part.Inverse;
            foreach(var point in part.Points){
                var p=slot.Rig.Model.Basis*(transform*point);
                yield return new V(p.X,p.Z*.5f)*(slot.Scale/zoom);
            }
        }
    }
    public V Joint(WildBeast b,string bone,V fallback,float extension=0){
        foreach(var s in slots)if(s.Taken&&s.Subject==b){
            var rig=s.Rig;int i=rig.Skeleton.FindBone(bone);
            if(i<0)return fallback;
            var local=rig.Skeleton.GetBoneGlobalPose(i)*new D(0,extension,0);
            var p=Pitch*(rig.Model.Basis*local);
            return s.Foot+new V(p.X,-p.Y)*s.Scale;
        }
        return fallback;
    }
    public V Muzzle(WildBeast b,V fallback){
        foreach(var slot in slots)if(slot.Taken&&slot.Subject==b){
            var skeleton=slot.Rig.Skeleton;
            // Use the rest-space extension to the leading end of the jaw.
            var jaw=skeleton.GetBoneGlobalPose(skeleton.FindBone("jaw"));
            var p=Pitch*(slot.Rig.Model.Basis*(jaw*new D(0,b.Kind==4?.58f:.88f,0)));
            return slot.Foot+new V(p.X,-p.Y)*slot.Scale;
        }
        return fallback;
    }
    public int ActionOf(WildBeast b)=>slots.Find(s=>s.Subject==b&&s.Taken)?.Action??-1;
    public void Begin(){
        ++frame;
        if(frame>2&&primer!=null){primer.Free();primer=null;}
        expectedPatrols=expectedBosses=0;
        foreach(var s in slots)if(s.Taken){s.Holder.Visible=false;s.Taken=false;}
    }
    public void ReleasePages(){
        primer?.Free();primer=null;
        foreach(var page in pages.Concat(patrolPages))page.Free();
        pages.Clear();patrolPages.Clear();slots.Clear();
    }
    Slot CreateSlot(int kind,int expected,Slot? original){
        bool small=kind>=8;
        var pool=small?patrolPages:pages;
        if(pool.Count==0||pool[^1].Filled==pool[^1].Grid*pool[^1].Grid){
            int grid=expected switch{1=>1,2 or 3 or 4=>2,_=>MaxGrid};
            pool.Add(new(owner,small?320:640,grid));
        }
        var page=pool[^1];
        var slot=new Slot(kind,page,page.Filled++,original);
        slots.Add(slot);
        return slot;
    }
    Slot Take(int kind,WildBeast? b){
        Slot? found=null,spare=null,original=null;
        foreach(var slot in slots)if(slot.Rig.Kind==kind){
            original??=slot;
            if(slot.Taken)continue;
            if(slot.Subject==b){found=slot;break;}
            if(spare==null||spare.Frame>slot.Frame)spare=slot;
        }
        found??=spare;
        found??=CreateSlot(kind,kind>=8?expectedPatrols:expectedBosses,original);
        if(found.Subject!=b||found.Frame!=frame-1){
            found.Action=-1;found.Seen=-100;
            found.Rig.ResetBlend();found.Subject=b;
        }
        found.Taken=true;found.Holder.Visible=true;found.Frame=frame;
        return found;
    }
    Rect2 Draw(Slot s,Rect2 box,V foot,float size,float alpha,float zoom){
        // The shadows and the rig must go to the same active draw callback.
        var canvas=owner.DrawingCanvas;
        float scale=size*s.Rig.Units;
        s.Scale=scale;s.Foot=foot;
        var raster=s.Raster(box,foot,scale,zoom);
        if(s.Coil.Length!=0){
            // A continuous, tapering shadow. Clip each strip to the previous
            // normal instead of stacking opaque discs at the vertebrae.
            void Shade(V a,V b,V c){
                // In a vertical coil consecutive vertebrae may project onto
                // one another. Elide subpixel triangles before tessellation.
                if(Math.Abs((b-a).Cross(c-a))>1)
                    canvas.DrawColoredPolygon([a,b,c],new Color(.05f,.095f,.09f,.28f*alpha));
            }
            V prevA=default,prevB=default;
            for(int i=0;i<s.Coil.Length;i++){
                var tangent=(s.Coil[Math.Min(i+1,s.Coil.Length-1)]-s.Coil[Math.Max(i-1,0)])*new V(1,2);
                var width=.42f*Math.Clamp((s.Coil.Length-i)/5f,.13f,1);
                var half=tangent.Orthogonal().Normalized()*new V(1,.5f)*width*scale;
                var pos=foot+s.Coil[i]*scale;
                if(i>0){
                    Shade(prevA,prevB,pos+half);
                    Shade(prevB,pos-half,pos+half);
                }
                prevA=pos+half;prevB=pos-half;
            }
        }else{
            canvas.DrawSetTransform(foot,0,new V(1,.5f));
            for(int i=0;i<4;i++)canvas.DrawCircle(V.Zero,(23-3*i)*size,new Color(.06f,.10f,.12f,.093f*alpha),true,-1,true);
            foreach(int i in s.Paws){
                var contact=s.Rig.Model.Basis*s.Rig.Skeleton.GetBoneGlobalPose(i).Origin;
                var pixel=new V(contact.X,contact.Z)*scale;
                float weight=Math.Clamp(.39f-contact.Y*.5f,.04f,.31f)*alpha;
                canvas.DrawCircle(pixel,.33f*scale,new Color(.04f,.06f,.06f,weight),true,-1,true);
                canvas.DrawCircle(pixel,.47f*scale,new Color(.05f,.08f,.09f,weight*.42f),true,-1,true);
            }
            canvas.DrawSetTransformMatrix(Transform2D.Identity);
            if(s.Subject!=null)foreach(var (bone,sole) in s.Soles){
                var contact=s.Rig.Model.Basis*(s.Rig.Skeleton.GetBoneGlobalPose(bone)*sole);
                float weight=.37f*alpha*(1-Mathf.SmoothStep(.02f,.17f,contact.Y));
                if(weight<=.005f)continue;
                canvas.DrawSetTransform(foot+new V(contact.X,contact.Z*.5f)*scale,0,new V(1,.5f));
                canvas.DrawCircle(V.Zero,.22f*scale,new Color(.03f,.058f,.05f,weight),true,-1,true);
            }
            canvas.DrawSetTransformMatrix(Transform2D.Identity);
        }
        canvas.DrawTextureRectRegion(s.Page.Picture,raster.Destination,raster.Source,new Color(1,1,1,alpha));
        return new(foot+box.Position*scale,box.Size*scale);
    }
    public void Portrait(int kind,Rect2 space,float maxSize){
        var s=Take(kind,null);
        s.Glow(0,0);s.Rig.Pose(0,.21,2.53f);
        var box=s.Project();
        float size=Math.Min(maxSize,Math.Min(space.Size.X/box.Size.X,space.Size.Y/box.Size.Y)/s.Rig.Units);
        Draw(s,box,space.GetCenter()-box.GetCenter()*size*s.Rig.Units,size,1,1);
    }
    Rect2 PatrolPose(Slot s,WildBeast b,PatrolMember member,V foot,float size,float zoom,double tick,bool moving){
        var form=World.Scouts[b.Kind-8];
        int action;double phase;
        double contact=member.Heavy?(double)form.Peak/form.Last:(double)form.Tap/form.End;
        float charge=0;
        if(b.Dead>=0){action=4;phase=(tick-b.Dead)/11;}
        else if(b.Strike>0||member.Impact+4>tick){
            action=member.Heavy?6:b.Kind==12&&member.Swings%4==3?9:2;
            if(b.Strike>0){
                double rise=Math.Clamp((tick-b.Charge)/(b.Strike-b.Charge),0,1);
                phase=contact*rise;
                charge=(float)rise*(member.Heavy?.58f:.21f);
            }else{
                phase=contact+(1-contact)*(tick-member.Impact)/4;
                charge=(float)Math.Max(0,(1-(tick-member.Impact)/4)*.38);
            }
        }else if(moving&&tick<member.Dash+3){
            action=7;phase=Math.Clamp((tick-member.Dash)/3,0,.9999);
            charge=.19f;
            foot.Y-=size*(float)(Math.Sin(Math.PI*phase)*(b.Kind switch{10=>13,17=>9,9=>0,11=>3,_=>6}));
        }else if(b.Hit+3>tick){action=3;phase=(tick-b.Hit)/3;}
        else if(moving){
            action=b.Target>0&&!b.GroundWalk&&b.Kind is not (9 or 11 or 13)?WildRig.Chase:WildRig.Patrol;
            phase=b.GroundWalk?World.TravelPhase(b,owner.WildRegion(b.Map),tick):(tick+3*b.Id)/(10*s.Rig.Duration(action));
        }
        else{action=b.Target==0?0:5;phase=action==5?Math.Min(1,(tick-b.Stepped)/9):(tick+b.Id*3)/(10*s.Rig.Duration(0));}
        if(s.Action!=action){s.Action=action;s.Start=action switch{2 or 6 or 9=>b.Charge,7=>member.Dash,4=>b.Dead,3=>b.Hit,_=>tick};}
        s.Glow(charge,(float)phase);
        s.Rig.Transition(action,phase,s.Heading,Math.Max(0,(tick-s.Start)/10));
        return Draw(s,s.Project(),foot,size,b.Dead>=0?Math.Clamp((float)(14+b.Dead-tick)/5,0,1):1,zoom);
    }
    public Rect2 Beast(WildBeast b,V foot,float size,float zoom,double tick,float bearing){
        var s=Take(b.Kind,b);
        double elapsed=tick-s.Seen;
        if(elapsed<0||elapsed>20){s.Action=-1;s.Rig.ResetBlend();}
        if(s.Action<0)s.Heading=bearing;
        else if(b.Dead<0){
            // During uncoiling the short coil rotates first, the extended tail then follows its corridor.
            bool extended=World.Sliding(b,tick)&&b.Strike==0;
            double turnRate=extended?1.47:b.Strike>0?.78:.53;
            float step=(float)(elapsed*(extended?1.21:.76));
            float yaw=Mathf.AngleDifference(s.Heading,bearing);
            s.Heading+=Math.Clamp(yaw*(1-Mathf.Exp(-(float)(elapsed*turnRate))),-step,step);
        }
        s.Seen=tick;
        bool moving=b.From!=b.Cell&&tick<b.Stepped+World.StrideTicks(b);
        bool open=s.Action is 1 or 7 or 8||b.Kind==6&&s.Action==9;
        if(b.Scout is {} member)return PatrolPose(s,b,member,foot,size,zoom,tick,moving);
        int attack=World.BossArt(b).Clip;
        int action=0;double phase=-1;
        if(b.Dead>=0){action=4;phase=(tick-b.Dead)/11;}
        else if(b.Strike>0){
            action=attack;double wind=(tick-b.Charge)/(b.Strike-b.Charge);
            int wave=b.Cast!.Wave;
            double a=wave==0?0:World.ContactPhase(World.BossArt(b),wave-1);
            phase=a+(World.ContactPhase(World.BossArt(b),wave)-a)*Math.Clamp(wind,0,1);
        }else if(b.Cast is {} cast&&cast.Impact+5>tick){action=attack;
            double contact=World.ContactPhase(World.BossArt(b),cast.Wave);
            phase=contact+(1-contact)*(tick-cast.Impact)/5;}
        else if(b.Hit+4>tick){action=3;phase=(tick-b.Hit)/4;}
        else if(moving){
            if(b.Kind==6&&(!open||(s.Action==9&&tick<s.Start+3))&&tick<b.Stepped+3)action=9;
            else if(b.Target!=0&&b.Aim<0&&b.Cell!=b.From&&b.Stepped+3>tick&&b.Kind!=6&&b.Hp<.5)action=7;
            else action=WildRig.Locomotion(b.Target!=0);
        }else if(b.Kind==6&&World.Sliding(b,tick))action=10;
        else if(b.Target!=0)action=5;
        else if((tick+17*b.Id)%133<22)action=5;
        if(s.Action!=action){
            // A slow frame or a fast-forward can skip the beginning of the new clip.
            // Never freeze at a stale blended pose when the simulation is paused mid-step.
            double origin=action==attack?b.Charge:action switch{
                2 or 6=>b.Charge,3=>b.Hit,4=>b.Dead,
                1 or 8 when s.Action==9=>b.Stepped+3,
                1 or 8 when s.Action is 1 or 7 or 8=>tick,
                1 or 7 or 8 or 9=>b.Stepped,
                10=>b.Stepped+World.StrideTicks(b),
                _=>tick
            };
            s.Action=action;s.Start=Math.Min(origin,tick);
        }
        double age=(tick-s.Start)/10;
        if(phase<0)phase=action switch{
            9=>age/.3,10=>age/.4,5=>b.Target!=0?age/s.Rig.Duration(5):((tick+17*b.Id)%133)/22,
            0=>(tick+3*b.Id)/(10*s.Rig.Duration(0)),_=>age/s.Rig.Duration(action)
        };
        float heat=0;
        if(b.Dead<0&&b.Cast is {} active){
            if(b.Strike>0)heat=.8f*Mathf.SmoothStep(.04f,.94f,(float)((tick-b.Charge)/(b.Strike-b.Charge)));
            if(tick-active.Impact<5)heat=Math.Max(heat,1-Mathf.SmoothStep(0,5,(float)(tick-active.Impact)));
        }
        s.Glow(heat,(float)phase);
        s.Rig.Transition(action,phase,s.Heading,age);
        var bounds=s.Project();
        return Draw(s,bounds,foot,size,b.Dead>=0?Math.Clamp((float)(14+b.Dead-tick)/5,0,1):1,zoom);
    }
}
