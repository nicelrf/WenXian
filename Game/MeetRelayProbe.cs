using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using IO=System.IO;
namespace WenXian.Game;
public partial class Main {
    IO.FileStream? relayStream;
    int relayFrame,relayStar,relayAirframes,relayPass;
    long relayStart;
    string relayShot="";
    // Find a genuine close finish with an independent replay. This capture
    // uses the same player-facing camera and the unmodified simulation.
    long FindCloseFinish(){
        var replay=MeetFixture.Create(rules,24,24,seed:3721,liveDodge:true);
        var meet=replay.Meets.Single();
        replay.Advance(meet.OpenAt);
        while(meet.Announced&&replay.Tick<meet.OpenAt+15000){
            replay.Advance(1);
            if(meet.Rite is {Phase:"收势"} r&&r.Since==replay.Tick&&r.FromA.Gap(r.FromB)<4){
                GD.Print($"CLINCH {replay.Tick} pair={r.First}/{r.Second} gap={r.FromA.Gap(r.FromB):F4} bow={r.Until} after={r.A.Mark.Gap(r.B.Mark):F4}");
                return replay.Tick;
            }
        }
        throw new InvalidOperationException("未覆盖贴身决胜");
    }
    void RelayProbe(bool film,bool finish){
        try{
            if(++captureFrame<5)return;
            const int lead=24;
            int k=film?3:1;
            if(captureFrame==5){
                world=MeetFixture.Create(rules,24,24,seed:3721,liveDodge:true);
                EnterWorld();Speed(0);
                var meet=world.Meets.Single();
                relayStart=(finish?FindCloseFinish():meet.OpenAt)-lead;
                world.Advance(relayStart);WatchGallery(meet);
                if(finish)ToggleMeetDetail();
                pointer=new(-300,-500);Engine.MaxFps=0;
            }
            var m=world.Meets[0];
            if(captureFrame>9){
                var r=m.Rite;
                string shot=(r?.Phase??(m.Running==null?"候":"斗法"))+" "+m.Preparing?.Phase+" "+m.Returning?.Phase;
                bool changed=shot!=relayShot;
                if(changed){
                    GD.Print($"RELAY {world.Tick} {shot} stage={r?.First}/{r?.Second} prep={m.Preparing?.First}/{m.Preparing?.Second} returning={m.Returning?.First}/{m.Returning?.Second}");
                    relayShot=shot;
                }
                if(finish&&world.Tick==relayStart+lead&&relayFrame%k==0)
                    Expect(r is {Phase:"收势"}&&r.FromA.Gap(r.FromB)<4,"实际对局出现近身决胜");
                if(finish&&r is {Phase:"还礼"}){
                    if(relayPass==0)Expect(r.A.Mark.Gap(r.B.Mark)>=59.999,"退开还礼");
                    relayPass++;
                }
                bool air=false;
                foreach(var e in m.Entries){
                    if(world.Get(e.Person) is not {} p||!world.MeetProcession(p,carry,out var move)||!move.Boat||move.Lift<.7)continue;
                    air=true;break;
                }
                if(air)relayAirframes++;
                if(!finish&&m.Returning!=null&&r?.Phase=="上阶")relayPass++;
                if(film){
                    using var frame=GetViewport().GetTexture().GetImage();
                    if(relayStream==null){
                        GD.Print($"RGB {frame.GetWidth()}x{frame.GetHeight()}");
                        relayStream=IO.File.Create(IO.Path.Combine(capture,"relay.rgb"));
                    }
                    frame.Convert(Image.Format.Rgb8);relayStream.Write(frame.GetData());
                }else if(changed||finish&&r?.Phase is ("收势" or "还礼")||air&&relayFrame%3==0||relayFrame%30==0||r?.Phase is "上阶" or "下阶"&&relayFrame%5==0)
                    Snapshot($"relay-{world.Tick}");
                if(world.Tick-relayStart>=(finish?105:390)){
                    relayStream?.Dispose();relayStream=null;
                    if(finish)Expect(relayPass==13*k,"退开后完整还礼");
                    else Expect(relayPass>0&&relayAirframes>0,"候场交接与飞舟同时出现在实机流程");
                    GD.Print($"RELAY COMPLETE {relayFrame+1} air={relayAirframes} overlap={relayPass} hash={Storage.Hash(world)}");
                    running=false;GetTree().Quit();return;
                }
                if(++relayFrame%k==0){world.Advance(1);SyncArena();}
                carry=relayFrame%k/(double)k;
            }
            if(finish){
                if(world.Get(following) is {} actor)Track(actor);
                QueueRedraw();return;
            }
            // Capture-only camera. Never move the actors or set combat outcomes.
            double age=world.Tick-m.OpenAt+carry;
            var origin=SitePoint(m.Site);
            meetDetail=m.Rite!=null;
            zoom=2.58f;camera=origin-new V(0,9);
            if(age<0){
                zoom=MeetZoom;camera=GalleryCentre(m);
            }else if(m.Rite is {Leaving:false} rite&&m.Groups.Sum(g=>g.Next)==0){
                if(relayStar==0)relayStar=world.MeetTrips[rite.First].Berth>=2*World.MeetRingSeats?rite.First:rite.Second;
                if(world.Get(relayStar) is {} a&&world.MeetProcession(a,carry,out var move)){
                    float u=rite.Phase switch{
                        "行礼"=>0,
                        "登台"=>1-Mathf.SmoothStep(0f,1f,(float)move.Progress),
                        _=>1
                    };
                    var point=new V((float)move.X,(float)move.Y);
                    zoom=Mathf.Lerp(zoom,4.2f,u);
                    camera=camera.Lerp(point-new V(0,15),u);
                }
            }else if(m.Preparing is {Phase:"整衣" or "离席"} p){
                // Frame the next pair and the live fight within the same shot.
                var seatA=world.MeetDock(m.Site,p.First);var seatB=world.MeetDock(m.Site,p.Second);
                int far=world.MeetTrips[p.First].Berth>world.MeetTrips[p.Second].Berth?p.First:p.Second;
                var farSeat=far==p.First?seatA:seatB;
                var offset=new V(farSeat.X,farSeat.Y)-origin;
                float reach=p.Phase=="整衣"?Mathf.SmoothStep(0,.78f,(float)((FieldTime-p.Since)/(p.Until-p.Since)))
                    :1-Mathf.SmoothStep(.47f,1f,(float)((FieldTime-p.Since)/(p.Until-p.Since)));
                camera+=offset*.42f*reach;
                zoom=Mathf.Lerp(zoom,Math.Min(1.75f,Math.Min(605/(Math.Abs(offset.X)*.62f+95),292/(Math.Abs(offset.Y)*.62f+68))),reach);
            }else if(m.Groups.Sum(g=>g.Next)==1){
                // Stay on the side of the next pair while they step past
                // the departing fighter. Pull out again as they separate.
                float u=Mathf.SmoothStep(246,266,(float)age)*(1-Mathf.SmoothStep(310,350,(float)age));
                zoom=Mathf.Lerp(2.58f,4.35f,u);
                camera.X+=140*u;
            }
            QueueRedraw();
        }catch(Exception e){
            relayStream?.Dispose();relayStream=null;GD.PrintErr("RELAY FAILED ",e);running=false;GetTree().Quit(2);
        }
    }
}
