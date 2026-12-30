using Godot;
using System.Runtime.InteropServices;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Use the same dressed stone as the plinth. Sample just the faces
    // between the joints, so a block can be cut to fit a junction.
    sealed partial class Flagstones {
        readonly List<int> indices=[];
        readonly List<V> points=[],uv=[];
        readonly List<Color> colors=[];
        static readonly V[] faces=[new(76,85),new(99,97),new(149,108),new(98,120),new(152,85),new(188,108)];
        public V Size;
        public bool Visible=>indices.Count>0;
        public void Clear(){indices.Clear();points.Clear();uv.Clear();colors.Clear();}
        public void Quad(V a,V b,V c,V d,Color color,uint grain){
            int n=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            var start=faces[grain%faces.Length];
            var along=new V(24,0);var down=new V(0,6);
            if((grain&64)!=0){start+=along;along=-along;}
            uv.Add(start/Size);uv.Add((start+along)/Size);uv.Add((start+along+down)/Size);uv.Add((start+down)/Size);
            for(int j=0;j<4;j++)colors.Add(color);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        public void Draw(Rid canvas,ImageTexture texture){
            RenderingServer.CanvasItemAddTriangleArray(canvas,CollectionsMarshal.AsSpan(indices),
                CollectionsMarshal.AsSpan(points),CollectionsMarshal.AsSpan(colors),CollectionsMarshal.AsSpan(uv),
                default,default,texture.GetRid(),indices.Count/3);
        }
    }
    readonly Flagstones flagstones=new();
    readonly HashSet<(int Deck,int Shore)> streetRamps=[];
    void PaveBankStreets(Region m,Sect s){
        foreach(var road in world.Trees(current).Streets){
            if(road.Site!=s.Site)continue;
            flagstones.Size=CourtSheet("Deck").Texture.GetSize();
            streetDoors.UnionWith(road.Doors);
            var origin=MapPoint(m,road.Stops[0])+V.Down*road.Offset;
            float length=m.Point(road.Stops[^1]).X-origin.X;
            var pin=Screen(origin.X,origin.Y);
            const float half=BankStreet.HalfWidth,arm=BankStreet.BranchHalf,radius=BankStreet.Turn;
            float top=-2*road.Offset;
            Color mortar=new(.61f,.62f,.57f),shadow=new(.34f,.37f,.28f,.54f);
            Color light=new(1.18f,1.15f,1.05f),side=new(.78f,.78f,.72f);
            V Point(V p)=>pin+Iso(p)*zoom;
            void Face(V a,V b,V c,V d,Color color,uint grain=0)=>
                flagstones.Quad(Point(a),Point(b),Point(c),Point(d),color,grain);
            uint Seed(V p)=>Mix((int)(p.X*17+43*p.Y),m.Seed);
            void Mark(V p){
                V place=origin+Iso(p);
                courtSteps.Add(place);
                int k=m.CellAt(place.X,place.Y);
                floorCells.Add(k);clearedYards.Add(k);
            }
            // Irregular dressed slabs with shallow bevels. Adjacent stones
            // share one cut, including the radial cuts around the two bends.
            void Slab(V a,V b,V c,V d,bool rim=false){
                uint g=Seed(a);
                float value=(rim?.77f:.89f)+(g%19)*.009f;
                Color stone=new(value*1.012f,value,value*.98f);
                V ac=(c-a).Normalized(),bd=(d-b).Normalized();
                a+=ac*.55f;b+=bd*.65f;c-=ac*.77f;d-=bd*.63f;
                Face(a,b,c,d,stone,g);
                if(zoom<.72f)return;
                float t=rim?.16f:.07f;
                Face(a,b,b.Lerp(c,t),a.Lerp(d,t),light,g);
                Face(d,c,c.Lerp(b,t),d.Lerp(a,t),side,g);
                if(rim)return;
                Face(a,a.Lerp(b,.045f),d.Lerp(c,.035f),d,light,g);
                Face(b,b.Lerp(a,.038f),c.Lerp(d,.054f),c,side,g);
            }
            void Edge(V a,V b,V c,V d){
                var drop=new V(0,2.2f);
                Face(a+drop,b+drop,c+drop,d+drop,shadow);
                Face(a,b,c,d,mortar);
                int n=Math.Max(1,Mathf.RoundToInt(a.DistanceTo(b)/10));
                for(int i=0;i<n;i++){
                    float p=i/(float)n,q=(i+1)/(float)n;
                    Slab(a.Lerp(b,p),a.Lerp(b,q),d.Lerp(c,q),d.Lerp(c,p),true);
                }
            }
            void Strip(V a,V b,V c,V d){
                Face(a,b,c,d,mortar);
                V ab=(b-a).Normalized()*3.8f,dc=(c-d).Normalized()*3.8f;
                Slab(a+ab,b-ab,c-dc,d+dc);
                Edge(a,d,d+dc,a+ab);
                Edge(b,c,c-dc,b-ab);
                Mark((a+b+c+d)*.25f);
            }
            // One unobstructed central run. The edge stops at each
            // opening, then flares into the narrower approach.
            float last=radius;
            for(int i=1;i<road.Stops.Length-1;i++){
                float x=m.Point(road.Stops[i]).X-origin.X;
                float l=x-arm-14,r=x+arm+14;
                if(l>last)Edge(new(last,-half),new(l,-half),new(l,-half+4),new(last,-half+4));
                last=r;
            }
            if(last<length-radius)Edge(new(last,-half),new(length-radius,-half),new(length-radius,-half+4),new(last,-half+4));
            Edge(new(radius,half),new(length-radius,half),new(length-radius,half-4),new(radius,half-4));
            float span=length-2*radius;
            int count=Math.Max(1,Mathf.RoundToInt(span/19));
            var a=new V(radius,-half+4);var d=new V(radius,half-4);
            for(int j=1;j<=count;j++){
                float x=radius+span*j/count;
                float skew=j==count?0:((int)(Mix(j,m.Seed)%6)-2.5f)*.56f;
                V b=new(x+skew,a.Y),c=new(x-skew,d.Y);
                Face(a,b,c,d,mortar);
                Slab(a,b,c,d);
                Mark((a+c)*.5f);a=b;d=c;
            }
            // Turn at each end of the row without a dead end or a
            // rectangular patch left over at the outside of the turn.
            foreach(int sign in new[]{1,-1}){
                float x=sign==1?0:length;
                V center=new(x+sign*radius,-radius);
                V near=new(x+sign*arm,-radius),far=new(x-sign*arm,-radius);
                for(int j=1;j<=4;j++){
                    V radial=new(-sign*Mathf.Cos(j*Mathf.Pi/8),Mathf.Sin(j*Mathf.Pi/8));
                    float w=arm+(half-arm)*j/4;
                    V p=center+radial*(radius-w),q=center+radial*(radius+w);
                    Strip(near,far,q,p);near=p;far=q;
                }
            }
            foreach(int stop in road.Stops){
                float x=m.Point(stop).X-origin.X;
                bool landing=stop==road.Shore;
                float begin=top+(landing?28:18);
                if(landing){
                    // Start at the exact ends of the bridge's final board.
                    // Ease into the opening before widening to a full lane.
                    streetRamps.Add((road.Deck,road.Shore));
                    int sign=Math.Sign(m.Point(stop).X-m.Point(road.Deck).X);
                    V At(float dx,float y)=>new(x+sign*dx,top+y);
                    V back=At(-27.52f,-4.48f),front=At(-4.48f,-27.52f);
                    V u=At(-20,5),v=At(3,-13);
                    V p=At(-16,15),q=At(7,7);
                    Strip(back,front,v,u);
                    Strip(u,v,q,p);
                    Strip(p,q,At(arm,28),At(-arm,28));
                    Mark(new(x,top));
                }
                int n=Math.Max(1,Mathf.RoundToInt((-radius-begin)/14));
                V left=new(x-arm,begin),right=new(x+arm,begin);
                for(int i=1;i<=n;i++){
                    float z=begin+(-radius-begin)*i/n;
                    V p=new(x-arm,z),q=new(x+arm,z);
                    Strip(left,right,q,p);left=p;right=q;
                }
                if(stop==road.Stops[0]||stop==road.Stops[^1])continue;
                // The two fan-shaped shoulders of each T belong to its
                // branch. No duplicate paving over the through lane.
                V bottom=new(x,-half+4);
                V lo=bottom+V.Left*(arm-4),hi=bottom+V.Right*(arm-4);
                Face(left,right,hi,lo,mortar);
                Slab(left+V.Right*4,right+V.Left*4,hi,lo);
                foreach(int sign in new[]{-1,1}){
                    V at=sign<0?left:right;
                    V mid=at+new V(sign*4,11),end=new(x+sign*(arm+14),-half);
                    V inset=at+new V(-sign*4,0),corner=mid+new V(-sign*3,3),tail=end+V.Down*4;
                    Edge(at,mid,corner,inset);Edge(mid,end,tail,corner);
                    V tip=sign<0?lo:hi;
                    V cut=tip.Lerp(tail,.28f);
                    Face(inset,corner,cut,tip,mortar);Slab(inset,corner,cut,tip);
                    Face(corner,tail,cut,cut,mortar);Slab(corner,tail,cut,cut);
                }
                Mark(bottom);
            }
        }
    }
}
