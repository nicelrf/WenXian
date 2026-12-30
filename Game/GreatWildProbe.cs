using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    V wildSmallExtent;
    int groundSamples;
    void ProbeBossMesh(WildBeast beast,string phase){
        var origin=camera+(BeastFoot(beast)-new V(720,450))/zoom;
        var map=world.Maps[beast.Map];
        int count=0;
        var actor=world.Get(beast.Target);
        var hero=actor==null?default:world.MotionAt(actor);
        double near=double.PositiveInfinity;
        foreach(var offset in LiveWilds.GroundSamples(beast,zoom)){
            V at=origin+offset;
            if(!map.Land(map.CellAt(at.X,at.Y))||!world.GroundClear(beast.Map,at.X,at.Y,at.X,at.Y))
                throw new InvalidDataException($"兽体触地形 {beast.Name} {phase} {at}");
            if(actor!=null)near=Math.Min(near,Math.Sqrt(Math.Pow(hero.X-at.X,2)+4*Math.Pow(hero.Y-at.Y,2)));
            count++;
        }
        groundSamples+=count;
        Expect(count>100&&near>6,$"3D clearance {beast.Kind} {phase} points={count} actor={near:F1}");
    }
    double bossExpectedLoss;
    void StartBossTrial(int kind,bool approach=false){
        bossExpectedLoss=0;
        var m=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
        world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["escape2"]=400},[m],greatWild:true);
        var hero=world.SpawnAt(0,32*64+32,new BirthPlan{Name="沈砚",Roots=1});
        Expect(world.EditVital(hero,new(hero.Name,hero.Roots,2,Discipline.Spell,0,200,100,100,false))==""&&world.Possess(hero),"early core "+kind);
        foreach(var other in world.Mountains!.Beasts)other.NextStep=world.Tick+2000;
        var boss=world.Mountains.Beasts.Single(b=>b.Kind==kind);
        var terrain=world.Maps[1];
        int pos=world.Mountains.Dens[boss.Den].Cell;
        int distance=kind==4?-5:5;
        int target=approach?pos+distance-distance*terrain.Width:pos+4-(int)Math.Floor(Math.Sqrt(Math.Pow(World.WildReach(boss),2)-16))*terrain.Width;
        Expect(world.ControlMove(1,target)=="","pilot enters "+kind);
        world.Advance(hero.Until-world.Tick);
        hero.Bag.Papers.Clear();hero.Bag.Gear.Clear();
        // End staging after the pilot has landed. Everyone resumes normal movement.
        foreach(var other in world.Mountains.Beasts)other.NextStep=world.Tick+World.WildKinds[other.Kind].Pace;
        boss.Cell=boss.From=pos;boss.NextStep=world.Tick+1;
        EnterWorld();Speed(0);ViewWild(1,pos);zoom=1.35f;
        var at=terrain.Point(pos);camera=new V(at.X+80,at.Y+36);pointer=new V(1379,228);
    }
    void GreatWildTest(){
        if(captureFrame==0&&OS.GetCmdlineUserArgs().Contains("--remains"))remainsTrial=true;
        if(remainsTrial){CheckRemains();return;}
        if(captureFrame==0&&OS.GetCmdlineUserArgs().FirstOrDefault(x=>x.StartsWith("--bossduel=")) is {} direct&&
           int.TryParse(direct[11..],out int kindId)&&World.LesserBoss(kindId)){
            StartBossTrial(kindId,true);
            var at=world.MotionAt(world.Get(1)!);
            var start=world.Maps[1].Point(world.Mountains!.Beasts.Single(x=>x.Kind==kindId).Cell);
            zoom=1.65f;camera=new V((float)(at.X+start.X)*.5f,(float)(at.Y+start.Y)*.5f+8);
            world.Advance(1);
            Engine.MaxFps=60;command="play";QueueRedraw();
            GD.Print($"BOSS DUEL READY {kindId} {world.PossessedId} {World.BossArt(world.WildThreat(world.Get(1)!)!).Name}");
            return;
        }
        if(captureFrame==0&&OS.GetCmdlineUserArgs().FirstOrDefault(x=>x.StartsWith("--lair=")) is {} chosen&&
           int.TryParse(chosen[7..],out var species)&&WildStage.Rigged(species)){
            world=new(418,30,rules,maps:[Region.Generate(418,0,96,96)],greatWild:true);
            var b=world.Mountains!.Beasts.First(x=>x.Kind==species);
            var den=world.Mountains.Dens[b.Den];
            b.From=b.Cell=den.Cell;
            EnterWorld();Speed(0);ViewWild(b.Map,den.Cell);
            Engine.MaxFps=60;command="play";QueueRedraw();
            GD.Print($"WILDS LAIR READY {b.Kind} {b.Name} {den.Cell}");
            return;
        }
        if(++captureFrame%6!=0)return;
        try{
            int step=++probeStep;
            var p=world.Get(1);
            switch(step){
                case 1:ClickHome(0);break;
                case 2:Expect(view==Page.Create,"creation");Click(400,85);break;
                case 3:Click(525,167);break;
                case 4:Expect(draftBearings.Length==6&&!Compass.Cardinal(draftBearings[5]),"山界默认预览在空余斜向");break;
                case 5:
                    Expect(drafts.Count==5&&draftBearings.Skip(1).Take(4).All(Compass.Cardinal),"五张人界占中州和四正方位");
                    Snapshot("01-creation");Click(321,756);break;
                case 6:
                    Expect(world.GreatWildMap==5&&world.People.Count==0&&speed==0,"six maps on creation");
                    toastLife=0;Press(Key.M);break;
                case 7:Snapshot("02-compass");ClickBearing(5,false);break;
                case 8:
                    Expect(current==5,"select mountain");Press(Key.P);Press(Key.B);
                    Expect(!placing&&view==Page.Game,"placement and terrain restrictions");toastLife=0;break;
                case 9:Snapshot("03-valleys");Click(295,118);break;
                case 10:
                    Expect(view==Page.GreatWild,"open from map button");
                    Snapshot("04-dens");Click(908,760);break;
                case 11:Expect(current==5&&view==Page.Game,"view den");Snapshot("05-trail");Press(Key.Tab);break;
                case 12:{
                    Expect(current==0,"six-map cycle");
                    var human=world.Maps[0];var dest=human.FindLand(human.Cells.Length/2);
                    var actor=world.SpawnAt(0,dest,new BirthPlan{Name="柳秋辞",Roots=1});
                    Expect(world.EditVital(actor,new(actor.Name,actor.Roots,2,Discipline.Spell,0,100,100,100,false))=="","edit from human world");
                    world.Apply(rules,new(world.Config){["risk"]=0});
                    Select(1,true);Press(Key.R);Press(Key.Y);break;
                }
                case 13:
                    Expect(world.PossessedId==1&&view==Page.GreatWild,"possession opens Y");
                    Snapshot("06-travel");Click(1054,760);break;
                case 14:
                    Expect(p!.CrossingId!=0&&world.Area[p.Target]!=5,"斜向山界先飞往一张人界");
                    world.Advance(p.Until-world.Tick);
                    Expect(p.CrossingId!=0&&world.Area[p.Target]==5,"抵达中转界后继续入山");
                    world.Advance(p.Until-world.Tick);
                    zoom=2.45f;FocusControl(p);toastLife=0;break;
                case 15:
                    Expect(world.OnMap(p!)==5,"arrival");
                    Click(364,759);break;
                case 16:{
                    Expect(world.Mountains!.Foraged==1,"pick material from nest");
                    for(int i=0;i<120&&world.WildThreat(p!)?.Strike is null or 0;i++)world.Advance(1);
                    var b=world.WildThreat(p!)!;
                    Expect(b!=null&&b.Strike>world.Tick,"incoming strike");
                    world.Advance(Math.Max(0,b!.Strike-world.Tick-3));
                    zoom=2.4f;Track(p!);toastLife=0;break;
                }
                case 17:{
                    Snapshot("07-warning");
                    var beast=world.WildThreat(p!)!;
                    Press(Key.E);
                    var at=BeastFoot(beast)-V.Down*13*zoom;
                    Click(at.X,at.Y);
                    break;
                }
                case 18:
                    Expect(world.Mountains!.Fighters[1].NextAttack>world.Tick,"left click attacks beast");
                    Expect(world.Mountains.Fighters[1].Evade>world.Tick,"E dodge");
                    world.Advance(3);toastLife=0;break;
                case 19:
                    Snapshot("08-fight");savedState=Storage.Hash(world);
                    world=Storage.Decode(Storage.Encode(world),rules);
                    Expect(Storage.Hash(world)==savedState,"save and load with player inside");
                    EnterWorld();Speed(0);FocusControl(world.Get(1)!);break;
                case 20:Click(813,756);break;
                case 21:
                    Expect(p!.CrossingId!=0,"real return crossing");
                    world.Advance(p.Until-world.Tick);
                    Expect(world.OnMap(p)==world.Area[world.Crossings[1].From]&&world.Mountains!.Returned==1&&world.Crossings.Count==3,"回到入山前的最后一张人界");Press(Key.Y);break;
                case 22:Snapshot("09-return");Click(700,192);break;
                case 23:Click(406,438);break;
                case 24:
                    Expect(wildPick==20&&world.Mountains!.Dens[wildPick].Kind==17,"view kite post");Snapshot("10-kite");Click(898,755);break;
                case 25:Snapshot("11-kite-land");Press(Key.Y);break;
                case 26:Press(Key.Escape);Press(Key.F3);break;
                case 27:ClickGroup("十万大山");break;
                case 28:Expect(group=="十万大山","settings group");Snapshot("12-settings");Click(174,794);break;
                case >=29 and <=36:{
                    int kind=step-29;
                    var d=world.Mountains!.Dens[(new[]{0,1,8,9,15,16,19,20})[kind]];
                    if(step>29)Snapshot("habitat-"+(kind-1));
                    ViewWild(5,d.Cell);break;
                }
                case 37:Snapshot("habitat-7");break;
                case 38:Press(Key.F1);break;
                case 39:Expect(view==Page.Help,"open guide");Click(205,741);break;
                case 40:{
                    Expect(helpSection==5,"open mountain and medicine guide");
                    Snapshot("13-guide");
                    var pack=world.Mountains!;
                    Expect(World.WildKinds.Count==13&&pack.Beasts.All(b=>World.WildKinds.ContainsKey(b.Kind))&&
                        pack.Dens.All(d=>World.WildKinds.ContainsKey(d.Kind)),"three guardians and ten patrol species only");
                    GD.Print($"WILDS ART {LiveWilds.ClipCount}/38 boss clips, {wildPieces.Count} landscape pieces");
                    Expect(wildPieces.Count==33&&LiveWilds.ClipCount==38,"final art completeness");
                    Press(Key.Escape);world.ReleasePossession();break;
                }
                case >=41 and <=52:{
                    int j=step-41;
                    int kind=(j/4) switch{0=>1,1=>4,_=>6};
                    var w=world.Mountains!;
                    var beast=w.Beasts.First(x=>x.Kind==kind&&x.Map==5&&x.Dead<0);
                    var den=w.Dens[beast.Den];var m=world.Maps[5];
                    if(j%4==0){
                        // Controlled staging for a close view even if every resident has walked away.
                        ViewWild(5,den.Cell);pointer=new V(1390,208);
                        beast.Cell=beast.From=den.Cell;
                        beast.Strike=beast.NextAttack=0;beast.Target=0;beast.Hit=-100;
                    }else if(j%4==1){
                        Expect(LiveWilds.ActionOf(beast) is 0 or 5,"guard pose");
                        Expect(!wildCaptionBoxes.Any(r=>r.Intersects(new Rect2(20,104,302+m.Name.Length*17,39))),"clear wild HUD "+kind);
                        ProbeBossMesh(beast,"guard");Snapshot("guardian-"+kind);
                        var r=beastBounds[beast.Id];
                        Expect(r.Size.X>110&&r.Size.Y>80&&r.HasPoint(BeastFoot(beast)-V.Down*18),"guard projection");
                        beast.From=den.Cell+1;beast.Stepped=world.Tick-4;
                        beast.NextStep=world.Tick+3;
                    }else if(j%4==2){
                        Expect(LiveWilds.ActionOf(beast)==WildRig.Patrol,"live patrol");
                        ProbeBossMesh(beast,"patrol");Snapshot("patrol-"+kind);beast.Target=1;world.Advance(1);
                    }else{
                        Expect(LiveWilds.ActionOf(beast)==WildRig.Chase,"live chase");
                        Snapshot("chase-"+kind);beast.Target=0;
                    }
                    break;
                }
                case 53:{
                    Press(Key.Y);wildPick=world.Mountains!.Dens.FindIndex(d=>d.Kind==6);wildDepth=wildPick/6;break;
                }
                case 54:{
                    Expect(view==Page.GreatWild&&LiveWilds.Active>=2,"live mountain panel");
                    Snapshot("14-bosses");break;
                }
                case >=55 and <=72:{
                    int test=step-55,kind=(test/6) switch{0=>1,1=>4,_=>6};
                    if(test%6==0){
                        // Actual possession and crossing. Stage one resident at detection range,
                        // then let WildTick acquire, pursue, wind up and hit with normal rules.
                        var land=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
                        world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["escape2"]=400},[land],greatWild:true);
                        var hero=world.SpawnAt(0,32*64+32,new BirthPlan{Name="沈砚",Roots=1});
                        Expect(world.EditVital(hero,new(hero.Name,hero.Roots,2,Discipline.Spell,0,200,100,100,false))==""&&world.Possess(hero),"test pilot");
                        var pack=world.Mountains!;
                        var resident=pack.Beasts.First(o=>o.Kind==kind);var nest=pack.Dens[resident.Den];
                        foreach(var other in pack.Beasts)other.NextStep=world.Tick+300;
                        var m=world.Maps[1];
                        int start=nest.Cell,finish=nest.Cell-5*m.Width+5;
                        Expect(world.ControlMove(1,finish)=="","lair flight");
                        world.Advance(hero.Until-world.Tick);
                        Expect(world.OnMap(hero)==1&&m.Land(start),"lair arrival");
                        resident.Cell=resident.From=start;resident.NextStep=world.Tick+1;
                        EnterWorld();Speed(0);ViewWild(1,nest.Cell);zoom=1.43f;var center=m.Point(nest.Cell);camera=new V(center.X+75,center.Y-12);
                        pointer=new V(1379,228);
                        break;
                    }
                    var beast=world.Mountains!.Beasts.First(o=>o.Kind==kind);
                    if(test%6==1){
                        world.Advance(1);
                        Expect(beast.Target==1&&beast.From!=beast.Cell,"real pursuit "+kind);
                    }else if(test%6==2){
                        world.Advance(5);
                    }else if(test%6==3){
                        Expect(LiveWilds.ActionOf(beast)==8,"in-game chase clip "+kind);
                        if(kind==6)Expect(beastBounds[beast.Id].Size.X>520,"extended serpent in pursuit");
                        ProbeBossMesh(beast,"pursuit");Snapshot("pursuit-"+kind);
                        for(int n=0;n<40&&beast.Strike==0;n++)world.Advance(1);
                        Expect(beast.Strike>world.Tick,"real warning "+kind);
                        world.Advance(beast.Strike-world.Tick-3);
                    }else if(test%6==4){
                        Expect(LiveWilds.ActionOf(beast)==World.BossArt(beast).Clip,"real windup animation "+kind);
                        ProbeBossMesh(beast,"warning");Snapshot("warning-"+kind);
                        var aim=beastBounds[beast.Id].GetCenter();
                        if(!LiveWilds.NearBody(beast,aim))aim=BeastFoot(beast)-V.Down*48*zoom;
                        Click(aim.X,aim.Y);
                        Expect(world.Mountains.Fighters[1].LastTarget==beast.Id,"live rig click "+kind);
                        string hash=Storage.Hash(world);
                        world=Storage.Decode(Storage.Encode(world),rules);
                        Expect(hash==Storage.Hash(world),"wake in territory "+kind);
                        world.Advance(3);pointer=new V(1380,230);
                    }else{
                        Expect(beast.Strike==0&&beast.NextAttack==world.Tick+Math.Max(5,world.I("roundTicks")-6)&&beast.Cast?.Impact==world.Tick,"impact "+kind);
                        ProbeBossMesh(beast,"impact");Snapshot("impact-"+kind);
                    }
                    break;
                }
                case >=73 and <=76:{
                    int n=step-73;
                    var dens=world.Mountains!.Dens.Where(d=>WildStage.Rigged(d.Kind)).ToArray();
                    Expect(dens.Length==3&&dens.Select(d=>d.Kind).Distinct().Count()==3&&world.Mountains.Beasts.Count(b=>b.Boss)==3,"three single-guardian sites");
                    if(n==0)world.ReleasePossession();
                    if(n>0){
                        var prior=dens[n-1];
                        int cuts=wildStack.Count(v=>v.Part?.Kind==prior.Kind);
                        Expect(cuts>=6,"assembled landmarks "+(n-1));
                        bool clear=true;
                        for(int j=0;j<wildCaptionBoxes.Count;j++)
                            for(int i=0;i<j;i++)clear&=!wildCaptionBoxes[i].Intersects(wildCaptionBoxes[j]);
                        Expect(clear,"separate wild captions "+(n-1));
                        Snapshot($"site-{n-1:00}-{prior.Kind}");
                    }
                    if(n<3){ViewWild(1,dens[n].Cell);zoom=1.13f;}
                    else {SwitchMap(1);zoom=.18f;}
                    break;
                }
                case 77:{
                    Expect(LiveWilds.Active==0,"distant map culls actor stages");
                    Snapshot("sites-valley");
                    break;
                }
                case >=78 and <=86:{
                    int j=step-78,k=(j/3) switch{0=>1,1=>4,_=>6};
                    if(j==0)world=new(418,0,rules,maps:[Region.Generate(418,0,64,64)],greatWild:true);
                    var boss=world.Mountains!.Beasts.Single(b=>b.Kind==k);
                    var den=world.Mountains.Dens[boss.Den];
                    if(j%3==0){
                        // Capture only. Same model/pose/zoom; no world tick or save at the old size.
                        ViewWild(1,den.Cell);zoom=1.65f;
                        var spot=world.Maps[1].Point(den.Cell);camera=new V(spot.X,spot.Y-56);
                        boss.Size/=3;
                    }else if(j%3==1){
                        wildSmallExtent=beastBounds[boss.Id].Size;Snapshot("scale-before-"+k);
                        boss.Size*=3;
                    }else{
                        var factor=beastBounds[boss.Id].Size/wildSmallExtent;
                        Expect(factor.DistanceTo(new V(3,3))<.0002f,$"same zoom 3x {k}, {factor.X:F4} x {factor.Y:F4}, body={boss.Size}");
                        ProbeBossMesh(boss,"same zoom");Snapshot("scale-after-"+k);
                    }
                    break;
                }
                case >=87 and <=119:{
                    // Three real uninterrupted rotations, no injected strikes or healing.
                    int row=(step-87)/11,stage=(step-87)%11;
                    int kind=row switch{0=>1,1=>4,_=>6};
                    if(stage==0){
                        StartBossTrial(kind);
                        break;
                    }
                    var chief=world.Mountains!.Beasts.Single(b=>b.Kind==kind);
                    if(stage==10){
                        Expect(view==Page.GreatWild&&wildPick==chief.Den,"boss arts panel "+kind);
                        Snapshot("arts-panel-"+kind);break;
                    }
                    int index=(stage-1)/3;
                    if(stage%3==1){
                        for(int frame=0;frame<42&&chief.Strike==0;frame++)world.Advance(1);
                        Expect(chief.Strike>world.Tick&&chief.Cast?.Index==index,"boss cast "+kind+"/"+index);
                        world.Advance(chief.Strike-world.Tick-3);
                    }else if(stage%3==2){
                        Expect(LiveWilds.ActionOf(chief)==World.BossArt(chief).Clip,"live cast clip "+kind+"/"+index);
                        ProbeBossMesh(chief,"tell");Snapshot($"art-{kind}-{index}");
                        for(int hit=0;chief.Strike>0&&hit<3;hit++){
                            // A chest injury from the previous pulse reduces the HP cap.
                            var actor=world.Get(1)!;
                            double hp=world.Stats(actor).Health;
                            var art=World.BossArt(chief);
                            world.Advance(chief.Strike-world.Tick-1);
                            var at=world.MotionAt(actor,1);
                            bool inside=false;
                            for(int zone=0;zone<World.ZoneCount(art);zone++){
                                var z=World.BossZone(world.Maps[1],chief,hit,zone);
                                if(!z.Contains(at.X,at.Y))continue;
                                if(World.Ram(art.Move)){
                                    double front=World.BossFront(chief);
                                    double d=(at.X-z.X)*Math.Cos(z.Angle)+2*(at.Y-z.Y)*Math.Sin(z.Angle);
                                    if(d<front-34||d>front+chief.Cast!.Drive+20)continue;
                                }
                                inside=true;
                            }
                            if(inside)bossExpectedLoss+=world.BossVitality/36*.25*art.Force/hp;
                            GD.Print($"CHECK REGION {kind}/{index}/{hit} inside={inside} drive={chief.Cast!.Drive:F1}");
                            GD.Print($"PRE HIT {kind}/{index}/{hit} hp={hp:F3} injury={actor.Disability?.Kind}");
                            world.Advance(chief.Strike-world.Tick);
                            Expect(chief.Cast?.Impact==world.Tick,"boss wave "+kind+"/"+index+"/"+hit);
                        }
                    }else{
                        var loss=world.Mountains.Fighters[1].Loss;
                        double expected=bossExpectedLoss;
                        Expect(Math.Abs(loss-expected)<.000001&&chief.Strike==0,$"live damage {kind}/{index} lost {loss*100:F2}%");
                        ProbeBossMesh(chief,"hit");Snapshot($"hit-{kind}-{index}");
                        if(index==2){OpenGreatWild();wildPick=chief.Den;wildDepth=wildPick/6;}
                    }
                    break;
                }
                case 120:{
                    GD.Print("WORLD SURFACE SAMPLES "+groundSamples);
                    GD.Print("WILDS UI PASS");running=false;GetTree().Quit();return;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WILDS UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
