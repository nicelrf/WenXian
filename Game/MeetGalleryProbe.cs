using Godot;
using WenXian.Sim;
using IO=System.IO;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Isolated --capture scene. One tick per six rendered frames for the
    // 60 Hz take, one per frame for the contact-sheet / determinism check.
    IO.FileStream? galleryFrames;
    int galleryFrame,galleryVisitors,galleryWalkers;
    string galleryPhase="";
    long galleryStart;
    const int GalleryLead=68;
    void PrepareGallery(){
        world=MeetFixture.Create(rules,seed:3725,liveDodge:true);
        EnterWorld();Speed(0);
        var m=world.Meets[0];galleryStart=m.OpenAt-GalleryLead;
        world.Advance(galleryStart);
        WatchGallery(m);pointer=new(-500,-500);
        Engine.MaxFps=0;
        Expect(Arena&&speed==1&&m.Entries.Count==9,"五宗九人，正常速度入席");
        world.DuelResolved+=d=>{
            if(d.MeetPriority>0)GD.Print($"RESULT {world.Tick} {world.Who(d.Winner)} {d.Result} {d.Rounds.Count} exchanges");
        };
    }
    void PassGallery(MeetWorld m,int side){
        // Only arrange starting walks, not a spectator list. The same
        // invitation, walk, stop and departure rules run as in a normal game.
        var region=world.Maps[m.Map];int c=world.Cell(m.Site),n=region.Width;
        foreach(var (start,end) in side==0?new[]{(2+8*n,2+6*n),(3+7*n,3+5*n)}:new[]{(8+2*n,6+2*n),(7+3*n,5+3*n)}){
            var p=world.SpawnAt(m.Map,c+start);
            string why=world.GuideWalk(p,m.Map,c+end);
            GD.Print($"WALK {p.Id} {p.Name} {why} {p.Until}");
        }
    }
    void GalleryCamera(MeetWorld m){
        // Use exactly the same close-up the player can choose. The reel
        // starts with both banks in sight before we follow one contestant.
        if(m.Rite is {Phase:"整衣"}&&!meetDetail)ToggleMeetDetail();
        if(world.Get(following) is {} actor)Track(actor);
    }
    void GalleryFilm(bool film){
        try{
            if(++captureFrame<5)return;
            if(captureFrame==5)PrepareGallery();
            var m=world.Meets[0];int k=film?6:1;
            if(captureFrame>9){
                string phase=(m.Rite?.Phase??(m.Running!=null?"斗法":m.Drawn?"换场":"候场"))+" "+m.Returning?.Phase;
                int viewers=world.MeetVisitors.Values.Count(v=>v.Watching);
                bool changed=galleryPhase!=phase;
                if(changed||viewers!=galleryVisitors){
                    GD.Print($"GALLERY {world.Tick} {phase} {m.Rite?.First} {m.Rite?.Second} visitors={viewers} " +
                        string.Join(" ",world.MeetVisitors.Select(x=>$"{x.Key}:{x.Value.Started}/{x.Value.Until}")));
                    galleryPhase=phase;galleryVisitors=viewers;
                }
                galleryWalkers=Math.Max(galleryWalkers,viewers);
                if(film){
                    using var frame=GetViewport().GetTexture().GetImage();
                    if(galleryFrames==null){
                        GD.Print($"RGB {frame.GetWidth()}x{frame.GetHeight()}");
                        galleryFrames=IO.File.Create(IO.Path.Combine(capture,"meet.rgb"));
                    }
                    frame.Convert(Image.Format.Rgb8);
                    galleryFrames.Write(frame.GetData());
                }else if(changed||galleryFrame%14==0||
                    m.Rite is {Phase:"上阶" or "下阶" or "整衣" or "落座"} r&&(world.Tick-r.Since)%2==0)
                    Snapshot($"frame-{world.Tick}");
                if(m.Drawn&&m.Returning==null&&m.Rite is not {Leaving:true}&&m.Groups[0].Next>0){
                    galleryFrames?.Dispose();galleryFrames=null;
                    Expect(m.Groups[0].Bouts[0].Winner>0&&galleryWalkers>=2,"首场胜负及路人围观");
                    GD.Print($"MEET GALLERY COMPLETE frames={galleryFrame+1} viewers={galleryWalkers} hash={Storage.Hash(world)}");
                    running=false;GetTree().Quit();return;
                }
                if(++galleryFrame%k==0){
                    world.Advance(1);
                    if(world.Tick==m.OpenAt-43)PassGallery(m,0);
                    if(world.Tick==m.OpenAt-36)PassGallery(m,1);
                    SyncArena();
                    if(world.Tick-galleryStart>950)throw new Exception("超过录制时长");
                }
                carry=galleryFrame%k/(double)k;
            }
            GalleryCamera(m);QueueRedraw();
        }catch(Exception e){
            galleryFrames?.Dispose();galleryFrames=null;
            GD.PrintErr("MEET GALLERY FAILED ",e);running=false;GetTree().Quit(2);
        }
    }
}
