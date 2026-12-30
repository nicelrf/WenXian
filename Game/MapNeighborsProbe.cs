using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    bool HasNeighborLink(int map)=>hits.Any(hit=>hit.action==mapNeighborClicks[map]);

    void ClickNeighborLink(int map){
        var button=hits.Single(hit=>hit.action==mapNeighborClicks[map]).r.GetCenter();
        Click(button.X,button.Y);
    }

    void MapNeighborsTest(){
        if(++captureFrame%5!=0)return;
        try{
            int east=Array.IndexOf(world.Bearings,3);
            switch(++probeStep){
                case 1:
                    var maps=Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,512,512)).ToArray();
                    world=new World(418,0,rules,maps:maps,greatWild:true);
                    world.SpawnAt(0,maps[0].FindLand(maps[0].Cells.Length/2+maps[0].Width/2));
                    EnterWorld();Speed(0);toastLife=0;
                    savedState=Storage.Hash(world);
                    break;
                case 2:
                    Expect(current==0&&Enumerable.Range(1,5).All(HasNeighborLink),"central overview shows all five neighboring maps");
                    Snapshot("overview");ClickNeighborLink(east);
                    break;
                case 3:
                    Expect(current==east&&fieldRegion==world.Maps[east]&&zoom==Fit(world.Maps[east]),"single click opens the eastern map");
                    Expect(HasNeighborLink(0)&&!HasNeighborLink(Array.IndexOf(world.Bearings,7)),"return link skips the map beyond the central neighbor");
                    ClickNeighborLink(0);
                    break;
                case 4:
                    Expect(current==0&&Storage.Hash(world)==savedState,"round trip preserves the paused world and actor location");
                    zoom=.5f;
                    break;
                case 5:
                    Expect(!Enumerable.Range(1,5).Any(HasNeighborLink),"zoomed inland view has no screen-pinned neighbor links");
                    camera=MapEdgePoint(world.Maps[0],1,0);
                    break;
                case 6:
                    Expect(HasNeighborLink(east)&&Enumerable.Range(1,5).Count(HasNeighborLink)==1,"panning to the eastern edge reveals its link");
                    Snapshot("eastern-edge");ClickNeighborLink(east);
                    break;
                case 7:
                    Expect(current==east,"the link also works at close zoom");
                    ClickNeighborLink(0);
                    break;
                case 8:
                    Expect(!Compass.Cardinal(world.Bearings[world.GreatWildMap]),"the mountain realm is diagonal in this world");
                    ClickNeighborLink(world.GreatWildMap);
                    break;
                case 9:
                    Expect(current==world.GreatWildMap&&fieldRegion==world.Maps[current],"diagonal link opens the current mountain realm");
                    Snapshot("mountain");ClickNeighborLink(0);
                    break;
                case 10:
                    Expect(current==0&&Storage.Hash(world)==savedState,"return from the mountains preserves world state");
                    Press(Key.M);
                    break;
                case 11:
                    Expect(compassOpen&&!Enumerable.Range(0,6).Any(HasNeighborLink),"open atlas owns its clicks");
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,512,512)]);
                    EnterWorld();Speed(0);toastLife=0;
                    break;
                case 12:
                    Expect(world.Maps.Length==1&&!Enumerable.Range(0,6).Any(HasNeighborLink),"a lone map has no neighbor links");
                    GD.Print("MAP NEIGHBORS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MAP NEIGHBORS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
