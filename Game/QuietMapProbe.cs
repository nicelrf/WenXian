using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    (double X,double Y) roomBeforeFollow;
    void CheckInterior(Actor p,bool watching){
        var place=world.IndoorAt(p)??throw new Exception("no indoor location for "+p.Id);
        var site=world.Sites[place.Site];
        var wall=place.Room is {} room?new HouseBase(world.Sects[place.Site].Appearance,room,site.X,site.Y)
            :World.CaveBase(world.Caves[place.Site].Level,site.X,site.Y);
        var pos=world.Where(p);
        Expect(wall.Contains(pos.X,pos.Y)&&pos!=(p.X,p.Y),"world position inside the wall, separate from the departure point");
        var faded=painted.Where(x=>SolidHouse(x.Item)&&x.Faded).ToArray();
        if(!watching){
            Expect(watchedRoom==null&&faded.Length==0&&rendered.All(x=>x.id!=p.Id),"opaque room and no exposed resident");
            roomBeforeFollow=pos;return;
        }
        var v=Screen(pos.X,pos.Y);
        Expect(pos==roomBeforeFollow&&watchedRoom==place&&focusFoot==v&&rendered.Single(x=>x.id==p.Id).v==v&&
            !roofPins.ContainsKey(p.Id),"follow keeps the same indoor position, with no outdoor marker");
        Expect(faded.Length==1&&WatchedHouse(faded[0].Item)&&faded[0].Below>rendered.FindIndex(x=>x.id==p.Id)&&
            SolidProp(faded[0].Item,v-Vector2.Down*8*PersonSize)&&ActorAt(v-Vector2.Down*16*PersonSize)==p.Id,
            "only the occupied building fades above the pickable resident");
    }
    void QuietMapTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            switch(++probeStep){
                case 1:
                    FieldStage(23);
                    p=Artisan(Crop,31,43);
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);
                    Expect(world.BuildCave(p),"start the keeper's cave");
                    world.Advance(world.I("caveBuildMonths")*World.Month);
                    Expect(p.Cave==p.Site&&p.Wolves is {Count:2},"finished cave and two bonded wolves");
                    p.Act=Work.Meditate;p.Until=world.Tick+World.Year;p.Why="在洞府中打坐修炼";
                    world.Star(p);Select(p.Id,false);zoom=3;Track(p);density=true;
                    savedState=Storage.Hash(world);break;
                case 2:
                    Expect(selected==p.Id&&following==0&&p.Star&&agents.Count==0&&rendered.Count==0&&
                        focusFoot==null&&roofPins.Count==0&&ActorAt(Screen(p.X,p.Y))==0&&
                        counts[0]==1&&locals[p.Site]==1,"selected favourite indoors is counted but has no map target");
                    CheckInterior(p,false);Snapshot("cave");Click(1006,248);break;
                case 3:
                    Expect(following==p.Id&&rendered.Single().id==p.Id&&batch.PeopleSubmitted==1,
                        "follow shows the keeper alone");
                    CheckInterior(p,true);Snapshot("following");Click(1006,248);break;
                case 4:
                    Expect(selected==p.Id&&following==0&&rendered.Count==0&&Storage.Hash(world)==savedState,
                        "cancel follow hides the keeper without changing the world");
                    CheckInterior(p,false);world=Storage.Decode(Storage.Encode(world),rules);
                    Expect(Storage.Hash(world)==savedState&&world.Where(world.Get(1)!)==roomBeforeFollow,"occupied cave restored");
                    world.Advance(World.Month);density=false;break;
                case 5:{
                    Expect(p.Act==Work.Meditate&&p.Wolves is {Count:2}&&rendered.Count==0,"still hidden after continuing");
                    var visitor=Artisan(Crop,28,42);visitor.Act=Work.Meditate;
                    visitor.X+=48;visitor.Y+=17;visitor.Until=world.Tick+World.Year;
                    Expect(visitor.Site==p.Site,"visitor at the same address");break;
                }
                case 6:
                    Expect(rendered.Single().id==2,"visitor meditating outside is visible");
                    Snapshot("visitor");
                    Expect(world.Challenge(p,world.Get(2)!,DuelMotive.Spar)?.Live!=null,"spar starts at home");
                    break;
                case 7:
                    Expect(formation.Count==2&&rendered.Count==2&&batch.PeopleSubmitted==4,"both fighters and both wolves");
                    Snapshot("spar");
                    for(int i=0;i<150&&p.Encounter!=null;i++)world.Advance(1);
                    Expect(p.Encounter==null&&world.Spars==1,"spar settled after the final cast");
                    Expect(p.Wolves is {Count:2},"both wolves still bonded");break;
                case 8:
                    Expect(p.Act==Work.Rest&&rendered.Single().id==2&&batch.PeopleSubmitted==1&&
                        focusFoot==null&&!roofPins.ContainsKey(p.Id),"only visitor visible while owner rests after spar");
                    CheckInterior(p,false);Snapshot("settled");Click(1006,248);break;
                case 9:
                    Expect(following==p.Id&&rendered.Count==2&&batch.PeopleSubmitted==2,"follow shows resting keeper without wolves");
                    CheckInterior(p,true);Snapshot("rest-follow");Click(1006,248);
                    foreach(var a in world.People){
                        a.Act=Work.Heal;a.InjuryUntil=a.Until=world.Tick+World.Month;a.Why="静养伤势";
                    }
                    p.SevereWound=true;density=true;savedState=Storage.Hash(world);break;
                case 10:
                    Expect(following==0&&WoundedHere(p)&&rendered.Single().id==2&&roofPins.Count==0&&
                        focusFoot==null&&batch.PeopleSubmitted==1,"wounded owner indoors, wounded visitor outside");
                    CheckInterior(p,false);Snapshot("cave-heal");Click(1006,248);break;
                case 11:
                    Expect(following==p.Id&&rendered.Exists(r=>r.id==p.Id)&&batch.PeopleSubmitted==2&&
                        Storage.Hash(world)==savedState,"follow shows wounded keeper without changing recovery");
                    CheckInterior(p,true);Snapshot("heal-follow");Click(1006,248);
                    world=Storage.Decode(Storage.Encode(world),rules);
                    Expect(Storage.Hash(world)==savedState,"healing and ownership restored");
                    world.Advance(1);break;
                case 12:
                    Expect(p.Act==Work.Heal&&following==0&&rendered.Single().id==2,"still indoors after resuming recovery");
                    p.Act=Work.Rest;p.SevereWound=false;density=false;
                    Expect(world.Send(p,world.Locate(0,Crop+3),false)&&p.Moving,"leave home");break;
                case 13:{
                    Expect(rendered.Exists(r=>r.id==1)&&batch.PeopleSubmitted==rendered.Count,"travelling without visible pets");
                    p.Act=Work.Heal;p.RestAfterEscape=World.Month;
                    Expect(Withdrawing(p)&&world.IndoorAt(p)==null,"a moving casualty is not convalescing indoors");
                    FieldStage(39);
                    var leader=Artisan(Crop,37);world.Promote(leader,true);
                    Expect(world.FoundSect(leader),"open a school with a dorm");
                    var sect=world.Sects[leader.Site];
                    var dorm=sect.Buildings.Single(b=>b.Kind==Hall.Dorm);
                    var student=Artisan(Crop,26);
                    Expect(world.Admit(sect,student)&&world.Residence(student)==dorm,"disciple assigned to this dorm");
                    student.Act=Work.Meditate;
                    Expect(world.IndoorAt(student)==null,"disciple at the main hall is not in their dorm");
                    var peer=Artisan(Crop,29);
                    Expect(world.Admit(sect,peer)&&world.Residence(peer)==dorm&&world.Send(peer,peer.Home,false),
                        "second resident assigned the same room and walking home");
                    // Keep the leader in the hall while both disciples walk.
                    // A free leader could volunteer at a new construction site.
                    leader.Act=Work.Calm;leader.Until=world.Tick+World.Year;
                    Expect(world.Send(student,student.Home,false)&&student.Moving,"walk to the assigned room");
                    // A pair walking the same approach can yield to each other.
                    // Wait for actual arrival instead of relying on the initial ETA.
                    long deadline=Math.Max(student.Until,peer.Until)+World.Month;
                    while((student.Moving||peer.Moving)&&world.Tick<deadline)world.Advance(1);
                    Expect(student.Site==student.Home&&!student.Moving&&peer.Site==peer.Home&&!peer.Moving,
                        $"both arrive at the door ({student.Act} {student.Site}/{student.Home}, {peer.Act} {peer.Site}/{peer.Home})");
                    leader.Act=Work.Calm;student.Act=Work.Retreat;
                    student.Since=world.Tick;student.Until=world.Tick+World.Year;student.Why="在弟子房内闭关";
                    peer.Act=Work.Rest;peer.Until=world.Tick+World.Year;
                    world.Star(leader);Select(student.Id);zoom=2.6f;Track(student);break;
                }
                case 14:
                    Expect(following==0&&rendered.Count==0&&counts[0]==3&&world.Where(world.Get(2)!)!=world.Where(world.Get(3)!),
                        "roster lookup leaves hall and shared dorm closed, with distinct beds");
                    CheckInterior(world.Get(2)!,false);
                    Snapshot("dorm");Click(1006,248);break;
                case 15:
                    Expect(following==2&&rendered.Single().id==2&&roofPins.Count==0,"only the followed disciple appears");
                    CheckInterior(world.Get(2)!,true);
                    Snapshot("dorm-follow");
                    Click(1006,248);
                    p.Act=Work.Rest;p.Shop.LastWork=0;p.Why="在大殿内休息";
                    world.Get(2)!.Act=Work.Heal;world.Get(2)!.Why="在弟子房内养伤";
                    break;
                case 16:
                    Expect(following==0&&selected==2&&p.Star&&agents.Count==0&&rendered.Count==0&&
                        counts[0]==3&&roofPins.Count==0,"resting leader and healing disciple stay indoors when unfollowed");
                    CheckInterior(world.Get(2)!,false);
                    Snapshot("dorm-heal");Click(1006,248);break;
                case 17:
                    CheckInterior(world.Get(2)!,true);Snapshot("dorm-heal-follow");
                    roomBeforeFollow=world.Where(world.Get(3)!);Select(3,true);break;
                case 18:
                    CheckInterior(world.Get(3)!,true);
                    Expect(rendered.Single().id==3,"switching roommates leaves the previous resident hidden");
                    Snapshot("roommate");roomBeforeFollow=world.Where(p);Select(1,true);break;
                case 19:
                    CheckInterior(p,true);Snapshot("main-hall");Click(1006,248);break;
                case 20:{
                    CheckInterior(p,false);
                    var tutor=world.Get(2)!;var pupil=world.Get(3)!;
                    tutor.Act=Work.Teach;tutor.Focus=pupil.Id;tutor.Why="在房内传授功法";
                    pupil.Act=Work.Learn;pupil.Focus=tutor.Id;pupil.Why="在房内研习功法";
                    roomBeforeFollow=world.Where(pupil);Select(pupil.Id,true);break;
                }
                case 21:{
                    CheckInterior(world.Get(3)!,true);
                    Expect(rendered.Single().id==3&&world.IndoorAt(world.Get(2)!)?.Room==watchedRoom?.Room,
                        "the private lesson stays indoors");
                    Snapshot("study");var foot=rendered[0].v;
                    DoubleClick(foot.X,foot.Y-16*PersonSize);break;
                }
                case 22:{
                    Expect(following==3&&view==Page.Game,"clicking the resident through the wall keeps follow active");
                    var sect=world.MemberOf(p)!;
                    var forge=sect.Buildings.Find(b=>b.Kind==Hall.Forge);
                    if(forge==null){
                        forge=sect.Survey(world.Maps[0],Hall.Forge)!;
                        sect.Buildings.Add(forge);world.ConstructionRevision++;
                    }
                    p.Shop.Job=Vocation.Forge;p.Shop.LastWork=world.Tick;
                    sect.Orders[p.Id]=new(){LastPublicShift=world.Tick,Recipe=Design.Needle,Done=1,Total=3};
                    Expect(world.IndoorAt(p)?.Room==forge,"a public order puts the artisan in the forge");
                    roomBeforeFollow=world.Where(p);Select(p.Id,true);break;
                }
                case 23:
                    CheckInterior(p,true);Snapshot("forge");
                    world.MemberOf(p)!.Orders.Clear();
                    Expect(world.Send(p,world.Locate(0,Crop+4),false)&&p.Moving,"start walking from a workshop");break;
                case 24:
                    Expect(following==1&&watchedRoom==null&&rendered.Any(x=>x.id==1)&&
                        !painted.Any(x=>SolidHouse(x.Item)&&x.Faded),"leaving closes the room without cancelling follow");
                    Load("courts");Speed(0);
                    var marcher=world.People.First(a=>a.Moving&&a.Wolves is {Count:>0}&&world.InCampaign(a));
                    Select(marcher.Id,true);zoom=2.1f;toastLife=0;break;
                case 25:
                    Expect(marchers.ContainsKey(selected)&&formation.Count==0&&rendered.Exists(r=>r.id==selected)&&
                        batch.PeopleSubmitted==rendered.Count,"mobilized keepers hide wolves until contact");
                    Snapshot("march");
                    GD.Print("QUIET MAP COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("QUIET MAP FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
