using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // Only used by --scenario=inspector with an isolated --capture directory.
    byte[]? thoughtFrame;
    Thought? savedThought;
    void InspectorTest(){
        if(++captureFrame%6!=0)return;
        byte[] Pixels(){
            using var image=GetViewport().GetTexture().GetImage();
            // Scenery can animate even while the simulation is paused.
            float scale=Math.Min(image.GetWidth()/1440f,image.GetHeight()/900f);
            int x=(int)(image.GetWidth()*.5f+(DetailX-720)*scale);
            int y=(int)(image.GetHeight()*.5f+(610-450)*scale);
            using var panel=image.GetRegion(new Rect2I(x,y,(int)(DetailWidth*scale),(int)(114*scale)));
            return panel.GetData();
        }
        try{
            var p=world.Get(selected)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,300,rules,maps:Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                    EnterWorld();Speed(0);toastLife=0;world.Advance(World.Year*16);
                    p=world.People.First(a=>!a.Moving&&a.Arts.Count==0&&a.Act!=Work.Learn&&a.Links.Count>7&&a.History.Count>7&&a.History.Count(IsMilestone)>2);
                    for(int i=0;i<3;i++)world.SeedHistoricalArt(p);
                    Expect(p.Arts.Count==3&&p.Voice?.Topic==VoiceTopic.Created,"three arts and one latest thought");
                    Select(p.Id);pointer=new(1413,76);savedState=Storage.Hash(world);
                    GD.Print("Inspector seed ",world.Seed," actor ",p.Id," newest ",p.Voice!.Text);
                    break;
                case 2:
                    Snapshot("latest");thoughtFrame=Pixels();savedThought=p.Voice;
                    p.Voice=null;break;
                case 3:
                    Expect(!Pixels().SequenceEqual(thoughtFrame!),"latest thought visible");
                    p.Voice=savedThought;savedThought=null;break;
                case 4:
                    Expect(Pixels().SequenceEqual(thoughtFrame!),"restoring the only thought restores the frame");
                    thoughtFrame=null;Click(1087,ProfileTabsY+30);break;
                case 5:
                    Expect(part==1&&index==0,"life tab");Snapshot("life");Click(1278,845);break;
                case 6:
                    Expect(index==1,"life paging");Click(1015,128);break;
                case 7:
                    Expect(Inspecting&&part==1&&index==1,"rank stamp is read-only on life page");Snapshot("rank");break;
                case 8:
                    Click(1181,ProfileTabsY+30);break;
                case 9:
                    Expect(Inspecting&&part==2&&index==0,"relationship tab");Snapshot("relations");
                    pointer=new(1084,556);break;
                case 10:
                    Expect(savedState==Storage.Hash(world),"reciprocal opinion preview never writes a bond");
                    Snapshot("relationship-hover");Click(1276,ProfileTabsY+30);break;
                case 11:
                    Expect(Inspecting&&part==3,"arts tab");Snapshot("arts");Click(1367,ProfileTabsY+30);break;
                case 12:
                    Expect(Inspecting&&part==4,"intervention tab");Snapshot("heaven");Click(1015,128);break;
                case 13:
                    Expect(Inspecting&&part==4,"rank stamp is read-only on intervention tab");break;
                case 14:
                    Click(944,640);break;
                case 15:
                    Expect(!panning&&following==p.Id,"inner edge consumes click");Click(1006,248);break;
                case 16:
                    Expect(following==0&&selected==p.Id,"unfollow without closing");Click(1372,67);break;
                case 17:
                    Expect(selected==0&&following==0&&savedState==Storage.Hash(world),"panel closes without simulation changes");
                    Load("sample");
                    Expect(view==Page.Books,"open the packaged example");
                    toastLife=0;savedState=Storage.Hash(world);break;
                case 18:
                    Snapshot("books");Click(410,281);break;
                case 19:
                    Expect(view==Page.Story&&chapters.Count>0,"biography index available");
                    Snapshot("biography");Click(341,311+(chapters.Count-1)*53);break;
                case 20:
                    Expect(index==chapters[^1].line/StoryLines,"jump to final chapter");Snapshot("last-chapter");Click(341,311);break;
                case 21:
                    Expect(view==Page.Story&&sub==0&&index==0,"return to first chapter");Press(Key.Escape);break;
                case 22:
                    Expect(view==Page.Books,"return to collection");Open(Page.Places);break;
                case 23:
                    Expect(view==Page.Places,"places panel");Snapshot("places");Open(Page.Library);break;
                case 24:
                    Expect(cachedRows!=null&&cachedRows.Select(row=>row.Technique).SequenceEqual(
                        world.Laws.Where(f=>f.Origin!="筑基择道").Reverse()),"default library excludes personal foundation arts");
                    Snapshot("library");
                    Click(359,209);break;
                case 25:
                    Expect(sub==1&&cachedRows!.Count>0&&cachedRows.Select(row=>row.Technique).SequenceEqual(
                        world.Laws.Where(f=>f.Origin!="筑基择道").OrderByDescending(f=>f.Need)
                            .ThenByDescending(f=>f.Grade).ThenByDescending(f=>f.HasFixedGain?f.FixedGain:f.Power)),
                        "library sorted by realm, grade and benefit");
                    Click(1143,698);break;
                case 26:
                    Expect(view==Page.Law,"open lineage from preview");Press(Key.Escape);break;
                case 27:
                    Expect(view==Page.Library&&sub==1,"return to sorted library");
                    Open(Page.Roster);pointer=new(442,344);break;
                case 28:
                    Expect(cachedRows?.Count==world.People.Count&&directoryFocus==1,"roster row follows pointer");
                    Snapshot("roster");Click(624,216);break;
                case 29:
                    Expect(filter=="宗主"&&cachedRows!.Any(r=>r.Person!=null&&world.PositionInSect(r.Person)=="宗主"),"rulers filter");
                    Snapshot("rulers");Click(1146,117);break;
                case 30:
                    Expect(filter==""&&cachedRows?.Count==world.People.Count,"clear filter");
                    filter="#"+world.People[0].Id;ResetFields();break;
                case 31:
                    Expect(cachedRows?.Count==1&&cachedRows[0].Person==world.People[0],"exact identifier");
                    Click(1143,698);break;
                case 32:
                    Expect(Inspecting&&selected==world.People[0].Id,"preview opens highlighted person");
                    pointer=new(1050,204);break;
                case 33:
                    Expect(savedState==Storage.Hash(world),"directory and trait previews preserve simulation");
                    Snapshot("trait-hover");Click(1070,674);break;
                case 34:
                    Expect(view==Page.Sea,"voice opens mind");
                    var subject=world.People.First(a=>!a.Child&&a.Voice is {Kind:ThoughtKind.Reflection} v&&
                        a.Friend>0&&v.Text.Contains(world.Who(a.Friend)));
                    Select(subject.Id);toastLife=0;pointer=new(125,105);
                    savedState=Storage.Hash(world);
                    GD.Print("Sample ",subject.Name," ",subject.Voice!.Text);break;
                case 35:
                    Expect(Inspecting&&part==0,"sample reflection on overview");
                    Snapshot("reflection");Press(Key.N);break;
                case 36:
                    Expect(view==Page.Sea&&seaHover==Work.Rest,"same thought on the mind screen");
                    Snapshot("reflection-mind");Press(Key.N);break;
                case 37:
                    Expect(Inspecting&&savedState==Storage.Hash(world),"reading thoughts leaves the example untouched");
                    // Only the starting cultivation and the odds are fixed.
                    // Let the game schedule retreats, retries and the next move.
                    world=new World(418,0,rules,new(rules.Default){
                        ["chance0"]=0,["loss"]=0,["risk"]=0,["visitors"]=0,["insight"]=0
                    },maps:[Region.Generate(418,0,128,128)]);
                    world.SetOffer(World.PillKey,new(250,0));
                    p=world.SpawnOnLand(0,new BirthPlan{Name="陆照川",Type=2,Goal=0,Roots=1});
                    p.Xp=world.Need(p);
                    EnterWorld();Speed(0);Select(p.Id);toastLife=0;
                    NextVoiceGate(p,1);break;
                case 38:
                    Snapshot("gate-1");NextVoiceGate(p,3);break;
                case 39:
                    Snapshot("gate-3");
                    world=Storage.Decode(Storage.Encode(world),rules);
                    NextVoiceGate(world.Get(selected)!,5);break;
                case 40:
                    Snapshot("gate-5");NextVoiceGate(p,8);break;
                case 41:
                    Snapshot("gate-8");world.Config["chance0"]=100;
                    NextVoiceGate(p,0);break;
                case 42:
                    Snapshot("gate-win");Click(1087,ProfileTabsY+30);break;
                case 43:
                    Expect(part==1&&p.History.Count(f=>f.Tag==FactTag.Attempt)==8,"all eight attempts remain in the biography");
                    Snapshot("gate-life");
                    GD.Print("INSPECTOR COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("INSPECTOR FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void NextVoiceGate(Actor p,int failures){
        for(int i=0;i<1200;i++){
            world.Advance(World.Month);
            if(failures==0?p.Rank==1:p.Voice?.Topic==VoiceTopic.Failed&&World.PastOf(p).Failures==failures){
                Expect(failures!=0||p.Voice is {Topic:VoiceTopic.Victory} v&&v.Text.Contains('八'),"gate outcome "+failures);
                GD.Print("Gate ",world.Tick," ",p.Name," ",p.Voice!.Text);
                Select(p.Id);toastLife=0;return;
            }
        }
        throw new Exception($"gate {failures} did not resolve, rank {p.Rank}, {p.Why}");
    }
}
