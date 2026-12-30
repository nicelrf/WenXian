using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void NarrativeProbe(){
        if(++captureFrame%8!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    world=MeetFixture.Create(rules);
                    var meet=world.MeetAt(0)!;
                    long deadline=meet.OpenAt+12*World.Year;
                    while(meet.History.Count==0&&world.Tick<deadline)world.Advance(1);
                    var medal=meet.History.Single().Medals.First(m=>m.Place==1);
                    world=Storage.Decode(Storage.Encode(world),rules);
                    EnterWorld();Speed(0);Select(medal.Person);
                    break;
                case 2:
                    var champion=world.Get(selected)!;
                    Expect(champion.Voice?.Text.Contains("魁首")==true,"夺魁心声在读档后的实机人物面板显示");
                    Snapshot("夺魁心声");
                    part=1;index=0;fullLife=false;
                    break;
                case 3:
                    var person=world.Get(selected)!;
                    Expect(milestones.Count(i=>person.History[i].Tag==FactTag.MeetOutcome)==1&&
                        milestones.All(i=>person.History[i].Type!=Deed.Spar||person.History[i].Tag==FactTag.MeetOutcome),
                        "默认要事只显示大会名次，普通的逐场切磋不占要事");
                    Snapshot("大会要事");
                    OpenLife(person);
                    Expect(LifeRows(openedLife!).Any(i=>person.History[i].Tag==FactTag.MeetOutcome),"生平篇章使用同一套要事筛选");
                    break;
                case 4:
                    Snapshot("生平篇章");
                    GD.Print("NARRATIVE COMPLETE");
                    running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr("NARRATIVE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
