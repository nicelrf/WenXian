using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    readonly List<ulong> battleDraws=[];
    int busiestBattle;
    // Include reinforcements and any concurrent raids. Compare each sampled
    // tick to an independent replay of the same war instead of assuming a
    // constant size for the armies in the packaged world.
    byte[]? paceOpening;
    readonly List<(long tick,int participants)> paceSamples=[];
    void BattlePaceTest(){
        if(++frames==5){Load("courts");return;}
        if(frames<35)return;
        if(frames==35){Speed(1);return;}
        if(measuredStart==0&&!world.ActiveDuels.Any(d=>d.Unit!=null)&&world.Tick<150)return;
        if(measuredStart==0){paceOpening=Storage.Encode(world);measuredStart=Time.GetTicksUsec();simStart=world.Tick;}
        if(paceSamples.Count==0||paceSamples[^1].tick!=world.Tick){
            int count=world.ActiveDuels.Count(d=>d.Unit is {Out:false}&&d.Live!=null);
            busiestBattle=Math.Max(busiestBattle,count);
            paceSamples.Add((world.Tick,count));
        }
        if(world.Tick-simStart<90)return;
        double sec=(Time.GetTicksUsec()-measuredStart)*1e-6;
        var gaps=battleDraws.Skip(1).Select((v,i)=>(v-battleDraws[i])*.001).OrderBy(v=>v).ToArray();
        var reference=Storage.Decode(paceOpening!,rules);
        bool ok=busiestBattle>=12&&gaps.Length>1;
        foreach(var (tick,count) in paceSamples){
            reference.Advance(tick-reference.Tick);
            ok&=reference.ActiveDuels.Count(d=>d.Unit is {Out:false}&&d.Live!=null)==count;
        }
        ok&=Storage.Hash(reference)==Storage.Hash(world);
        GD.Print($"BATTLE REPLAY {paceSamples.Count} distinct ticks, match={ok}");
        if(ok){
            GD.Print($"BATTLE PACE x{speed} actors={world.People.Count} peak_fighters={busiestBattle} sec={sec:F3} sim_steps={world.Tick-simStart} steps/s={(world.Tick-simStart)/sec:F2} draws={battleDraws.Count} draws/s={battleDraws.Count/sec:F2} p95_gap_ms={gaps[(int)(gaps.Length*.95)]:F2} worst_gap_ms={gaps[^1]:F2}");
        }else GD.PrintErr($"Insufficient battle samples peak={busiestBattle}, draws={battleDraws.Count}");
        running=false;GetTree().Quit(ok?0:1);
    }
    void MillenniumTest(){
        if(++captureFrame%5!=0)return;
        void Search(string key,string query){
            int slot=fieldKeys.IndexOf(key);
            Expect(slot>=0&&fields[slot].Visible,"visible search field "+key);
            fields[slot].Text=query;
            fields[slot].EmitSignal(LineEdit.SignalName.TextChanged,query);
        }
        try{
            switch(++probeStep){
                case 1:Load("millennium");break;
                case 2:
                    Expect(view==Page.Dynasty&&world.Tick==1000*World.Year&&world.CourtById(dynastyId)==null,"inspect lost court");
                    savedState=Storage.Hash(world);toastLife=0;break;
                case 3:Snapshot("millennium");Search("courtQuery",dynastyId.ToString());probeStep=40;break;
                case 41:Expect(visibleCourts.Count==1&&visibleCourts[0].Id==dynastyId,"search by court number");
                    Click(349,193);break;
                case 42:Expect(visibleCourts.Count==schoolRoll.Count,"reset court search");Click(601,102);probeStep=3;break;
                case 4:Expect(courtTimeline?.Length>0,"lineage after extinction");Snapshot("lineage");Click(703,108);break;
                case 5:Expect(courtTimeline?.Any(e=>e.Text.Contains("往来终止"))==true,"archived foreign relations");Snapshot("diplomacy");Click(811,108);break;
                case 6:Expect(view==Page.Wars&&archiveWars&&endedWars.Length==world.CampaignSeq&&world.CampaignSeq>1,"historical battles");
                    Snapshot("wars");
                    if(endedWars.Length>WarsPerPage)Click(337,795);
                    else Click(230,230+92*(endedWars.Length-1));
                    break;
                case 7:
                    int row=Math.Min(WarsPerPage,endedWars.Length-1);
                    Expect(warBookPage==row/WarsPerPage&&warFocus==endedWars[row].Campaign,"navigate historic battles");Click(1243,192);break;
                case 8:Expect(chronCampaign==endedWars[Math.Min(WarsPerPage,endedWars.Length-1)].Campaign&&foundEntries!.Count>=2,"open previous battle");
                    Snapshot("report");Click(1151,103);break;
                case 9:Expect(foundEntries!.Count>8&&foundEntries.All(e=>e.Category is not ("" or "细记"))&&
                        foundEntries.Count==world.Chronicle().Count(),"read millennium milestones");Snapshot("archive");Click(815,799);break;
                case 10:Expect(index==1&&Storage.Hash(world)==savedState,"browsing records never advances time");
                    Search("archiveYear",(1+foundEntries![0].Tick/World.Year).ToString());probeStep=50;break;
                case 51:Expect(index==0&&foundEntries is {Count:>0}&&foundEntries.Count<chronSource!.Count&&
                        foundEntries.All(e=>1+e.Tick/World.Year==long.Parse(chronYear)),"chronicle year filter");
                    Search("archiveKeyword",foundEntries![0].Text[..2]);break;
                case 52:Expect(foundEntries is {Count:>0}&&foundEntries.All(e=>e.Text.Contains(chronKeyword)&&
                        1+e.Tick/World.Year==long.Parse(chronYear)),"combine year and keyword");
                    Snapshot("filtered");Click(1140,99);break;
                case 53:Expect(chronYear==""&&chronKeyword==""&&foundEntries!.Count==world.Chronicle().Count(),"clear archive search");
                    Click(1197,795);break;
                case 54:Expect(chronOldest&&foundEntries![0].Tick==chronSource![^1].Tick&&
                        Storage.Hash(world)==savedState,"chronological order and searches leave history intact");
                    Snapshot("oldest");Press(Key.Escape);probeStep=10;break;
                case 11:Expect(view==Page.Game,"return to world");world.Advance(World.Year);
                    Expect(Storage.Hash(Storage.Decode(Storage.Encode(world),rules))==Storage.Hash(world),"year 1001 archive roundtrip");
                    GD.Print("MILLENNIUM COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
    void DynastyTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1: Snapshot("home");Load("courts");break;
                case 2:
                    Expect(view==Page.Game&&world.Campaigns.Count==1&&(world.Realm!=null)==World.SecretRealmsEnabled&&speed==0,"open directed preview paused");
                    toastLife=0;savedState=Storage.Hash(world);break;
                case 3: Snapshot("battle");Press(Key.F8);break;
                case 4: Expect(view==Page.Dynasty&&world.CourtById(dynastyId)?.Id==1,"open court by keyboard");
                    Snapshot("court");Click(590,106);break;
                case 5: Expect(sub==1&&successors is {Count:6},"six candidates");Snapshot("heir");
                    Expect(savedState==Storage.Hash(world),"observing a battle and heir evaluations is read-only");
                    Click(1209,481);break;
                case 6: Expect(world.CourtById(1)!.Heir==successors![1].Person,"designate by click");Click(694,111);break;
                case 7: Expect(sub==2,"diplomacy");Snapshot("pact");Click(811,109);break;
                case 8: Expect(view==Page.Wars&&!archiveWars&&world.Campaigns.Count==1,"campaign muster");Snapshot("muster");Click(1220,194);break;
                case 9: Expect(view==Page.Game,"locate battlefield");FullContact();break;
                // Multiple reinforcements may enter on the tick that crosses FullContact's
                // threshold. Require unique fighters on both sides, all in that same battle.
                case 10:{
                    var war=world.Campaigns.Single();
                    var active=world.ActiveDuels.Where(d=>d.Unit is {Out:false}&&d.Live!=null).ToArray();
                    Expect(active.Length>=12&&active.Select(d=>d.First).Distinct().Count()==active.Length&&
                        active.All(d=>d.CampaignId==war.Id&&d.Site==active[0].Site&&war.Contains(d.First))&&
                        active.Any(d=>war.SideA.Contains(d.First))&&active.Any(d=>war.SideB.Contains(d.First)),
                        $"at least twelve autonomous combatants on one battlefield ({active.Length})");
                    Snapshot("clash");Press(Key.F5);savedState=Storage.Hash(world);break;
                }
                case 11:Press(Key.F9);break;
                case 12:Click(924,539);break;
                case 13:Expect(savedState==Storage.Hash(world),"mid-battle quick save reload");
                    if(!AtlasShown)Click(755,53);
                    probeStep=130;break;
                case 131:Expect(view==Page.Game&&AtlasShown,"expand map tools for court shortcut");
                    Click(639,120);probeStep=13;break;
                case 14:Expect(view==Page.Dynasty,"map button");Click(822,109);break;
                case 15:Snapshot("war");Click(675,795);probeStep=90;break;
                case 91:{
                    var battle=world.Campaigns.Single();
                    int row=battle.SideB.Skip(index*6).Take(6).ToList().FindIndex(id=>InThisWar(battle,id) is {Live:not null});
                    Expect(showWarAid&&row>=0,"live defender in the visible roster");
                    Click(1250,408+row*50);probeStep=15;break;
                }
                case 16:Expect(view==Page.Duels&&duelDetail?.Motive==DuelMotive.War,"view live battlefield");
                    Snapshot("round");Press(Key.V);break;
                case 17:Expect(view==Page.Wars,"V opens the war ledger from a live fight");Click(1215,798);break;
                case 18:Expect(view==Page.Confirm,"stop war confirmation");Click(919,538);break;
                case 19:Expect(world.ActiveDuels.Count==0&&world.Campaigns.Count==0,"all live duels ended");
                    Expect(view==Page.Wars&&archiveWars&&lastWar?.War!=null,"war now listed as ended");Snapshot("after");Click(1213,193);break;
                case 20:Expect(view==Page.Chronicle&&foundEntries is {Count:2},"war report after peace");
                    Snapshot("reports");Click(656,312);break;
                case 21:Expect(openedEntry!=null,"read a full event");Snapshot("event");Press(Key.Escape);break;
                case 22:Expect(openedEntry==null,"return to war ledger");Click(1152,97);break;
                case 23:Click(248,249);break;
                case 24:Expect(chronOptions?.Count==4,"extinct court in archive");Snapshot("picker");Click(331,271);break;
                case 25:Expect(chronCourt==4&&foundEntries!.Any(e=>e.Text.Contains("灭宗")),"lost court search");
                    Snapshot("lost");Click(251,800);break;
                case 26:Expect(view==Page.Dynasty&&dynastyId==4,"return to extinct court");
                    Snapshot("extinct");Click(962,109);break;
                case 27:Expect(view==(World.SecretRealmsEnabled?Page.Realm:Page.Chronicle),"court navigation");Snapshot("court-link");Press(Key.Escape);break;
                case 28:OpenArchive();break;
                case 29:Click(429,251);break;
                case 30:Expect(chronOptions!.Count==world.People.Count+world.Books.Count&&!chronOptions.Any(o=>o.Name=="许长庚"),"unstarred dead not searchable");
                    Press(Key.Escape);break;
                case 31:Click(662,246);break;
                case 32:Expect(chronOptions!.Count==world.Laws.Count,"law chooser");Click(298,270);break;
                case 33:Expect(chronLaw>=0&&foundEntries!.Count>0,"transmission history by law");Snapshot("law");
                    Press(Key.Escape);break;
                case 34:Press(Key.F3);break;
                case 35:ClickGroup("宗门与外交");break;
                case 36:Expect(group=="宗门与外交","balance rules available");Snapshot("rules");
                    GD.Print("DYNASTY COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
}
