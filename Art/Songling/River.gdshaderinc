uniform sampler2D lawn : filter_linear_mipmap, repeat_enable;
uniform sampler2D woods : filter_linear_mipmap, repeat_enable;
uniform sampler2D cliffs : filter_linear_mipmap, repeat_enable;
uniform sampler2D valley : filter_linear_mipmap, repeat_enable;
uniform sampler2D lake : filter_linear, repeat_enable;
uniform sampler2D soil : filter_linear, repeat_enable;
uniform vec2 view_size=vec2(1440.,900.);


// Flat, partly submerged stones. Local derivatives stay in world space.
vec3 shingle(vec3 ground,vec2 p,float abundance){
    vec2 uv=p*vec2(.24,.378)+flecks(p*.096).rg*.65;
    vec4 roll=flecks(floor(uv));
    vec2 q=fract(uv)-.5-.55*roll.xy;
    q.y+=q.x*roll.z*.76;
    float size=.13+.171*roll.w;
    float amount=.87*abundance*smoothstep(-.25,.21,roll.y);
    float rock=1.-smoothstep(size-.04,size+.033,length(q));
    float d=1.-smoothstep(size-.08,size+.10,length(q-vec2(.041,.083)));
    vec3 stone=mix(vec3(.345,.337,.244),vec3(.886,.803,.584),smoothstep(-.17,.11,-q.y-q.x*.51+roll.z*.13));
    return mix(ground*(1.-.39*d*amount),stone,rock*amount);
}

vec3 pool_color(vec2 p,float edge,float depth,float light,vec4 patch,vec4 grit,float detail){
    float deep=smoothstep(.065,.88,depth+.06*light);
    float shelf=1.-smoothstep(.05,.31,depth+patch.a*.085*detail);
    float shallows=smoothstep(-.57,.025,edge+patch.b*.062);
    vec3 color=mix(vec3(.147,.462,.50),vec3(.066,.254,.369),deep);
    color=mix(color,vec3(.239,.586,.562),shelf*.75);
    color=mix(color,vec3(.47,.718,.609)+vec3(.10,.082,.035)*patch.b,shallows*(.38+detail*.5));
    if(detail>.0){
        vec2 facets=water_facets(p);
        float flow=facets.x;
        // Only displace the painted water. Keep the bank and its depth fixed.
        float roll=sin(dot(p,vec2(.037,.235))+1.37*water_time+patch.b*1.7);
        vec2 drift=vec2(.56*water_time+patch.a*4.+flow*1.34,patch.g*1.18+roll*.81);
        vec2 st=(p+drift)/vec2(517.,292.);
        vec3 ripple=texture(lake,st).rgb;
        float glitter=smoothstep(.45,.88,ripple.r);
        float wave=clamp(ripple.g-.718,-.13,.09);
        float stain=.053*light+.029*patch.a+.073*flow+.41*wave+.014*roll;
        color+=detail*(stain+grit.a*.019*shallows)*vec3(.82,1.,1.);
        // Broken glints travel in groups. Let the fine tips fade first as
        // they approach a pixel, leaving just the broad wash on the overview.
        float sun=smoothstep(-.18,.31,light+.22*roll);
        float tilt=smoothstep(-.13,.41,facets.y+.23*roll);
        float shine=smoothstep(.28,1.45,scale)*(.36+.64*sun)*(1.-.55*shelf);
        float glint=glitter*(.08+shine*(.21+.68*tilt));
        glint+=shine*tilt*smoothstep(.33,.56,flow)*.84;
        float lap=abs(edge+.074+.044*flow+.022*patch.g);
        float crest=(1.-smoothstep(.003,.028,lap))*smoothstep(-.13,.31,patch.b+flow*.45);
        color=mix(color,vec3(.94,.992,.896),detail*min(1.,glint+.44*crest));
        color*=1.-.22*detail*smoothstep(-.109,-.009,edge);
    }
    return color;
}
void fragment(){
    vec2 world=(UV-.5)*view_size/scale+eye;
    vec2 dim=vec2(textureSize(field,0));
    vec2 grid=grid_at(world,dim);
    vec2 tex=world/vec2(512.,256.);
    float detail=smoothstep(.085,.54,scale);
    vec2 bend=meander(world)*detail;
    vec2 at_bank=grid+bend;
    vec4 land=texture(field,at_bank/dim);
    // Field B rises by 32/255 per cell. If any of the 3x3 contour taps
    // touches land, the bilinear distance is at most three cells. Beyond
    // four, skip the four contour fetches and the unbent tile lookup.
    float bank_mask=0.;
    bool dry=false;
    if(land.b<.5){
        bank_mask=contour(at_bank,dim);
        dry=dry_tile(grid,dim);
    }
    float inside=mix(land.r,bank_mask-.014,detail);
    float edge=inside-.50;
    // Keep the painted bank on the same side as the terrain cell. The
    // curved contour still shapes the wash, sand and submerged wall.
    if(dry!=(edge>=0.)){
        vec2 corner=.5-abs(fract(grid)-.5);
        float lip=.001+.45*min(corner.x,corner.y);
        edge=dry?lip:-lip;
    }
    vec2 plane=world*vec2(1.,2.);
    vec4 patch=flecks(plane/16.+bend);
    vec4 grit=flecks(plane/1.26);
    vec4 rockgrain=flecks(plane/4.47+grit.rg*.23);
    vec3 grass=texture(lawn,tex).rgb;
    vec3 silt=texture(soil,tex).rgb;
    float g=grass.g-.716;
    float m=(texture(lawn,tex*vec2(.39,.34)+vec2(.47,.61)).g-.716)*1.29;
    float sky=flecks(plane/74.).g+patch.r*.34;
    vec3 color;
    if(edge<0.){
        color=pool_color(world,edge,land.b,sky,patch,grit,detail);
        // Front-facing earth has a sunlit lip and a darker wet foot.
        if(edge>-.36&&detail>.0){
            float height=.076+patch.b*.072+rockgrain.g*.032;
            float face=contour(at_bank-vec2(height),dim)-.514;
            float wall=smoothstep(-.012,.009,face);
            vec3 loam=mix(vec3(.237,.231,.18),vec3(.597,.496,.32),
                          clamp(.94+edge*8.+grit.g*.19+rockgrain.r*.42,0.,1.));
            loam+=.39*(texture(cliffs,tex*1.48).rgb-.55)+patch.a*.084;
            loam+=vec3(.12,.11,.067)*smoothstep(-.033,-.003,edge);
            color=mix(color,loam,wall*detail);
            float lapping=max(edge,face);
            float gravel=smoothstep(-.18,.25,patch.r+.38*rockgrain.z)*smoothstep(-.163,.018,lapping);
            color=shingle(color,world,gravel*(.27+.54*wall)*smoothstep(.65,1.81,scale));
            color=mix(color,vec3(.87,.95,.813),.64*detail*(1.-smoothstep(.002,.024,abs(lapping+.023)))
                      *smoothstep(-.105,.26,patch.a+grit.a*.45));
        }
    }else{
        float grove=smoothstep(.19,.84,land.g+.13*m);
        ivec2 tile=ivec2(clamp(floor(grid),vec2(0.),dim-vec2(1.)));
        float valley_tile=texelFetch(field,tile,0).a;
        float bed_edge=texture(field,(grid+.72*bend)/dim).a;
        float bed=mix(land.a,mix(smoothstep(.07,.93,bed_edge+.20*patch.b+.09*rockgrain.r),valley_tile,.10),detail);
        // Peak and valley share a continuous stone base. Interpolating only G
        // at the foot of a cliff would turn the boundary into a strip of forest.
        float rock=max(smoothstep(.84,.98,land.g+land.a),bed);
        vec3 cliff=texture(cliffs,tex).rgb;
        // Raised rock shoulders catch the light. The damp foot and the
        // lower part of the slope deepen towards the centre of the pass.
        if(bed>0.){
            float shoulder=texture(field,(at_bank-vec2(.79,.51))/dim).g;
            float shade=smoothstep(.66,1.,shoulder+.09*patch.b);
            // Vary sediment beds across broad valley floors. Blend only along
            // irregular seams so individual rocks retain their relief at 4x.
            vec4 drift=flecks(plane/139.);
            float seam=smoothstep(-.075,.075,drift.r+.29*patch.g+.083*rockgrain.r);
            vec3 floor_stone=mix(texture(valley,tex).rgb,
                texture(valley,tex*1.293+vec2(.37,.54)).rgb,seam);
            float moss=smoothstep(.12,.42,drift.b+.46*patch.a+.23*rockgrain.b);
            floor_stone*=vec3(.975,1.015,1.04)*(1.-.24*shade+.11*drift.a);
            floor_stone=mix(floor_stone,floor_stone*vec3(.68,.88,.53),moss*.58);
            cliff=mix(cliff,floor_stone,bed);
        }
        vec3 sungrass=mix(vec3(.332,.506,.291),vec3(.713,.77,.383),smoothstep(.46,.91,grass.g));
        vec3 base=mix(grass*vec3(.89,.9,.875),sungrass,.3);
        base=mix(base,mix(texture(woods,tex).rgb,vec3(.164,.34,.249),.22),grove);
        base+=sky*vec3(.125,.093,.017)+patch.g*vec3(.081,.058,.018)+rockgrain.g*.032+grit.a*.036;
        base+=vec3(.069,.042,.002)*smoothstep(.09,.37,grit.b+rockgrain.g*.62);
        base=mix(base,cliff*vec3(.84,.89,.92),rock);
        color=base;
        if(detail<1.){
            // Keep relief legible once individual trees and peaks are tiny.
            vec2 lightstep=vec2(1.31,.41);
            float sun=texture(field,(grid+lightstep)/dim).g;
            float shade=texture(field,(grid-lightstep)/dim).g;
            float canopy=smoothstep(.16,.77,land.g);
            float stone=rock;
            float tint=flecks(plane/295.).a+.58*sky;
            vec3 hills=mix(vec3(.517,.641,.361),vec3(.169,.399,.306),canopy);
            hills+=vec3(.175,.13,.034)*tint;
            vec3 ridge=mix(vec3(.327,.42,.409),vec3(.722,.732,.64),
                           smoothstep(-.56,.49,sky+tint*.43));
            ridge=mix(ridge,vec3(.57,.60,.53)+tint*.082,bed);
            vec3 distant=mix(hills,ridge,stone)+.108*(sun-shade);
            color=mix(distant,base,detail);
        }
        color*=1.+clamp(m,-.25,.28)*.36*detail;
        if(edge<.46&&detail>.0){
            float rough=rockgrain.r*.082+grit.b*.063;
            float beach=clamp(.114+patch.r*.32+sky*.16-grove*.096,-.013,.265);
            float dry=edge+rough;
            vec3 sand=mix(vec3(.76,.671,.46),silt*vec3(.96,.956,.868),.52);
            sand+=patch.a*.066+rockgrain.b*.091+grit.g*.12;
            sand=mix(sand*.83,sand,smoothstep(-.005,.046,dry));
            vec3 moss=mix(vec3(.57,.649,.307),vec3(.358,.544,.291),grove)+g*.45+rockgrain.r*.121+grit.a*.1;
            float grassline=edge+rough*1.45+g*.28;
            vec3 bank=mix(sand,moss,smoothstep(beach-.069,beach+.041,grassline));
            bank=mix(bank,color,smoothstep(beach-.036,beach+.18,grassline));
            bank=mix(bank,cliff*.83,rock*.7);
            float gravel=smoothstep(-.18,.25,patch.r+.38*rockgrain.z)*(1.-smoothstep(.041,.218,edge));
            color=shingle(mix(color,bank,detail),world,gravel*smoothstep(.82,1.96,scale));
        }
    }
    if(great_wild){
        float light=smoothstep(-.46,.49,wild_cloud(world));
        float stone=smoothstep(.80,1.,land.g);
        color=under_cloud(color)*mix(.58,1.,light)*mix(.86,1.1,stone);
    }
    COLOR=vec4(color,1.);
}
