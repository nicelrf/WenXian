using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    readonly List<(string Label,int Cell,float Zoom)> oreViews=[];
    void OreFieldProbe(){
        if(++captureFrame%10!=0)return;
        try{
            if(probeStep==0){
                seed=56872898;
                var land=Region.Generate(seed,0,5000,5000);
                world=new World(seed,0,rules,maps:[land],greatWild:true);
                EnterWorld();Speed(0);toastLife=0;pointer=new(20,425);
                var cells=world.Mines.Values.Select(v=>world.Cell(v.Site)).ToArray();
                GD.Print($"ORE FIELD seed={seed} {land.Width}x{land.Height} count={cells.Length} density={world.C("mineDensity")}");
                File.WriteAllLines(Path.Combine(capture,"sites.csv"),cells.Select(k=>$"{k%land.Width},{k/land.Width}"));
                oreViews.Add(("01-overview",-1,Fit(land)));
                SelectOreViews(land,cells);
                // Match the small grove on the reported hillside, without
                // depending on gate placement (gates avoid new mine mouths).
                oreViews.Add(("05-hillside",1260*land.Width+2707,.076f));
                oreViews.Add(("06-range",1276*land.Width+2828,.034f));
                var hills=new Region.Foothills(land);
                var inner=world.Mines.Values.Where(v=>!hills.Edge(world.Cell(v.Site))).ToArray();
                GD.Print($"ORE LOCATIONS edge={cells.Length-inner.Length} interior={inner.Length}");
                Expect(inner.Length>0&&inner.All(v=>v.Grade>=2),"rare interior deposits only");
                var rare=inner[0];
                int peak=world.Cell(rare.Site);
                GD.Print($"INTERIOR {rare.Name} ({peak%land.Width},{peak/land.Width})");
                oreViews.Add(("07-interior",peak,.14f));
                oreViews.Add(("08-valley",world.Cell(rare.Mouth),.66f));
            }else{
                var (name,cell,scale)=oreViews[probeStep-1];
                var m=world.Maps[current];
                var visible=resourcePins.Take(pinCount).Where(p=>p.Bounds.HasArea()&&p.Sign<=MapSign.Spent).ToArray();
                int mines=visible.Sum(p=>p.Count);
                GD.Print($"VIEW {name} center=({cell%m.Width},{cell/m.Width}) zoom={scale:F6} represented={mines} icons={visible.Length}");
                Expect(world.Tick==0&&world.People.Count==0&&current==0&&Math.Abs(zoom-scale)<.00001f,"paused at creation, intended zoom");
                if(cell<0)Expect(mines==world.Mines.Count,"all ore represented at overview");
                if(name=="04-barren")Expect(mines==0,"no ore in the barren view");
                Snapshot(name);
                if(probeStep==oreViews.Count){
                    GD.Print("ORE FIELD COMPLETE");running=false;GetTree().Quit();return;
                }
            }
            var next=oreViews[probeStep++];
            zoom=next.Zoom;camera=next.Cell<0?Vector2.Zero:MapPoint(world.Maps[current],next.Cell);
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ORE FIELD FAILED ",e);running=false;GetTree().Quit(2);}
    }

    // Only select camera positions. Use the same zoom, the same world and
    // real mountains in every view, including the one with no mines.
    void SelectOreViews(Region m,int[] sites){
        const float scale=.076f;
        int rich=-1,sparse=-1,bare=-1,best=0,poorRock=0,bareRock=0;
        for(int y=300;y<m.Height-300;y+=32)for(int x=300;x<m.Width-300;x+=32){
            int k=y*m.Width+x;
            if(m.Cells[k]!=(byte)Ground.Peak)continue;
            int rocks=0,hits=0,outside=0;
            for(int i=-240;i<=240;i+=16)for(int j=-240;j<=240;j+=16)
                if(m.Cells[k+(i+j)/2+(j-i)/2*m.Width]==(byte)Ground.Peak)rocks++;
            foreach(int c in sites){
                int dx=c%m.Width-x,dy=c/m.Width-y;
                int a=Math.Abs(dx-dy),b=Math.Abs(dx+dy);
                if(a<268&&b<253)hits++;
                if(a<315&&b<325)outside++;
            }
            if(hits>best){best=hits;rich=k;}
            if(hits is >=2 and <=4&&outside<=5&&rocks>poorRock){poorRock=rocks;sparse=k;}
            if(outside==0&&rocks>bareRock){bareRock=rocks;bare=k;}
        }
        Expect(rich>=0&&sparse>=0&&bare>=0,"three distinct mountain views");
        oreViews.Add(("02-rich",rich,scale));
        oreViews.Add(("03-sparse",sparse,scale));
        oreViews.Add(("04-barren",bare,scale));
    }
}
