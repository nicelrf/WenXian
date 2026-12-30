using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    // Exercise the same mouse routing and HUD that ship with the game.
    // No synthetic attacks or hit positions. Check the autonomous opening,
    // then replay legal escort orders to see each contact independently.
    byte[]? warOpening;
    int leaderId,orderedEnemy,wardId;
    SkillCast? originalCast;
    void ReachBattle(Func<bool> ready){
        long deadline=world.Tick+350;
        while(!ready()&&world.Campaigns.Count!=0&&world.Tick<deadline)world.Advance(1);
        if(!ready())throw new InvalidOperationException("未观察到预期交锋，刻 "+world.Tick);
    }
    void FullContact()=>ReachBattle(()=>world.ActiveDuels.Count(d=>d.Unit is {Out:false}&&d.Live!=null)>=12&&
        world.ActiveDuels.Any(d=>d.Live?.A.Cast is {Resolved:0}));
    void FreeWarProbe(){
        if(++captureFrame%4!=0)return;
        try{
            Vector2? MapTarget(int id){
                if(roofPins.TryGetValue(id,out var pin)&&WarActorUnder(pin)==id)return pin;
                if(!formation.ContainsKey(id))return null;
                var center=formation[id].Foot-Vector2.Down*19*PersonSize;
                for(int radius=0;radius<=12;radius+=3)for(int i=0;i<8;i++){
                    var at=center+Vector2.Right.Rotated(Mathf.Tau*i/8)*radius;
                    if(at.X>0&&at.X<(Inspecting?ProfileLeft:1440)&&at.Y>210&&at.Y<811&&WarActorUnder(at)==id)return at;
                }
                return null;
            }
            void PressFighter(int id,bool right){
                var at=MapTarget(id)??throw new Exception("can't select visible fighter "+id);
                Expect(WarActorUnder(at)==id,"map hit test selects fighter "+id);
                if(!right){DoubleClick(at.X,at.Y);return;}
                foreach(bool pressed in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                    Position=at,GlobalPosition=at,ButtonIndex=MouseButton.Right,Pressed=pressed,
                    ButtonMask=pressed?MouseButtonMask.Right:0},true);
            }
            IEnumerable<DuelRound> CurrentHits()=>world.ActiveDuels.SelectMany(d=>d.Rounds).Where(h=>h.Tick==world.Tick&&!h.SecondLeads);
            void SeekHit(int n)=>ReachBattle(()=>CurrentHits().Any(h=>n==1?h.Intercepted&&h.Attack.Move.EndsWith("弓")&&h.Attack.Loss>0:
                h.Attack.Move=="焚天火雨"&&h.Targets==n&&CurrentHits().Count(other=>other.Source==h.Source&&
                    other.CastAt==h.CastAt&&other.Attack.Loss>0)==n));
            // Reissue a real escort order from the same opening for each
            // demonstration. Keep the default force even on the arrow branch.
            void Escort(int targets){
                Load("courts");
                // Use the current opening's actual contact times. The final
                // replay follows the survivors all the way to occupation.
                const int tick=102,escort=1,ward=5;
                ReachBattle(()=>world.Tick==tick);
                var guard=world.Get(escort)!;
                Expect(world.OrderWar(guard,ward)&&guard.Encounter?.Unit?.Support==ward,"vanguard escorts an ally");
                if(targets>0)SeekHit(targets);
            }
            Duel Row()=>world.Get(leaderId)!.Encounter!;
            switch(++probeStep){
                case 1:Load("courts");break;
                case 2:
                    Expect(world.Campaigns.Count==1&&speed==0,"load two armies paused");
                    Expect(world.Campaigns[0].Clash==0&&world.People.Any(p=>p.Moving&&world.InCampaign(p)),"open on the live march");
                    Expect(!inArena&&view==Page.Game,"ordinary map during a campaign");
                    ReachBattle(()=>world.ActiveDuels.Any(d=>d.Unit!=null));
                    Expect(world.ActiveDuels.Count<12&&world.Campaigns[0].Front!=world.Campaigns[0].Site,
                        "roadside contact before the rest arrive");
                    FullContact();break;
                case 3:{
                    var stage=world.ActiveDuels.Where(d=>d.Unit!=null&&d.Live!=null).ToArray();
                    GD.Print($"live {stage.Length}, formation {formation.Count}, rendered {rendered.Count}, tick {world.Tick}");
                    Expect(!inArena&&view==Page.Game&&stage.Length>=12&&formation.Count==stage.Length&&
                        stage.All(d=>rendered.Count(r=>r.id==d.First)==(d.Unit!.Escaped?0:1)),"every fighter, including arriving reinforcements, rendered once");
                    Expect(stage.GroupBy(d=>d.Second).Any(g=>g.Count()>1),"overlapping targets in autonomous combat");
                    var person=stage.First(d=>d.Unit is {Out:false}&&d.Live!.A.Cast is {Resolved:0}&&MapTarget(d.First)!=null);
                    originalCast=person.Live!.A.Cast;
                    leaderId=person.First;
                    warOpening=Storage.Encode(world);savedState=Storage.Hash(world);
                    Snapshot("clash");PressFighter(leaderId,false);break;
                }
                case 4:
                    Expect(selected==leaderId,"select the caster on the map");
                    // Selecting someone opens the profile and recentres the camera.
                    // Choose a target in the remaining viewport on the current frame.
                    orderedEnemy=world.ActiveDuels.First(d=>d.Unit is {Out:false}&&d.Unit.Red!=Row().Unit!.Red&&
                        d.First!=Row().Second&&d.First!=originalCast!.AimedAt&&MapTarget(d.First)!=null).First;
                    PressFighter(orderedEnemy,true);break;
                case 5:
                    Expect(Row().Second==orderedEnemy&&Row().Unit?.Order==orderedEnemy&&Row().Live?.A.Cast==originalCast&&
                        originalCast!.AimedAt!=orderedEnemy,"right click changes target without redirecting a committed cast");
                    wardId=world.ActiveDuels.First(d=>d.Unit is {Out:false}&&d.Unit.Red==Row().Unit!.Red&&
                        d.First!=leaderId&&MapTarget(d.First)!=null).First;
                    Snapshot("turn");PressFighter(wardId,true);break;
                case 6:
                    Expect(Row().Unit?.Support==wardId&&Row().Unit?.Order==wardId,"right click an ally to escort");
                    var copy=Storage.Decode(Storage.Encode(world),rules);
                    Expect(copy.Get(leaderId)!.Encounter!.Unit!.Support==wardId&&Storage.Hash(copy)==Storage.Hash(world),"support order restored");
                    Snapshot("guard");PressFighter(leaderId,true);break;
                case 7:
                    Expect(Row().Unit?.Order==0,"right click self restores autonomy");
                    world=Storage.Decode(warOpening!,rules);EnterWorld();Speed(0);FocusCampaign(world.Campaigns.Single());
                    Expect(savedState==Storage.Hash(world),"restore opening for autonomous play");
                    Escort(3);break;
                case 8:case 9:{
                    int n=11-probeStep;
                    var hits=CurrentHits().Where(h=>h.Targets==n&&h.Attack.Move=="焚天火雨").ToArray();
                    foreach(var h in hits)GD.Print($"RAIN {world.Tick} {h.Source} -> {h.Target}, loss={h.Attack.Loss}");
                    Expect(hits.Length==n&&hits.All(h=>h.Attack.Loss>0&&h.Source==hits[0].Source&&h.CastAt==hits[0].CastAt)&&
                        hits.Select(h=>h.Target).Distinct().Count()==n,"one fire rain injures "+n+" independent targets");
                    Snapshot("rain-"+n);
                    Escort(n==3?2:1);break;
                }
                case 10:{
                    var blocked=CurrentHits().First(h=>h.Intercepted&&h.Attack.Move.EndsWith("弓"));
                    Expect(blocked.Target!=blocked.AimedAt&&blocked.Attack.Loss>0,
                        "a third fighter really catches the arrow and loses health");
                    Snapshot("intercept");Escort(0);
                    ReachBattle(()=>world.Campaigns[0].AlarmB.Received>0&&world.ActiveDuels.Any(d=>d.Chase!=null));break;
                }
                case 11:{
                    var c=world.Campaigns.Single();
                    Expect(c.AlarmB.Received>c.AlarmB.Sent&&c.AlarmB.Relief.Count==3&&c.Hold==0&&c.Front>=0&&
                        world.ActiveDuels.Any(d=>d.Unit is {Out:false}&&d.Live!=null),"elder receives report, pursuers leave line while combat continues");
                    Snapshot("relief");world.Advance(1);
                    ReachBattle(()=>world.People.Any(p=>p.Moving&&p.RestAfterEscape>0));break;
                }
                case 12:
                    Expect(world.People.Any(p=>p.Moving&&p.RestAfterEscape>0),"covered retreat continues to shelter");
                    Snapshot("escape");
                    ReachBattle(()=>world.Campaigns.Any(c=>c.Hold>=10&&c.Front<0));break;
                case 13:
                    Expect(world.Campaigns[0].Vanguard.Count>0&&world.ActiveDuels.All(d=>d.Unit==null),"survivors only claim the objective after combat");
                    Snapshot("occupation");world.Advance(260);break;
                case 14:
                    Expect(world.Campaigns.Count==0&&world.ActiveDuels.All(d=>d.Unit==null)&&world.WarDuels>18&&
                        world.DuelDeaths>0&&world.Escapes>0&&world.Duels.All(d=>d.CampaignId==0),
                        "pursuit, escape and casualties without individual war reports");
                    Expect(Storage.Hash(world)==Storage.Hash(Storage.Decode(Storage.Encode(world),rules)),"postwar archive roundtrip");
                    GD.Print("FREE WAR COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr("FREE WAR FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
