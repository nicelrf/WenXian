using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // A film fixture controls the departure lanes, never the subsequent
    // foot positions, gait, collision response, dialogue or camera turns.
    void RoadCast(int total,bool lesson=false){
        FieldStage(lesson?381:418,true);carry=0;turns.Clear();
        var m=world.Maps[0];
        int start=Crop-3+3*96;
        for(int y=-8;y<=4;y++)for(int x=-9;x<=9;x++)
            m.SuppressedTrees.Add(Crop+x*(1-96)+y*96);
        SendRoadGroup(start,total,lesson);
        zoom=total<=2?7:total==3?6:3.85f;
        world.Advance(4);TrackRoadCast();
    }
    void SendRoadGroup(int start,int total,bool lesson,bool stroll=true){
        var m=world.Maps[0];
        var party=new Outing{Stage=OutingStage.Walk,Leader=world.People.Count+1,Origin=world.Locate(0,start),Stop=1,
            Deadline=World.Year,GraceLimit=2*World.Year,Activity=RambleAct.View,Stops=[RambleAct.View],
            Destination=world.Locate(0,start+6*(1-96))};
        party.Route.Add(party.Destination);
        world.Outings.Add(party);
        int[] outfits=[66,23,89,38,47,72,25,81];
        for(int i=0;i<total;i++){
            int origin=start-i%2-i%4/2*(1-96)-i/4*2*(1+96);
            var p=Artisan(origin,i==0&&lesson?78:24+i,outfits[i]);
            party.Members.Add(p.Id);p.Party=party;p.Focus=party.Target;
            p.Journey=1;p.Fatigue=0;
            if(lesson&&i==1){
                p.Teacher=party.Leader;world.Get(party.Leader)!.Pupils.Add(p.Id);
            }
            if(i%2==1){
                var q=world.Get(p.Id-1)!;
                p.Links[q.Id]=new(){Like=93,Trust=80};q.Links[p.Id]=new(){Like=93,Trust=80};
            }
            int[] path=Enumerable.Range(0,7).Select(j=>origin+j*(1-96)).ToArray();
            (p.X,p.Y)=m.Point(origin);
            var goal=m.Point(path[^1]);
            world.FollowField(p,party.Target,goal.X,goal.Y,path,i==0?Work.Invite:Work.Keep,"沿岸同行",
                              purpose:stroll?JourneyPurpose.Patrol:JourneyPurpose.Routine);
        }
    }
    int TalkingParties()=>roadParts.Keys.Select(id=>world.Get(id)!.Party!.Leader).Distinct().Count();
    void RoadCrowdCast(){
        var m=Region.Generate(236,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray());
        world=new World(236,0,rules,maps:[m]);EnterWorld();Speed(0);
        zoom=1.42f;labels=false;carry=0;toastLife=0;pointer=new(1399,51);turns.Clear();
        for(int j=0;j<12;j++)
            SendRoadGroup(Crop+(j%3-1)*4*(1-96)+(j/3-1)*4*(1+96),8,false,j%2==0);
        world.Advance(6);
        for(int i=0;i<30;i++){
            TrackRoadCast();GatherPeople();
            if(roadParts.Count>=20&&TalkingParties()>=5)return;
            world.Advance(1);
        }
        throw new Exception("insufficient simultaneous conversations");
    }
    void CheckRoadCrowd(){
        int walking=world.People.Count(p=>p.Moving&&p.Step!=null&&p.Leg!=null&&world.WalkingNow(p));
        int visible=rendered.Where(r=>!r.tiny&&r.v.X>=0&&r.v.X<1440&&r.v.Y>=0&&r.v.Y<900).Select(r=>r.id).Distinct().Count();
        int groups=TalkingParties();
        int stroll=roadParts.Keys.Count(id=>world.Get(id)!.Leg!.Style==Gait.Stroll);
        GD.Print($"ROAD CROWD tick {world.Tick}, walking {walking}, visible {visible}, instanced {Sky.CrowdCount}, groups {groups}, chatting {roadParts.Count} ({stroll} stroll, {roadParts.Count-stroll} travel)");
        Expect(walking==96&&visible==96&&Sky.CrowdCount==96,"all twelve parties walking in the same view");
        Expect(groups>=5&&roadParts.Count>=20&&stroll>0&&stroll<roadParts.Count,"concurrent gestures on both gaits");
        foreach(int id in roadParts.Keys){
            var a=world.Get(id)!;var info=socialParts[id];
            if(a.Party!=world.Get(info.Other)?.Party||info.Pose!=StepPose(a,RescueAge(a)))
                throw new Exception("incorrect partner or gait in crowd");
        }
    }
    void TrackRoadCast(){
        V middle=V.Zero;
        foreach(var a in world.People){
            var step=world.MotionAt(a,carry);
            middle+=new V((float)step.X,(float)step.Y);
        }
        camera=middle/world.People.Count+new V(3,-14);
    }
    void CheckWalkingTalk(){
        var kinds=new HashSet<RoadPose>();
        for(int count=2;count<=8;count++){
            RoadCast(count,count==3);
            int active=0,largest=0,rests=0;
            for(int i=0;i<90;i++){
                world.Advance(1);TrackRoadCast();GatherPeople();
                if(roadParts.Count==0){rests++;continue;}
                active++;largest=Math.Max(largest,roadParts.Count);
                foreach(var (id,part) in roadParts){
                    var p=world.Get(id)!;var info=socialParts[id];kinds.Add(part.Action);
                    if(!p.Moving||info.Other==id||p.Party!=world.Get(info.Other)?.Party||
                       !roadParts.ContainsKey(info.Other)||info.Pose!=StepPose(p,RescueAge(p))||part.Amount is <0 or >1)
                        throw new Exception("wrong party or stride "+id+" at "+world.Tick);
                }
            }
            GD.Print($"ROAD COUNT {count}, active {active}, peak {largest}, rests {rests}");
            if(active==0||largest<2||rests==0)throw new Exception("no measured pauses / partners "+count);
        }
        Expect(kinds.Count>=5,"walking gestures visibly vary, "+string.Join(",",kinds));
        RoadCast(2);FindRoadPair();
        var a=world.Get(1)!;
        string before=Storage.Hash(world);var partA=socialParts[1];var turn=roadParts[1];
        GatherPeople();GatherPeople();
        Expect(before==Storage.Hash(world)&&partA==socialParts[1]&&turn==roadParts[1],"paused walking pose, identical world");
        var s=a.Step!;
        s.Wait=true;GatherPeople();Expect(roadParts.Count==0,"yielding before talking");s.Wait=false;
        s.KeepRight=true;GatherPeople();Expect(roadParts.Count==0,"narrow file");s.KeepRight=false;
        a.Mind.Interrupted=true;GatherPeople();Expect(roadParts.Count==0,"urgent action suppresses talk");a.Mind.Interrupted=false;
        s.X+=180;s.NextX+=180;GatherPeople();Expect(roadParts.Count==0,"lost contact");s.X-=180;s.NextX-=180;
        GatherPeople();Expect(roadParts.Count==2,"conversation resumes in range");

        // Confirm that the normal invitation and terrain planners produce
        // conversations outside the fixed lanes used for the review film.
        FieldStage(418,true);carry=0;
        var guide=Artisan(Crop,24);
        var o=new Outing{Leader=guide.Id,Origin=guide.Site,Destination=guide.Site};
        foreach(int offset in new[]{-3,-4*96,-2-6*96,-8}){
            var peer=Artisan(Crop+offset,28);
            peer.Until=2000;world.Attune(peer,Work.Keep,1);
            guide.Links[peer.Id]=new(){Like=85,Trust=75};peer.Links[guide.Id]=new(){Like=82,Trust=70};
            o.Asked.Add(peer.Id);
        }
        var f=guide.Mind.Begin();world.Observe(guide,f);f.Choice=Work.Invite;world.SendOuting(guide,o,f);
        int steps=0,seen=0;
        while(guide.Party!=null&&world.Tick<2600){
            world.Advance(1);
            if(o.Stage!=OutingStage.Walk)continue;
            TrackRoadCast();GatherPeople();steps++;if(roadParts.Count>0)seen++;
            if(steps>=120&&seen>=15)break;
        }
        Expect(seen>0,$"ordinary invitation, {seen}/{steps} moving ticks with visible exchanges");
    }
    void FindRoadPair(){
        for(int i=0;i<92;i++){
            TrackRoadCast();GatherPeople();
            if(roadParts.Count>=2&&roadParts.Values.Any(x=>x.Amount>.8f))return;
            world.Advance(1);
        }
        throw new Exception("no active walking pair");
    }
    const int RoadFrames=120;
    int roadFrame;
    void RoadTalkProbe(){
        try{
            if(command=="road-talk-film"){
                if(captureFrame>0){
                    using var image=GetViewport().GetTexture().GetImage();
                    if(image.SaveJpg(System.IO.Path.Combine(capture,$"walk{roadFrame:D4}.jpg"),.98f)!=Error.Ok)
                        throw new IOException("road review frame");
                    roadFrame++;
                }
                if(roadFrame>=RoadFrames*3){
                    GD.Print("ROAD FILM COMPLETE ",roadFrame);running=false;GetTree().Quit();return;
                }
                if(roadFrame%RoadFrames==0){
                    int take=roadFrame/RoadFrames;
                    RoadCast(take==0?2:take==1?3:8,take==1);
                    int cycle=(int)((world.Tick+World.IdentityRoll(world.Seed,1,world.Outings[0].Target)%45)%45);
                    world.Advance((45-cycle)%45);
                }else if(roadFrame%2==0)world.Advance(1);
                carry=(roadFrame%2)*.5;TrackRoadCast();
                captureFrame++;QueueRedraw();return;
            }
            if(++captureFrame%3!=0)return;
            switch(probeStep++){
                case 0:CheckWalkingTalk();RoadCast(2);FindRoadPair();break;
                case 1:Expect(rendered.Count==2,"both walkers rendered");Snapshot("pair");RoadCast(3,true);FindRoadPair();break;
                case 2:Snapshot("lesson");RoadCast(8);FindRoadPair();break;
                case 3:Snapshot("eight");RoadCrowdCast();break;
                case 4:
                    CheckRoadCrowd();
                    Snapshot("crowd");GD.Print("ROAD TALK COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ROAD TALK FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawRoadTalkFilm(){
        GatherPeople();Terrain(world.Maps[current]);DrawScene();
        int take=roadFrame/RoadFrames;
        string title=take==0?"故友沿岸闲谈":take==1?"师徒边走边说":"三五成伴";
        Color band=new("102e30f4"),rice=new("fff3d0"),trim=new("dcbc7d");
        Fill(0,0,1440,98,band);Line(0,96,1440,trim);
        SealText(48,70,"问仙",47,trim);
        T(182,64,"结伴游山",24,new Color("c9decb"),190);
        T(720,71,title,42,rice,550,1,true);
        T(1385,66,$"{take+1:00}   /   03",26,trim,240,2);
        Fill(0,892,1440,8,band);Fill(0,892,(roadFrame+1)*1440f/(RoadFrames*3),8,trim);
    }
}
