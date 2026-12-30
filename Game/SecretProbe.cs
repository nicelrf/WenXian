using Godot;
using WenXian.Sim;
using static WenXian.Sim.SecretArt;
namespace WenXian.Game;

public partial class Main {
    int manualFrame,manualClip,manualStill;
    void GroupStompProbe(bool film){
        BannerStage(true);
        world.Config["duelForce"]=1;world.Config["evadeWill"]=0;
        var c=world.Campaigns.Single();
        var giant=world.Get(c.SideA[0])!;
        giant.Manuals=new(){Known=1<<(int)Giant};
        Expect(world.SelectSecret(giant,Giant),"group giant main");
        void Place(int id,double x,double y){
            var p=world.Get(id)!;
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
        }
        Place(giant.Id,-35,-15);
        Place(c.SideA[1],-103,-52);Place(c.SideA[2],-112,11);
        for(int j=0;j<3;j++)Place(c.SideB[j],-3,-34+j*19);
        for(int n=0;n<24&&giant.Encounter?.Live?.A.Cast==null;n++)world.Advance(1);
        var shot=giant.Encounter!.Live!.A.Cast!;
        Expect(shot.Blow.Move==World.Stomp,"group stomp cast");
        for(int j=0;j<3;j++){
            var body=world.Get(c.SideB[j])!.Encounter!.Live!.A;
            body.X=body.PrevX=body.HomeX=shot.AimX+(j==0?19:j==1?27:4);
            body.Y=body.PrevY=body.HomeY=shot.AimY+(j-1)*16;
        }
        if(!film){
            world.Advance((int)(shot.Release-world.Tick));
            GD.Print("GROUP STOMP ",shot.Victims.Length," · ",string.Join(',',shot.Victims));
            Expect(shot.Victims.Length==3&&shot.Victims.All(c.SideB.Contains),"three enemy impacts");
        }
        pointer=new(130,166);zoom=3.04f;camera=new(-19,-72);selected=0;carry=0;labels=false;toastLife=0;
    }
    void SecretProbe(){
        bool film=command=="manual-film";
        if(++captureFrame<(film?2:5))return;
        captureFrame=0;
        string[] titles=["shelf","books","swords","marsh","wolf","giant","couple","yin","waves","swords-cast","swords-hit","swords-return","swords-play","swords-end","wolf-claw","giant-play","rebirth","backfire","crowd","stomp-rise","stomp-land","stomp-far","stomp-recover","stomp-group"];
        if(!film&&OS.GetCmdlineUserArgs().Contains("--wolf-views"))
            titles=[..titles,"wolf-side","wolf-howling","wolf-step","wolf-reach","wolf-wide","wolf-left"];
        try{
            int n;
            if(film){
                ReadOnlySpan<int> sequence=[2,5,23,4,3,6,8,16];
                ReadOnlySpan<int> duration=[105,57,39,60,46,47,24,75];
                if(manualFrame>0){
                    Snapshot("shot"+(manualStill++).ToString("D4"));
                    if(manualFrame<duration[manualClip]){
                        int divisor=sequence[manualClip]==8?4:3;
                        if(manualFrame%divisor==0)world.Advance(1);
                        carry=(manualFrame%divisor+.08)/divisor;
                        if(sequence[manualClip]==8)Track(world.People[0]);
                        manualFrame++;QueueRedraw();return;
                    }
                    manualClip++;
                }
                if(manualClip>=sequence.Length){
                    GD.Print("MANUAL FILM COMPLETE ",manualStill);running=false;GetTree().Quit();return;
                }
                n=sequence[manualClip];manualFrame=1;GD.Print("MANUAL CLIP ",titles[n]," ",manualStill);
            }else n=probeStep++;
            if(!film&&n>0){
                Snapshot(titles[n-1]);
                Expect(Storage.Hash(world)==savedState,"render must not alter "+titles[n-1]);
                if(n==1){
                    var recipient=world.Get(selected)!;
                    int stones=recipient.Stones;
                    Click(1020,742);
                    Expect(recipient.Bag.CopiesOf(Yin)==0&&Storage.Hash(world)==savedState,"secret shelf has no purchase action");
                    if(giftAmount==""){
                        ClickTreasurySlot(0);
                        Expect(giftAmount=="1"&&Storage.Hash(world)==savedState,"manual selection defaults to a single volume");
                        probeStep--;QueueRedraw();return;
                    }
                    Click(620,795);
                    Expect(recipient.Bag.CopiesOf(Yin)==1&&recipient.Reading(Yin)!=null&&recipient.Stones==stones,
                        "secret shelf gifts the selected manual without payment");
                }
            }
            if(n==titles.Length){GD.Print("MANUALS COMPLETE");running=false;GetTree().Quit();return;}
            if(n==23){
                GroupStompProbe(film);
                savedState=Storage.Hash(world);QueueRedraw();return;
            }
            FieldStage(23,n==8);
            var p=Artisan(Crop,28,68);
            var q=Artisan(Crop,32,66);
            p.Until=q.Until=World.Year*60;p.End=q.End=100*World.Year;
            p.X=p.FromX=p.ToX=-34;q.X=q.FromX=q.ToX=34;
            p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=14;
            p.Roots=31;p.DivineRoots=true;
            if(film&&n!=8)p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=-14;
            selected=n is 0 or 1 or 7 or 8?p.Id:0;zoom=3.25f;labels=false;carry=.48;toastLife=0;
            pointer=new(130,166);
            camera=new(0,-12);
            int shot=n;
            if(n>=24){
                int direction=n==29?-1:1;
                p.X=p.FromX=p.ToX=-70*direction;
                q.X=q.FromX=q.ToX=70*direction;
                q.Y=q.FromY=q.ToY=n==29?48:30;
                zoom=n==28?1.15f:4;
                n=4;
            }else if(n>=19)n=5;
            if(n is >=9 and <=15)n=n switch{14=>4,15=>5,_=>2};
            switch(n){
                case 0:OpenTreasury("秘籍");break;
                case 1:
                    world.PlanPath(p,Discipline.Body);world.Promote(p,true);
                    p.Manuals=new(){Known=1<<(int)Giant};
                    Expect(world.SelectSecret(p,Giant)&&world.GiveTreasure(p,World.BookOf(Swords).Key),"start study");
                    Open(Page.School);sub=2;break;
                case >=2 and <=5:{
                    var art=n switch{2=>Swords,3=>Marsh,4=>WolfGod,_=>Giant};
                    world.PlanPath(p,n switch{3=>Discipline.Spell,4=>Discipline.Spirit,_=>Discipline.Body});world.Promote(p,true);
                    p.Manuals=new(){Known=1<<(int)art};
                    if(n==2||n==5)Expect(world.SelectSecret(p,art),"choose "+art);
                    if(n==2)world.AcquireWear(p,Armory.Weapon(1,0),true);
                    world.PlanPath(q,Discipline.Body);world.Promote(q,true);
                    world.Config["duelForce"]=1;world.Config["evadeWill"]=0;
                    if(shot is >=19 and <=22){
                        p.X=p.FromX=p.ToX=shot==21?34:-28;
                        q.X=q.FromX=q.ToX=shot==21?-1:-5;
                        p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=-9;
                        Expect(world.Possess(p)&&world.PlayerChallenge(p,q,DuelMotive.Wealth)=="","stomp fighter");
                        double x=q.X,y=q.Y;
                        Expect(world.PlayerStrike(p,x,y,Array.IndexOf(world.PlayerAttacks(p),World.BookOf(Giant).Name))=="","transform");
                        Expect(world.PlayerStrike(p,x,y,Array.IndexOf(world.PlayerAttacks(p),World.Stomp))=="","order stomp");
                        for(int t=0;t<18&&p.Encounter?.Live?.A.Cast==null;t++)world.Advance(1);
                        var s=p.Encounter!.Live!.A.Cast!;
                        Expect(s.Blow.Move==World.Stomp,"stomp attack");
                        world.Advance((int)(s.Release-world.Tick)+(shot==19?-2:shot==22?1:0));
                        if(shot is 20 or 21)Expect(s.Resolved==world.Tick&&!s.Miss,"stomp connects");
                        carry=0;zoom=2.8f;camera=new(0,-58);selected=0;break;
                    }
                    Expect(world.Challenge(p,q,DuelMotive.Wealth)!=null,"fight "+art);
                    world.Advance(film?1:shot switch{9=>2,10=>12,11=>15,12=>23,13=>98,14=>13,
                        24 or 28 or 29=>1,25=>3,26=>5,27=>6,_=>n==4?2:9});
                    if(shot>=24){
                        carry=shot is 25 or 26?.5:.04;
                        Expect(world.AuraOf(p)?.Wolf is {Placed:true},"deployed "+titles[shot]);
                    }
                    Expect(world.AuraOf(p)?.Art==art,"active "+art);
                    if(n==5){zoom=2.5f;camera.Y=-44;}
                    if(shot is 12 or 15)zoom=1.17f;
                    if(shot==10)Expect(world.AuraOf(p)?.Blades?.Any(b=>world.Tick-b.At<=2)==true,"sword hit");
                    break;
                }
                case 6:
                    world.ChosenSex[p.Id]=false;world.ChosenSex[q.Id]=true;
                    Expect(world.EditTie(p,q,DivineTie.Pair)=="","pair");
                    p.Manuals=new(){Known=1<<(int)Lovers};q.Manuals=new(){Known=1<<(int)Lovers};
                    p.Act=q.Act=Work.Meditate;zoom=4;
                    Expect(world.DualPractice(p),"couple active");break;
                case 7:
                    Expect(world.Apprentice(p,q,true),"direct pupil");
                    p.Manuals=new(){Known=1<<(int)Yin};p.End=World.Year*10+1;world.Advance(1);
                    Expect(p.Manuals.Mark==q.Id,"soul seal");zoom=4;break;
                case 16:case 17:{
                    for(int seed=23;seed<82;seed++){
                        FieldStage(seed);
                        p=Artisan(Crop,68,68);q=Artisan(Crop,26,66);
                        p.Until=q.Until=World.Year*20;
                        if(!world.Apprentice(p,q,true))continue;
                        p.Manuals=new(){Known=1<<(int)Yin};p.End=World.Year*7+1;
                        world.Advance(1);
                        if((world.Get(q.Id)!=null)!=(n==17))continue;
                        var host=world.People.Single(x=>x.Manuals?.BackfireAt>0||x.Manuals?.Former==p.Id);
                        if(!film)world.Advance(12);camera=new((float)host.X,(float)host.Y-20);
                        zoom=4;labels=false;selected=0;toastLife=0;
                        break;
                    }
                    Expect(world.People.Any(x=>n==16?x.Manuals?.Former==p.Id:x.Manuals?.BackfireAt>0),titles[n]);
                    break;
                }
                case 18:{
                    world.Config["duelForce"]=1;world.Config["evadeWill"]=0;
                    for(int i=0;i<4;i++){
                        var art=new[]{Swords,WolfGod,Giant,Marsh}[i];
                        if(i>0){p=Artisan(Crop,29,65+i);q=Artisan(Crop,33,58+i);}
                        p.Roots=31;p.DivineRoots=true;
            if(film&&n!=8)p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=-14;
                        world.PlanPath(p,i switch{1=>Discipline.Spirit,3=>Discipline.Spell,_=>Discipline.Body});world.Promote(p,true);
                        world.PlanPath(q,Discipline.Body);world.Promote(q,true);
                        p.X=p.FromX=p.ToX=i%2==0?-152:103;q.X=q.FromX=q.ToX=p.X+62;
                        p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=i<2?-54:88;
                        p.Manuals=new(){Known=1<<(int)art};
                        if(i is 0 or 2)Expect(world.SelectSecret(p,art),"crowd main");
                        Expect(world.Challenge(p,q,DuelMotive.Wealth)!=null,"crowd fight");
                    }
                    zoom=1.98f;world.Advance(4);
                    Expect(world.People.Count(x=>world.AuraOf(x)!=null)==4,"four simultaneous manifestations");
                    break;
                }
                case 8:{
                    world.PlanPath(p,Discipline.Spell);world.Promote(p,true);world.Promote(p,true);
                    p.Manuals=new(){Known=1<<(int)Waves};
                    var m=world.Maps[0];var start=m.Point(Crop);
                    p.X=p.FromX=p.ToX=start.X;p.Y=p.FromY=p.ToY=start.Y;
                    var reason=world.GuideWalk(p,0,Crop+6*96+6);
                    Expect(reason==""&&p.Leg?.Water!=null,"flight "+reason);
                    for(int t=0;t<500&&!world.RidingWave(p);t++)world.Advance(1);
                    Expect(world.RidingWave(p),"over sea");if(!film)world.Advance(3);
                    Expect(world.RidingWave(p),"wake active");
                    Track(p);break;
                }
            }
            if(film){
                if(n is >=2 and <=6)camera.Y=n==5?-73:-36;
                if(n==2)zoom=3.85f;
                if(n==3)zoom=2.94f;
                selected=0;carry=.025;labels=false;toastLife=0;
            }
            savedState=Storage.Hash(world);QueueRedraw();
        }catch(Exception e){GD.PrintErr("MANUALS FAILED ",probeStep," ",e);running=false;GetTree().Quit(2);}
    }
}
