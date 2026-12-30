namespace WenXian.Sim;

// Controlled terrain shared by the command-line and rendering probes. Routes
// use legal neighbouring cells and the normal journey clock, fatigue and feet.
// Origins and destinations are distinct. Everyone must take the same bridge.
internal static class NarrowField {
    internal const int Size=256,Left=124,Right=132,Row=128;
    internal enum StartFatigue { Fresh, OneBank, EmptyStamina, Alternating, Varied, MostlyExhausted }
    internal static World Create(Rules rules,int count=10000,double pace=.7,bool packed=false,bool twoWay=false,bool vertical=false,bool straight=false,StartFatigue fatigue=StartFatigue.Fresh) {
        if(count<1||count>10000)throw new ArgumentOutOfRangeException(nameof(count));
        if(twoWay&&count%2!=0)throw new ArgumentException("Two equal banks required");
        var cells=Enumerable.Repeat((byte)Ground.Grass,Size*Size).ToArray();
        for(int y=0;y<Size;y++)if(y!=Row)
            for(int x=Left+1;x<Right;x++)cells[vertical?y+x*Size:x+y*Size]=(byte)Ground.Sea;
        var m=Region.Generate(418,0,Size,Size,pixels:cells);
        for(int c=0;c<cells.Length;c++)m.SuppressedTrees.Add(c);
        var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,
            ["artisanRate"]=0,["fairVisit"]=0,["fairValue"]=100,["insight"]=0,
            ["risk"]=0,["shopChance"]=0,["settle"]=0,["pace"]=pace,["population"]=10000},maps:[m]);
        if(twoWay){
            // Both streams are asked to walk through exactly the same seven
            // centre points. Each bank has room to disperse beyond the mouth.
            int rows=straight?1:(int)Math.Ceiling(Math.Sqrt(count)/2),cols=(count/2+rows-1)/rows;
            int Cell(int x,int y)=>vertical?y+(Size-x)*Size:x+y*Size;
            for(int i=0;i<count;i++){
                int dir=i%2==0?1:-1, k=(i/2)%rows,r=(i/2)/rows;
                int near=dir>0?Left:Right, far=dir>0?Right:Left;
                int x=near-dir*(2+r), y=Row+dir*k;
                int destX=far+dir*(cols-r+w.I("passageRadius")), destY=Row+dir*(2*k+2);
                if(straight){destX=far+dir*(2*cols+w.I("passageRadius")-r);destY=Row;}
                var p=w.SpawnAt(0,Cell(x,y));
                p.Fatigue=fatigue switch{
                    StartFatigue.OneBank when dir<0=>1,
                    StartFatigue.EmptyStamina=>1,
                    StartFatigue.Alternating=>(r+k)%2,
                    StartFatigue.Varied=>i*73%17/16d,
                    StartFatigue.MostlyExhausted=>i%5==0?.1:1,
                    _=>0
                };
                var path=new List<int>{Cell(x,y)};
                void WalkTo(int toX,int toY){
                    while(x!=toX||y!=toY){
                        x+=Math.Sign(toX-x);y+=Math.Sign(toY-y);path.Add(Cell(x,y));
                    }
                }
                WalkTo(near,Row);WalkTo(far,Row);
                if(!straight){
                    WalkTo(far+dir,Row);WalkTo(far+dir,destY-dir);
                    WalkTo(destX,destY-dir);
                }
                WalkTo(destX,destY);
                var pt=m.Point(path[^1]);p.Focus=w.Locate(0,path[^1]);
                w.FollowField(p,p.Focus,pt.X,pt.Y,path.ToArray(),Work.Wander,"过桥赶路");
            }
            return w;
        }
        int side=(int)Math.Ceiling(Math.Sqrt(count));
        for(int i=0;i<count;i++){
            int r=i/side,k=i%side,offset=(k+1)/2*(k%2==1?1:-1);
            int x=Left-1-r,y=Row+offset;
            // The stationary destination grid starts beyond the far apron.
            int destX=Right+side-r+w.I("passageRadius"),destY=Row+(packed?offset:2*offset+1);
            int origin=x+y*Size,goal=destX+destY*Size;
            var p=w.SpawnAt(0,origin);
            var route=new List<int>(side*2+20){origin};
            void Towards(int u,int v){
                while(x!=u||y!=v){
                    x+=Math.Sign(u-x);y+=Math.Sign(v-y);route.Add(x+y*Size);
                }
            }
            Towards(Left,Row);Towards(Right,Row);
            // The far bank has parallel aisles, leaving the way clear for later
            // walkers even after every earlier arrival has stopped in place.
            if(!packed){
                Towards(Right+1,Row);Towards(Right+1,destY-1);
                Towards(destX,destY-1);
            }
            Towards(destX,destY);
            var pt=m.Point(goal);p.Focus=w.Locate(0,goal);
            w.FollowField(p,p.Focus,pt.X,pt.Y,route.ToArray(),Work.Wander,"过桥赶路");
        }
        return w;
    }
}
