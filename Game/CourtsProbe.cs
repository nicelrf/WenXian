using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    byte[] courtsOpening=[];
    void CourtsProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                const int n=128,mid=64*n+64;
                var map=Region.Generate(315,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
                var next=new World(761,0,rules,new(rules.Default){
                    ["visitors"]=0,["sectChance"]=0,["warKill"]=0,["risk"]=0,["warParty"]=2,["duelForce"]=1
                },[map]);
                foreach(var (cell,name) in new[]{(mid-28,"沈长川"),(mid+28,"陆明远"),(mid+25*n,"温如意"),(mid-25*n,"许昭")}){
                    Actor Born(string label){
                        var p=next.SpawnAt(0,cell,new BirthPlan{Name=label,Roots=1,Type=6});
                        next.PlanPath(p,Discipline.Body);next.Promote(p,true);
                        p.Stones=5000;p.Until=World.Year*4;next.SetConsignment(p,false);return p;
                    }
                    var head=Born(name);Expect(next.FoundSect(head),"建立独立山门");
                    var court=next.Leads(head)!;Expect(next.MoveMaterial(court,head,5,true,3000),"宗门公库");
                    var disciple=Born("");disciple.Friend=head.Id;Expect(next.Admit(court,disciple),"招录门人");
                }
                next.Reindex();world=next;seed=761;EnterWorld();Speed(0);toastLife=0;
                courtsOpening=Storage.Encode(world);OpenDynasty(2,2);return;
            }
            var a=world.CourtById(1)!;var b=world.CourtById(2)!;
            var c=world.CourtById(3)!;var d=world.CourtById(4)!;
            switch(probeStep){
                case 2:Click(1123,101);break;
                case 3:Expect(sub==5,"外交进入附庸");Snapshot("offer");Click(1058,605);break;
                case 4:Click(920,541);break;
                case 5:
                    Expect(world.PatronOf(b)==d,"实点订立附庸");toastLife=0;
                    world.Advance(World.Year);savedState=Storage.Hash(world);break;
                case 6:
                    Expect(b.Charter!.Total>0&&Storage.Hash(world)==savedState,"岁贡与只读观察");
                    Snapshot("charter");
                    Expect(world.DeclareWar(a,b)&&world.SendAid(d,world.WarOf(a)!),"守方援军");
                    OpenWars(world.WarOf(a)!.Id);break;
                case 7:Click(1055,797);break;
                case 8:Expect(showSiege,"合兵与攻守");Click(1076,603);break;
                case 9:Expect(world.WarOf(c)?.Attacks(c.Id)==true,"实点调兵协攻");Click(684,395);break;
                case 10:
                    Expect(world.WarOf(c)?.Assault==AssaultPlan.Enclose,"切换合围");
                    world.Advance(13);toastLife=0;break;
                case 11:Snapshot("siege");Click(913,794);break;
                case 12:Expect(warCourts&&showWings,"攻方分宗");Snapshot("wings");Click(1221,393);break;
                case 13:Expect(!showWings&&warCourts,"守方分宗");Snapshot("aid");Click(1224,793);break;
                case 14:Click(920,541);break;
                case 15:
                    Expect(archiveWars&&lastWar?.War is {Wings.Length:1,Aid.Length:1}&&world.Campaigns.Count==0,"战后两军归档");
                    Snapshot("settled");OpenDynasty(b.Id,5);break;
                case 16:Click(1232,489);break;
                case 17:Click(920,541);break;
                case 18:
                    Expect(b.Charter==null&&world.WarBlock(d,b)!="","独立后保留休兵");
                    Expect(Storage.Hash(world)==Storage.Hash(Storage.Decode(Storage.Encode(world),rules)),"读回一致");
                    RestoreWorld(Storage.Decode(courtsOpening,rules),"breach");Speed(0);toastLife=0;break;
                case 19:
                    foreach(int id in b.Roster)world.Get(id)!.DuelReady=World.Year;
                    Expect(world.DeclareWar(a,b),"大殿遭围");
                    var siege=world.WarOf(a)!;
                    world.DirectSiege(siege,AssaultPlan.Rush,GuardPlan.Hold);
                    foreach(int id in a.Roster){
                        var p=world.Get(id)!;p.Site=siege.Site;
                        (p.X,p.Y)=world.Maps[0].Point(world.Cell(siege.Site));p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
                    }
                    world.Advance(18);
                    Expect(siege.Breached&&siege.HallLoss>0&&siege.StoreLoss>0,"山门实地占领与两处战损");
                    Locate(b.Site);zoom=1.85f;labels=true;pointer=new(1360,55);break;
                case 20:Snapshot("damage");OpenWars(world.WarOf(a)!.Id);break;
                case 21:Click(1052,792);break;
                case 22:Snapshot("breach");Click(1231,448);break;
                case 23:Click(922,541);break;
                case 24:
                    Expect(b.Charter?.Surrender==true&&b.Stones==3000&&world.Campaigns.Count==0,"守方请降，库藏未动");
                    Snapshot("surrender");
                    GD.Print("COURTS COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
}
