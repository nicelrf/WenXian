using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    // Choose worlds that draw the requested look naturally. No overrides on the saved sect.
    void CourtWorld(int look,bool group=false){
        int seed=Enumerable.Range(1,10000).First(n=>group?
            World.FoundingLook(n,1,0)/10==0&&World.FoundingLook(n,2,1)/10==1&&World.FoundingLook(n,3,2)/10==2:
            World.FoundingLook(n,1,0)==look);
        var m=Region.Generate(418,0,128,128,pixels:group?Enumerable.Repeat((byte)1,128*128).ToArray():null);
        world=new World(seed,0,rules,new(rules.Default){["buildMonths"]=1,["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0},maps:[m]);
        for(int site=0;site<(group?3:1);site++){
            int cell=group?(49+site*15)+(79-site*15)*128:m.FindLand(64+64*128);
            var a=world.SpawnAt(0,cell,new BirthPlan{Roots=1});a.Stones=5000;a.Until=World.Year*10;world.Promote(a,true);
            if(!world.FoundSect(a))throw new Exception("founding");
            var home=world.Sites[site];a.X=home.X-28;a.Y=home.Y+26;
        }
        world.Advance(World.Month);
        if(!group&&world.Sects[0].Appearance!=look)throw new Exception("unexpected look");
        EnterWorld();Speed(0);ShowCompound(world.Sects[0]);toastLife=0;
    }
    void CheckCourt(Sect s,int count){
        var court=art.Courts[s.Appearance];
        var props=scenery.Where(b=>b.Site==s.Site&&b.House!=null).ToList();
        if(props.Count!=count||s.Buildings.Count!=count)throw new Exception($"missing houses {s.Site}, {props.Count}/{count}");
        foreach(var prop in props){
            var b=prop.House!;
            var (x,y)=b.Anchor;var home=world.Sites[s.Site];
            if(prop.Sprite!=court.House(b,x>0,zoom<.32f)||
                prop.Foot.DistanceTo(Screen(home.X+x,home.Y+y))>.05f||
                world.Maps[0].CellAt(home.X+x,home.Y+y)!=b.Cell(world.Maps[0],s.Site))
                throw new Exception("sprite or plot mismatch "+b.Title);
            var full=court.House(b,x>0,false);
            var tiny=court.House(b,x>0,true);
            if(tiny.Size.X*3<full.Size.X||tiny.Size.Y*3<full.Size.Y)
                throw new Exception("clipped miniature "+b.Title);
            var point=prop.Foot-new Vector2(0,(b.Kind==Hall.Main?32:16)*HallScale(b.Kind)*zoom);
            if(!ReferenceEquals(CompoundAt(point)?.House,b))throw new Exception("click missed "+b.Title);
        }
        if(count>=15){
            int Elevations(Hall kind)=>props.Where(p=>p.House!.Kind==kind)
                .Select(p=>p.Sprite.Region).Distinct().Count();
            if(Elevations(Hall.Dorm)!=3||Elevations(Hall.Elder)!=2)
                throw new Exception("repeated dorm or elder hall "+court.Paint.Code);
        }
        Expect(s.Buildings.Select(b=>b.Anchor).Distinct().Count()==count,$"{court.Paint.Code} {count} houses, anchors, picking");
    }
    void CourtTest(){
        if(++captureFrame%3!=0)return;
        try{
            int step=probeStep++;
            if(step==0)CourtWorld(0);
            else if(step<=2*Sect.Looks){
                int i=(step-1)/2;
                var s=world.Sects[0];
                string code=art.Courts[i].Paint.Code;
                if(step%2==1){
                    CheckCourt(s,2);
                    if(courtStages.GetValueOrDefault(s.Site)!=$"{CourtFinish(i/10)}2"||
                        !courtSheets[courtStages[s.Site]].Visible)throw new Exception("missing founding court "+code);
                    if(i%10==1)Snapshot(code+"-first");
                    world=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(World.Month*13);
                    EnterWorld();Speed(0);ShowCompound(world.Sects[0]);toastLife=0;
                }else{
                    if(s.Appearance!=i)throw new Exception("look changed on reload");
                    CheckCourt(s,15);
                    if(!scenery.Any(v=>v.Sprite==art.Courts[i].Arch)||courtStages.GetValueOrDefault(s.Site)!=$"{CourtFinish(i/10)}f"||
                        !courtSheets[courtStages[s.Site]].Visible)
                        throw new Exception("missing gate or garden "+code);
                    Snapshot(code);
                    if(i+1<Sect.Looks)CourtWorld(i+1);else{
                        CourtWorld(0,true);
                        world.Advance(World.Month*13);
                        Locate(1);zoom=.5f;
                    }
                }
            }else switch(step-2*Sect.Looks){
                case 1:
                    foreach(var s in world.Sects.Values)CheckCourt(s,15);
                    Snapshot("three");
                    var school=world.Sects[1];savedState=school.Appearance.ToString();
                    for(int n=0;n<120;n++){
                        var p=world.SpawnOnLand(1);p.Until=World.Year*10;
                        if(!world.Admit(school,p))throw new Exception("admission");
                        var (x,y)=world.Residence(p)!.Anchor;
                        p.X=world.Sites[1].X+x;p.Y=world.Sites[1].Y+y;p.Act=Work.Rest;
                    }
                    world=Storage.Decode(Storage.Encode(world),rules);world.Advance(World.Month);
                    EnterWorld();Speed(0);ShowCompound(world.Sects[1]);toastLife=0;break;
                case 2:
                    var expanded=world.Sects[1];CheckCourt(expanded,16);
                    Expect(expanded.Count(Hall.Dorm)==7&&expanded.Appearance.ToString()==savedState,"seventh dorm matches after reload");
                    Snapshot("seventh");
                    var room=scenery.Single(v=>v.Site==1&&v.House is {Kind:Hall.Dorm,Number:7});
                    DoubleClick(room.Foot.X,room.Foot.Y-18*room.Scale);break;
                case 3:
                    Expect(view==Page.Compound&&roomFilter is {Number:7},"open seventh dorm on map");
                    Snapshot("room-seven");Back();Locate(1);zoom=.24f;break;
                case 4:
                    foreach(var s in world.Sects.Values)CheckCourt(s,s.Site==1?16:15);
                    Snapshot("far");Load("sample");Open(Page.Game);Speed(0);toastLife=0;
                    ShowCompound(world.Sects.Values.MinBy(s=>s.Site)!);break;
                default:
                    var sample=world.Sects.Values.OrderBy(s=>s.Site).ToArray();
                    int visit=step-2*Sect.Looks-5,stage=visit-sample.Length;
                    if(stage<0){
                        var town=sample[visit];
                        var houses=scenery.Where(p=>p.Site==town.Site&&p.House!=null).ToArray();
                        Expect(houses.Length==town.Buildings.Count&&houses.All(p=>
                            Math.Abs(p.Scale-HallScale(p.House!.Kind)*zoom*(zoom<.32f?3:1))<.001f),
                            $"sample site {town.Site} original size {houses.Length}");
                        Snapshot("sample-"+town.Site);
                        if(visit+1<sample.Length)ShowCompound(sample[visit+1]);
                        else OpenSect(sample.Where(s=>s.Has(Hall.Dorm)).MaxBy(s=>
                            s.Buildings.Count(b=>(b.X,b.Y)!=Sect.Plot(b.Kind,b.Number)))!);
                        break;
                    }
                    if(stage==0){
                        Snapshot("island-overview");Click(410,199);break;
                    }
                    if(stage==1){
                        Expect(hallTab==1,"quarters via sect panel");
                        int modeWidth=828/(world.Sects[compoundSite].WildCourt?5:3);
                        Click(465+modeWidth*2+modeWidth/2,264);break;
                    }
                    if(stage==2){
                        Expect(hallMode==2,"building list via sect panel");
                        Snapshot("island-list");Click(550,390);break;
                    }
                    Expect(roomFilter is {Beds:>0},"room via list without clicking map");
                    Snapshot("island-room");
                    GD.Print("COURTS COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("COURTS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
