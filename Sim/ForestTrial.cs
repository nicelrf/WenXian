namespace WenXian.Sim;

internal static class ForestTrial {
    internal const int Seed=418,Side=128;
    internal static (World World,Actor Founder,Sect Court) Found(Rules rules){
        var w=new World(Seed,0,rules,new(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["artisanRate"]=0,["shopChance"]=0,
            ["courtShare"]=0,["directPay"]=0,["courtAid"]=0,["settle"]=0
        },[Region.Generate(Seed,0,Side,Side)]);
        var m=w.Maps[0];
        int mid=Side/2*(Side+1);
        foreach(var (lo,hi) in TerrainBrush.Rows(m,mid,30))for(int c=lo;c<=hi;c++){
            if(m.Cells[c]!=(byte)Ground.Grass||Enumerable.Range(0,4).Any(d=>!m.OpenGround(m.Adjacent(c,d))))continue;
            if(w.NearbyLoggingTree(0,c,9,c)<0)continue;
            var p=w.SpawnAt(0,c,new BirthPlan{Roots=1});
            w.Promote(p,true);p.Stones=1000;p.Until=20*World.Year;
            if(!w.FoundSect(p))throw new InvalidOperationException($"自然山野的开宗地点不可用 {c}: {w.CanBuild(p,p.Site)}");
            var court=w.Leads(p)!;
            court.Stones=5000;
            if(w.NearbyLoggingTree(0,w.ActualCell(p),10,w.ActualCell(p))<0)
                throw new InvalidOperationException("开宗后附近没有可砍的林木");
            return (w,p,court);
        }
        throw new InvalidOperationException("没有找到相邻的草地、森林和开宗用地");
    }
    internal static (int Start,int Tree) ObstructedWalk(World w){
        var m=w.Maps[0];
        int mid=Side/2*(Side+1);
        foreach(var (lo,hi) in TerrainBrush.Rows(m,mid,30))for(int a=lo;a<=hi;a++){
            if(m.Cells[a]!=(byte)Ground.Grass)continue;
            var start=m.Point(a);
            if(!w.GroundClear(0,start.X,start.Y,start.X,start.Y))continue;
            foreach(var (left,right) in TerrainBrush.Rows(m,a,7))for(int b=left;b<=right;b++){
                if(m.DistanceSquared(a,b)<9||!m.Connected(a,b)||!w.LoggingTree(0,b,out _))continue;
                var end=m.Point(b);
                var obstacle=World.NaturalHit(m,w.Trees(0),start.X,start.Y,end.X,end.Y);
                if(obstacle.Tree&&obstacle.Cell!=b&&w.HouseClear(0,start.X,start.Y,end.X,end.Y)&&
                    m.LandSegment(start.X,start.Y,end.X,end.Y)&&w.GroundClear(0,end.X,end.Y,end.X,end.Y))return (a,b);
            }
        }
        throw new InvalidOperationException("没有找到由真实树干阻挡直线的自然林地");
    }
}
