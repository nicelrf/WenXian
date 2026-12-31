namespace WenXian.Sim;

public sealed partial class World {
    const int MinForestMonths=36,MaxForestMonths=60,ForestPatchSide=8;
    public (int Min,int Max) ForestGrowthMonths=>(ForestMonths(MinForestMonths),ForestMonths(MaxForestMonths));
    int ForestMonths(int months)=>(months*I("produceGrowth")+99)/100;
    static int ForestPatch(Region m,int cell)=>cell%m.Width/ForestPatchSide*ForestPatchSide+
        cell/m.Width/ForestPatchSide*ForestPatchSide*m.Width;

    // Native trees that have been logged are the restocking cohort. Trees
    // removed for a road, a building or a safety clearance are not counted.
    internal bool ForestCanHarvest(int map,int cell){
        var m=Maps[map];var trees=Trees(map);
        int patch=ForestPatch(m,cell),x=patch%m.Width,y=patch/m.Width,balance=0;
        for(int row=y;row<Math.Min(m.Height,y+ForestPatchSide);row++)
        for(int col=x;col<Math.Min(m.Width,x+ForestPatchSide);col++){
            int k=row*m.Width+col;
            if(m.Cells[k]!=(byte)Ground.Wood||!trees.TryCollisionRoot(k,out var tree,ignoreFelling:true)||tree.Garden)continue;
            balance+=m.FelledTrees?.ContainsKey(k)==true?-1:1;
        }
        return balance>=2;
    }

    void MarkFelledTree(int map,int cell){
        var m=Maps[map];
        int months=MinForestMonths+(int)(IdentityRoll(m.Seed,cell,77201)%(MaxForestMonths-MinForestMonths+1));
        long ready=((Tick+Month-1)/Month+ForestMonths(months))*Month;
        (m.FelledTrees??=[]).Add(cell,ready);
        m.ForestRevision++;
    }

    readonly HashSet<int> plantingForest=[],blockedForest=[];
    readonly List<int> ripeForest=[];
    void GrowForest(){
        for(int map=0;map<Maps.Length;map++){
            var m=Maps[map];
            if(m.FelledTrees is not {Count:>0} felled)continue;
            ripeForest.Clear();
            foreach(var (cell,due) in felled)if(due<=Tick)ripeForest.Add(cell);
            if(ripeForest.Count==0)continue;
            plantingForest.Clear();blockedForest.Clear();
            var trees=Trees(map);
            foreach(int cell in ripeForest){
                // Mature trees draw from the same regional stock shown in the world bar.
                // Check all mature roots before spending stock so a blocked tree never starves its neighbours.
                felled.Remove(cell);
                if(m.Cells[cell]==(byte)Ground.Wood&&trees.TryCollisionRoot(cell,out var tree)&&!tree.Garden)
                    plantingForest.Add(cell);
            }
            // A mature root is tested against current feet and committed
            // movements before it is made solid for the next walk plan.
            if(plantingForest.Count>0)ProtectFeet(map,plantingForest,blockedForest);
            foreach(int cell in blockedForest)felled.Add(cell,Tick+Month);
            int restored=0;
            foreach(int cell in ripeForest){
                if(!plantingForest.Contains(cell)||blockedForest.Contains(cell))continue;
                if(m.Harvest==0){felled.Add(cell,Tick+Month);continue;}
                m.Harvest--;restored++;
            }
            if(felled.Count==0)m.FelledTrees=null;
            if(restored>0)m.ForestRevision++;
        }
    }
}
