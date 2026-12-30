using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    void LifeScene(int scene){
        if(scene==3){
            CourtWorld(10);
            world.Advance(World.Month*13);
            EnterWorld();Speed(0);ShowCompound(world.Sects[0]);toastLife=0;labels=false;
            var site=world.Sites[0];zoom=2.08f;camera=new V(site.X,site.Y+18);
        }else{
            HarbourScene();
            if(scene==1){zoom=3.5f;camera=new V(-95,-76);}
            if(scene==2){zoom=2.96f;camera=new V(101,82);}
        }
        var home=world.Sites[0];
        for(int i=0;i<4;i++){
            var a=world.SpawnOnLand(0,new BirthPlan{Woman=i%2==0,Roots=1});
            a.X=home.X+(i switch{0=>-11,1=>18,2=>-125,_=>60});
            a.Y=home.Y+(i switch{0=>27,1=>37,2=>20,_=>68});
            a.Facing=i%2==0?Facing.SouthEast:Facing.SouthWest;
            a.Act=i==2?Work.Meditate:Work.Rest;
        }
        pointer=new V(1375,65);
        lifeEnabled=true;flightSeason=int.MinValue;
        lifeClock=5.5;motionTime=lifeClock;
    }
    bool InFrame(WildArt k)=>(lifeKinds&(1u<<(int)k))!=0;
    void LifeReport(string title){
        GD.Print($"{title} sprites={lifeCount}, kinds={string.Join(",",Enum.GetValues<WildArt>().Where(InFrame))} pools={shoals.Count}, trees={branches.Count}, bank={banks.Count}, people={agents.Count}");
        for(int i=0;i<shoals.Count;i++){
            var pool=shoals.Items[i];
            GD.Print($"pool {pool.At} depth={pool.Size} phase={Portion(pool.Seed)*37}");
        }
        Snapshot(title);
    }
    void WildLifeTest(){
        try{
            QueueRedraw();
            if(command=="life-bench"){LifeTiming();return;}
            if(command=="life-film"){LifeFilm();return;}
            if(++captureFrame%5!=0)return;
            switch(++probeStep){
                case 1:LifeScene(0);savedState=Storage.Hash(world);break;
                case 2:
                    LifeReport("harbour");
                    Expect(lifeCount is >0 and <=155&&InFrame(WildArt.Crane)&&InFrame(WildArt.Koi)&&InFrame(WildArt.Butterfly),"cranes, koi, butterflies within budget");
                    Expect(Math.Abs(PersonSize-.60f*zoom*1.16f)<.001&&rendered.Any(r=>ActorAt(r.v-V.Down*18*PersonSize)==r.id),"60% and pickable in front of building");
                    Expect(lifeClock==5.5&&Storage.Hash(world)==savedState,"pause freezes embellishments and simulation");
                    lifeClock=19.5;break;
                case 3:Expect(InFrame(WildArt.Swallow)&&Storage.Hash(world)==savedState,"swallows, same simulation");Press(Key.F3);break;
                case 4:Snapshot("settings");Click(1037,345);break;
                case 5:
                    Expect(!lifeEnabled&&!HasChanges(),"F3 local switch without dirty rules");
                    lifeEnabled=true;LoadDisplaySettings();Expect(!lifeEnabled,"reload local preference");
                    Press(Key.Escape);break;
                case 6:
                    Expect(view==Page.Game&&lifeCount==0&&!lifeVisible&&shoals.Count==0,"no draw or site collection when disabled");
                    Press(Key.F3);break;
                case 7:Click(1037,345);break;
                case 8:Press(Key.Escape);break;
                case 9:
                    Expect(lifeEnabled&&lifeCount>0,"resume decoration");
                    world=Storage.Decode(Storage.Encode(world),rules);
                    Expect(Storage.Hash(world)==savedState,"save round trip");
                    world.Advance(2);Expect(world.Tick==2,"continue current save");
                    LifeScene(1);break;
                case 10:LifeReport("garden");Expect(InFrame(WildArt.Leaf)&&InFrame(WildArt.Butterfly),"petals and butterflies on planted peach");LifeScene(2);break;
                case 11:{
                    LifeReport("waters");
                    var leader=shoals.Items.Take(shoals.Count).OrderByDescending(s=>s.Size).First();
                    lifeClock=1.5*Math.PI/(leader.Size==2?.59:.94)-Portion(leader.Seed)*37;
                    while(lifeClock<0)lifeClock+=4*Math.PI/(leader.Size==2?.59:.94);
                    break;
                }
                case 12:Expect(InFrame(WildArt.Jump),"koi leap at turn");LifeReport("leap");lifeClock=70.7;break;
                case 13:
                    Expect(InFrame(WildArt.Star),"occasional meteor");
                    world.Reshape(0,Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray());break;
                case 14:
                    Expect(!InFrame(WildArt.Koi)&&shoals.Count==0&&banks.Count==0&&fallsSites.Count==0,"edit removes water effects");
                    LifeScene(3);break;
                case 15:LifeReport("court");zoom=.27f;break;
                case 16:
                    Expect(!lifeVisible&&lifeCount==0,"skip overview");
                    FieldStage(23,true);lifeClock=5;break;
                case 17:
                    Expect(world.Wild&&lifeCount>0&&auraSites.Count>0,"wilderness anchors");
                    LifeReport("wilderness");
                    for(int i=0;i<400;i++)world.SpawnAt(0,Crop);
                    break;
                case 18:
                    // Outdoor spacing can push people off the viewport at 3×.
                    // Check the decoration budget against the actual visible crowd.
                    GD.Print($"near crowd, visible={agents.Count}, sprites={lifeCount}");
                    Expect(world.People.Count==400&&agents.Count is >0 and <=400,"near view of dispersed group");
                    zoom=.57f;break;
                case 19:
                    GD.Print($"wide crowd, visible={agents.Count}, sprites={lifeCount}");
                    Expect(agents.Count==400&&lifeCount is >0 and <=44&&!InFrame(WildArt.Koi),"limit sprites for crowds");
                    for(int i=400;i<1200;i++)world.SpawnAt(0,Crop);
                    break;
                case 20:
                    Expect(agents.Count==1200&&lifeCount==0&&!lifeVisible,"no decoration at 1200");
                    GD.Print("WILD LIFE COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){
            lifeFilmStream?.Dispose();
            GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);
        }
    }
    ulong lifeLast;
    readonly List<int> lifeSamples=[];
    int lifePeak;
    void LifeTiming(){
        const int frames=420,warm=50,period=warm+frames;
        int round=captureFrame/period,frame=captureFrame++%period;
        ulong now=Time.GetTicksUsec();
        if(frame==0&&round>0){
            lifeSamples.Sort();
            GD.Print($"AB {round} pan={round>8} enabled={lifeEnabled} fps={1000000/lifeSamples.Average():F2} mean_ms={lifeSamples.Average()/1000:F3} median_ms={lifeSamples[frames/2]*.001:F3} p95_ms={lifeSamples[frames*95/100]*.001:F3} peak_items={lifePeak}");
            Expect(lifeEnabled?lifePeak is >0 and <=155:lifePeak==0,"batch budget");
            if(round==16){GD.Print("LIFE BENCH COMPLETE");running=false;GetTree().Quit();return;}
        }
        if(round==0&&frame==0){LifeScene(0);Engine.MaxFps=0;}
        if(frame==0){lifeEnabled=round%8 is 1 or 2 or 4 or 7;lifeSamples.Clear();lifePeak=0;}
        if(frame>=warm){lifeSamples.Add((int)(now-lifeLast));lifePeak=Math.Max(lifePeak,lifeCount);}
        if(round>=8)camera=new V(-5+125*MathF.Sin(frame*.02f),-55+83*MathF.Cos(frame*.02f));
        lifeClock=2+frame/60d;motionTime=lifeClock;
        lifeLast=now;
    }
    FileStream? lifeFilmStream;
    void LifeFilm(){
        const int frames=24*7,warm=6;
        int shot=captureFrame/(frames+warm),frame=captureFrame++%(frames+warm);
        if(frame==0){
            if(shot==0){
                lifeFilmStream=File.Create(Path.Combine(capture,"map.rgb"));
                Engine.MaxFps=0;
            }
            LifeScene(shot);
        }
        if(frame>=warm){
            using var image=GetViewport().GetTexture().GetImage();
            image.Convert(Image.Format.Rgb8);
            lifeFilmStream!.Write(image.GetData());
            if(frame==frames+warm-1){
                GD.Print($"SHOT {shot} done");
                if(shot==3){lifeFilmStream.Dispose();running=false;GetTree().Quit();}
            }
        }
        lifeClock=(shot switch{0=>2d,1=>15d,2=>9.5d,_=>3d})+Math.Max(0,frame-warm+1)/24d;
        motionTime=lifeClock;
    }
}
