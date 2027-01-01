using Godot;
using System.Runtime.InteropServices;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

// Scenery shader. People arrive as transparent 3D viewport regions in depth order.
internal sealed class MapWardrobe
{
    public ShaderMaterial Material { get; }
    const string Code = """
        shader_type canvas_item;
        uniform sampler2D tour_craft : filter_linear_mipmap, repeat_disable;
        uniform sampler2D greenery : filter_linear, repeat_disable;
        uniform sampler2D alpine : filter_linear_mipmap, repeat_disable;
        uniform sampler2D figure_mask : filter_nearest, repeat_disable;
        uniform vec2 view_origin;
        uniform vec2 view_size=vec2(1440.,900.);
        // FIGURE_QUERY
        // STREAM_FUNCTIONS
        varying flat float garment;
        varying flat float tone;
        varying flat float canopy;
        varying flat float contact_shade;
        varying vec3 tree_uv;
        varying vec2 figure_uv;
        varying vec2 stream_uv;
        varying vec2 reflected_at;
        varying vec4 ink;
        uniform vec2 cliff_origin;
        uniform float stride_clock;
        void vertex() {
            canopy=0.;
            contact_shade=0.;
            figure_range=ivec2(0);
            tree_uv=vec3(0.);
            figure_uv=(VERTEX-view_origin)/view_size;
            if(UV.y<=-4.){
                int start=figure_index(COLOR.rgb);
                vec4 header=figure_entry(start);
                vec4 coord=figure_entry(start+1);
                figure_range=ivec2(start+2,start+2+int(header.x));
                COLOR.rgb=vec3(coord.xy+VERTEX*coord.zw,header.z);
                bool tree=UV.y>=-5.;
                UV.y=(tree?-4.:-9.)-UV.y;
                canopy=tree?2.:1.;
                if(tree&&UV.x>-28.){
                    vec3 tint=COLOR.b<.83?vec3(.73,.76,.81):vec3(1.);
                    tree_uv=vec3(COLOR.rg,header.y);
                    COLOR.rgb=tint;
                }
            }
            // Walking quads in the extra UV band carry the velocity of a
            // committed segment in canvas pixels. Never predict past its end.
            // In multi-tick batches RGB indexes the latest immutable
            // position buffer. Keep the original UV bands for short jobs.
            if(UV.y>=9.5 && UV.x>=0. && UV.x<=1.){
                int slot=figure_index(COLOR.rgb);
                contact_shade=UV.y>=13.5?2.:(UV.y>=11.5?1.:0.);
                UV.y-=10.+contact_shade*2.;
                VERTEX+=motion_offset(slot);
                if(contact_shade==0.)COLOR=vec4(1.);
            }else if(UV.y>=5.5 && UV.x>=0. && UV.x<=1.){
                contact_shade=UV.y>=7.5?2.:1.;
                UV.y-=contact_shade>1.?8.:6.;
                VERTEX+=stride_clock*(round(COLOR.rg*255.)-vec2(128.))*.25;
            }else if(UV.y>=3.5 && UV.x>=0. && UV.x<=1.){
                UV.y-=4.;
                VERTEX+=stride_clock*(round(COLOR.rg*255.)-vec2(128.))*.25;
                COLOR=vec4(1.);
            }
            garment=-1.;
            tone=0.;
            stream_uv=vec2(0.);
            reflected_at=vec2(0.);
            if(contact_shade>1.)reflected_at=(VERTEX-vec2(720.,450.))/scale+eye;
            ink=COLOR;
            if(UV.x>=2.){
                garment=-4.;
                tone=floor(UV.x*.5)-1.;
                UV.x-=2.*(tone+1.);
            } else if(UV.x<=-32.){
                // The device atlas is a transparent, premultiplied viewport.
                garment=-17.;
                UV.x=-32.-UV.x;
            } else if(UV.x<=-28.){
                garment=-16.;
                tone=UV.x<=-30.?1.:0.;
                UV.x=-28.-tone*2.-UV.x;
            } else if(UV.x<=-26.){
                garment=-15.;
                UV.x=-26.-UV.x;
            } else if(UV.x<=-22.){
                garment=UV.x<=-24.?-14.:-13.;
                UV.x=(garment==-14.?-24.:-22.)-UV.x;
                reflected_at=(VERTEX-vec2(720.,450.))/scale+eye;
            } else if(UV.x<=-20.){
                garment=-12.;
                UV.x=-20.-UV.x;
            } else if(UV.x<=-18.){
                garment=-11.;
                UV.x=-18.-UV.x;
                tone=floor(UV.y*.5);
                UV.y-=tone*2.;
            } else if(UV.x<=-16.){
                garment=-10.;
                UV.x=-16.-UV.x;
            } else if(UV.x<=-14.){
                garment=-9.;
                UV.x=-14.-UV.x;
            } else if(UV.x<=-12.){
                garment=-8.;
                UV.x=-12.-UV.x;
                tone=floor(UV.y*.5);
                UV.y-=tone*2.;
            } else if(UV.x<=-10.){
                garment=-7.;
                UV.x=-10.-UV.x;
                reflected_at=(VERTEX-vec2(720.,450.))/scale+eye;
            } else if(UV.x<=-8.){
                garment=-6.;
                UV.x=-8.-UV.x;
                reflected_at=(VERTEX-vec2(720.,450.))/scale+eye;
            } else if(UV.x<=-6.){
                garment=-5.;
                UV.x=-6.-UV.x;
            } else if(UV.x<=-2.){
                garment=-2.;
                stream_uv=(-UV-vec2(2.))*vec2(156.,204.);
                UV=cliff_origin+stream_uv*2./vec2(textureSize(alpine,0));
            }
        }
        vec4 rock_color(vec2 at){
            vec4 c=texture(alpine,at);
            return vec4(c.rgb/max(.001,c.a),c.a);
        }
        // In the wake, x measures distance astern, y measures lateral drift.
        // Use the same bank contour as the water and the reflected canopy.
        vec4 surge(vec2 uv,vec2 world,float phase){
            vec2 p=(uv-.5)*vec2(2.,1.84)+vec2(.63,0.);
            vec2 dim=field_dim;
            float sea=1.-smoothstep(.32,.53,contour(grid_at(world,dim)+meander(world),dim));
            vec2 scroll=vec2(cos(phase),sin(phase));
            vec2 q=p*vec2(4.5,6.2);
            vec2 fold=flecks(q+scroll*.6).rb;
            vec2 chop=flecks(q*2.5+fold+scroll*1.3).ga;
            vec2 grainy=flecks(q*8.7+2.*chop+scroll*2.).rg;
            float spume=flecks(q*24.+3.*chop+scroll*3.).b;
            float wake=p.x+.15+.072*fold.x+.034*chop.y;
            float trail=smoothstep(-.05,.19,wake)*(1.-smoothstep(.61,1.66,wake+.19*fold.y));
            float side=abs(p.y+.074*fold.y+.036*chop.x+.018*grainy.x);
            float width=.394*sqrt(max(wake,0.))+.114*wake;
            float dist=side-width;
            float edge=1.-smoothstep(.015,.19,dist);
            float lace=chop.x*.28+grainy.y*.48+spume*.42;
            float arc=dist+.028*sin(phase*2.-p.x*19.+p.y*8.)+.042*chop.y;
            float face=1.-smoothstep(.014,.22,abs(arc+.054));
            float crest=1.-smoothstep(.008,.103,abs(arc-.011));
            float bow=length(p*vec2(.95,1.2)+vec2(-.07,0.))+.047*chop.x;
            float lip=(1.-smoothstep(.004,.077,abs(bow-.235)))*(1.-smoothstep(.05,.25,p.x));
            float lines=cos(64.*(dist+.06*p.x)+6.*fold.g+phase*3.);
            float ripple=smoothstep(.15,.98,lines+lace)*face;
            float foam=smoothstep(.41,.97,max(crest,lip)+lace*1.6+chop.y*.5);
            float white=max(lip,max(foam,crest*.56+ripple*.42));
            float current=1.-smoothstep(.015,.235,side+.035*chop.x);
            float swell=dist+.23+.023*sin(phase*3.-wake*27.)+.04*fold.y;
            float breaking=(1.-smoothstep(.002,.065,abs(swell)))*smoothstep(.17,.49,wake);
            float curls=sin(31.*swell+phase*3.+2.*fold.y);
            float froth=smoothstep(.36,.87,breaking+lace+curls*.23);
            white=max(white,.69*froth*clamp(.58+1.27*lace+grainy.y*.52,0.,1.));
            float eddy=current*(.61+.33*sin(41.*(side-wake*.06)+phase*2.+fold.x*3.)+lace);
            vec3 color=mix(vec3(.018,.239,.32),vec3(.02,.688,.73),clamp(face+eddy+.15*ripple,0.,1.));
            color=mix(color,vec3(.47,.95,.915),clamp(.44*ripple+.72*crest+.54*eddy,0.,1.));
            color=mix(color,vec3(.93,1.,.99),clamp(white+.4*lip,0.,1.));
            float opacity=max(lip,trail*edge*clamp(.24+.71*face+.76*white+eddy+lace+.22*breaking,0.,1.));
            return vec4(color,sea*opacity*(1.-smoothstep(.78,.914,side)));
        }
        // Irregular pieces of soil separated by narrow incandescent gaps.
        // Keep the breaks stationary while the light and dust travel outward.
        vec4 fissure(vec2 uv,float t){
            vec2 p=(uv-.5)*2.;
            vec2 warp=flecks(p*6.7).gb;
            vec2 chip=flecks(p*21.+warp).ra;
            float grit=flecks(p*73.+chip*2.).b;
            float r=length(p);
            float reach=.62+.42*smoothstep(0.,.14,t);
            float margin=reach-.18*warp.x-.095*chip.y-.055*grit;
            float visible=(1.-smoothstep(margin*.47,margin,r))*(1.-smoothstep(.86,.996,r));
            vec2 q=(p+.085*warp+.043*chip+.011*grit)*(6.7-3.01*r);
            vec2 cell=floor(q);
            vec2 local=q-cell;
            vec2 f=vec2(10.);
            vec2 n=vec2(0.);
            float rock=0.;
            for(int x=-1;x<=1;x++){
                for(int y=-1;y<=1;y++){
                    vec2 k=vec2(float(x),float(y));
                    vec3 hash=textureLod(grain,(cell+k+vec2(98.5,141.5))/256.,0.).rgb;
                    vec2 d=k+.12+.76*hash.xy-local;
                    float dd=dot(d,d);
                    if(dd<f.x){f.y=f.x;f.x=dd;rock=hash.b;n=d;}
                    else f.y=min(dd,f.y);
                }
            }
            float gap=(sqrt(f.y)-sqrt(f.x))*.5;
            float scale_edge=max(.004,.011+.094*pow(max(.0,1.-r),2.)+.024*chip.y+.016*grit);
            float aa=clamp(.5*fwidth(gap),.006,.065);
            float hole=1.-smoothstep(scale_edge-aa,scale_edge+aa,gap);
            float bevel=1.-smoothstep(scale_edge,scale_edge+.048,gap);
            float heat=1.-smoothstep(.0,.58,t);
            float flame=1.-smoothstep(.0,.84,gap/scale_edge);
            vec3 coal=vec3(.086,.053,.04);
            vec3 stone=mix(vec3(.19,.123,.081),vec3(.53,.414,.275),rock*.86+.29*grit+.21*warp.y);
            float sun=clamp(dot(n,vec2(.76,1.2))+.27,.0,1.);
            stone=mix(stone,mix(coal,vec3(.88,.71,.44),sun),bevel);
            float plume=clamp(.52+.82*flame+.59*warp.y+.24*grit-.97*r,.0,1.);
            vec3 lava=mix(coal,vec3(.98,.39,.022),smoothstep(.0,.61,plume)*heat);
            lava=mix(lava,vec3(1.,.942,.51),smoothstep(.52,.99,plume)*heat);
            vec3 lit=mix(stone,lava,hole);
            lit+=heat*vec3(.26,.137,.017)*exp(-gap*11.);
            float dust=(1.-smoothstep(.12,.68,r+.14*warp.y+.082*chip.y))*mix(.68,1.,rock);
            float a=visible*clamp(dust+bevel*.73+hole+.26*(1.-r),.0,1.);
            return vec4(lit,a*(1.-smoothstep(.38,1.,t)));
        }
        void fragment(){
            if(contact_shade>0.){
                if(contact_shade>1.){
                    vec2 dim=field_dim;
                    if(!dry_tile(grid_at(reflected_at,dim),dim))discard;
                }
                COLOR=vec4(vec3(16.,31.,53.)/255.,texture(TEXTURE,UV).a*ink.a);
            }
            else if(garment==-16.){
                vec4 c=texture(TEXTURE,UV);
                if(tone>.5){
                    c=texture(greenery,UV);
                    c.rgb/=max(.001,c.a);
                }
                float d=length(ink.rg-.5)/.052;
                float veil=(1.-smoothstep(.76,1.18,d));
                if(ink.b>.1) veil*=smoothstep(.31,.63,d);
                COLOR=vec4(c.rgb,c.a*ink.a*(1.-veil*.86));
            }
            else if(garment==-15.){
                vec2 u=dFdx(UV)*.29, v=dFdy(UV)*.29;
                // Red carries the number of quarter units across the page.
                // The grid divides each cell, so the taps stay inside its depth pass.
                vec2 grid=round(ink.r*255.)*vec2(40.,32.);
                vec2 p=UV;
                vec2 span=fwidth(UV)*grid;
                if(max(span.x,span.y)<1.){
                    p=(floor(UV*grid)+.5)/grid;
                    u=vec2(.24/grid.x,0.);
                    v=vec2(0.,.24/grid.y);
                }
                vec4 c=texture(TEXTURE,p-u-v)+texture(TEXTURE,p+u-v)
                    +texture(TEXTURE,p-u+v)+texture(TEXTURE,p+u+v);
                COLOR=vec4(c.rgb/max(.001,c.a),c.a*.25);
            }
            else if(garment==-14.)COLOR=fissure(UV,ink.r);
            else if(garment==-13.)COLOR=surge(UV,reflected_at,ink.r*6.283185);
            else if(garment==-12.){
                // Four samples along the banks of the marsh.
                vec2 u=dFdx(UV)*.32, v=dFdy(UV)*.32;
                vec4 a=texture(TEXTURE,UV-u-v), b=texture(TEXTURE,UV+u-v);
                vec4 c=texture(TEXTURE,UV+u+v), d=texture(TEXTURE,UV-u+v);
                float sum=a.a+b.a+c.a+d.a;
                vec3 lit=(a.rgb*a.a+b.rgb*b.a+c.rgb*c.a+d.rgb*d.a)/max(.001,sum);
                COLOR=vec4(lit,sum*.25)*ink;
            }
            else if(garment==-17.||(garment==-11.&&tone>.5)){
                // Device icons and 4x gate plates both use premultiplied alpha.
                vec4 c=texture(TEXTURE,UV);
                COLOR=vec4(c.rgb/max(.001,c.a),c.a)*ink;
            }
            else if(garment==-10.){
                // A dedicated quad between the world and HUD. Mist shares the
                // world's projection, so a pan never drags it with the window.
                vec2 p=UV-.5;
                vec2 pos=eye+(p*view_size)/scale;
                vec2 wind=vec2(water_time*2.9,water_time*.34);
                vec2 band=pos*vec2(.74,2.45)-wind;
                float cloud=wild_cloud(band);
                float curls=flecks(band*.057+cloud*.65).r;
                float veil=smoothstep(.02,.63,cloud+.19*curls);
                float rim=smoothstep(.09,.49,dot(p,p));
                float fog=(.024+veil*.25)*smoothstep(.08,.63,scale);
                float shadow=.34*rim;
                float a=fog+shadow*(1.-fog);
                COLOR=vec4(mix(vec3(.034,.055,.086),vec3(.58,.67,.71),fog/max(.001,a)),a);
            }
            else if(garment==-9.){
                // Premultiplied atlas. Keep the filter within each cell's gutter.
                vec2 size=vec2(textureSize(tour_craft,0));
                vec2 span=fwidth(UV)*size;
                float lod=clamp(log2(max(max(span.x,span.y),1.)),0.,3.);
                float map_mip=round(ink.r*255.);
                vec2 p=UV;
                if(lod<=map_mip){
                    vec2 grid=size/exp2(map_mip);
                    p=(floor(p*grid)+.5)/grid;
                    lod=map_mip;
                }
                vec4 c=textureLod(tour_craft,p,lod);
                COLOR=vec4(c.rgb/max(c.a,.003),c.a*ink.a);
            }
            else if(garment==-8.){
                vec4 c=rock_color(UV);
                if(tone>0.)c=scenery_color(TEXTURE,c,int(tone)-1);
                COLOR=c*ink;
            }
            else if(garment==-7.){
                vec2 dim=field_dim;
                float ground=smoothstep(.39,.62,field_at(grid_at(reflected_at,dim)).r);
                vec2 d=vec2(2.,3.)/vec2(textureSize(greenery,0));
                float cover=texture(greenery,UV).a*.5+.25*(texture(greenery,UV+d).a+texture(greenery,UV-d).a);
                COLOR=vec4(.054,.142,.137,ink.a*cover*ground);
            }
            else if(garment==-6.){
                vec2 dim=field_dim;
                vec2 grid=grid_at(reflected_at,dim);
                vec2 pos=grid+meander(reflected_at);
                float wet=dry_tile(grid,dim)?0.:1.-smoothstep(.31,.47,contour(pos,dim));
                float ripple=water_displacement(reflected_at);
                float shift=ripple*(3.+14.*ink.g)*smoothstep(.0,.19,min(ink.r,1.-ink.r));
                vec4 branch=texture(greenery,UV+vec2(shift,0.)/vec2(textureSize(greenery,0)));
                vec3 c=branch.rgb/max(.001,branch.a);
                vec3 water=mix(vec3(.034,.199,.216),c*vec3(.52,.71,.65),.42);
                COLOR=vec4(water,wet*branch.a*ink.a*(1.-smoothstep(.34,1.05,ink.g)*.92)*clamp(.87-1.47*ripple,.03,1.));
            }
            else if(garment==-5.){
                vec4 c=texture(greenery,UV);
                COLOR=vec4(c.rgb/max(.001,c.a),c.a)*ink;
            }
            else if(garment==-4.)COLOR=scenery_color(TEXTURE,texture(TEXTURE,UV),int(tone))*ink;
            else if(garment==-2.){
                vec4 cliff=rock_color(UV);
                // A damp edge and narrow wash follow the silhouette where
                // the side rocks enter the pool, clear of the falling ribbon.
                float shore=smoothstep(135.,151.,stream_uv.y)*smoothstep(15.,25.,abs(stream_uv.x-94.));
                vec2 dy=vec2(0.,1.)/vec2(textureSize(alpine,0));
                float above=texture(alpine,UV-dy*3.).a;
                float below=texture(alpine,UV+dy*9.).a;
                cliff.rgb=mix(cliff.rgb,vec3(.075,.245,.236),shore*(1.-below)*.51);
                vec4 fall=flowing(stream_uv,cliff);
                float wash=shore*above*(1.-fall.a)*(.38+.17*sin(stream_uv.x*.37+stream_clock*2.));
                fall.rgb=mix(fall.rgb,vec3(.71,.91,.82),wash);
                fall.a+=wash;
                COLOR=fall*ink;
            }
            if(great_wild&&(garment==-16.||garment==-11.||garment==-8.||garment==-5.||garment==-2.||garment==-6.)){
                COLOR.rgb=under_cloud(COLOR.rgb);
            }
            if(canopy>0.){
                // Compute the ordinary union and focus independently so a
                // different prop's submission cannot change the blend order.
                float remain=1.;
                float attention=0.;
                vec2 point=figure_uv*view_size+view_origin;
                for(int i=figure_range.x;i<figure_range.y;i++){
                    vec4 actor=figure_entry(i);
                    float d2=figure_distance(actor,point,stride_clock);
                    if(d2>=1.)continue;
                    float w=1.-smoothstep(.5,1.,sqrt(d2));
                    if(actor.z<0.)attention=max(attention,w);
                    else remain*=1.-w;
                }
                float weight=1.-remain*(1.-attention);
                float focus=attention/max(.00001,weight);
                float reveal=weight*mix(.40,.75,focus);
                if(canopy==2.){
                    // Feather the foliage into a gentle crown-wide wash.
                    // The narrow stem stays substantially more solid.
                    float trunk=smoothstep(.52,.73,tree_uv.y)*(1.-smoothstep(.025,.085,abs(tree_uv.x-.5)));
                    float leaves=1.-smoothstep(.54,.78,tree_uv.y);
                    reveal=mix(tree_uv.z*leaves,mix(.40,.75,focus),mix(weight,sqrt(weight),.6))*(1.-.48*trunk);
                }
                if(reveal>0.){
                    // Share the reveal across all overlapping opaque layers.
                    float decay=max(.004,1.-texture(figure_mask,figure_uv).r);
                    if(decay>=.74)COLOR.a*=1.-reveal;
                    else{
                        float layers=round(log(decay)/log(.75)*16.)/16.;
                        COLOR.a=min(COLOR.a,1.-pow(reveal,COLOR.a/layers));
                    }
                }
            }
        }
        """;
    public MapWardrobe(PixelArt art,string banks,ImageTexture grain){
        var stream=Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"Stream.gdshaderinc");
        if(stream.Length==0)throw new InvalidDataException("缺少溪涧着色器");
        var dye=Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"Yun.gdshaderinc");
        if(dye.Length==0)throw new InvalidDataException("缺少场景配色着色器");
        Material=new ShaderMaterial{Shader=new Shader{Code=Code.Replace("// FIGURE_QUERY",FigureMask.Query).Replace("// STREAM_FUNCTIONS",banks+stream+"\n"+dye)}};
        Material.SetShaderParameter("grain",grain);
        Material.SetShaderParameter("greenery",art.Riparian);
        Material.SetShaderParameter("alpine",art.Alpine);
        Material.SetShaderParameter("dye_origin",art.DyeOrigin);
        Material.SetShaderParameter("cliff_origin",art.CascadeOrigin);
    }
    public static int Index(Attire look,int stage){
        int body="BDCP".IndexOf(look.Body);
        int piece=look.Series switch{'S'=>100,'M'=>104,_=>0};
        return stage*432+body*108+piece+look.Number-1;
    }
    public static int Panel(Attire look)=>look.Series switch{
        'S'=>look.Number-1,
        'M'=>4+(look.Number-1)*11+look.Dye,
        _=>48+("BDCP".IndexOf(look.Series)*100+look.Number-1)*5+look.Dye
    };
    public static int Stage(int age,bool elder)=>age<10?0:age<16?1:elder?3:2;
}

public partial class Main
{
    MapWardrobe? mapWardrobe;
    WeaponArt armArt=null!;
    // Differentiate the projected path, including entry, exit, bends, playmates
    // and chases. The symmetric interval rounds corners without changing motion.
    float RouteYaw(Actor a,Facing fallback){
        if(a.Playmate!=0&&!World.WalkingToPlay(FieldTime)&&world.Get(a.Playmate) is {} mate){
            if(socialFeet.TryGetValue(a.Id,out var f)&&socialFeet.TryGetValue(mate.Id,out var g))
                return Bearing(g.X-f.X,g.Y-f.Y,fallback);
            var here=world.MotionAt(a,Math.Min(carry,1));var there=world.MotionAt(mate,Math.Min(carry,1));
            return Bearing(there.X-here.X,there.Y-here.Y,fallback);
        }
        if(a.Moving||a.Step is {ClearRoad:true} or {Passage:not null}||a.Guardian!=0&&world.Get(a.Guardian) is {Moving:true}||a.Playmate!=0||a.Encounter?.Chase!=null){
            // Outside the committed tick MotionAt returns the original road.
            // Measuring across that boundary made a landing pilot turn first
            // toward the road and then back toward the next actual footfall.
            if(world.WalkingNow(a)&&a.Step is {} step){
                double dx=step.NextX-step.X,dy=step.NextY-step.Y;
                // A held step or a tiny sideways correction is not a new heading.
                if(dx*dx+4*dy*dy>.0025)return Bearing(dx,dy,fallback);
                if(turns.TryGetValue(a.Id,out var last)&&last.frame==sceneFrame-1)return last.yaw;
                return (int)fallback*Mathf.Pi/4;
            }
            double t=Math.Min(carry,1);
            if(a.Leg is {Flight:>0} leg&&a.OwnJourney){
                var pass=leg.Passage(a);
                if(FieldTime>=pass.Start&&FieldTime<=pass.End){
                    var start=world.MotionAt(a,pass.LiftOff-world.Tick);
                    var end=world.MotionAt(a,pass.Touchdown-world.Tick);
                    return Bearing(end.X-start.X,end.Y-start.Y,fallback);
                }
            }
            var u=world.MotionAt(a,t-.42);
            var v=world.MotionAt(a,t+.42);
            if(Math.Abs(v.X-u.X)+Math.Abs(v.Y-u.Y)>1e-6)return Bearing(v.X-u.X,v.Y-u.Y,fallback);
        }
        if(a.Playmate!=0&&world.Get(a.Playmate) is {} friend){
            var p=world.MotionAt(a,Math.Min(carry,1));var q=world.MotionAt(friend,Math.Min(carry,1));
            return Bearing(q.X-p.X,q.Y-p.Y,fallback);
        }
        return (int)fallback*Mathf.Pi/4;
    }
    // Turn at most one half-turn in 0.24 s. Never feed display state back
    // into simulation, and never animate a turn while the world is paused.
    readonly Dictionary<int,(float yaw,double time,int frame)> turns=[];
    int sceneFrame;
    float FaceActor(Actor a,float target){
        double now=FieldTime;
        ref var prev=ref CollectionsMarshal.GetValueRefOrAddDefault(turns,a.Id,out bool known);
        if(known&&prev.frame==sceneFrame-1&&now>=prev.time){
            float max=(float)((now-prev.time)*Math.PI/(.24*World.TickRate));
            float diff=Mathf.AngleDifference(prev.yaw,target);
            target=Mathf.Wrap(prev.yaw+Math.Clamp(diff,-max,max),-Mathf.Pi,Mathf.Pi);
        }
        prev=(target,now,sceneFrame);
        return target;
    }
    void DrawLand(Attire look,int age,V foot,float size,float yaw,AirPose pose,bool devil=false,Wearable? gear=null,
                  bool group=false){
        int lod=group?(agents.Count>=1200?1:2):0;
        var model=Sky.Model(look,age,lod);
        DrawLandModel(model,look.Dye,foot,size,yaw,pose,devil,gear,group);
    }
    void DrawLandModel(FlightModels.Figure model,int dye,V foot,float size,float yaw,AirPose pose,
                       bool devil,Wearable? gear,bool group){
        var view3=pose.First>=StrideBank.Walk?FlightStage.StepView(yaw):FlightStage.Camera(yaw);
        if(group)Sky.InGroup(batch,model,dye,devil,gear,foot,size,view3,pose,agents.Count);
        else Sky.OnFoot(batch,model,dye,devil,gear,foot,size,view3,pose,actorCount:agents.Count);
    }
    bool Grouped(Actor a)=>agents.Count>=80&&a.Id!=selected&&a.Id!=following&&!a.Star;
    double IdleSeconds=>motionTime??FieldTime/World.TickRate;
    void DressActor(Actor a,V foot,float size,Facing side,YoungPose action,int step,float arc=0){
        if(action is YoungPose.Boat or YoungPose.Sword or YoungPose.Wind){
            float flightYaw=FaceActor(a,RouteYaw(a,side));
            var way=action==YoungPose.Boat?Way.Boat:action==YoungPose.Sword?Way.Sword:Way.Escape;
            Sky.Begin(foot,size);
            PutFlier(a,FlightStage.Camera(flightYaw),Vector3.Zero,Sail(way,FlightPhase(a)));
            Sky.Submit(batch);return;
        }
        int stage=RescueAge(a);
        bool group=Grouped(a)&&action<YoungPose.Toss;
        var look=world.OutfitOf(a);
        var model=Sky.Model(look,stage,group?(agents.Count>=1200?1:2):0);
        bool walk=step>=0;
        double seconds=walk?FieldTime/World.TickRate:IdleSeconds;
        var pose=action switch{
            YoungPose.Sit=>AirPose.Field(FieldCycle.Breathe,seconds*2.8+a.Id),
            YoungPose.Toss or YoungPose.Kick=>KickPose(a,side,FieldTime),
            YoungPose.Read or YoungPose.Turn=>ReadPose(FieldTime+a.Id),
            >=YoungPose.Toss=>PlayPose(action,seconds),
            _=>walk&&a!=referenceWalker?StepPose(a,stage,model):AirPose.Gait(stage,walk,a.Id,seconds)
        };
        if((walkingCrowd!=null||naturalWalking!=null)&&a.Step is {ClearRoad:true})crowdClearPoses[a.Id]=pose;
        float yaw=FaceActor(a,RouteYaw(a,side));
        DrawLandModel(model,look.Dye,foot,size,yaw,pose,a.Devil,a.Wearing(BodySlot.Weapon),group);
        if(action>=YoungPose.Toss)art.DrawPlayProp(batch,action,side,foot,size*(stage==0?.64f:.84f),arc,true,yaw);
    }
    static AirPose KickPose(Actor a,Facing side,double frame){
        // Keep the planted foot down. Reach the kick pose when the shuttle
        // arrives and ease back into the catch while it rises again.
        double t=(frame+a.Id)%12/12;
        double gap=a.Playmate==0?Math.Min(t,1-t)*1.2:
            side==Facing.SouthEast?PassPhase(frame):1-PassPhase(frame);
        return new(102,103,1-EaseSeat(gap/.43));
    }
    static AirPose ReadPose(double t){
        double phase=t%32;
        return new(106,107,EaseSeat((phase-23)/4)*(1-EaseSeat((phase-27)/5)));
    }
    static AirPose PlayPose(YoungPose action,double seconds){
        int frame=102+(int)action-(int)YoungPose.Toss;
        if(action is YoungPose.Kick or YoungPose.Toss)return new(frame,frame,0);
        if(action is YoungPose.Read or YoungPose.Turn)return new(frame,frame,0);
        return new(frame,frame==104?105:104,.12f+.12f*MathF.Sin((float)seconds*6));
    }
}
