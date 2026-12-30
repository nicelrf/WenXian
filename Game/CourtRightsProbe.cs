using Godot;
using WenXian.Sim;
namespace WenXian.Game;
public partial class Main {
    void CourtRightsProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                Load("sample");Speed(0);
                var sect=world.Sects.Values.MaxBy(x=>x.Roster.Count)!;
                Expect(sect.Direct.Count>=3&&sect.Roster.Count>=100,"real sample seats");
                selected=sect.Leader;Open(Page.Game);OpenSect(sect);
                savedState=Storage.Hash(world);toastLife=0;return;
            }
            var s=world.Sects[compoundSite];
            switch(probeStep){
                case 2:Snapshot("summary");Click(373,200);break;
                case 3:Expect(hallTab==1,"roster");Snapshot("people");Click(1046,263);break;
                case 4:Expect(hallMode==3,"direct seats");Snapshot("direct");Click(1090,369);break;
                case 5:Expect(hallTab==2&&s.Direct.ContainsKey(steward),"direct inspection");Snapshot("stock");Click(1204,202);break;
                case 6:Expect(hallTab==6,"accounts");Snapshot("ledger");Click(851,263);break;
                case 7:Expect(hallMode==1,"requisitions");Snapshot("requests");
                    Expect(Storage.Hash(world)==savedState,"read-only inspection");
                    OpenSect(world.Sects.Values.MinBy(x=>x.Stones)!);break;
                case 8:Expect(world.Austerity(s),"low balance");Snapshot("duty");AtHall(6);break;
                case 9:Snapshot("suspended");OpenWardrobe(world.Get(s.Leader)!);break;
                case 10:Snapshot("robe");Open(Page.Game);Press(Key.F3);break;
                case 11:Expect(view==Page.Settings,"open settings");ClickGroup("宗门财权");break;
                case 12:Expect(group=="宗门财权"&&draft["courtFloor"]=="2000","settings defaults");Snapshot("settings");GD.Print("COURT RIGHTS COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception ex){GD.PrintErr(ex.ToString());running=false;GetTree().Quit(1);}
    }
}
