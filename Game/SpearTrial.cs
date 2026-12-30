using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Pause on the first frame where a sidestep can no longer change the bearing.
    // The player and the autonomous fighter use the same movement and collision checks.
    bool spearTraining;
    void OpenSpearTrial(){
        // A lateral step at this opening leads to a landed spear counter and follow-up.
        const int n=96,k=n*48+48,start=27;
        var map=Region.Generate(start,0,n,n);
        var land=(byte[])map.Cells.Clone();
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int row=Math.Abs(x+y-96),col=Math.Abs(x-y);
            if(row<=9&&col<=10)land[x+y*n]=row>7||col>8?(byte)2:(byte)1;
        }
        var zone=Region.Generate(start,0,n,n,pixels:land);
        // Keep the practice lane visible beneath the foreground canopy.
        foreach(var (left,right) in TerrainBrush.Rows(zone,k,3))
            for(int cell=left;cell<=right;cell++)zone.SuppressedTrees.Add(cell);
        var next=new World(start,0,rules,new(rules.Default){["duelForce"]=1,["roundTicks"]=9},[zone]);
        var center=zone.Point(k);
        Actor Student(string name,bool woman,int slot,int dx,int robe){
            var p=next.SpawnAt(0,k,new BirthPlan{Name=name,Woman=woman,Roots=1});
            next.PlanPath(p,Discipline.Body);next.Promote(p,true);
            p.Stones=850;p.Until=World.Year;
            p.Born=-26*World.Year;p.End=p.Born+100*World.Year;
            p.X=p.FromX=p.ToX=center.X+dx;p.Y=p.FromY=p.ToY=center.Y;
            next.BuyRobe(p,robe,2);
            // Both students have set their other weapons aside for the exercise.
            foreach(var item in p.Bag.Gear)item.Equipped=false;
            p.Bag.Papers.Clear();next.RefreshOffers(p);
            if(!next.AcquireWear(p,PracticeWeapon(slot,0,woman?Affinity.Mana:Affinity.Attack),true))
                throw new InvalidOperationException("试战兵器未能就位");
            return p;
        }
        var spear=Student("叶知远",false,2,-90,68);var bow=Student("闻照雪",true,8,90,66);
        if(next.Challenge(bow,spear,DuelMotive.Spar)==null)throw new InvalidOperationException("试战场地未就绪");
        while(next.Tick<8&&bow.Encounter?.Live?.A.Cast==null)next.Advance(1);
        if(bow.Encounter?.Live?.A.Cast is {IsArrow:true} shot)
            next.Advance(shot.Release-BowSpec.LockTicks-next.Tick);
        world=next;seed=start;EnterWorld();Speed(0);spearTraining=true;
        zoom=3.6f;Select(spear.Id);ToggleArena();
        Notice($"射向已定，{BowSpec.LockSeconds:0.0} 秒后离弦  ·  按 Q 点向侧方，再按空格。直接按空格可看双方自行过招");
    }
    void SpearPracticeProbe(){
        if(++captureFrame%4!=0)return;
        try{
            switch(++probeStep){
                case 1:Snapshot("menu");OpenSpearTrial();break;
                case 2:Expect(spearTraining&&world.Get(selected)?.Encounter?.Live?.A.Cast is {IsArrow:true,Resolved:0} shot&&
                    shot.Release-world.Tick==BowSpec.LockTicks&&speed==0,"open trial at the exact bearing lock of a real arrow");
                    Expect(Storage.Hash(world)==Storage.Hash(Storage.Decode(Storage.Encode(world),rules)),"training world is saveable");
                    pausedAt=world.Tick;toastLife=0;break;
                case 3:Snapshot("start");Press(Key.Q);break;
                case 4:{
                    Expect(GuidingDodge,"select a lateral step");
                    V pos=DodgeOrigin(dodgeGuide!)+new V(0,95);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos},true);
                    break;
                }
                case 5:{
                    Snapshot("direction");V pos=DodgeOrigin(dodgeGuide!)+new V(0,95);Click(pos.X,pos.Y);
                    Expect(!GuidingDodge&&world.Tick==pausedAt,"input queues a step, no skipped time");
                    world.Advance(5);toastLife=0;break;
                }
                case 6:{
                    Snapshot("flight");
                    var arrow=world.Get(selected)!.Encounter!.Live!.A.Cast!;
                    world.Advance(arrow.End+1-world.Tick);break;
                }
                case 7:{
                    Expect(world.Get(selected)?.Encounter?.Rounds.FirstOrDefault() is {Miss:true,Dodged:true},"manual choice evades a real arrow");
                    Snapshot("avoided");
                    var log=world.Get(selected)!.Encounter!.Rounds;
                    var fighter=world.Get(selected)!.Encounter!.Live!.B;
                    // The arrow can expire one tick before the defender commits.
                    if(fighter.Cast==null)world.Advance(1);
                    Expect(fighter.Cast is {Rush:true,Counter:true}&&fighter.Steps>0,"the defender drives in on a real counter");
                    var snapshot=Storage.Decode(Storage.Encode(world),rules);
                    var before=world.Where(world.Get(selected)!);
                    var warning=(fighter.Cast!.AimX,fighter.Cast.AimY);
                    while(world.Tick<fighter.Cast.Release){
                        world.Advance(1);
                        Expect((fighter.Cast.AimX,fighter.Cast.AimY)==warning,"lunge commits to the same ground point");
                    }
                    Expect(world.Where(world.Get(selected)!)!=before,"the counter moves the fighter during wind-up");
                    world.Advance(70);snapshot.Advance(world.Tick-snapshot.Tick);
                    Expect(Storage.Hash(world)==Storage.Hash(snapshot),"mid-lunge restore keeps pushback and follow-ups");
                    Expect(log.Any(x=>x.Counter&&x.Rush&&!x.Miss)&&log.Any(x=>x.FollowUp&&!x.Miss),"dash riposte connects and chains into a second strike");
                    break;
                }
                case 8:Expect(world.Duels.Count==1&&world.Duels[0].Rounds.Count==0&&world.LongDuels>0,"spear closes distance and strikes");
                    Click(942,854);break;
                case 9:Expect(spearTraining&&world.Tick==pausedAt&&speed==0,"retry returns to wind-up");
                    Press(Key.Q);break;
                case 10:{
                    V pos=DodgeOrigin(dodgeGuide!)+new V(150,0);
                    Click(pos.X,pos.Y);
                    Expect(!GuidingDodge&&world.Tick==pausedAt,"forward direction chosen at the identical instant");
                    for(int i=0;i<16&&world.Get(selected)!.Encounter!.Rounds.Count==0;i++)world.Advance(1);
                    toastLife=0;break;
                }
                case 11:{
                    var arrow=world.Get(selected)!.Encounter!.Rounds.First();
                    Expect(!arrow.SecondLeads&&!arrow.Miss&&arrow.Attack.Loss>0&&arrow.Kind==CastKind.Bolt,
                        "charging into the same arrow deals damage");
                    Snapshot("struck");Click(942,854);break;
                }
                case 12:{
                    var at=DodgeOrigin(SelectedCombatant()!)+new V(0,-104);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=at,GlobalPosition=at},true);
                    Press(Key.E);
                    Expect(!GuidingDodge&&world.Tick==pausedAt&&SelectedCombatant()!.DashY<0,"E sends one upward step without toggling preview");
                    world.Advance(11);
                    Expect(world.Get(selected)!.Encounter!.Rounds[0].Dodged,"upper path also clears the arrow");
                    Click(942,854);break;
                }
                case 13:
                    var attacks=world.Get(selected)!.Encounter!.Rounds;
                    world.Advance(70);
                    Expect(world.Duels.Count==1&&attacks.Any(r=>r.SecondLeads)&&
                        attacks.Any(r=>!r.SecondLeads),"both fighters act autonomously without an order");
                    savedState=Storage.Hash(world);Press(Key.V);probeStep=90;break;
                case 91:Expect(!Arena&&Storage.Hash(world)==savedState,"leave immersive view at the same world time");
                    Click(879,53);break;
                case 92:Click(693,350);probeStep=13;break;
                case 14:Expect(view==Page.Home,"pause training at the title");ClickHome(1);break;
                case 15:Expect(view==Page.Create,"open creation over training");Click(319,760);break;
                case 16:Expect(view==Page.Confirm,"switching from training protects an unsaved world");Press(Key.Escape);break;
                case 17:Expect(view==Page.Create&&Storage.Hash(world)==savedState,"cancel leaves the training world unchanged");
                    Back();Load("courts");break;
                case 18:Expect(view==Page.Game&&!spearTraining&&world.Campaigns.Count==1&&speed==0,"switch to campaign without restarting");
                    savedState=Storage.Hash(world);Press(Key.V);break;
                case 19:
                    Expect(view==Page.Wars&&!inArena&&warFocus==world.Campaigns[0].Id&&Storage.Hash(world)==savedState,"V opens the ledger without advancing time");
                    Snapshot("muster");Press(Key.V);
                    Expect(view==Page.Game&&selected==0&&speed==0,"V returns to the ordinary map");FullContact();break;
                case 20:{
                    Snapshot("campaign");
                    int who=world.ActiveDuels[0].First;
                    var loc=formation[who].Foot;
                    Click(loc.X,loc.Y-10*PersonSize);break;
                }
                case 21:
                    Expect(Inspecting&&!inArena&&world.Get(selected)?.Encounter!=null,"select a moving combatant on the map");
                    Snapshot("focus");Press(Key.Escape);break;
                case 22:
                    Expect(!inArena&&selected==0&&view==Page.Game,"dismiss inspector");Press(Key.V);break;
                case 23:
                    Expect(view==Page.Wars&&speed==0,"reopen war in progress");Press(Key.Escape);
                    Expect(!Arena&&view==Page.Game&&speed==0,"escape leaves war details");
                    GD.Print("SPEAR TRIAL COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
}
