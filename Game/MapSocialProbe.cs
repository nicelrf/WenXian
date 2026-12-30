using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    int streetFrame;
    void MapSocialProbe(){
        bool film=command=="map-social-film";
        if(++captureFrame%3!=0&&(!film||probeStep==0))return;
        try{
            void Setup(bool conflict){
                FieldStage(418,!conflict);
                world.Config["visitors"]=0;world.Config["risk"]=0;
                selected=following=0;labels=false;zoom=1.68f;
                pointer=new(1200,810);
                if(conflict){
                    world.Config["plunder"]=100;world.Config["shopChance"]=0;
                    world.Config["artisanRate"]=0;world.Config["ransom"]=17;
                    var leader=world.SpawnAt(0,Crop,new BirthPlan{NatureIds=[World.HeartId("贪婪")]});
                    foreach(int offset in new[]{-1,-96,-2}){
                        var helper=world.SpawnAt(0,Crop+offset,new BirthPlan{NatureIds=[World.HeartId("残暴")]});
                        helper.Links[leader.Id]=new(){Like=72};leader.Links[helper.Id]=new(){Like=72};
                        world.Attune(helper,Work.Keep,1);
                    }
                    var mark=world.SpawnAt(0,Crop+3,new BirthPlan{NatureIds=[World.HeartId("质朴")]});
                    foreach(var p in world.People){
                        p.Until=World.Year*3;p.Stones=100;
                        p.Bag.AddPaper(Design.Fire,0,2,16);world.RefreshOffers(p);
                    }
                    mark.Xp=world.Need(mark)*.21;
                    world.AcquireWear(mark,Armory.Get(0,BodySlot.Robe,Affinity.Myth),true);
                    leader.Until=2;world.Advance(2);
                    Expect(leader.Party?.Kind==OutingKind.Raid,"autonomous raid planned");
                    return;
                }
                var a=world.SpawnAt(0,Crop,new BirthPlan{Name="凌清音"});
                var o=new Outing{Leader=a.Id,Origin=a.Site,Destination=a.Site};
                foreach(var (name,offset) in new[]{("许轻舟",-3),("孟小雪",-4*96),("谢辞",-2-6*96),("陆照川",-8)}){
                    var b=world.SpawnAt(0,Crop+offset,new BirthPlan{Name=name});
                    b.Until=2000;world.Attune(b,Work.Keep,1);
                    b.Links[a.Id]=new(){Like=82,Trust=70};a.Links[b.Id]=new(){Like=85,Trust=75};
                    o.Asked.Add(b.Id);
                }
                var f=a.Mind.Begin();world.Observe(a,f);f.Choice=Work.Invite;world.SendOuting(a,o,f);
            }
            void StepTo(Func<bool> done){
                long end=world.Tick+1600;
                while(!done()&&world.Tick<end)world.Advance(1);
                Expect(done(),"map activity at "+world.Tick);
            }
            if(probeStep==0){
                Setup(false);
                StepTo(()=>world.People[0].Party?.Stage==OutingStage.Walk);
                var a=world.People[0];
                Expect(a.Party?.Members.Count==5,"five companions gathered by the river");
                var site=world.Sites[a.Target];
                camera=new((float)(a.X+site.X)/2,(float)(a.Y+site.Y)/2-30);
                var spar1=world.SpawnAt(0,Crop+3-6*96);
                var spar2=world.SpawnAt(0,Crop+3-6*96);
                spar1.Until=spar2.Until=World.Year*3;
                spar1.X-=46;spar2.X+=42;
                spar1.Bag.AddPaper(Design.Fire,0,2,10);spar2.Bag.AddPaper(Design.Fire,0,2,10);
                Expect(world.Challenge(spar1,spar2,DuelMotive.Spar)!=null,"spar alongside ramble");
                if(!film)world.Advance(14);
                probeStep++;
            }else{
                if(selected!=0||following!=0||Arena)throw new Exception("unprompted camera change");
                if(film){
                    using var screen=GetViewport().GetTexture().GetImage();
                    if(screen.SaveJpg(System.IO.Path.Combine(capture,"map"+(++streetFrame).ToString("D4")+".jpg"),.96f)!=Error.Ok)
                        throw new IOException("cannot save map frame");
                    if(probeStep==1){
                        if(world.People[0].Party is not {Stage:OutingStage.Pause} party||world.Tick<party.Deadline-15){
                            if(world.Tick>1500||world.People[0].Party==null)throw new Exception("stopped before talk");
                            world.Advance(1);
                        }else {
                            Expect(party.Members.Count==5,"all five arrived");
                            GD.Print("SCENE ",streetFrame);Setup(true);probeStep++;
                        }
                    }else if(world.Raids==0&&world.Tick<900){
                        if(world.ActiveDuels.Count>0)probeStep=3;
                        world.Advance(world.ActiveDuels.Count==0?2:1);
                    }else {
                        Expect(world.Raids==1&&probeStep==3,"live melee recorded");
                        GD.Print("MAP FILM ",streetFrame," ",world.Duels.Last().Result," ",world.Duels.Last().Property);
                        running=false;GetTree().Quit();return;
                    }
                }else{
                    switch(probeStep++){
                        case 1:Snapshot("stroll");zoom=.25f;break;
                        case 2:Snapshot("far");zoom=.95f;break;
                        case 3:Snapshot("pass");zoom=1.6f;
                            StepTo(()=>world.People[0].Party is {Stage:OutingStage.Pause});
                            world.Advance(16);break;
                        case 4:Snapshot("talk");Setup(true);
                            StepTo(()=>world.ActiveDuels.Count==5);world.Advance(13);break;
                        case 5:Snapshot("raid");Expect(formation.Count==5,"all five bodies in ordinary view");
                            zoom=.26f;break;
                        case 6:Snapshot("raid-far");zoom=.95f;break;
                        case 7:Snapshot("raid-normal");
                            StepTo(()=>world.Raids==1);
                            GD.Print("MAP SOCIAL OK ",world.Duels.Last().Result);
                            running=false;GetTree().Quit();return;
                    }
                }
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr(ex);running=false;GetTree().Quit(1);}
    }
}
