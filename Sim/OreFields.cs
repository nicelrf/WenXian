namespace WenXian.Sim;

public sealed partial class Region {
    // Broad mineral belts, broken into smaller pockets along the actual ridges.
    // The same field is sampled at every density. Zero is always barren.
    internal sealed class OreField {
        readonly Noise belt,pocket,detail;
        internal OreField(Region m){
            var rng=new Random(m.Seed^0x39a71c6);
            int span=Math.Clamp(Math.Min(m.Width,m.Height)/4,42,270);
            belt=new(rng,m.Width,m.Height,span);
            pocket=new(rng,m.Width,m.Height,span/3);
            detail=new(rng,m.Width,m.Height,Math.Max(9,span/9));
        }
        internal float Richness(int x,int y)=>Math.Clamp(
            .20f+.76f*belt.At(x,y)+.40f*pocket.At(x,y)+.18f*detail.At(x,y),0,1);
    }

    internal IEnumerable<(int Peak,int Door,bool Interior)> NaturalOreSites(double density,HashSet<int> placed,HashSet<int> mouths){
        int limit=(int)Math.Round(Habitable/density,MidpointRounding.AwayFromZero);
        if(limit==0)yield break;
        var field=new OreField(this);
        var random=new Random(Seed^0x571df9);
        // Rolling once per peak prevents a long ridge from being filled by retries.
        // Maps with little habitable land get more draws per stretch of rock.
        // No island gets a guaranteed deposit.
        double small=15000d/(15000+Habitable);
        double rate=3200/density;
        const double maxBoost=2;
        int faces=0,edges=0;
        var foothills=new Foothills(this);
        List<(double Priority,int Peak,bool Interior)> candidates=[];
        for(int k=0;k<Cells.Length;k++){
            if(Cells[k]!=(byte)Ground.Peak||placed.Contains(k))continue;
            if(!OpenGround(Adjacent(k,0))&&!OpenGround(Adjacent(k,1))&&
               !OpenGround(Adjacent(k,2))&&!OpenGround(Adjacent(k,3)))continue;
            bool interior=!foothills.Edge(k);
            faces++;
            if(!interior)edges++;
            double strength=field.Richness(k%Width,k/Width);
            if(strength<=0)continue;
            // Keep lean stretches sparse even after concentrating sites on the rim.
            double weight=.0011+.060*strength*strength*(.6+.7*strength)+small*small*(.2+strength);
            double priority=random.NextDouble()/weight;
            if(interior)priority*=12;
            if(priority<rate*maxBoost)candidates.Add((priority,k,interior));
        }
        // Broad ranges have many more inward faces than exposed foothills.
        // Redistribute part of the lost opportunity without filling the rim.
        double boost=Math.Min(maxBoost,.9*Math.Sqrt(faces/(double)Math.Max(1,edges)));
        // Lower density takes a prefix of the same draws, including their order.
        candidates.Sort();
        const int minGap=30,bucket=80;
        Dictionary<(int,int),List<(int Peak,int Radius)>> buckets=[];
        var spacing=new Random(Seed^0x75a30d1);
        int rimMines=0,deep=0;
        foreach(var (priority,k,interior) in candidates){
            if(priority>=rate*boost)break;
            // Do not compensate for lost sites by adding more interior mines.
            if(interior&&deep*40>=rimMines)continue;
            int x=k%Width,y=k/Width,bx=x/bucket,by=y/bucket;
            double strength=field.Richness(x,y);
            int radius=minGap+(int)(spacing.NextDouble()*(bucket-minGap-32*strength)*(1-small));
            bool clear=true;
            for(int u=bx-1;u<=bx+1&&clear;u++)for(int v=by-1;v<=by+1;v++){
                if(!buckets.TryGetValue((u,v),out var group))continue;
                foreach(var prior in group){
                    int gap=Math.Max(prior.Radius,radius);
                    if(DistanceSquared(k,prior.Peak)<gap*gap){clear=false;break;}
                }
                if(!clear)break;
            }
            if(!clear)continue;
            int door=MineValley(k,mouths,true,foothills:foothills);
            if(door<0)continue;
            if(!buckets.TryGetValue((bx,by),out var list))buckets[(bx,by)]=list=[];
            list.Add((k,radius));mouths.Add(door);
            if(interior)deep++;else rimMines++;
            yield return (k,door,interior);
            if(--limit==0)yield break;
        }
    }
}
