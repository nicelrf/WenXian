using WenXian.Sim;

namespace WenXian.Sim {
    public sealed partial class World {
        internal static void CheckPlacementGround(Rules rules,Action<bool,string> check){
            const int side=79;
            var rng=new Random(418);
            var tiles=new byte[side*side];
            for(int i=0;i<tiles.Length;i++)tiles[i]=(byte)rng.Next(4);
            var map=Region.Generate(418,0,side,side,pixels:tiles);
            var world=new World(418,0,rules,maps:[map]);
            var trees=world.Trees(0);
            var index=new PlacementGround(map);
            index.Prepare(trees,null);
            for(int i=0;i<tiles.Length;i++){
                bool draw=trees.TryGet(i,out var tree),solid=trees.TryCollisionRoot(i,out var trunk);
                if(draw!=solid||draw&&(tree.X!=trunk.X||tree.Y!=trunk.Y||tree.Scale!=trunk.Scale))
                    throw new Exception($"tree geometry differs at {i}");
            }
            check(true,"collision-only tree queries match rendered trunk geometry");

            void Rays(int count){
                for(int i=0;i<count;i++){
                    var (ax,ay)=map.Point(rng.Next(tiles.Length));
                    var (bx,by)=i%3==0?map.Point(rng.Next(tiles.Length)):(ax,ay);
                    double x=ax+rng.NextDouble()*80-40,y=ay+rng.NextDouble()*60-30;
                    double tx=i%7==0?x:bx+rng.NextDouble()*80-40,ty=i%7==0?y:by+rng.NextDouble()*60-30;
                    if(NaturalHit(map,trees,x,y,tx,ty)!=NaturalHit(map,trees,x,y,tx,ty,3,false,index))
                        throw new Exception($"indexed terrain changed the first hit on ray {i}");
                }
            }
            for(int plan=0;plan<4;plan++){
                index.StartPlan();
                index.Prepare(trees,null);
                Rays(1000);
            }
            check(true,"reused masks preserve exact hits across four unchanged plans");

            int rooted=Enumerable.Range(0,tiles.Length).First(k=>trees.TryCollisionRoot(k,out _));
            trees.TryCollisionRoot(rooted,out var root);
            NaturalHit(map,trees,root.X,root.Y,root.X,root.Y,3,false,index);
            map.SuppressedTrees.Add(rooted);
            index.StartPlan();
            index.Prepare(trees,null);
            check(NaturalHit(map,trees,root.X,root.Y,root.X,root.Y)==NaturalHit(map,trees,root.X,root.Y,root.X,root.Y,3,false,index),
                "the next plan observes a suppressed trunk");
            int[] peaks=Enumerable.Range(0,tiles.Length).Where(k=>map.Cells[k]==3).Take(2).ToArray();
            void RelocateStep(int step,int restored){
                map.Steps.Clear();
                map.Steps.Add(step);
                map.ResetLand();
                index.StartPlan();
                index.Prepare(trees,null);
                foreach(int peak in new[]{step,restored}){
                    var (x,y)=map.Point(peak);
                    if(NaturalHit(map,trees,x,y,x,y)!=NaturalHit(map,trees,x,y,x,y,3,false,index))
                        throw new Exception("a moved step left the obstacle index stale");
                }
            }
            RelocateStep(peaks[0],peaks[1]);
            RelocateStep(peaks[1],peaks[0]);
            check(true,"the next plan observes both cells when an equal-count set of steps moves");
            Rays(4000);
            check(true,"changed terrain agrees with the uncached path after rebuilding masks");
        }
    }
}
