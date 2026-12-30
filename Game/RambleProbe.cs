using Godot;
using WenXian.Sim;
using R=WenXian.Sim.RambleAct;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Each card uses the normal scene, depth sort, cloth, hands and clock.
    // The fixture changes only the activity and framing of this small party.
    static readonly R[] rambleFilm=[R.Tea,R.Chess,R.Qin,R.Paint,R.Poetry,R.Tea,R.Talk,R.Picnic,R.Wine,R.Shade,R.Fish,R.Arts];
    static readonly int[] rambleSizes=[3,4,5,6,7,8,8,6,5,7,8,8];
    static readonly R[] rambleChecks=Enum.GetValues<R>();
    const int RambleShots=150;
    readonly Dictionary<int,(V foot,float yaw)> fixedSeatCheck=[];
    float largestGlance;
    string? seatError;
    void CheckFixedSeat(Actor a,V foot,float yaw,AirPose pose){
        if(fixedSeatCheck.TryGetValue(a.Id,out var before)&&
           (!foot.IsEqualApprox(before.foot)||Math.Abs(Mathf.AngleDifference(yaw,before.yaw))>.0001f))
            seatError=$"rotating / moving seat {a.Id} frame {probeStep}";
        fixedSeatCheck[a.Id]=(foot,yaw);
        largestGlance=Math.Max(largestGlance,Math.Abs(pose.SeatTurn)*3.2f);
    }
    int rambleFrame;
    void ArrangeRamble(R activity,int count=3){
        bool shore=activity is R.Skim or R.Splash or R.Fish;
        fixedSeatCheck.Clear();largestGlance=0;
        FieldStage(311,shore);world.Tick=0;carry=0;turns.Clear();
        var m=world.Maps[0];
        int cell=shore?Crop+97:Crop;
        for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++)m.SuppressedTrees.Add(cell+i+j*96);
        var (x,y)=m.Point(cell);
        var party=new Outing{Stage=OutingStage.Pause,Kind=OutingKind.Ramble,Activity=activity,Stop=1,
            Leader=1,Showman=1,Deadline=World.Month,Winner=1,ViewCell=shore?cell+97:-1};
        int site=world.Locate(0,cell);
        party.Route.Add(site);
        world.Outings.Add(party);
        for(int k=0;k<count;k++){
            var a=Artisan(cell,k switch{0=>33,1=>28,2=>72,3=>43,4=>23,5=>37,6=>63,_=>30},
                k switch{0=>40,1=>58,2=>66,3=>12,4=>32,5=>80,6=>52,_=>90});
            a.Party=party;party.Members.Add(a.Id);a.Act=k==0?Work.Invite:Work.Keep;
            float shift=count==3?k switch{0=>-12,1=>0,_=>12}:0;
            int dy=k switch{0=>-2,1=>3,_=>-3};
            a.X=x+shift;a.Y=y+dy-(shore?10:0);a.Until=World.Month;
            a.Facing=k==0?Facing.East:Facing.West;
        }
        zoom=shore?6.35f:activity==R.Race?4.25f:RestingTogether(activity)?9:7;
        if(count>3)zoom=count<6?8:7.35f;
        if(shore&&count>3)zoom=6.5f;
        camera=new(x,y-(shore?6:activity==R.Stars?23:RestingTogether(activity)?9:13));
        pointer=new(1405,815);
    }
    static readonly (R act,int n)[] partyChecks=rambleChecks.Where(RestingTogether)
        .SelectMany(act=>Enumerable.Range(2,7).Select(n=>(act,n))).ToArray();
    int seatCheck;
    void CheckRambleSeats(){
        if(seatCheck>0){
            var (act,n)=partyChecks[seatCheck-1];
            var party=world.Get(1)!.Party!;
            Expect(rendered.Count==n&&socialParts.Count==n&&gatheringSpots.ContainsKey(party),"whole party seated "+n+" "+act);
            foreach(var (foot,id,_) in rendered){
                V at=gatheringSpots[party]+SpotOffset(act,GuestNumber(party,id),n);
                Expect(world.WalkingNow(world.Get(id)!)&&foot.IsEqualApprox(Screen(at.X,at.Y)),"rendered planned seat "+id);
                Expect(ActorAt(foot-V.Down*PersonSize*12)==id,"seated and selectable "+id);
                Expect(socialParts[id].Other!=id&&party.Members.Contains(socialParts[id].Other),"looks at companion "+id);
            }
            Snapshot($"party-{n}-{act}");
            string hash=Storage.Hash(world);
            var positions=socialFeet.ToArray();
            float before=zoom;
            zoom=.22f;GatherPeople();zoom=before;GatherPeople();
            Expect(positions.All(p=>socialFeet[p.Key].IsEqualApprox(p.Value))&&Storage.Hash(world)==hash,
                "same seats and world after camera cut "+n);
        }
        if(seatCheck==partyChecks.Length){
            GD.Print("PARTY SEATS COMPLETE ",seatCheck);running=false;GetTree().Quit();return;
        }
        var next=partyChecks[seatCheck++];
        ArrangeRamble(next.act,next.n);
        // Exercise a non-leader presenter and the wrap to the first guest.
        var o=world.Get(1)!.Party!;
        o.Showman=next.n;
        world.Advance(World.Month/2);rambleFrame=Array.IndexOf(rambleChecks,next.act);
        QueueRedraw();
    }
    void RambleProbe(){
        if(++captureFrame<4)return;
        try{
            if(captureFrame==4){
                for(int guests=2;guests<=8;guests++){
                    var (length,interval)=ToastTiming(guests);
                    double seconds=length*World.Month*.79/World.TickRate;
                    Expect(seconds>=.70&&interval>0&&Math.Abs(ToastBegin+(guests-1)*interval+length-ToastEnd)<1e-6&&
                        ToastLift(0)==0&&ToastLift(.46f)==1&&ToastLift(1)==0,$"toast pace for {guests} guests: {seconds:F3}s");
                }
            }
            bool film=command=="ramble-film";
            var cards=film?rambleFilm:rambleChecks;
            int n=film?RambleShots:1;
            if(!film&&captureFrame%4!=0)return;
            if(!film&&seatCheck!=0){CheckRambleSeats();return;}
            if(probeStep>0){
                var last=cards[(probeStep-1)/n];
                int expected=film?rambleSizes[(probeStep-1)/n]:3;
                if(rendered.Count!=expected||last!=R.Cultivate&&socialParts.Count!=expected)
                    throw new Exception($"missing actor / pose {last} {rendered.Count} / {socialParts.Count}");
                if(film){
                    if(seatError!=null)throw new Exception(seatError);
                    if(probeStep%n==0){
                        Expect(fixedSeatCheck.Count==expected,"stationary roots "+last);
                        if(last is R.Talk or R.Poetry or R.Shade||last==R.Tea&&expected>3)
                            Expect(largestGlance>.2f,"looking around "+last);
                        GD.Print("FIXED SEATS ",expected," ",last," frames ",n," max glance ",largestGlance);
                    }
                    using var frame=GetViewport().GetTexture().GetImage();
                    if(frame.SaveJpg(System.IO.Path.Combine(capture,$"stop{probeStep-1:0000}.jpg"),.97f)!=Error.Ok)
                        throw new IOException("无法保存游山镜头");
                }else{
                    Snapshot($"stop-{(int)last:00}-{last}");
                    GD.Print("RAMBLE SHOT ",last," ",string.Join(" ",socialParts.Values.Select(p=>p.Verb)));
                    var p=rendered.First(a=>a.id==1);
                    foreach(var person in rendered){
                        float height=RestingTogether(last)?12:16;
                        Expect(ActorAt(person.v-V.Down*height*PersonSize)==person.id,"pick "+last+" "+person.id);
                    }
                    if(RestingTogether(last)){
                        var team=world.Get(1)!.Party!;
                        Expect(gatheringSpots.ContainsKey(team),"same gathering "+last);
                        Expect(socialParts.Values.All(x=>x.Pose.IsSocial),"group pose "+last);
                    }
                    if(last==R.Qin){
                        var first=socialParts[1];string hash=Storage.Hash(world);
                        GatherPeople();Expect(first==socialParts[1]&&Storage.Hash(world)==hash,"paused activity has no simulation side effects");
                    }
                }
            }
            if(probeStep==cards.Length*n){
                GD.Print("RAMBLE COMPLETE ",probeStep);
                if(!film){CheckRambleSeats();return;}
                running=false;GetTree().Quit();return;
            }
            int j=probeStep/n,k=probeStep%n;
            var activity=cards[j];
            if(k==0)ArrangeRamble(activity,film?rambleSizes[j]:3);
            double at=film?World.Month*(k+.05)/n:activity switch{
                R.Wine=>34,R.Splash=>24,R.Skim=>21,R.Fish=>25,R.Chess=>30,R.Poetry=>9,R.Paint=>39,
                R.Guard=>25,R.Race or R.Chase=>14,R.Flowers=>33,_=>24
            };
            world.Tick=(long)at;carry=at-world.Tick;
            rambleFrame=j;probeStep++;QueueRedraw();
        }catch(Exception e){GD.PrintErr("RAMBLE FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawRambleReel(){
        GatherPeople();Terrain(world.Maps[current]);DrawScene();
        var cards=command=="ramble-film"?rambleFilm:rambleChecks;
        Color band=new(0x102f30f8),paper=new(0xfff2d2ff),tint=new(0xdcc082ff);
        Fill(0,0,1440,105,band);Line(0,103,1440,tint);
        SealText(52,74,"问仙",49,tint);
        T(186,69,$"{world.Outings[0].Members.Count} 人同游",24,paper,220);
        T(720,73,World.RambleName(cards[rambleFrame]),42,paper,488,1,true);
        T(1386,68,$"{rambleFrame+1:00}   /   {cards.Length:00}",26,tint,270,2);
        Fill(0,758,1440,142,band);Line(0,758,1440,tint);
        int seats=world.Outings[0].Members.Count,width=1440/seats;
        for(int k=0;k<seats;k++){
            int x=width/2+k*width;
            T(x,817,world.Who(k+1),25,tint,width-24,1,true);
            T(x,861,socialParts.TryGetValue(k+1,out var part)?part.Verb:"同伴共修",seats>5?20:25,paper,width-24,1);
            if(k<seats-1)Rhombus(x+width/2,828,6,tint);
        }
        Fill(0,895,1440*(float)probeStep/(cards.Length*(command=="ramble-film"?RambleShots:1)),5,tint);
    }
}
