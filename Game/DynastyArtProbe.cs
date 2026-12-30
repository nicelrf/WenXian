using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Visual fixture. The six volunteers are put at the field before the
    // first tick. The campaign and its independent casts then use the world clock.
    void BannerStage(bool weaponsOnly=false){
        FieldStage(23);
        zoom=3.18f;labels=true;
        int site=world.Locate(0,Crop);
        var land=world.Maps[0];
        var founders=new List<Sect>();
        foreach(int d in new[]{-1,1}){
            var king=Artisan(Crop+d*13*(1-96),32);
            world.Promote(king,true);king.Stones=2800;
            if(!world.FoundSect(king))throw new InvalidOperationException("没有建成验收山门");
            var court=world.MemberOf(king)!;
            founders.Add(court);
            foreach(int robe in d<0?new[]{68,42,97}:new[]{80,66,16}){
                var p=Artisan(world.Cell(king.Site),robe==16?77:26,robe);
                int style=robe switch{68=>0,42=>3,97=>7,80=>8,66=>1,_=>6};
                world.PlanPath(p,style==Armory.Staff?Discipline.Spirit:Discipline.Body);world.Promote(p,true);
                if(weaponsOnly){
                    p.Bag.Gear[0].Ready=World.Month;
                    p.Bag.Papers.Clear();
                }
                var weapon=Armory.Weapon(1,style);
                if(!world.Admit(court,p)||!world.AcquireWear(p,weapon,true))throw new InvalidOperationException("验收出战失败");
                p.Site=site;
                (p.X,p.Y)=land.Point(Crop);
                p.X+=d*(robe%2==0?42:68);
                p.Y+=robe switch{68 or 80=>-26,42 or 66=>3,_=>32};
                p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            }
        }
        Expect(world.DeclareWar(founders[0],founders[1],"山口争地",site),"campaign established at field");
        var c=world.Campaigns.Single();
        c.SideA.AddRange(founders[0].Roster.Where(id=>id!=founders[0].Leader));
        c.SideB.AddRange(founders[1].Roster.Where(id=>id!=founders[1].Leader));
        c.PresentA=c.PresentB=3;
    }
    void DynastyArtTest(){
        try{
            int f=captureFrame++;
            if(f==0&&OS.GetCmdlineUserArgs().Contains("--guide-film")){
                OpenSpearTrial();guideFilm=battleFilm=battleFrames=true;
                guideRounds=world.Get(1)!.Encounter!.Rounds;
                QueueRedraw();return;
            }
            if(f==0&&OS.GetCmdlineUserArgs().Contains("--duo-film")){
                FieldStage(23);
                var a=Artisan(Crop,28,68);var b=Artisan(Crop,78,66);
                a.Until=b.Until=World.Year;
                a.X-=66;b.X+=66;
                foreach(var p in new[]{a,b}){world.PlanPath(p,Discipline.Body);world.Promote(p,true);p.Bag.Gear[0].Ready=World.Month;p.Bag.Papers.Clear();}
                world.Config["duelForce"]=1;
                Expect(world.AcquireWear(a,PracticeWeapon(2,0,Affinity.Attack),true)&&
                    world.AcquireWear(b,PracticeWeapon(8,0,Affinity.Mana),true),"spear against bow in open field");
                Expect(world.Challenge(a,b,DuelMotive.Wealth) is {Live:not null},"independent movement film");
                zoom=4;Speed(1);toastLife=0;
                duoFilm=battleFilm=battleFrames=true;
                QueueRedraw();return;
            }
            if(f==0&&OS.GetCmdlineUserArgs().Contains("--court-film")){
                Load("courts");toastLife=0;Speed(1);
                var c=world.Campaigns.Single();
                GD.Print("COURTS start=",world.Tick," clash=",c.Clash);
                courtFilm=battleFilm=battleFrames=true;
                QueueRedraw();return;
            }
            if(courtFilm||duoFilm||guideFilm){
                if(!CaptureBattle(f-1))QueueRedraw();
                return;
            }
            if(!World.SecretRealmsEnabled&&f==0){
                BannerStage();captureFrame=10;
            }else if(f==0){
                FieldStage(23);labels=true;
                var entrant=Artisan(Crop,31,76);
                Expect(world.OpenRealmAt(entrant.Site,0,false)&&world.SeekRealm(entrant),"entered a heart tower");
                savedState=Storage.Hash(world);
            }else if(f==2){
                var p=painted.Single(x=>x.Item.Mark?.War==0).Item;
                var center=p.Foot-new V(0,39)*p.Scale;
                Expect(!rendered.Any(x=>x.id==1)&&world.Get(1)!.InRealm,"visitor hidden behind gate");
                Expect(MapPropAt(center)?.Mark?.War==0&&Storage.Hash(world)==savedState,"opaque portal picked, drawing leaves world unchanged");
                Snapshot("heart");
                DoubleClick(center.X,center.Y);
                Expect(view==Page.Realm,"gate opens roster");
            }else if(f==3){
                FieldStage(23);labels=true;zoom=3.23f;camera.Y-=20;
                Expect(world.OpenRealmAt(world.Locate(0,Crop),2,true),"armory entrance");
            }else if(f==5){
                Snapshot("armory");world.Tick=world.Realm!.Seal;
            }else if(f==7){
                Snapshot("sealed");zoom=.26f;
            }else if(f==9){
                Snapshot("distant");BannerStage();
            }else if(f==12){
                Snapshot("muster");
                Expect(formation.Count==0&&marchers.Count==6&&marchers.Values.Select(v=>v.Foot).Distinct().Count()==6,
                    "six mobile volunteers at their own coordinates");
                Expect(painted.All(p=>p.Item.Mark?.War is null or 0),"no staged standards or clearing");
                var id=world.Campaigns.Single().Id;
                Click(715,844);
                Expect(view==Page.Wars&&warFocus==id&&!inArena,"map button opens wars on demand");
                Open(Page.Game);pointer=new(1400,31);Speed(1);
                world.Config["duelForce"]=1;world.Advance(1);
                Expect(world.ActiveDuels.Count(d=>d.CampaignId>0&&d.Chase==null)>0,"live engagement");
                savedState=Storage.Hash(world);
                battleFilm=OS.GetCmdlineUserArgs().Contains("--live-film");
                battleFrames=battleFilm||OS.GetCmdlineUserArgs().Contains("--dynasty-clip");
            }else if(f>12){
                if(f==13)Expect(Storage.Hash(world)==savedState,"no game changes while drawing combat");
                if(CaptureBattle(f-13))return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DYNASTY ART FAILED ",e);running=false;GetTree().Quit(2);}
    }

    readonly Dictionary<SkillCast,(double X,double Y)> testedAim=[];
    readonly HashSet<string> battleShots=[];
    bool battleFilm,battleFrames,courtFilm,duoFilm,guideFilm;
    int trackedFighter;
    List<DuelRound>? guideRounds;
    bool CaptureBattle(int frame){
        int length=guideFilm?217:courtFilm?210:battleFilm?180:81;
        if((courtFilm||duoFilm||guideFilm)&&frame>=length){
            if(guideFilm){
                Expect(guideRounds!.FirstOrDefault() is {Miss:true,Dodged:true}&&guideRounds!.Any(s=>s.Kind==CastKind.Melee),
                    "guided sidestep dodges arrow and spear closes in");
            }
            GD.Print("LIVE complete tick=",world.Tick," shots=",string.Join(" ",battleShots)," casts=",testedAim.Count);
            running=false;GetTree().Quit();return true;
        }
        if(frame>=length+2){
            Snapshot("observe");
            GD.Print("LIVE SHOTS ",string.Join(" ",battleShots)," · casts ",testedAim.Count);
            Expect(testedAim.Count>1&&battleShots.Contains("moving")&&battleShots.Contains("aim"),
                "independent casts and real movement observed");
            GD.Print("DYNASTY ART COMPLETE");running=false;GetTree().Quit();return true;
        }
        if(frame>=length){
            if(frame==length){
                foreach(var (id,p) in formation){
                    var here=p.Foot-new V(0,PersonSize*19);
                    if(p.Body==null||ActorAt(here)!=id||here.X<70||here.X>1350||here.Y<220||here.Y>740)continue;
                    DoubleClick(here.X,here.Y);
                    Expect(selected==id,"click selects the moving fighter");
                    trackedFighter=id;
                    break;
                }
                Expect(trackedFighter>0,"at least one selectable participant");
            }else{
                var p=formation[trackedFighter];
                Expect(p.Foot.X>10&&p.Foot.X<ProfileLeft&&p.Foot.Y>196&&p.Foot.Y<590,
                    "tracked fighter framed between controls and HUD");
            }
            return false;
        }
        void Shot(string key){ if(battleShots.Add(key)){Snapshot(key);GD.Print("SHOT ",key," frame ",frame);} }
        foreach(var (id,p) in formation){
            if(p.Body is not {} body)continue;
            V pos=p.Foot;
            if(AtFormation(world.Get(id)!) is not {} loc||Screen(loc.X,loc.Y).DistanceTo(pos)>.2f)
                throw new InvalidOperationException("tracked point and drawn foot diverged");
            if(Math.Abs(body.X-body.PrevX)+Math.Abs(body.Y-body.PrevY)>.001)Shot("moving");
            if(body.DodgeUntil>CombatTime&&body.DodgeUntil>0&&body.DodgeUntil<=world.Tick+4)Shot("dodge");
            if(body.Cast is not {} s)continue;
            if(testedAim.TryGetValue(s,out var aim)&&aim!=(s.AimX,s.AimY))throw new InvalidOperationException("aim drifts");
            testedAim[s]=(s.AimX,s.AimY);
            if(CombatTime<s.Release)Shot("aim");
            if(s.Resolved==0&&CombatTime>s.Release+1&&s.Kind==CastKind.Bolt)Shot("cast");
            if(s.Kind==CastKind.Melee&&s.Resolved!=0&&CombatTime>=s.Resolved)Shot("melee");
            if(s.Resolved>0&&CombatTime>=s.Resolved)Shot(s.Miss?"miss":"impact");
        }
        if(world.ActiveDuels.Any(d=>d.Live is {A.Cast.Resolved:0,B.Cast.Resolved:0}))Shot("simultaneous");
        if(frame==42)Snapshot("reply");
        if(courtFilm&&frame%30==0)Snapshot("tick-"+world.Tick);
        if(battleFrames){
            if(battleFilm){
                using var shot=GetViewport().GetTexture().GetImage();
                if(shot.GetFormat()!=Image.Format.Rgb8)shot.Convert(Image.Format.Rgb8);
                File.WriteAllBytes(System.IO.Path.Combine(capture,$"live-{frame:000}.rgb"),shot.GetData());
            }else Snapshot($"duel-{frame:00}");
        }
        if(guideFilm&&frame<57){
            if(frame==12)Press(Key.Q);
            if(frame>=12&&frame<45){
                V pos=DodgeOrigin(dodgeGuide!)+new V(0,95*Mathf.SmoothStep(12,26,frame));
                GetViewport().PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos},true);
                if(frame==44){Snapshot("guide");Click(pos.X,pos.Y);}
            }
            if(frame==56){Press(Key.Space);toastLife=0;}
            return false;
        }
        if(frame%3==2)world.Advance(1);
        carry=(frame+1)%3/3d;
        if(duoFilm&&world.ActiveDuels.FirstOrDefault()?.Live is {} duel){
            var p=BattlefieldPoint(duel.A);
            var q=BattlefieldPoint(duel.B);
            camera=(p+q)*.5f-new V(0,18);
        }
        if(guideFilm&&world.Get(following) is {} watched)Track(watched);
        return false;
    }
}
