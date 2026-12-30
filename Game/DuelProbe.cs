using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    // Let the UI hop to the next impact repeatedly, never replace world time
    // or any combat state with probe values.
    bool ContinueReport(bool untilChase=false){
        if(duelDetail is not {Ongoing:true} current||untilChase&&current.Chase!=null)return false;
        if(world.Tick-current.Started>500)throw new Exception("Unexpectedly long duel");
        Click(561,781);probeStep--;return true;
    }
    int skirmishArcher;
    void DuelTest(){
        if(++captureFrame%6!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){
                        ["concede"]=0,["raidKill"]=100,["feudKill"]=100,["visitors"]=0,["shopChance"]=0,
                        ["duelWait"]=1,["chaseRange"]=1,["socialWalk"]=0,["fleePace"]=10,["sectChance"]=0,["artisanRate"]=0,["evadeWill"]=0
                    },[Region.Generate(418,0,96,96,forest:0)]);
                    EnterWorld();Speed(0);
                    // Keep the observer and both fighters on one unobstructed patch.
                    var terrain=world.Maps[0];
                    int center=Enumerable.Range(0,terrain.Cells.Length).Where(c=>c%96 is >12 and <83&&c/96 is >12 and <83)
                        .OrderBy(c=>terrain.DistanceSquared(c,Crop))
                        .First(c=>Enumerable.Range(-3,7).All(k=>Enumerable.Range(c+96*k-3,7).All(i=>terrain.Cells[i]==1)));
                    var first=world.SpawnAt(0,center,new BirthPlan{Name="沈砚"});
                    first.Bag.Gear[0].Ready=World.Month;first.Bag.Papers.Clear();world.RefreshOffers(first);
                    var challenger=world.SpawnAt(0,center,new BirthPlan{Name="霍凌川"});
                    var student=world.SpawnAt(0,center,new BirthPlan{Name="林衡"});
                    Expect(world.Apprentice(first,student,true),"teacher and pupil start together");world.Star(first);
                    world.PlanPath(challenger,Discipline.Spell);world.Promote(challenger,true);
                    world.PlanPath(student,Discipline.Body);world.Promote(student,true);world.Promote(student,true);
                    for(int i=0;i<6;i++)world.SpawnAt(0,center);
                    foreach(var p in world.People)p.Until=World.Year*2;
                    Select(2);Press(Key.F6);savedState=Storage.Hash(world);break;
                }
                case 2:Expect(view==Page.Duels&&sub==1&&opponents.Count==8,"select F6 contacts");Snapshot("local");Click(938,379);break;
                case 3:Expect(view==Page.Confirm,"warn before fighting for property");Click(762,537);break;
                case 4:Expect(Storage.Hash(world)==savedState,"cancel has no effects");Click(936,379);break;
                case 5:Click(925,535);break;
                case 6:Expect(duelDetail is {Ongoing:true,Live:not null,Chase:null,Rounds.Count:0}&&world.DuelDeaths==0,"armed but no instant damage");
                    Snapshot("ready");pausedAt=world.Tick;Click(403,781);probeStep=110;break;
                case 111:Expect(world.Tick==pausedAt+1&&duelDetail?.Live!=null,"single step advances the live encounter by one world tick");
                    Click(558,785);break;
                case 112:Expect(duelDetail?.Rounds.Count>0&&world.DuelDeaths==0,"jump to first actual impact");
                    Snapshot("first");savedState=Storage.Hash(world);break;
                case 113:Expect(savedState==Storage.Hash(world),"battle overview is read-only");
                    Click(544,782);break;
                case 114:if(ContinueReport(true))break;
                    Expect(duelDetail is {Ongoing:true,Chase:not null}&&world.DuelDeaths==0,"pursuit starts before loot or death");
                    probeStep=6;
                    Snapshot("chase");Click(280,785);break;
                case 7:Expect(view==Page.Game&&selected==2,"open live map at pursuer");
                    var pursuit=world.Get(2)!.Encounter!;
                    world.Advance((pursuit.Next-world.Tick)/2);toastLife=0;break;
                case 8:Snapshot("map");Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);Select(2);break;
                case 9:Expect(Storage.Hash(world)==savedState&&world.Get(2)!.Encounter?.Chase!=null,"Windows save and load during pursuit");Press(Key.F6);break;
                case 10:
                    Expect(duelDetail?.Chase!=null,"reopen current chase after loading");
                    Click(511,786);break;
                case 11:
                    Expect(duelDetail?.Fallen==1&&world.Books.Count==1&&world.Get(3)!.Testimony==3,"resolve death, biography and eyewitness");
                    Snapshot("wealth");Press(Key.Escape);break;
                case 12:Expect(view==Page.Duels&&duelDetail==null,"return to reports");Click(970,203);probeStep=220;break;
                case 221:Expect(sub==5&&world.Duels.Any(x=>x.Motive==DuelMotive.Wealth),"select wealth outcomes with a person selected");
                    Snapshot("raids");Press(Key.Escape);probeStep=12;break;
                case 13:world.Get(2)!.Until=World.Year;world.Advance(World.Month);Select(3);Click(1365,ProfileTabsY+30);break;
                case 14:Expect(part==HeavenPart,"open intervention");Click(1310,702);break;
                case 15:Expect(view==Page.Duels&&opponents[0].Id==2&&World.HasFeud(world.Get(3)!,2),"verified enemy first");
                    Snapshot("evidence");Click(1048,383);break;
                case 16:Expect(view==Page.Confirm,"confirm blood feud");Click(920,531);break;
                case 17:Expect(duelDetail is {Motive:DuelMotive.Blood,Live:not null,Evidence.Length:>0},"active feud keeps testimony");Click(521,786);break;
                case 18:if(ContinueReport())break;
                    Expect(duelDetail is {Fallen:2,Winner:3}&&world.DuelDeaths==2,"killer fell once");
                    Snapshot("feud");Press(Key.Escape);break;
                case 19:Click(1107,98);break;
                case 20:Expect(view==Page.Duels&&duelDetail==null,"no tuning shortcut in duel records");Snapshot("records");break;
                case 21:Press(Key.Escape);break;
                case 22:Select(4);Press(Key.F6);break;
                case 23:Click(828,444);break;
                case 24:Expect(duelDetail is {Motive:DuelMotive.Spar,Fallen:0,Ongoing:true}&&world.Spars==0,"nonlethal spar starts live");
                    Snapshot("spar-start");Click(550,784);probeStep=120;break;
                case 121:if(ContinueReport())break;
                    Expect(duelDetail is {Motive:DuelMotive.Spar,Fallen:0,Rounds.Count:0}&&world.Spars==1,"live spar eventually settled");
                    Snapshot("spar");Press(Key.Escape);probeStep=24;break;
                case 25:Snapshot("reports");Press(Key.Escape);break;
                case 26:Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 27:Expect(savedState==Storage.Hash(world),"identical after Windows quick save and restore");
                    var mirror=Storage.Decode(Storage.Encode(world),rules);
                    Select(3);zoom=4;world.Advance(101);for(int i=0;i<101;i++)mirror.Advance(1);
                    Expect(Storage.Hash(world)==Storage.Hash(mirror),"camera and tick batching independent");
                    Select(1);toastLife=0;break;
                case 28:{
                    Open(Page.Game);Speed(0);
                    // Previous participants may have left after the replay.
                    var bow=world.SpawnOnLand();var spear=world.SpawnOnLand();
                    skirmishArcher=bow.Id;
                    bow.Until=spear.Until=world.Tick+World.Year;
                    spear.Stones=100;
                    world.Apply(rules,new(world.Config){["duelForce"]=1,["evadeWill"]=100,["roundTicks"]=7});
                    foreach(var fighter in new[]{bow,spear}){
                        world.PlanPath(fighter,Discipline.Body);world.Promote(fighter,true);
                        fighter.Bag.Gear[0].Ready=world.Tick+World.Month;
                        fighter.Bag.Papers.Clear();
                        world.RefreshOffers(fighter);
                    }
                    Expect(world.AcquireWear(bow,PracticeWeapon(8,0,Affinity.Attack),true)&&
                        world.AcquireWear(spear,PracticeWeapon(2,0,Affinity.Attack),true),"equip bow and spear");
                    var reason=world.DuelBlock(bow,spear,DuelMotive.Wealth);
                    var ongoing=world.Challenge(bow,spear,DuelMotive.Wealth);
                    Expect(ongoing?.Ongoing==true,$"start an armed skirmish with active evasion ({bow.Act}/{spear.Act} {reason})");
                    Select(skirmishArcher);Press(Key.F6);break;
                }
                case 29:{
                    var liveFight=duelDetail!.Live!;
                    if(liveFight.A.Cast==null&&liveFight.B.Cast==null){Click(402,780);probeStep--;break;}
                    Snapshot("aim");Click(283,786);probeStep=130;break;
                }
                case 131:{
                    var clash=world.Get(skirmishArcher)!.Encounter!;
                    var fight=clash.Live!;
                    if(fight.A.DodgeUntil<=world.Tick&&fight.B.DodgeUntil<=world.Tick){
                        world.Advance(1);toastLife=0;probeStep--;break;
                    }
                    Snapshot("dodge-map");Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                }
                case 132:
                    Expect(savedState==Storage.Hash(world)&&world.Get(skirmishArcher)!.Encounter?.Live!=null,"restore in-flight skills during a dodge");
                    Select(skirmishArcher);Press(Key.F6);break;
                case 133:Snapshot("dodge");Click(551,780);probeStep=29;break;
                case 30:Expect(duelDetail?.Rounds.Count>0,"advance to next impact from duel page");Snapshot("impact");
                    Click(515,782);break;
                case 31:{
                    if(ContinueReport())break;
                    var recorded=duelDetail!;
                    Expect(recorded is {Ongoing:false,Rounds.Count:0,Chase:null}&&world.ActiveDuels.Count==0&&world.LongDuels>0&&world.Dodges>0,"retain only the outcome after a long fight");
                    Snapshot("outcome");Select(1);toastLife=0;probeStep=33;break;
                }
                case 34:{
                    Expect(view==Page.Story,"read the late teacher's biography");Snapshot("book");
                    Save("duel-review");
                    var land=Region.Generate(23,0,96,96,forest:0);
                    world=new World(23,0,rules,maps:[land]);EnterWorld();Speed(0);toastLife=0;
                    int ground=Enumerable.Range(0,land.Cells.Length).First(c=>c%96 is >12 and <83&&c/96>24&&
                        Enumerable.Range(-3,7).All(k=>Enumerable.Range(c+96*k-3,7).All(land.OpenGround)));
                    // Exercise manual direction input without an AI step or a higher-realm lock.
                    world.Apply(rules,new(world.Config){["evadeWill"]=0,["stagePressure"]=0,["rankPressure"]=0,["concede"]=100});
                    var attacker=Artisan(ground,28,68);
                    var target=Artisan(ground,26,66);
                    attacker.Until=target.Until=World.Year;
                    attacker.X-=59;target.X+=59;attacker.Y=target.Y;
                    foreach(var actor in new[]{attacker,target}){
                        actor.Bag.Gear[0].Ready=World.Month;actor.Bag.Papers.Clear();world.RefreshOffers(actor);
                    }
                    world.PlanPath(attacker,Discipline.Body);world.Promote(attacker,true);
                    world.AcquireWear(attacker,PracticeWeapon(8,0,Affinity.Attack),true);
                    Expect(world.Challenge(attacker,target,DuelMotive.Wealth)!=null,"manual sidestep fixture, AI dodging and realm suppression disabled");
                    for(int i=0;i<12&&attacker.Encounter!.Live!.A.Cast==null;i++)world.Advance(1);
                    var arrow=attacker.Encounter!.Live!.A.Cast!;
                    world.Advance(arrow.Release-BowSpec.LockTicks-world.Tick);
                    Expect(arrow.IsArrow&&arrow.Release-world.Tick==3,"queue the step only after the bow stops adjusting");
                    Expect(world.DodgeBlock(target)=="","defender free to sidestep "+world.DodgeBlock(target));
                    zoom=3.7f;Select(1);toastLife=0;probeStep=150;break;
                }
                case 151:Press(Key.Q);
                    Expect(!GuidingDodge&&world.DodgeBlock(world.Get(1)!)!="","cannot order the archer to dodge during wind-up");
                    Press(Key.F6);probeStep=160;break;
                case 161:Click(1010,296);break;
                case 162:Expect(view==Page.Game&&following==2&&speed==0,"follow the opposing fighter by name from battle details");
                    Press(Key.Q);probeStep=151;break;
                case 152:Expect(GuidingDodge&&speed==0,"Q enables a paused directional preview");
                    Press(Key.Escape);Expect(!GuidingDodge&&selected==2,"Escape cancels only the direction preview");
                    Click(415,742);break;
                case 153:{
                    Expect(GuidingDodge,"use HUD to guide defender independently of F6");
                    var spot=DodgeOrigin(dodgeGuide!)+new Vector2(72,98);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=spot,GlobalPosition=spot},true);
                    break;
                }
                case 154:{
                    Snapshot("guide");pausedAt=world.Tick;
                    var defender=dodgeGuide!;
                    var foot=DodgeOrigin(defender);var before=(defender.X,defender.Y);
                    Click(foot.X+72,foot.Y+98);
                    Expect(!GuidingDodge&&world.Tick==pausedAt&&before==(defender.X,defender.Y)&&defender.DodgeUntil>pausedAt&&
                        Math.Abs(defender.DashY/defender.DashX-98d/72)<.001,"screen angle retained, no movement before time resumes");
                    Press(Key.Q);
                    Expect(!GuidingDodge,"a second order cannot override an active dodge");
                    Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                }
                case 155:{
                    var body=world.Get(2)!.Encounter!.Live!.B;
                    Expect(savedState==Storage.Hash(world)&&body.DodgeUntil>world.Tick,"paused direction survives a quick save");
                    zoom=3.7f;Select(2);
                    double y=body.Y;world.Advance(1);
                    Expect(body.Y>y&&world.DodgeBlock(world.Get(2)!)!="","a real step occurs after resuming, then a cooldown");
                    for(int i=0;i<15&&world.Get(2)!.Encounter!.Rounds.Count==0;i++)world.Advance(1);
                    Expect(world.Get(2)!.Encounter!.Rounds[0] is {Dodged:true,Miss:true},"manual sidestep actually evades the aimed shot");
                    toastLife=0;break;
                }
                case 156:Snapshot("guided-miss");Press(Key.F1);break;
                case 157:Snapshot("help");Open(Page.Game);selected=following=0;Load("duel-review");Speed(0);probeStep=34;break;
                case 35:Open(Page.Game);Press(Key.F6);toastLife=0;break;
                case 36:Expect(view==Page.Duels&&world.Wild&&world.Duels.Count is >0 and <=World.DuelLimit,"reload this run's generated-world reports");Snapshot("generated-reports");
                    Click(549,202);break;
                case 37:Expect(sub==4,"filter fatalities");Snapshot("filtered");Click(209,203);probeStep=180;break;
                case 181:Click(1198,294);probeStep=37;break;
                case 38:Expect(duelDetail?.Rounds.Count==0,"generated outcome only");Snapshot("natural");Press(Key.Escape);break;
                case 39:{
                    Press(Key.Escape);
                    // There may be no surviving disabled fighter in this run.
                    var wounded=world.People.FirstOrDefault(p=>p.DisabledByWound);
                    if(wounded==null){
                        GD.Print("SOURCE fixture for disability");
                        world=new World(418,0,rules,new(rules.Default){["concede"]=100,["disabilityRate"]=100,["evadeWill"]=0},maps:[Region.Generate(418,0,96,96)]);
                        EnterWorld();Speed(0);
                        var attacker=world.SpawnOnLand(0,new BirthPlan{Roots=1});
                        wounded=world.SpawnOnLand(0,new BirthPlan{Roots=1});
                        world.PlanPath(attacker,Discipline.Body);world.Promote(attacker,true);
                        world.Challenge(attacker,wounded,DuelMotive.Wealth);
                        while(attacker.Encounter!=null)world.Advance(1);
                    }
                    Select(wounded.Id);part=7;break;
                }
                case 40:Expect(world.Get(selected)!.DisabledByWound,"disability after combat visible on attributes");Snapshot("wound");break;
                case 41:{
                    var subject=world.People.FirstOrDefault(p=>p.Ties?.Cases?.Any(d=>d.Cause==Offense.Blood)==true);
                    if(subject==null){
                        GD.Print("SOURCE fixture for testimony");
                        world=new World(418,0,rules,maps:[Region.Generate(418,0,96,96)]);
                        EnterWorld();Speed(0);
                        var master=world.SpawnOnLand();var enemy=world.SpawnOnLand();subject=world.SpawnOnLand();
                        world.Apprentice(master,subject,true);world.Die(master,"遇害",enemy);
                    }
                    Select(subject.Id);toastLife=0;Click(1181,ProfileTabsY+30);break;
                }
                case 42:Expect(part==2,"open current relationships");Click(1008,409);break;
                case 43:
                    Expect(bondTab==BondTab.Enemies&&bondList!.Pending.Concat(bondList.Ended).Any(d=>d.Cause==Offense.Blood),
                        "blood feud on the enemies tab");
                    Snapshot("blood-feud");Click(1333,474);break;
                case 44:Expect(part==5&&world.Get(selected)!.Testimony!=0,"trace a grievance to its witness");
                    GD.Print("SOURCE ",world.Who(selected)," at ",world.Tick);Snapshot("source");
                    GD.Print("DUELS COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DUELS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
