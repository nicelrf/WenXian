namespace WenXian.Sim;

public enum Relief { Coast, Strait, Basin, Islands, Spine, River }

// Each parameter describes a local draft. The save stores the actual tiles,
// including any subsequent brush strokes, and never has to regenerate a map.
public readonly record struct Geography(int Sea,int Roughness,int Forest,int Mountains)
{
    public static Relief Shape(int seed)=> (Relief)new Random(seed^0x76147e21).Next(6);
    public static Geography Roll(int seed){
        var rng=new Random(seed^0x5724ac);
        var (sea,roughness)=Shape(seed) switch{
            Relief.Islands=>(rng.Next(63,76),rng.Next(76,101)),
            Relief.Spine=>(rng.Next(49,69),rng.Next(20,69)),
            Relief.River=>(rng.Next(34,48),rng.Next(15,60)),
            Relief.Strait=>(rng.Next(43,63),rng.Next(27,78)),
            Relief.Basin=>(rng.Next(42,63),rng.Next(20,68)),
            _=>(rng.Next(36,60),rng.Next(12,85))
        };
        return new(sea,roughness,rng.Next(20,56),rng.Next(6,20));
    }
}

public sealed partial class Region
{
    // Reusable, smoothly interpolated noise. All wavelengths are in local cells.
    sealed class Noise(Random rng,int width,int height,int scale){
        readonly int stride=width/scale+2;
        readonly float[] nodes=Enumerable.Range(0,(width/scale+2)*(height/scale+2))
            .Select(_=>rng.NextSingle()*2-1).ToArray();
        static float Ease(float v)=>v*v*(3-2*v);
        public float At(float x,float y){
            float u=x/scale,v=y/scale;
            int a=(int)u,b=(int)v,i=b*stride+a;
            u=Ease(u-a);v=Ease(v-b);
            return (1-v)*(nodes[i]*(1-u)+nodes[i+1]*u)+v*(nodes[i+stride]*(1-u)+nodes[i+stride+1]*u);
        }
    }
    // Rank the field instead of relying on a fixed height cutoff. Works even
    // on small maps where a low-frequency octave can be almost flat.
    static float Level(ReadOnlySpan<float> values,int percentile){
        if(percentile<=0)return float.NegativeInfinity;
        if(percentile>=100)return float.PositiveInfinity;
        const int bins=4096;
        var hist=new int[bins];
        int count=0;
        foreach(float value in values)if(float.IsFinite(value)){
            hist[Math.Clamp((int)MathF.Floor(value*512)+bins/2,0,bins-1)]++;count++;
        }
        int remaining=(int)((long)count*percentile/100);
        for(int i=0;i<bins;i++)if((remaining-=hist[i])<0)return (i-bins/2)/512f;
        return float.PositiveInfinity;
    }
    void Sculpt(int sea,int roughness,int forest,int mountains){
        var defaults=Geography.Roll(Seed);
        var relief=Geography.Shape(Seed);
        sea=sea<0?defaults.Sea:Math.Clamp(sea,25,78);
        forest=forest<0?defaults.Forest:Math.Clamp(forest,0,100);
        mountains=mountains<0?defaults.Mountains:Math.Clamp(mountains,0,35);
        float broken=(roughness<0?defaults.Roughness:Math.Clamp(roughness,0,100))*.01f;
        int w=Width,h=Height,n=w*h,span=Math.Min(w,h);
        var rng=new Random(Seed^0x51ea13);
        int pitch=Math.Max(6,(int)(span/(2.2f+broken*4.2f)));
        int padding=span/5+2;
        Noise Layer(int size)=>new(rng,w+2*padding,h+2*padding,Math.Max(2,size));
        var east=Layer(span/6);var south=Layer(span/6);
        var shape=Layer(pitch);var shelf=Layer(span/3);
        var detail=new List<Noise>();
        for(int scale=pitch/2;scale>=2;scale/=2)detail.Add(Layer(scale));
        using var elevation=new Scratch<float>(n);
        using var rockField=new Scratch<float>(n);
        using var moisture=new Scratch<float>(n);
        var heights=elevation.Data;
        var ridge=Layer(span/5);var ridgeDetail=Layer(span/13);
        var rain=Layer(span/6);var grove=Layer(span/15);var fleck=Layer(span/37);
        var stone=rockField.Data;var wet=moisture.Data;
        float cx=.3f+.4f*rng.NextSingle(),cy=.3f+.4f*rng.NextSingle();
        float wind=rng.NextSingle()*2-1;
        float axis=rng.NextSingle()*MathF.Tau,cos=MathF.Cos(axis),sin=MathF.Sin(axis);
        float phase=rng.NextSingle()*MathF.Tau,channel=.035f+.044f*rng.NextSingle();
        float edgeWidth=.12f+.13f*rng.NextSingle();
        // Noise tables are complete before the rows run independently. No
        // shared random draws, including when a large map uses several cores.
        void Row(int y){
          for(int x=0;x<w;x++){
            int i=y*w+x;
            float u=x+padding+east.At(x,y)*span*.086f,v=y+padding+south.At(x,y)*span*.086f;
            float dx=u/w-padding/(float)w-cx,dy=v/h-padding/(float)h-cy;
            float inland=Math.Max(0,1-(dx*dx+dy*dy)*8);
            float edge=Math.Min(Math.Min(x,w-1-x),Math.Min(y,h-1-y))/(span*edgeWidth);
            // Seeded tectonic axes, bent by the same continuous displacement as
            // the coast. Axes are in relative coordinates even on narrow maps.
            float px=dx+(cx-.5f)*.65f,py=dy+(cy-.5f)*.65f;
            float along=px*cos+py*sin,across=py*cos-px*sin;
            float radius=MathF.Sqrt(along*along*.8f+across*across*1.2f);
            float bend=across+.065f*MathF.Sin(phase+along*11);
            float large=relief switch{
                Relief.Strait=>.58f*inland-3.2f*Math.Max(0,1-Math.Abs(bend)/(channel*2.4f)),
                Relief.Basin=>1.24f-5*Math.Abs(radius-.32f)-2*Math.Max(0,1-radius/(channel+.15f)),
                Relief.Islands=>.56f*inland+.27f*MathF.Cos(bend*39+phase),
                Relief.Spine=>1.7f-5.6f*Math.Abs(bend)-along*along*2.2f,
                Relief.River=>.95f*inland-3.6f*Math.Max(0,1-Math.Abs(bend)/.025f),
                _=>inland*(1.27f-broken*.42f)
            };
            float z=shape.At(u,v)+shelf.At(u,v)*.54f+large;
            float amp=.47f;
            foreach(var layer in detail){z+=layer.At(u,v)*amp;amp*=.59f;}
            float fall=Math.Max(0,1-edge);
            heights[i]=edge==0?float.NegativeInfinity:z-2.45f*fall*fall;
            // Fold a separate height field into chains. Forests follow broader
            // rain bands, with fine local breaks, rather than tracing the coast.
            float crag=ridgeDetail.At(u,v),grain=fleck.At(x,y);
            stone[i]=.28f*z+.18f*grain+.18f*crag-Math.Abs(ridge.At(u,v)+crag*.36f)*1.6f;
            wet[i]=rain.At(u,v)+.58f*grove.At(u,v)+.26f*grain+dy*wind;
          }
        }
        if(n>=250_000)Parallel.For(0,h,new ParallelOptions{MaxDegreeOfParallelism=6},Row);
        else for(int y=0;y<h;y++)Row(y);
        Cells=new byte[n];
        float water=Level(heights.AsSpan(0,n),sea);
        for(int i=0;i<n;i++)if(heights[i]>water)Cells[i]=1;
        EnsureIslands(span,rng);
        // Keep a walkable rim around mountain ranges, including narrow capes.
        for(int i=0;i<n;i++){
            if(!Land(i)){wet[i]=float.NegativeInfinity;stone[i]=float.NegativeInfinity;continue;}
            if(!Land(i-1)||!Land(i+1)||!Land(i-w)||!Land(i+w))stone[i]=float.NegativeInfinity;
        }
        float rock=Level(stone.AsSpan(0,n),100-mountains),wood=Level(wet.AsSpan(0,n),100-forest);
        for(int i=0;i<n;i++)if(Cells[i]!=0)
            Cells[i]=(byte)(stone[i]>=rock?3:wet[i]>=wood?2:1);
        if(mountains>0)CarveValleys();
    }

    void EnsureIslands(int span,Random rng){
        // Sample open water by distance to the nearest shore. An irregular
        // offshore cluster remains detached even on very continental rolls.
        int w=Width,h=Height;
        using var buffer=new Scratch<ushort>(Cells.Length,true);
        var gap=buffer.Data;
        for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++){
            int c=x+w*y;
            if(Cells[c]==0)gap[c]=(ushort)(Math.Min(gap[c-1],gap[c-w])+1);
        }
        int center=-1,best=0;
        for(int y=h-2;y>0;y--)for(int x=w-2;x>0;x--){
            int c=x+w*y;
            gap[c]=(ushort)Math.Min(gap[c],Math.Min(gap[c+1],gap[c+w])+1);
            if(gap[c]>best){best=gap[c];center=c;}
        }
        if(best<4)return;
        float r=Math.Min(span*(.048f+rng.NextSingle()*.05f),(best-1)*.54f);
        float phase=rng.NextSingle()*6.28f;
        int lobes=rng.Next(2,6);
        for(int y=-best;y<=best;y++)for(int x=-best;x<=best;x++){
            if(Math.Abs(x)+Math.Abs(y)>=best-1)continue;
            float a=MathF.Atan2(y,x);
            float radius=r*(1+.25f*MathF.Sin(lobes*a+phase)+.17f*MathF.Cos(2*a-phase)+.14f*rng.NextSingle());
            if(x*x+y*y<=radius*radius)Cells[center+x+y*w]=1;
        }
    }
}
