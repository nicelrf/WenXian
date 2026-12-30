namespace WenXian.Sim;

// Ground coordinates before 2:1 projection. Walls block walkers, but it
// is the larger stone sill and its border that must clear the next house.
internal readonly struct CourtPlinth {
    readonly double x,y,u,v,w,d,cut;
    CourtPlinth(HouseBase wall,double width,double depth,double front,double corner,double? originX=null,double? originY=null){
        (u,v)=wall.GroundAxis;
        x=(originX??wall.X)-v*front;y=(originY??2*wall.Y)+u*front;
        w=width*.5;d=depth*.5;cut=corner;
    }
    // Reserve both finishes. The dry pad is 105 x 90, the quay is 96 x 83
    // plus a 1.4 rim, six units forward. Either can appear after a flood.
    internal static float Trim(Building b){
        if(b.Shallow)return b.Kind==Hall.Dorm?(b.Number<=2?.86f:.84f):.80f;
        return b.Kind==Hall.Store&&(b.X,b.Y)==Sect.Plot(b.Kind,b.Number)?.8f:.87f;
    }
    internal static CourtPlinth Reserve(int style,Building b)=>Facing(style,b,true,Trim(b));
    internal static CourtPlinth Wide(int style,Building b){
        var wall=new HouseBase(style,b,0,0);
        return b.Kind==Hall.Main?new(wall,192,152,17,6):new(wall,105,94,2,9);
    }
    internal static CourtPlinth Facing(int style,Building b,bool quay,float size){
        var wall=new HouseBase(style,b,0,0);
        if(b.Kind==Hall.Main)return new(wall,191.8,151.8,17,6.8);
        return quay?new(wall,98.8*size,85.8*size,6*size,6.8*size):new(wall,105*size,90*size,0,12*size);
    }
    // The continuous courtyard has one paved surface. Its fixed wings
    // and central apron have a different origin from the loose thresholds.
    internal static CourtPlinth InCourt(int style,Building b){
        var wall=new HouseBase(style,b,0,0);
        var (cx,cy)=b.Anchor;
        return b.Kind==Hall.Main?new(wall,190,146,36,13,0,-54):
            new(wall,98,82,0,12,cx+Math.Sign(cx)*7,2*cy-17);
    }
    internal static CourtPlinth Forecourt(int style,Building main,bool large){
        var wall=new HouseBase(style,main,0,0);
        return large?new(wall,182,184,152,27,0,-54):
            new(wall,style/Sect.Tones==1?164:156,144,102,22,0,-54);
    }
    // Project a chamfered rectangle on a unit direction. A cut removes
    // the same length from the two sides meeting at that corner.
    double Radius(double a,double b){
        double along=Math.Abs(u*a+v*b),across=Math.Abs(u*b-v*a);
        return w*along+d*across-cut*Math.Min(along,across);
    }
    internal double FrontY=>(y+Radius(0,1))*.5;
    bool Apart(in CourtPlinth other,double a,double b,double clearance)=>
        Math.Abs((x-other.x)*a+(y-other.y)*b)>=Radius(a,b)+other.Radius(a,b)+clearance;
    const double diag=.7071067811865476;
    // Lower bound on clear ground around a foot point, in the same
    // unprojected units as the width of the steps.
    internal double Clearance(double px,double py){
        double dx=px-x,dy=2*py-y;
        double a=Math.Abs(dx*u+dy*v)-w,b=Math.Abs(dy*u-dx*v)-d;
        return Math.Max(Math.Max(a,b),(a+b+cut)*diag);
    }
    bool Separates(in CourtPlinth other,double clearance)=>
        Apart(other,u,v,clearance)||Apart(other,-v,u,clearance)||
        Apart(other,(u-v)*diag,(v+u)*diag,clearance)||Apart(other,(u+v)*diag,(v-u)*diag,clearance);
    internal bool Clears(in CourtPlinth other,double clearance=5)=>
        Math.Abs(x-other.x)>240+clearance||Math.Abs(y-other.y)>240+clearance||
        Separates(other,clearance)||other.Separates(this,clearance);
}
