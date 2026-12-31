// Shared by the ground and the reflected silhouettes. Coordinates are in
// projected world units, anchored to the map even when the camera is panned.
uniform sampler2DArray field : filter_linear, repeat_disable;
uniform vec2 field_dim;
uniform sampler2D grain : filter_linear, repeat_enable;
uniform vec2 eye;
uniform float scale;
uniform float water_time;
uniform bool great_wild;

// Grey daylight under the ridgeline. Deep foliage goes blue-black while
// exposed earth holds a little ochre. Only ground and scenery use this curve.
vec3 under_cloud(vec3 c){
    float y=dot(c,vec3(.26,.62,.12));
    float green=smoothstep(-.07,.14,c.g-c.b);
    vec3 cool=mix(vec3(.009,.026,.045),vec3(.67,.735,.79),pow(max(y,0.),1.25));
    vec3 chroma=(c-vec3(y))*mix(.33,.17,green);
    return cool+chroma;
}

vec2 grid_at(vec2 p, vec2 dim){
    return vec2(p.x/64.+p.y/32.,p.y/32.-p.x/64.)+dim*.5;
}
// Each page has a one-pixel gutter on all four sides. Clamp in the
// original padded world before selecting the page, including at sea.
vec3 field_coord(vec2 grid){
    vec2 side=vec2(textureSize(field,0).xy)-2.;
    vec2 p=clamp(grid,vec2(.5),field_dim-.5);
    vec2 page=floor(p/side);
    return vec3((p-page*side+1.)/(side+2.),page.y*ceil(field_dim.x/side.x)+page.x);
}
vec4 field_at(vec2 grid){
    return texture(field,field_coord(grid));
}
bool dry_tile(vec2 grid,vec2 dim){
    return all(greaterThanEqual(grid,vec2(0.)))&&all(lessThan(grid,dim))&&
           field_at(floor(grid)+.5).r>.5;
}
vec4 flecks(vec2 p){
    return texture(grain,(p+.5)/256.)-.5;
}
float wild_cloud(vec2 p){
    vec2 drift=p*vec2(.0038,.0081);
    vec2 bend=flecks(drift*1.7).rg*.62;
    return flecks(drift+bend).b+.46*flecks(drift*2.46+bend).a+.22*flecks(drift*5.4).g;
}
vec2 meander(vec2 p){
    // Distort in the ground plane. A fine variation on the banks is separate
    // from the broad bends so it cannot shred the contour or follow highlights.
    vec2 q=p*vec2(1.,2.);
    vec2 slow=flecks(q/31.).rg;
    vec2 eddy=flecks(vec2(.76*q.x-.65*q.y,.65*q.x+.76*q.y)/9.+slow*.8).ba;
    return slow*.276+eddy*.096+flecks(q/2.9).rg*.038+flecks(q/1.12).ba*.015;
}
float contour(vec2 p,vec2 dim){
    // Compact quadratic reconstruction. Two bilinear offsets per axis
    // cover a 3x3 neighbourhood with continuous slopes at the cell borders.
    vec2 c=floor(p)+.5;
    vec2 lo=max(vec2(0.),(.355-(p-c))/.855);
    vec2 hi=max(vec2(0.),(.355+(p-c))/.855);
    vec2 a=c-lo*lo,b=c+hi*hi;
    return .25*(field_at(a).r+field_at(b).r
          +field_at(vec2(a.x,b.y)).r+field_at(vec2(b.x,a.y)).r);
}
// Two crossing ripples. The same two samples supply the displacement for
// reflections (x) and the changing tilt of the sunlit facets (y).
vec2 water_facets(vec2 world){
    vec2 band=world*vec2(.078,.51);
    vec2 swell=flecks(band+vec2(.34,.24)*water_time).rg;
    vec2 chop=flecks(band*vec2(1.9,2.3)-vec2(.68,.37)*water_time).ab;
    return swell+.56*chop;
}
float water_displacement(vec2 world){
    return water_facets(world).x;
}
