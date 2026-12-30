// Local waterfall light and wake. The quad has 36 transparent texels below the cliff.
uniform float stream_clock;
const float intensity=0.72;
float seed(float k) {
 return fract(sin(k * 36.19 + 2.41) * 712.81);
}
float ribbon(vec2 p,float t,float a,float h,float cx,float bend,float radius){
 float depth = (p.y-a)/h;
 float u = clamp(depth,0.0,1.0);
 float center = cx+bend*(1.0-pow(1.0-u,3.0));
 float side = p.x-center;
 float envelope = (1.0-smoothstep(radius-2.0,radius+1.0,abs(side))) * smoothstep(0.0,0.06,depth)*(1.0-smoothstep(0.94,1.0,depth));
 // Constant acceleration along the plunge, grouped into short, uneven highlights.
 float strand = floor(side*0.63);
 float phase = seed(strand + cx);
 float falltime = sqrt(u+0.06);
 float dist = fract(falltime*2.45-t*(1.5+floor(phase*4.0)*0.25)+phase);
 float trail = smoothstep(0.05,0.18,dist)*(1.0-smoothstep(0.18,0.45,dist));
 return envelope * (trail-0.27) * (0.43 + 0.5*phase);
}
float splash(vec2 p,float t,vec2 origin,float w) {
 vec2 d=p-origin;
 float a=floor(d.x*.74);
 float f=fract(t*(2.0+floor(seed(a)*4.0)*.25)+seed(a+9.0));
 float h=4.0*f*(1.0-f)*(2.0+seed(a-3.2)*6.0);
 float spray=(1.0-smoothstep(0.3,1.45,abs(d.y+h))) * (1.0-smoothstep(0.7,1.,abs(d.x)/w));
 return spray*(1.-f*.45);
}
float wake(vec2 p,float t){
 vec2 d=p-vec2(94.,153.);
 if(d.y<9. || d.y>50.)return 0.;
 d.x+=1.4*sin(d.y*.53+t*6.2831853)+.8*sin(d.x*.79+d.y*1.45);
 float a=length(d*vec2(.44,1.));
 float crest=fract(a*.083-t*.75+.06*sin(d.x*.23+t*3.14159265));
 float line=1.-smoothstep(.01,.085,abs(crest-.5));
 float visibility=smoothstep(9.,15.,d.y)*(1.-smoothstep(23.,50.,a))*(1.-smoothstep(34.,50.,abs(d.x)));
 return line*visibility*smoothstep(-.68,.66,sin(d.x*.23+a*.34-t*3.14159265)+.45);
}
vec4 flowing(vec2 local_uv,vec4 pixel){
 vec2 p=floor(local_uv*2.)*.5+vec2(.25);
 if(p.y>=168.)pixel=vec4(0.);
 float t=stream_clock;
 float wet=smoothstep(0.28,0.6,pixel.b)*smoothstep(-.035,.025,pixel.b-pixel.r);
 float v=ribbon(p,t,28.,67.,70.,14.,11.)+ribbon(p,t,95.,58.,84.,10.,14.);
 float foam=splash(p,t,vec2(84,95),17.)+splash(p,t,vec2(94,153),23.);
 vec2 pool=(p-vec2(94.,153.))*vec2(.47,1.48);
 float ring=fract(length(pool)*.135-t*1.25);
 float wave=(1.-smoothstep(.0,.22,abs(ring-.46)))*smoothstep(0.,3.,pool.y)*(1.0-smoothstep(9.,18.,length(pool)));
 vec3 ink=mix(pixel.rgb,vec3(.085,.38,.49),clamp(-v*1.54,0.,1.));
 ink=mix(ink,vec3(.97,1.,1.),clamp(v*1.36+foam*.92+wave*.77,0.,1.));
 // The outer ring and spray can cross transparent pixels beyond the cutout.
 float w=(1.-pixel.a)*max(wake(p,t)*.55,max(wave*.74,foam*.72));
 vec4 result=vec4(mix(mix(pixel.rgb,ink,wet*intensity),vec3(.73,.98,.96),1.-pixel.a),pixel.a+w);
 {
  // Bring the cascade into the same air as the cliffs, keeping its moving glints.
  vec3 c=result.rgb;
  float l=dot(c,vec3(.24,.67,.09));
  vec3 muted=mix(vec3(l),c,mix(.55,.78,wet));
  vec3 mist=mix(vec3(.37,.415,.36),vec3(.30,.465,.49),wet);
  float glints=smoothstep(.75,1.,max(foam,wave))*wet;
  result.rgb=mix(muted,mist,.195)-smoothstep(.47,1.,l)*vec3(.112,.081,.068)+wet*smoothstep(.68,1.,l)*.058+glints*.043;
 }
 return result;
}
