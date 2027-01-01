uniform ivec2 dye_origin;

vec3 dye_ramp(sampler2D atlas,int row,float signal){
    return texelFetch(atlas,dye_origin+ivec2(int(clamp(signal*255.+.5,0.,255.)),row),0).rgb;
}
vec4 scenery_color(sampler2D atlas,vec4 src,int id){
    vec3 c=src.rgb;
    if(id>=30){
        float quartz=smoothstep(.035,.11,min(c.b-c.g,(c.r-c.g)*2.));
        c=mix(c,dye_ramp(atlas,60+id-30,c.b),quartz);
    }else{
        // Colour separates fired glaze from limewash, bronze and shadow.
        // Keep fine relief from the baked lighting even at the palest stops.
        float glaze=smoothstep(.016,.091,min(c.g,c.b)-c.r);
        float timber=smoothstep(.046,.137,c.r-c.g)*(1.-smoothstep(.35,.57,c.g));
        float v=max(c.b,c.g);
        vec3 tile=dye_ramp(atlas,id*2,v);
        vec3 wood=dye_ramp(atlas,id*2+1,c.r);
        float y=dot(tile,vec3(.27,.59,.14));
        tile=mix(tile,vec3(y),id>=20?.22:.13);
        if(id>=20)tile*=vec3(.90,.85,.88);
        c=mix(c,tile,glaze*(id==10?.63:.98));
        c=mix(c,wood,timber*(id==10?.15:.64));
        c-=max(c-.85,vec3(0.))*vec3(.39,.43,.31);
    }
    return vec4(c,src.a);
}
