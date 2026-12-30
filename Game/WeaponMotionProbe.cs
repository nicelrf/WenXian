using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Use the engine's actual projection, controls and save code. The optional
    // film samples the motion at 50 Hz for a half-speed review.
    bool weaponFilm,weaponRealtime,bowFilm;
    // Sample the actual F7 clock at 30 fps. Briefly rest between weapons
    // without stretching any part of a shot.
    void BowReel(int frame){
        if(frame>0){
            using var image=GetViewport().GetTexture().GetImage();
            if(image.GetFormat()!=Image.Format.Rgb8)image.Convert(Image.Format.Rgb8);
            File.WriteAllBytes(System.IO.Path.Combine(capture,$"bow-{frame-1:0000}.rgb"),image.GetData());
        }
        int step=frame;
        foreach(var item in attackPatterns.Values){
            if(item.Style!=Armory.Bow)continue;
            double end=PracticeClock(Armory.Bow,.82,true,item);
            int count=(int)Math.Ceiling((end+.52)*30);
            if(step>=count){step-=count;continue;}
            if(step==0){
                GD.Print($"BOW {frame} {count} {item.Name}");
                StartDemonstration(item);poseAngle=1;poseWest=false;posePaused=true;
            }
            demonstrationTime=PracticeClock(Armory.Bow,Math.Min(step/30d,end),false,item);
            QueueRedraw();return;
        }
        GD.Print("BOW FILM COMPLETE");running=false;GetTree().Quit();
    }
    bool FindWeaponCast(int id,int expected=-1){
        for(int i=0;i<120;i++){
            if(world.Get(id)?.Encounter is not {Live:{} live} d)return false;
            var fighter=id==d.First?live.A:live.B;
            if(fighter.Cast is {} s&&world.Tick>=s.Release&&(s.Resolved==0||world.Tick==s.Resolved)){
                int action=WeaponAction(s.Blow,out _);
                if(action>=0&&(expected<0||expected==action)){
                    carry=.76;
                    if(world.Get(selected) is {} watched)Track(watched);
                    return true;
                }
            }
            world.Advance(1);
        }
        return false;
    }
    void WeaponMotionTest(){
        int f=captureFrame++;
        try{
            if(f==0){
                bowFilm=OS.GetCmdlineUserArgs().Contains("--bow-film");
                weaponRealtime=OS.GetCmdlineUserArgs().Contains("--weapon-realtime");
                weaponFilm=weaponRealtime||OS.GetCmdlineUserArgs().Contains("--weapon-film");
                for(int style=0;style<13;style++){
                    Pattern? sample=style==Armory.Bow?Armory.Weapon(1,style):null;
                    for(int i=0;i<16;i++){
                        double key=.22+.6*i/15;
                        if(Math.Abs(PracticeClock(style,PracticeClock(style,key,true,sample),false,sample)-key)>1e-6)
                            throw new Exception("试招逐帧时钟 "+style);
                    }
                    if(style>=9)continue;
                    var s=new SkillCast{Kind=CastKind.Melee,Start=10,Release=16,Resolved=16};
                    for(int mode=0;mode<4;mode++){
                        s.Counter=mode==1;s.FollowUp=mode==2;s.Miss=mode==3;
                        float prev=-1;
                        for(int i=0;i<=180;i++){
                            float value=WeaponBeat(style,s,10+i/20d);
                            if(!float.IsFinite(value)||value<prev||value>1.000001f||
                                i<120&&value>=7f/15||i==120&&value!=7f/15||i==180&&value<.99999f)
                                throw new Exception($"兵器时序 {style}/{mode}/{i}: {value}");
                            prev=value;
                        }
                    }
                }
                Expect(true,"13 playback clocks and 9 hit, miss, counter, follow-up release tracks");
                var bows=attackPatterns.Values.Where(item=>item.Style==Armory.Bow).ToArray();
                foreach(var item in bows){
                    var bow=BowSpec.For(item);
                    if(Measure(BowCaption(bow),14)>204)throw new Exception("图鉴弓箭参数截断 "+item.Name);
                    double TimeAt(double key)=>PracticeClock(Armory.Bow,key,true,item);
                    double start=TimeAt(.22),release=TimeAt(.50),impact=TimeAt(.62);
                    if(Math.Abs(release-start-bow.Seconds)>1e-6||
                       Math.Abs((impact-release)*World.TickRate*bow.Speed-BowTrialSteps)>1e-6||BowTrialSteps>bow.Range)
                        throw new Exception("试招射时 "+item.Name);
                    var shot=new SkillCast{IsArrow=true,Kind=CastKind.Bolt,Release=bow.DrawTicks};
                    for(int i=0;i<=100;i++){
                        double t=i/100d;
                        double key=PracticeClock(Armory.Bow,start+t*bow.Seconds,false,item);
                        float live=WeaponBeat(Armory.Bow,shot,t*bow.DrawTicks);
                        if(Math.Abs(live-(key-.22)/.60)>1e-5||Math.Abs(TimeAt(key)-start-t*bow.Seconds)>1e-6||
                           Math.Abs(TimeAt(.50+t*.12)-release-t*(impact-release))>1e-6)
                            throw new Exception($"试招与实战拉弓、离弦时序 {item.Name} {i}");
                    }
                }
                Expect(bows.Length==17&&bows.Count(w=>w.Myth)==1,"17 bows match live draw, release and constant flight speed at 60 steps");
                FieldStage(23);
                var a=Artisan(Crop,28,68);var b=Artisan(Crop,78,66);
                a.Until=b.Until=World.Year;
                a.X-=42;b.X+=42;
                // No ready needle or fire paper in this fixture, so the real fallback uses the equipped weapon.
                foreach(var fighter in new[]{a,b}){world.PlanPath(fighter,Discipline.Body);world.Promote(fighter,true);fighter.Bag.Gear[0].Ready=World.Month;fighter.Bag.Papers.Clear();}
                Expect(world.AcquireWear(a,PracticeWeapon(2,0,Affinity.Attack),true)&&
                    world.AcquireWear(b,PracticeWeapon(8,0,Affinity.Mana),true),"equip genuine spear and bow");
                zoom=4;selected=a.Id;toastLife=0;
                Expect(attackPatterns.Count==148&&attackPatterns.Values.Select(v=>v.Style).Distinct().Count()==9,"148 unique weapons / 9 forms");
                foreach(var item in attackPatterns.Values){
                    foreach(string tail in new[]{"","·注灵"}){
                        var recorded=new ExchangeBlow(item.Name+tail,"",0,false);
                        if(WeaponAction(recorded,out var key)!=item.Style||key!=item)throw new Exception(item.Name);
                    }
                }
                Expect(WeaponAction(new("火球术","",0,false),out _)==-1&&WeaponAction(new("未出招","",0,false),out _)==-1,
                    "no phantom blade on school or missed move");
                var pair=world.Challenge(a,b,DuelMotive.Spar);
                Expect(pair is {Live:not null,Ongoing:true},"spar opens a live encounter");
                savedState=Storage.Hash(world);carry=0;
            }
            if(f==1){
                Expect(formation.Count==2&&rendered.Count==2&&formation[1].Foot.DistanceTo(formation[2].Foot)>100,
                    "two fighters separated in the field");
                Expect(Storage.Hash(world)==savedState,"drawing a live spar changes nothing");
                Expect(FindWeaponCast(1,2),"spear reaches its own release window");
            }
            if(f==2){
                Snapshot("spar-spear");var q=formation[1].Foot;
                Expect(ActorAt(q-new Vector2(0,19*PersonSize))==1,"pick the active spear wielder");
                Expect(FindWeaponCast(2,8),"bow reaches its own release window");
                savedState=Storage.Hash(world);
            }
            if(f==3){
                Snapshot("spar-bow");
                Expect(Storage.Hash(world)==savedState,"rendering hasn't changed this world");
                Press(Key.F7);
            }
            if(f==4){Snapshot("catalogue");Click(626,602);}
            if(f==5){
                Expect(demonstration?.Style==0,"F7 catalogue opens weapon preview");
                Click(648+7*45+12,628);
            }
            if(f==6){
                Expect(posePaused&&Math.Abs(demonstrationTime-.5)<.001,"frame selection pauses on release");
                Snapshot("release");
                float angle=PracticeAngle;
                Press(Key.Right);
                Expect(posePaused&&poseAngle==4&&Math.Abs(PracticeAngle-angle-Mathf.Pi/180)<.00001f,"one degree weapon orbit");
                Press(Key.Left);
                Expect(Math.Abs(PracticeAngle-angle)<.00001f,"reverse orbit without changing pose");
                poseAngle=0;Click(460,631);
            }
            if(f==7){
                Expect(posePlain,"inspect unlit form");Snapshot("unlit");posePlain=false;poseWest=true;Click(326,802);
            }
            if(f==8){
                Expect(demonstration is {Myth:true,Style:8}&&poseWest,"myth bow in reverse");
                Click(648+6*45+12,624);
            }
            if(f==9){Snapshot("draw");Click(648+9*45+12,624);}
            if(f==10){Snapshot("sun");Click(668,797);posePaused=true;demonstrationTime=.62;}
            if(f==11){
                Snapshot("axe");Press(Key.Escape);
                Expect(view==Page.Armory&&demonstration==null&&Storage.Hash(world)==savedState,"return without purchase or combat changes");
                Press(Key.Escape);poseWest=posePlain=false;Select(1);
            }
            if(f==12){
                FieldStage(23);
                var a=Artisan(Crop,28,68);var b=Artisan(Crop,78,66);
                a.Until=b.Until=World.Year;
                a.X-=42;b.X+=42;
                // No ready needle or fire paper in this fixture, so the real fallback uses the equipped weapon.
                foreach(var fighter in new[]{a,b}){world.PlanPath(fighter,Discipline.Body);world.Promote(fighter,true);fighter.Bag.Gear[0].Ready=World.Month;fighter.Bag.Papers.Clear();}
                world.Config["duelForce"]=1;
                Expect(world.AcquireWear(a,PracticeWeapon(1,0,Affinity.Mana),true)&&
                    world.AcquireWear(b,PracticeWeapon(3,0,Affinity.Attack),true),"equip sabre and halberd");
                var duel=world.Challenge(a,b,DuelMotive.Wealth);
                Expect(duel is {Ongoing:true,Chase:null},"live non-war engagement");
                world.Advance(3);zoom=4;selected=a.Id;Speed(0);
                Save("quick");savedState=Storage.Hash(world);
            }
            if(f==13){
                Expect(formation.Count==2&&Storage.Hash(world)==savedState,"live actor pair");
                Snapshot("wealth");Load("quick");Speed(0);
                Expect(Storage.Hash(world)==savedState,"read active duel");
                Expect(FindWeaponCast(1,1),"real sabre cast after reload");
                var duel=world.Get(1)!.Encounter!;
                Expect(duel.Live!=null&&AtFormation(world.Get(1)!)==BattlefieldPoint(duel.Live.A),
                    "resume at the simulated position without synthetic formation");
            }
            if(f==14){Snapshot("after-load");Select(1);OpenArmory();toastLife=0;}
            if(f>=15&&bowFilm){BowReel(f-15);return;}
            if(f>=15){
                int steps=weaponRealtime?43:weaponFilm?48:3;
                int n=f-15;
                Pattern Sample(int index)=>index<9?PracticeWeapon(index,1,(Affinity)(index%4)):
                    Armory.Get(index<13?index-8:1,BodySlot.Weapon,Affinity.Myth);
                int id=0,step=n;
                // A real-time recording includes the entire draw even when
                // a heavy bow takes longer than the usual 43-frame clip.
                while(id<15){
                    int span=steps;
                    if(weaponRealtime&&id<13&&Sample(id) is {Style:Armory.Bow} bow)
                        span=Math.Max(span,1+(int)Math.Ceiling(30*PracticeClock(Armory.Bow,.82,true,bow)));
                    if(step<span)break;
                    step-=span;id++;
                }
                int closing=id==15?step:-1;
                if(n>0&&closing<=0){
                    if(weaponFilm){
                        using var shot=GetViewport().GetTexture().GetImage();
                        if(shot.GetFormat()!=Image.Format.Rgb8)shot.Convert(Image.Format.Rgb8);
                        File.WriteAllBytes(System.IO.Path.Combine(capture,$"clip-{n-1:0000}.rgb"),shot.GetData());
                    }
                    else Snapshot($"inspect-{(n-1)/steps:00}-{(n-1)%steps}");
                }
                if(closing==0){
                    demonstration=null;BannerStage(true);labels=false;
                    world.Advance(1);
                    Expect(world.ActiveDuels.Count==6&&world.ActiveDuels.All(d=>d.Unit!=null&&d.Live!=null),
                        "six independent armed fighters on the field");
                    Expect(FindWeaponCast(world.ActiveDuels[0].First),"actual weapon attack in the field");
                    savedState=Storage.Hash(world);
                }else if(closing==1){
                    Expect(formation.Count==6&&rendered.Count==6&&Storage.Hash(world)==savedState,
                        "each combatant appears once without extra settlement");
                    Snapshot("campaign-strike");world.Advance(6);
                }else if(closing==2){
                    Snapshot("campaign-reply");
                    GD.Print("WEAPON MOTION COMPLETE");running=false;GetTree().Quit();return;
                }
                if(closing>=0){QueueRedraw();return;}
                if(step==0){
                    selected=id is 1 or 3 or 6 or 11 or 15?2:1;
                    var piece=Sample(id);
                    StartDemonstration(piece,id<13?-1:id-3);
                    poseWest=id%2!=0;posePaused=true;
                }
                demonstrationTime=weaponFilm?(step-4)*.02+.22:.22+(step==0?.16:step==1?.28:.4);
                if(weaponRealtime){
                    int weapon=trialTool<0?demonstration!.Style:trialTool;
                    demonstrationTime=PracticeClock(weapon,Math.Min(step/30d,PracticeClock(weapon,.82,true,demonstration)),false,demonstration);
                }
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("WEAPON MOTION FAILED step ",f," ",ex);running=false;GetTree().Quit(2);}
    }
}
