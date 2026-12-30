using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main
{
    // Route test events through the viewport, including GUI focus, instead of invoking UI callbacks.
    int probeStep;
    long pausedAt;
    string savedState="";
    void DoubleClick(float x,float y){
        Click(x,y);Click(x,y,true);
    }
    // Wait for the new set of hit areas before selecting an action.
    bool AtGrants(){
        if(Inspecting&&part==GrantPart)return true;
        Expect(Inspecting&&part==HeavenPart&&used==0,"heaven menu has no amount field");
        Click(1100,427);
        Expect(part==GrantPart,"open grants");
        probeStep--;return false;
    }
    void Click(float x,float y,bool twice=false){
        V pos=new V(x,y)+Position;
        foreach(bool pressed in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton{Position=pos,GlobalPosition=pos,
                ButtonIndex=MouseButton.Left,Pressed=pressed,DoubleClick=twice&&pressed,ButtonMask=pressed?MouseButtonMask.Left:0},true);
    }
    // Wait for a fresh draw of the editor before targeting any rule control.
    bool AtRuleEditor(){
        if(view==Page.Settings&&settingsTab==SettingsTab.Developer)return true;
        Expect(view==Page.Settings&&settingsTab==SettingsTab.General&&fieldKeys.Count==0,"ordinary settings have no editable rule fields");
        Click(437,844);
        Expect(view==Page.Settings&&settingsTab==SettingsTab.Developer,"enter developer settings");
        probeStep--;return false;
    }
    void ClickGroup(string name){
        if(!AtRuleEditor())return;
        var topic=ruleTopics[name];
        if(!BrowsingTopics||currentSection!=topic.Section){
            Click(204,SectionY+SectionHeight*(ruleSections.IndexOf(topic.Section)+.5f));
            Expect(BrowsingTopics&&currentSection==topic.Section,"open section "+topic.Section.Title);
            probeStep--;return;
        }
        int slot=topic.Section.Topics.IndexOf(topic);
        var center=TopicRect(slot,topic.Section).GetCenter();
        Click(center.X,center.Y);
        Expect(group==name,"open topic "+name);
    }
    bool AtRuleTopic(string name){
        if(view==Page.Settings&&settingsTab==SettingsTab.Developer&&group==name&&!SearchingRules&&!review)return true;
        int step=probeStep;
        ClickGroup(name);probeStep=step-1;
        return false;
    }
    void HoldKey(Key key,bool down)=>GetViewport().PushInput(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=down},true);
    void Press(Key key,bool ctrl=false){
        foreach(bool pressed in new[]{true,false})
            GetViewport().PushInput(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=pressed,CtrlPressed=ctrl},true);
    }
    void Expect(bool ok,string message){
        if(!ok)throw new Exception($"step {probeStep}, {message}, page {view}, active {selected}, index {index}");
        GD.Print("PASS ",message);
    }
    void CheckCaptureMap(string shot){
        if(world.Maps.Length==0)throw new InvalidDataException("截图缺少现行世界");
        foreach(var m in world.Maps)if(!m.Wild||m.Cells.Length==0||m.Cells.Length!=m.Width*m.Height)
            throw new InvalidDataException($"场景截图 {command}/{shot} 混入旧聚落地图或预铺道路");
        GD.Print($"ITEM MAP {shot} · {world.Maps.Length} wild · no settlement roads");
    }
    void Snapshot(string name){
        CheckCaptureMap(name);
        using var im=GetViewport().GetTexture().GetImage();
        var err=im.SavePng(System.IO.Path.Combine(capture,name+".png"));
        if(err!=Error.Ok)throw new IOException(err.ToString());
    }
    ulong measuredStart;
    long simStart;
    int frames;
    void Benchmark(){
        if(++frames==12){Select(1);Speed(5);return;}
        if(frames==80){measuredStart=Time.GetTicksUsec();simStart=world.Tick;return;}
        if(frames<=80)return;
        double elapsed=(Time.GetTicksUsec()-measuredStart)/1000000d;
        if(elapsed<12.0)return;
        long ticks=world.Tick-simStart;
        GD.Print($"REALTIME seconds={elapsed:F3} frames={frames-80} loop_hz={(frames-80)/elapsed:F2} ticks={ticks} ticks_per_second={ticks/elapsed:F2} actors={world.People.Count} speed={speed}");
        running=false;GetTree().Quit();
    }
    // Run twice against the same capture, adding --expect-off on the second launch.
    void VSyncTest(){
        if(++captureFrame%5!=0)return;
        try{
            bool initial=!OS.GetCmdlineUserArgs().Contains("--expect-off");
            void CheckMode(bool enabled,string stage){
                var mode=DisplayServer.WindowGetVsyncMode();
                Expect(mode==(enabled?DisplayServer.VSyncMode.Enabled:DisplayServer.VSyncMode.Disabled),stage+" "+mode);
            }
            switch(++probeStep){
                case 1:
                    CheckMode(initial,"startup");
                    if(OS.GetCmdlineUserArgs().Contains("--check-only")){running=false;GetTree().Quit();return;}
                    Snapshot("home");ClickHome(2);break;
                case 2:
                    Expect(view==Page.Settings&&setup&&rows.Count==0,"home settings");Click(1037,501);break;
                case 3:
                    CheckMode(!initial,"home toggle");
                    Expect(!HasChanges(),"display preference does not dirty rules");
                    toastLife=0;break;
                case 4:Snapshot(initial?"off":"on");Press(Key.Escape);break;
                case 5:
                    Expect(view==Page.Home,"no rules confirmation");
                    EnterWorld();Speed(0);toastLife=0;savedState=Storage.Hash(world);break;
                case 6:Click(839,52);break;
                case 7:
                    Expect(view==Page.Settings&&!setup,"map settings");CheckMode(!initial,"enter world");
                    if(!AtRuleTopic("修炼"))break;
                    Click(1190,242);break;
                case 8:Expect(HasChanges(),"rules draft");Click(184,742);break;
                case 9:
                    Expect(settingsTab==SettingsTab.General&&fieldKeys.Count==0,"back to ordinary settings");
                    Click(1036,501);break;
                case 10:
                    CheckMode(initial,"map toggle");Expect(HasChanges(),"rules draft retained");
                    if(!AtRuleEditor())break;
                    Click(1070,772);break;
                case 11:
                    CheckMode(initial,"discard rules draft");Expect(!HasChanges(),"rules discarded");
                    Click(184,742);break;
                case 12:Click(1037,501);break;
                case 13:CheckMode(!initial,"toggle again");Press(Key.Escape);break;
                case 14:Expect(view==Page.Game,"return to map");Press(Key.F3);break;
                case 15:
                    Expect(view==Page.Settings&&Storage.Hash(world)==savedState,"F3 settings, world unchanged");
                    Expect(settingsTab==SettingsTab.General&&rows.Count==0&&draft.Count==0,"reopen always starts on ordinary settings");
                    CheckMode(!initial,"reopen");GD.Print("VSYNC COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("VSYNC FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void PlayTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:Load("sample");break;
                case 2:Expect(view==Page.Books&&world.Books.Count>0&&world.Natural>0,"load biography fixture");Click(400,275);break;
                case 3:Expect(view==Page.Story,"open book");toastLife=0;break;
                case 4:Snapshot("chronicle");break;
                case 5:Expect(view==Page.Story&&sub==0&&storyLines.Count>0,"biography text");if(storyLines.Count>StoryLines)Click(820,779);break;
                case 6:Expect(index==(storyLines.Count>StoryLines?1:0),"biography paging");Press(Key.Escape);break;
                case 7:Press(Key.Escape);break;
                case 8:Expect(view==Page.Game,"back to world");Click(879,53);probeStep=60;break;
                case 61:Expect(barMenu,"main menu access");Click(790,260);probeStep=8;break;
                case 9:ClickHome(3);probeStep=-7;break;
                case -6:if(!AtRuleTopic("世间"))break;
                    Expect(setup&&view==Page.Settings&&group=="世间","pre-game setup");Click(1190,244);break;
                case -5:Click(1209,773);break;
                case -4:Click(1209,773);break;
                case -3:Expect(setupConfig["adult"]==17&&world.Config["adult"]==16,"settings isolated from loaded world");Click(173,791);break;
                case -2:Expect(view==Page.Home,"return to menu after setup");ClickHome(1);break;
                case -1:Expect(view==Page.Create,"atlas setup");Click(319,760);probeStep=9;break;
                case 10:Expect(view==Page.Confirm,"confirmation before new game");Click(936,534);break;
                case 11:
                    Expect(view==Page.Game&&world.People.Count==0&&world.Laws.Count==0&&world.Tick==0&&speed==0,"empty paused world, zero laws");
                    Press(Key.P);probeStep=-13;break;
                case -12:Expect(placing,"placement hotkey");Click(681,781);break;
                case -11:
                    Expect(dropSize==20,"choose twenty");var spot=CellScreen(world.Maps[0],world.Maps[0].FindLand(world.Maps[0].Cells.Length/2+world.Maps[0].Width/2));
                    Click(spot.X,spot.Y);break;
                case -10:
                    Expect(world.People.Count==20&&world.People.All(p=>p.Age(world.Tick)==17),"applied before manual placement");
                    Press(Key.Escape);break;
                case -9:Expect(!placing,"stop placement");Click(481,53);break;
                case -8:Click(490,122);probeStep=11;break;
                case 12:Expect(speed==5,"5x player control");Press(Key.Space);pausedAt=world.Tick;break;
                case 13:Expect(speed==0&&pausedAt==world.Tick,"pause");Press(Key.F,true);break;
                case 14:Click(536,220);break;
                case 15:Click(360,273);break;
                case 16:Expect(selected==1&&following==1,"select and follow from roster");Click(1072,248);break;
                case 17:Expect(world.Get(1)!.Star&&world.Books.Count==0,"favorite without premature biography");Click(1274,343);probeStep=69;break;
                case 70:toastLife=0;Click(1286,838);break;
                case 71:
                    Expect(Inspecting&&part==3&&world.Get(1)!.Rank==0&&world.Laws.Count==0,"no insight while refining qi");
                    Snapshot("qi-insight");Click(1368,ProfileTabsY+30);probeStep=17;break;
                case 18:
                    // A newly placed cultivator needs foundation before insight.
                    Click(1050,831);probeStep=65;break;
                case 66:Expect(view==Page.Divine&&divinePage==0,"rank in the vital editor");Click(356,569);probeStep=71;break;
                case 72:Click(1232,811);probeStep=66;break;
                case 67:Expect(view==Page.Confirm&&dialogText.Contains("筑基"),"confirm promotion");Click(930,534);break;
                case 68:Expect(view==Page.Divine&&divineSuccess,"rank applied");Press(Key.Escape);probeStep=61;break;
                case 62:
                    Expect(World.InsightRealm(world.Get(1)!.Rank)&&world.Laws.Count==1&&world.Laws[0].PrivateTeaching,
                        "foundation grants a private art before manual insight");
                    Click(1275,343);probeStep=68;break;
                case 69:
                    Expect(Inspecting&&part==3,"open arts directly");Snapshot("insight");
                    Click(1290,839);probeStep=18;break;
                case 19:
                    Expect(Inspecting&&part==3&&world.Laws.Count==2&&world.Laws[1].HasFixedGain&&
                        world.Get(1)!.Arts.Contains(1)&&world.Natural==0,"manual insight on the arts sheet");
                    Expect(toast.Contains(world.Laws[1].Name)&&toast.Contains(world.Laws[1].BenefitText),"show the new art and its benefit");
                    Snapshot("insight-result");
                    Press(Key.F3);break;
                case 20:if(!AtRuleTopic("修炼"))break;
                    Expect(view==Page.Settings,"settings hotkey");Click(1190,242);break;
                case 21:Expect(HasChanges()&&world.C("annual")==100,"draft isolated");Click(1219,772);break;
                case 22:Expect(review,"review before commit");Click(1219,772);break;
                case 23:Expect(!HasChanges()&&world.C("annual")>100,"apply draft");ClickGroup("已有功法");break;
                case 24:{
                    Expect(group=="已有功法","per-law group");
                    if(pinnedLaw==null){Click(1251,237);probeStep--;break;}
                    var power=fields[fieldKeys.IndexOf("v@p0")];
                    power.Text="82";power.EmitSignal(LineEdit.SignalName.TextChanged,power.Text);break;
                }
                case 25:Expect(HasChanges(),"power draft");Click(1219,772);break;
                case 26:Click(1219,772);break;
                case 27:Expect(world.Laws[0].Power==82,"existing law changed");Click(174,792);break;
                case 28:Expect(view==Page.Game&&selected==1,"settings preserves selection");Press(Key.F,true);break;
                case 29:Click(688,780);break;
                case 30:Expect(index==1,"roster paging with sidebar");Press(Key.Escape);break;
                case 31:Press(Key.F5);savedState=Storage.Hash(world);break;
                case 32:Expect(File.Exists(PathFor("quick")),"quick save");Click(1368,ProfileTabsY+30);break;
                case 33:Click(1060,832);probeStep=62;break;
                case 63:Expect(view==Page.Divine&&divinePage==0,"longevity editor");Click(1222,726);break;
                case 64:Expect(view==Page.Confirm&&dialogText.Contains("寿尽"),"confirm lifespan action");Press(Key.Escape);break;
                case 65:
                    Expect(view==Page.Divine&&Storage.Hash(world)==savedState,"cancelling lifespan action leaves world unchanged");
                    Click(1222,726);probeStep=33;break;
                case 34:Expect(view==Page.Confirm&&dialogText.Contains("寿尽"),"confirm death");Click(919,531);break;
                case 35:Expect(view==Page.Story&&world.Books.Count==1&&world.Get(1)==null,"posthumous book");Press(Key.Escape);break;
                case 36:Press(Key.Escape);break;
                case 37:Press(Key.F9);break;
                case 38:Expect(view==Page.Confirm,"confirm load");Click(919,531);break;
                case 39:Expect(view==Page.Game&&Storage.Hash(world)==savedState,"exact restore including per-law edits");Press(Key.C);break;
                case 40:Click(441,274);break;
                case 41:Expect(selected==1&&world.Books.Count==0,"restored living favorite");Click(1368,ProfileTabsY+30);break;
                case 42:Click(1090,610);break;
                case 43:Expect(view==Page.Places,"guide to destination");var target=world.Destinations(current).ToList().FindIndex(k=>k!=world.Get(1)!.Site&&world.Next(world.Get(1)!,k)>=0);Click(630+target%2*468,280+target/2*78);break;
                case 44:Expect(view==Page.Game&&world.Get(1)!.Moving,"real journey started");Click(992,ProfileTabsY+30);break;
                case 45:toastLife=0;pointer=new V(1380,58);break;
                case 46:Snapshot("journey");Click(481,53);break;
                case 47:Click(490,122);break;
                case 55:Expect(speed==5&&world.Tick>pausedAt,"live ticking after resume");GD.Print("PLAYTEST COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PLAYTEST FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
