using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

// --capture=... --scenario=field-eight. Start with eight real mine mouths,
// then inspect the other motions with the game's normal atlas and shader.
public partial class Main {
    int headingSheet=-1;
    static readonly string[] HeadingNames=["北","东北","东","东南","南","西南","西","西北"];
    static readonly string[] FieldTitles=["游水","呼救","招呼","调息","营造","押运","守望","接应","候班","作揖","研读","行笔"];
    bool captureStrikes;
    int strikePhase;
    void SetStrikePhase(int frame){
        double t=world.Get(1)!.Since+(frame+.15)*World.TickRate/24d;
        world.Tick=(long)t;carry=t-world.Tick;
    }
    void FieldHeadingTest(){
        try{
            int f=captureFrame++;
            if(f==0)captureStrikes=OS.GetCmdlineUserArgs().Contains("--all-strikes");
            if(f is >0 and <=8){
                var actor=world.Get(1)!;
                var side=(Facing)(f-1);
                if(captureStrikes){
                    if(rendered.Count!=1||!Swings(actor)||!scenery.Any(p=>p.Ore?.Site==actor.InMine&&!p.Entrance&&Reveal(p)))
                        throw new InvalidOperationException($"lost occlusion at {side} frame {strikePhase}");
                    Snapshot($"work-{f-1}-{strikePhase:00}");
                    if(strikePhase==21)Snapshot($"mine-{f-1}");
                    if(++strikePhase<32){
                        captureFrame--;SetStrikePhase(strikePhase);QueueRedraw();return;
                    }
                    strikePhase=0;
                }
                Expect(rendered.Count==1&&Swings(actor)&&FieldHeading(actor,FieldCycle.Mine,rendered[0].v,actor.Facing)==side,
                    "working miner faces "+side);
                var peak=scenery.Single(p=>p.Ore?.Site==actor.InMine&&!p.Entrance);
                Expect(peak.Foot.Y>rendered[0].v.Y&&Covers(peak,rendered[0].v-new V(0,6)*PersonSize)&&Reveal(peak),
                    "miner inside translucent peak "+side);
                Expect(focusContact is {} tip&&!scenery.Any(p=>p.Foot.Y>rendered[0].v.Y&&Covers(p,tip)&&!Reveal(p)),
                    "visible strike point "+side);
                if(!captureStrikes)Snapshot($"mine-{f-1}");
            }else if(f is >8 and <=40){
                int slot=f-9;
                Snapshot($"sheet-{slot/8}-{slot%8}");
                if(slot%8==7)Expect(batch.PeopleSubmitted==24,"three actions in eight headings "+slot/8);
            }
            if(f<8){
                FieldStage(23);
                int[] toward=[5,3,6,0,4,2,7,1];
                var m=world.Maps[0];
                var mine=SetVein(Crop,toward[f],3);
                var a=Artisan(world.Cell(mine.Mouth),26,66);
                var mouth=CellScreen(m,world.Cell(mine.Mouth));
                var heading=(Facing)f;
                a.QueueMine=mine.Site;
                Expect(FieldHeading(a,FieldCycle.Wait,mouth,a.Facing)==heading,"queue "+heading);
                a.QueueMine=-1;
                sentries[a.Id]=mine;
                Expect((int)FieldHeading(a,FieldCycle.Watch,mouth,a.Facing)==(f+4)%8,"guard "+heading);
                sentries.Clear();
                a.Water=new(){Shore=Crop,Stamina=30};
                Expect(FieldHeading(a,FieldCycle.Swim,mouth,a.Facing)==heading,"water step "+heading);
                a.Water=null;
                var (px,py)=m.Point(Crop);
                Expect(Motion.Direction(px-a.X,py-a.Y)==heading,"reach "+heading);
                Expect(world.QueueShift(a,mine,true),"enter mine "+heading);
                world.Advance(1);zoom=4;Select(a.Id,true);toastLife=0;
                SetStrikePhase(captureStrikes?0:21);
            }else if(f<40)headingSheet=f-8;
            else if(f<=52){
                headingSheet=-1;
                if(f>40){
                    var p=scenery.Single(p=>p.Ore?.Site==world.Get(1)!.InMine&&!p.Entrance);
                    Expect(p.PeakType==f-41&&Reveal(p)&&agents.Count==1,"occlusion on peak "+p.PeakType);
                }
                int k=f-40;
                if(k<12){
                    int seed=Enumerable.Range(1,1024).First(n=>((Mix(Crop,n)>>13)%12)==k);
                    FieldStage(seed);var mine=SetVein(Crop,6,k%4);
                    var a=Artisan(world.Cell(mine.Mouth),29,66);
                    if(!world.QueueShift(a,mine,true))throw new Exception("admission");
                    world.Advance(1);zoom=3;Select(a.Id,true);toastLife=0;
                }else{
                    FieldStage(23);var mine=SetVein(Crop,6,3);
                    var a=Artisan(world.Cell(mine.Mouth),26,66);
                    var b=Artisan(world.Cell(mine.Mouth),73,90);
                    if(!world.QueueShift(a,mine,true)||!world.QueueShift(b,mine,true))throw new Exception("paired admission");
                    world.Advance(1);zoom=4;world.Star(a);Select(a.Id);Track(a);toastLife=0;
                }
            }else if(f==53){
                Expect(agents.Count==0&&following==0&&selected==1,"favourite hidden before following");
                Snapshot("before");Click(1006,248);
            }else if(f<=85){
                Expect(rendered.Count==1&&rendered[0].id==1&&Swings(world.Get(1)!),"single followed worker "+(f-54));
                Snapshot($"strike-{f-54:00}");
                if(f==85)Click(1006,248);
            }else{
                Expect(selected==1&&following==0&&agents.Count==0&&world.Mines.Values.Single().Workers.Count==2&&
                    !scenery.Any(p=>p.Ore!=null&&Reveal(p)),"hidden after unfollow with occupancy intact");
                Snapshot("after");
                GD.Print("FIELD EIGHT COMPLETE");running=false;GetTree().Quit();return;
            }
            if(f is >=53 and <85)SetStrikePhase(f-53);
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FIELD EIGHT FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawHeadingSheet(){
        floor.Visible=false;
        int group=headingSheet/8,frame=headingSheet%8;
        EnsureWardrobe();
        Fill(0,0,1440,900,new Color("e8e7d6"));
        Fill(0,0,1440,100,dark);
        T(38,64,"问仙  ·  山野行止",34,gold,-1,0,true);
        T(1400,61,$"八向动作    /    {group+1:00}     第 {frame+1} 帧",21,white,-1,2);
        for(int d=0;d<8;d++)T(200+d*160,145,HeadingNames[d],21,jade,136,1);
        for(int i=0;i<3;i++){
            int y=168+i*235;
            Fill(22,y,1396,226,i%2==0?new Color("f6f2e3"):new Color("dedfce"));
            T(74,y+124,FieldTitles[group*3+i],25,ink,88,1,true);
        }
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<3;i++){
            int cycle=group*3+i;
            var look=cycle%2==0?new Attire('P',66,0,'P'):new Attire('D',68,0,'D');
            for(int d=0;d<8;d++){
                var foot=new V(200+d*160,359+235*i-(cycle is 0 or 1?37:cycle==3?17:0));
                batch.Draw(art.Shade,foot,2.1f,new Color("27493b45"));
                if(cycle==(int)FieldCycle.Rescue){
                    Sky.Begin(foot,4.22f);
                    Sky.Person(Sky.Model(look,2),look.Dye,false,null,FlightStage.Camera(Mathf.Pi*d/4),
                        Vector3.Zero,AirPose.Reach(32,frame*2));
                    Sky.Submit(batch);
                    continue;
                }
                DrawLand(look,2,foot,4.22f,d*Mathf.Pi/4,AirPose.Field((FieldCycle)cycle,frame));
            }
        }
        batch.Flush();
    }
}
