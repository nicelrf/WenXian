namespace WenXian.Sim;

public sealed partial class World {
    readonly record struct MineApproach(int Map,int Mouth,int Version,int Revision,double X,double Y,double DX,double DY) {
        public (double Along,double Side) At(double x,double y){
            double dx=x-X,dy=2*(y-Y);
            return (dx*DX+dy*DY,dy*DX-dx*DY);
        }
        public (double X,double Y) Point(double along,double side)=>
            (X+along*DX-side*DY,Y+(along*DY+side*DX)*.5);
    }
    readonly Dictionary<int,MineApproach> mineApproaches=[];
    readonly Dictionary<int,(double X,double Y)[]> mineAprons=[];
    Mine? MineForArrival(int site){
        foreach(var mine in Mines.Values)if(mine.Mouth==site)return mine;
        return null;
    }

    MineApproach MineLane(Mine mine){
        int map=Area[mine.Mouth];
        var ground=Maps[map];
        if(mineApproaches.TryGetValue(mine.Site,out var known)&&known.Mouth==mine.Mouth&&
            known.Version==ground.LandVersion&&known.Revision==ConstructionRevision)return known;
        var mouth=Sites[mine.Mouth];
        var peak=Sites[mine.Site];
        var houses=Houses(map);
        double outward=Math.Atan2(2*(mouth.Y-peak.Y),mouth.X-peak.X);
        double best=double.NegativeInfinity;
        for(int turn=0;turn<16;turn++){
            double angle=turn*Math.Tau/16;
            var (dy,dx)=Math.SinCos(outward+angle);
            var lane=new MineApproach(map,mine.Mouth,ground.LandVersion,ConstructionRevision,mouth.X,mouth.Y,dx,dy);
            double score=8*Math.Cos(angle);
            for(int reach=8;reach<=104;reach+=8){
                var (x,y)=lane.Point(reach,0);
                if(!ground.LandSegment(mouth.X,mouth.Y,x,y)||houses?.ClearStep(mouth.X,mouth.Y,x,y)==false)break;
                score+=8;
            }
            if(score>best){best=score;known=lane;}
        }
        mineAprons.Remove(mine.Site);
        return mineApproaches[mine.Site]=known;
    }
    static (double X,double Y)[] MineApron(MineApproach lane,Region ground,HouseGrid? houses){
        // The visible exterior can bend around a rock immediately by the
        // entrance. Search that small connected apron on foot.
        const int radius=17,width=radius*2+1,limit=26;
        Span<int> queue=stackalloc int[width*width];
        Span<byte> depth=stackalloc byte[width*width];
        depth.Clear();
        int center=radius+radius*width,count=1;
        queue[0]=center;depth[center]=1;
        var feet=new List<(double X,double Y)>();
        for(int head=0;head<count;head++){
            int cell=queue[head],col=cell%width,row=cell/width;
            double x=lane.X+(col-radius)*6,y=lane.Y+(row-radius)*3;
            if((col+row)%2==0)feet.Add((x,y));
            if(depth[cell]>=limit)continue;
            for(int dy=-1;dy<=1;dy++)
            for(int dx=-1;dx<=1;dx++){
                int a=col+dx,b=row+dy;
                if((uint)a>=width||(uint)b>=width)continue;
                int next=a+b*width;
                if(depth[next]>0||(a-radius)*(a-radius)+(b-radius)*(b-radius)>radius*radius)continue;
                double toX=x+dx*6,toY=y+dy*3;
                if(!ground.LandSegment(x,y,toX,toY)||houses?.ClearStep(x,y,toX,toY)==false)continue;
                depth[next]=(byte)(depth[cell]+1);queue[count++]=next;
            }
        }
        return feet.ToArray();
    }
    // An exit needs dry, unobstructed terrain. Other people can use the same
    // threshold in the same tick, including an arriving flight or another crew.
    bool MineExitFoot(Actor person,Mine mine,out Motion foot){
        var lane=MineLane(mine);
        // The breadth-first search always starts at the mouth. Test that
        // candidate live first. Only a blocked exit needs the surrounding
        // connected ground, in the original breadth-first order.
        if(!ArrayWall(lane.Map,lane.X,lane.Y,lane.X,lane.Y,person)&&
           CanTouchDown(person,lane.Map,lane.X,lane.Y)){
            foot=new(lane.X,lane.Y,Motion.Direction(lane.DX,lane.DY*.5,person.Facing));
            return true;
        }
        if(!mineAprons.TryGetValue(mine.Site,out var apron))
            mineAprons[mine.Site]=apron=MineApron(lane,Maps[lane.Map],Houses(lane.Map));
        foreach(var (x,y) in apron.AsSpan(1)){
            if(ArrayWall(lane.Map,lane.X,lane.Y,x,y,person)||
                !CanTouchDown(person,lane.Map,x,y))continue;
            foot=new(x,y,Motion.Direction(lane.DX,lane.DY*.5,person.Facing));
            return true;
        }
        foot=default;
        return false;
    }

    sealed partial class FootTraffic {
        bool OverlapsAtRest(int i){
            ref Body b=ref people[i];
            for(int row=Grid(b.Y-BodyDepth);row<=Grid(b.Y+BodyDepth);row++)
            for(int col=Grid(b.X-BodyWidth);col<=Grid(b.X+BodyWidth);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=links[j].Next){
                ref Body other=ref people[j];
                if(i!=j&&other.Map==b.Map&&other.Column==col&&other.Row==row&&
                    Math.Abs(other.X-b.X)<BodyWidth&&Math.Abs(other.Y-b.Y)<BodyDepth)return true;
            }
            return false;
        }

    }
}
