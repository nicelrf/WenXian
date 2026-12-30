using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Developer captures always use an isolated world. The captions belong
    // to the film only and never draw over a player's map.
    static readonly (Gesture left,Gesture right,string title,string a,string b)[] socialScenes=[
        (Gesture.Visit,Gesture.Ally,"相见","登门叙旧","结为挚友"),
        (Gesture.Apprentice,Gesture.Learned,"师门","弟子拜师","学成谢师"),
        (Gesture.Scroll,Gesture.Pills,"相赠","赠卷与接卷","送出筑基丹"),
        (Gesture.Confront,Gesture.Apology,"恩怨","当面对质","躬身致歉"),
        (Gesture.Tend,Gesture.Rescue,"援手","运气疗伤","脱险道谢"),
        (Gesture.Spar,Gesture.Farewell,"作别","切磋收招","临别嘱托")
    ];
    const int FilmTicks=60;
    int filmCard;
    void StageCast(){
        FieldStage(311);
        for(int row=-3;row<=3;row++)for(int col=-3;col<=3;col++)
            world.Maps[0].SuppressedTrees.Add(Crop+row*96+col);
        zoom=4;pointer=new(1402,820);world.Tick=0;
        var (x,y)=world.Maps[0].Point(Crop);
        camera=new(x,y-16);
        for(int i=0;i<4;i++){
            var a=Artisan(Crop,i==1?78:i==3?35:26,new[]{40,66,58,27}[i]);
            a.X=x+(i/2==0?-51:51)+(i%2==0?-19:19);a.Y=y+(i%2==0?-2:2);
            a.Until=World.Year;a.Facing=i%2==0?Facing.East:Facing.West;
        }
    }
    void SceneFrame(Gesture left,Gesture right,float phase){
        foreach(var p in world.People)p.Moment=default;
        void SetPair(int n,Gesture kind){
            var a=world.Get(n)!;var b=world.Get(n+1)!;
            world.ShowMoment(kind,a,b);
            if(!world.TryMoment(a,out var record))throw new Exception("cannot start "+kind);
            a.Moment=b.Moment=record with{Start=world.Tick-(long)Math.Floor(phase*record.Duration)};
        }
        // Each take covers the entire clip. Different clip lengths use
        // separate start ticks but the same continuous world clock.
        world.Tick=100;carry=0;
        SetPair(1,left);SetPair(3,right);
    }
    void SocialReel(){
        int f=probeStep-1;
        if(f>=0){
            using var screen=GetViewport().GetTexture().GetImage();
            if(screen.SaveJpg(System.IO.Path.Combine(capture,"pair"+f.ToString("D4")+".jpg"),.98f)!=Error.Ok)
                throw new IOException("capture failed");
            if(socialParts.Count!=4)throw new Exception("missing partner at "+f);
        }
        if(++f>=socialScenes.Length*FilmTicks){
            GD.Print("SOCIAL FILM COMPLETE ",f);running=false;GetTree().Quit();return;
        }
        filmCard=f/FilmTicks;
        int k=f%FilmTicks;
        if(f==0)StageCast();
        zoom=7;
        var scene=socialScenes[filmCard];
        // Sample both animations at high frame rate, without changing the
        // production durations or assigning a longer decision to anyone.
        if(k==0){
            SceneFrame(scene.left,scene.right,0);
            turns.Clear();
        }
        world.Tick=100+k;
        for(int i=1;i<=3;i+=2){
            Actor a=world.Get(i)!,b=world.Get(i+1)!;
            var m=a.Moment;
            double progress=(k+.05)/FilmTicks;
            double time=progress*m.Duration;
            a.Moment=b.Moment=m with{Start=world.Tick-(long)time};
        }
        probeStep++;QueueRedraw();
    }
    void DrawSocialReel(){
        GatherPeople();
        // Retiming is private to the montage. Both pairs play through the
        // production keyframes smoothly over the same number of film frames.
        float u=((probeStep-1)%FilmTicks+.05f)/FilmTicks;
        for(int i=1;i<=3;i+=2){
            var a=world.Get(i)!;var b=world.Get(i+1)!;var kind=a.Moment.Kind;
            Pair(a,socialFeet[i],b,socialFeet[i+1],EventPoses(kind,u),kind,u);
        }
        Terrain(world.Maps[current]);DrawScene();
        var scene=socialScenes[filmCard];
        Color band=new("102e30f5"),rice=new("fff3d0"),pale=new("c9decb"),trim=new("dcbc7d");
        Fill(0,0,1440,114,band);Line(0,112,1440,trim);
        SealText(52,77,"问仙",49,trim);
        T(186,71,"山中人事",24,pale,190);
        T(720,79,scene.title,46,rice,495,1,true);
        T(1386,73,$"{filmCard+1:00}   /   {socialScenes.Length:00}",26,trim,270,2);
        Fill(0,731,1440,169,band);Line(0,731,1440,trim);
        for(int i=0;i<2;i++){
            int x=i==0?360:1080;
            T(x,797,i==0?scene.a:scene.b,32,rice,560,1,true);
            T(x,843,socialParts[1+2*i].Verb+"   ·   "+socialParts[2+2*i].Verb,22,pale,560,1);
        }
        Rhombus(720,809,7,trim);
        Fill(0,895,(float)probeStep/(FilmTicks*socialScenes.Length)*1440,5,trim);
    }
    void VerifySocial(){
        StageCast();
        for(int j=1;j<=(int)Gesture.Refuse;j++){
            var kind=(Gesture)j;
            SceneFrame(kind,Gesture.Visit,.5f);
            GatherPeople();
            Expect(socialParts.Count==4&&socialParts[1] is {Lead:true,Other:2} part&&part.Kind==kind&&
                socialParts[2].Other==1&&socialParts[2].Facing==-part.Facing&&part.Pose.IsSocial&&
                socialParts[2].Pose.IsSocial,"paired poses "+kind);
        }
        var a=world.Get(1)!;var b=world.Get(2)!;
        SceneFrame(Gesture.Gift,Gesture.Trade,.5f);
        string hash=Storage.Hash(world);GatherPeople();var first=socialParts[1];
        GatherPeople();
        Expect(Storage.Hash(world)==hash&&first==socialParts[1],"paused poses and untouched state");
        b.X+=225;GatherPeople();Expect(!socialParts.ContainsKey(1),"no distant pass");
        FieldStage(5);
        a=Artisan(Crop,25);b=Artisan(Crop,40);a.X-=17;b.X+=17;
        world.Tick=20;GatherPeople();
        Expect(socialParts.Count==2&&socialParts[1].Other==2,"first meeting");
        string prior=socialParts[1].Verb;
        void ExpectMeeting(Courtesy expected,string verb){
            GatherPeople();
            Expect(socialParts.Count==2&&socialParts.Values.Any(p=>p.Verb==verb)&&
                socialParts[1].Other==2&&socialParts[2].Other==1,"wayside "+expected);
        }
        b.Rank=1;ExpectMeeting(Courtesy.Respect,"向前辈行礼");b.Rank=0;
        a.Family=new Kin{Mate=2};b.Family=new Kin{Mate=1};
        ExpectMeeting(Courtesy.Companion,"关切道侣");
        a.Family=new Kin{Father=2};b.Family=null;ExpectMeeting(Courtesy.Kin,"向长辈请安");
        a.Family=null;
        a.Teacher=b.Teacher=45;ExpectMeeting(Courtesy.Sect,"同门见礼");
        b.Teacher=a.Teacher=0;
        a.Friend=2;ExpectMeeting(Courtesy.Friend,"招呼故友");
        b.GriefUntil=300;ExpectMeeting(Courtesy.Comfort,"温言宽慰");b.GriefUntil=a.Friend=0;
        a.Links[b.Id]=new(){Memories=[new(Grace.Rescue,0,a.Site)]};
        ExpectMeeting(Courtesy.Owes,"躬身谢恩");
        a.Links[2]=new(){ChildhoodMeetings=World.FriendsAfter};
        b.Links[1]=new(){ChildhoodMeetings=World.FriendsAfter};
        ExpectMeeting(Courtesy.Childhood,"招呼儿时玩伴");
        a.Teacher=2;b.Pupils.Add(1);GatherPeople();
        Expect(socialParts.Count==2&&socialParts[1].Verb=="拜见师父"&&prior!=socialParts[1].Verb,"recognise the teacher");
        b.Act=Work.Meditate;GatherPeople();Expect(socialParts.Count==0,"no interruption of meditation");
        b.Act=Work.Rest;
        a.Ties=new Ledger{Cases=[new Dispute{Target=b.Id,Cause=Offense.Robbery}]};
        GatherPeople();Expect(socialParts[1].Verb=="冷眼相对","old resentment outranks a friendly greeting");
        world.Tick=49;GatherPeople();Expect(socialParts.Count==0,"the greeting ends");
        FieldStage(5);a=Artisan(Crop,36);b=Artisan(Crop,8);
        b.Guardian=a.Id;a.Wards=[b];world.Tick=20;
        ExpectMeeting(Courtesy.Guardian,"俯身叮嘱");
        if(World.FairsEnabled){
            FieldStage(5);var fair=new Fair{Site=world.Locate(0,Crop),Open=true};world.AddFair(fair);
            a=FairSeller(Crop,30,31);fair.Stalls.Add(a.Id);b=Artisan(Crop,30);
            a.Until=b.Until=World.Year;world.CheckFairs();world.Tick=20;
            ExpectMeeting(Courtesy.Browse,"招呼看货");
            world.ShowMoment(Gesture.Trade,a,b);world.Tick+=8;
            ExpectMeeting(Courtesy.Browse,"递交货物");
        }
        FieldStage(311);
        var o=new Outing{Stage=OutingStage.Pause,Leader=1,Stop=1,Deadline=World.Month};
        for(int i=0;i<8;i++){
            var p=Artisan(Crop,19+i);p.Party=o;o.Members.Add(p.Id);p.X+=(i%4-1.5f)*37;p.Y+=(i/4*2-1)*19;
        }
        var speakers=new HashSet<int>();
        world.Outings.Add(o);
        for(int i=0;i<World.Month;i++){
            world.Tick=i;GatherPeople();
            float phase=(float)i/World.Month;
            if(phase<.105f||phase>.895f){
                string verb=phase<.5f?"屈膝落座":"起身整衣";
                if(socialParts.Count!=8||socialParts.Values.Any(p=>p.Verb!=verb||p.Pose!=AirPose.Sit(SeatBlend(phase))))
                    throw new Exception("uneven seat transition at "+i);
                continue;
            }
            if(SeatedTime(phase)*World.Month<6){
                if(socialParts.Count!=8||socialParts.Values.Any(p=>p.Verb!="与同伴见礼"))
                    throw new Exception("missing seated greeting at "+i);
                continue;
            }
            var who=socialParts.Where(p=>p.Value.Verb!="听同伴讲述").ToArray();
            if(who.Length!=1||socialParts.Count!=8||socialParts.Any(p=>p.Key!=who[0].Key&&p.Value.Other!=who[0].Key))
                throw new Exception("out of turn at "+i);
            speakers.Add(who[0].Key);
        }
        Expect(speakers.Count==8,"all eight speak and face the current speaker");
        FieldStage(311);
        a=Artisan(Crop,7);b=Artisan(Crop,12);
        a.Playmate=b.Id;b.Playmate=a.Id;a.Pastime=b.Pastime=Pastime.Chat;
        world.Tick=8;GatherPeople();Expect(socialParts.Count==0&&Activity(a)==null,"children walk before chatting");
        world.Tick=12;GatherPeople();Expect(socialParts.Count==2,"children talk face to face");
        world.Tick=41;GatherPeople();Expect(socialParts.Count==0&&Activity(b)==null,"children leave together");
    }
    void SocialTest(){
        if(++captureFrame<4)return;
        try{
            if(command=="social-film"){SocialReel();return;}
            if(captureFrame%4!=0)return;
            switch(probeStep++){
                case 0:VerifySocial();StageCast();SceneFrame(Gesture.Scroll,Gesture.Pills,.5f);break;
                case 1:
                    Expect(socialHands.Count==4&&rendered.Count==4,"two independent handovers with four grips");
                    Snapshot("gifts");SceneFrame(Gesture.Apprentice,Gesture.Tend,.5f);break;
                case 2:
                    Expect(socialHands.Count==2,"treatment has two endpoints");
                    Snapshot("lesson-heal");
                    var at=rendered.Single(t=>t.id==1).v-V.Down*18*PersonSize;pointer=at;
                    Expect(ActorAt(at)==1,"gesturing actor is pickable");break;
                case 3:Snapshot("hover");Select(1,false);break;
                case 4:Snapshot("profile");StageCast();
                    foreach(var p in world.People)p.Moment=default;
                    var a=world.Get(1)!;var b=world.Get(2)!;
                    Expect(world.BeginTalk(a,b,150),"ordinary paired talk");
                    var c=world.Get(3)!;var d=world.Get(4)!;
                    Expect(world.Apprentice(c,d,true)&&world.SeedHistoricalArt(c)&&world.BeginLesson(c,d,c.Arts[0]),"ordinary lesson");
                    world.Tick=67;break;
                case 5:
                    Expect(socialParts.Count==4&&socialParts[3].Other==4,"long lesson and talk are visible");
                    Snapshot("long");StageCast();SceneFrame(Gesture.Gift,Gesture.Spar,.55f);
                    for(int j=0;j<96;j++){
                        var p=Artisan(Crop,27);p.X+=(j%16-8)*27;p.Y+=j/16<3?-62-22*(j/16):62+22*(j/16-3);
                    }
                    zoom=2;break;
                case 6:
                    Expect(rendered.Count==100&&socialParts.ContainsKey(1)&&Sky.CrowdCount>=80,"mixed crowd");
                    Snapshot("crowd");GD.Print("SOCIAL COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("SOCIAL FAILED ",ex);running=false;GetTree().Quit(2);}
    }
}
