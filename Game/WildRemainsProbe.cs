using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    bool remainsTrial;
    void CheckRemains(){
        if(MapBusy||ChangingMap)return;
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            World NewMap(int id)=>new(id,0,rules,maps:[Region.Generate(id,0,64,64)],greatWild:true);
            if(step==1){
                var pictured=new HashSet<int>();
                foreach(int id in new[]{1,8973,334,7543,100,20334,11458,614,59101,62199,82277,418}){
                    world=NewMap(id);
                    string hash=Storage.Hash(world);
                    var sites=ScatterRemains(world);
                    int giants=sites.Count(s=>s.Art<Skeletons);
                    GD.Print($"REMAINS world={id} giants={giants} travellers={sites.Count-giants} poses={string.Join(',',sites.Select(p=>p.Art).Distinct())}");
                    var map=world.Maps[1];
                    bool sitesValid=sites.All(p=>map.Land(p.Cell)&&!world.Trees(1).TryGet(p.Cell,out _)&&
                        world.Mountains!.Dens.All(d=>d.Cell!=p.Cell&&d.Detail!=p.Cell&&d.View!=p.Cell));
                    Expect(giants>=3&&sites.Count>giants&&sitesValid,"placement "+id);
                    pictured.UnionWith(sites.Select(p=>p.Art));
                    Expect(sites.SequenceEqual(ScatterRemains(world))&&Storage.Hash(world)==hash,"observation and repeat "+id);
                }
                var records=ScatterRemains(world);
                Expect(pictured.Count==RemainKeys.Length&&records.Select(p=>p.Art).Distinct().Count()==RemainKeys.Length,
                    "all current plates are represented in the screenshot fixture");
                var loaded=Storage.Decode(Storage.Encode(world),rules);
                Expect(records.SequenceEqual(ScatterRemains(loaded)),"identical placements after save and read");
                loaded.Advance(240);world.Advance(240);
                Expect(Storage.Hash(world)==Storage.Hash(loaded)&&records.SequenceEqual(ScatterRemains(loaded)),"continue after read");
                EnterWorld();Speed(0);pointer=new(1403,754);
                foreach(var r in records)GD.Print($"SITE {RemainKeys[r.Art]} {r.Cell%144} {r.Cell/144} scale={r.Size:F3}");
                ViewWild(1,records[0].Cell);zoom=1.08f;
            }else if(step<=RemainKeys.Length+2){
                Snapshot(step==2?"overview":RemainKeys[step-3]);
                if(step<=RemainKeys.Length+1){
                    int index=step-2;
                    var r=remains.First(s=>s.Art==index);
                    ViewWild(1,r.Cell);zoom=index<Skeletons?3.1f:4;
                    if(index>=Skeletons)camera.Y+=18;
                }else {
                    Expect(remainsArt.All(p=>p?.Texture!=null),"all Blender plates reached canvas");
                    ViewWild(1,world.Mountains!.Dens.First(d=>d.Kind==1).Cell);
                }
            }else if(step==RemainKeys.Length+3){
                Snapshot("gate");
                var giant=remains.First(r=>r.Art==1);
                var (x,y)=world.Maps[1].Point(giant.Cell);
                camera=new(x-46,y+21);zoom=3.55f;
            }else if(step==RemainKeys.Length+4){
                Snapshot("clearing");SwitchMap(0);zoom=1.75f;
            }else if(step==RemainKeys.Length+5){
                Snapshot("home");
                Expect(!world.IsGreatWild(current)&&!wildStack.Any(x=>x.Part?.Group=="remains"),"human map clear");
                GD.Print("REMAINS PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("REMAINS FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
