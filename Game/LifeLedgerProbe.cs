using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Built wholly in the capture world. No sample, save slot or real player is used.
    void PrepareLifeReview(){
        world=new World(761,0,rules,new(rules.Default){["visitors"]=0,["shopChance"]=0,["sectChance"]=0},
            maps:[Region.Generate(761,0,128,128)]);
        Actor Add(string name,bool female=false){
            var a=world.SpawnOnLand(0,new BirthPlan{Name=name,Woman=female});
            a.Until=world.Tick+World.Year*40;
            return a;
        }
        void Rename(Actor a,string name){
            var error=world.EditVital(a,new(name,a.Roots,a.Rank,a.Path,a.Xp,null,null,null,a.DisabledByWound));
            if(error!="")throw new Exception(error);
        }
        var a=Add("林衡");
        var junior=Add("江芷兰",true);
        var senior=Add("季晚舟",true);
        var teacher=Add("段云岫");
        var friend=Add("温归舟");
        var peer=Add("萧月夜",true);
        world.Apprentice(teacher,senior,true);
        world.Advance(World.Year);
        world.Apprentice(teacher,a,true);
        world.Advance(World.Year);
        world.Apprentice(teacher,junior,true);Rename(junior,senior.Name);
        world.EditBond(a,junior,new(63,42,84,56));
        world.EditBond(a,senior,new(31,75,35,80));
        world.EditBond(a,friend,new(92,87,98,73));
        world.EditBond(a,peer,new(91,86,91,81));
        world.Advance(World.Year);
        Rename(a,"谢青山");
        world.Advance(World.Year);
        Rename(a,"叶清徽");
        world.Star(a);
        var celebrated=Add("林衡");
        Rename(celebrated,"苏栖迟");world.Star(celebrated);
        var silent=Add("白予安");Rename(silent,"旧山客");
        world.Die(silent,"伤重不治");world.Die(celebrated,"寿元已尽");
        var teacherLook=ProfileLook.For(world,teacher);
        world.Die(teacher,"寿元已尽");
        world.Promote(a,true);
        world.EditBond(a,friend,new(98,92,99,81));
        for(int i=0;i<6;i++){
            world.Advance(World.Month);
            world.EditBond(a,friend,new(99,92+i,96,84+i));
        }
        world=Storage.Decode(Storage.Encode(world),rules);
        VerifyMemorial(teacher.Id,teacherLook);
        EnterWorld();Speed(0);Select(a.Id);toastLife=0;pointer=new(520,260);
        savedState=Storage.Hash(world);
    }
    void VerifyMemorial(int id,ProfileLook before){
        var past=world.Past[id];
        Expect(!world.Traceable(id)&&past.FormerNames==null,"unstarred portrait grants no biography or aliases");
        Expect(ProfileLook.Memorial(world,past)==(before with {Monochrome=true}),"same body, outfit, dye and age after reload");
        var remembered=before with {Monochrome=true};
        profileArt.Resolve(remembered,false,true,out _);
        profileArt.Get(before);
        Expect(profileArt.Cached(remembered),"a different row polling first does not drop a background portrait");
        static byte[] Pixels(Texture2D? texture){
            using var image=((CanvasTexture)texture!).DiffuseTexture.GetImage();
            return image.GetData();
        }
        foreach(bool large in new[]{false,true}){
            var color=Pixels(profileArt.Get(before,large));
            var mono=Pixels(RelationPortrait(id,large));
            int distinct=0;
            if(color.Length!=mono.Length)throw new Exception("portrait dimensions changed");
            for(int i=0;i<color.Length;i+=4){
                if(color[i+3]>127&&color[i]!=color[i+2])distinct++;
                if(mono[i]!=mono[i+1]||mono[i]!=mono[i+2]||color[i+3]!=mono[i+3]||
                    mono[i]!=(54*color[i]+183*color[i+1]+19*color[i+2]+128)>>8)
                    throw new Exception($"incorrect memorial pixel {i/4}");
            }
            Expect(distinct>100&&color.SequenceEqual(Pixels(profileArt.Get(before,large))),
                $"portrait #{id} {mono.Length/4} pixels grayscale, alpha identical, color cache intact");
        }
    }
    void PrepareMemorialReview(){
        var senior=world.Get(3)!;
        Expect(world.GiveRobe(senior,12,2),"dyed robe before passing");
        var before=ProfileLook.For(world,senior);
        world.Die(senior,"伤重不治");
        string path=System.IO.Path.Combine(capture,"memorial.wxs");
        Storage.Write(path,world);
        var loaded=Storage.Read(path,rules);
        Expect(Storage.Hash(world)==Storage.Hash(loaded),"memorial save and reload");
        world.Advance(World.Month);loaded.Advance(World.Month);
        Expect(Storage.Hash(world)==Storage.Hash(loaded),"memorial simulation continues identically for one month");
        world=loaded;
        VerifyMemorial(senior.Id,before);
        Expect(world.Get(2)!.Name==senior.Name&&!ProfileLook.For(world,world.Get(2)!).Monochrome,"same-name junior still in color");
        EnterWorld();Speed(0);Select(1);toastLife=0;
        OpenLife(world.Get(1)!,senior.Id,true,LifeCircle.School);ShowSchool(openedLife!);
    }
    void LifeLedgerTest(){
        if(++captureFrame%6!=0)return;
        void Search(string key,string value){
            int slot=fieldKeys.IndexOf(key);
            Expect(slot>=0&&fields[slot].Visible,"field "+key);
            fields[slot].Text=value;fields[slot].EmitSignal(LineEdit.SignalName.TextChanged,value);
        }
        try{
            var s=openedLife;
            switch(++probeStep){
                case 1:PrepareLifeReview();break;
                case 2:Click(1181,343);break;
                case 3:Click(1270,404);break;
                case 4:
                    Expect(bondTab==BondTab.School&&bondList!.Fellows(world).SequenceEqual([3,2]),"teacher deceased, class still in admission order");
                    Snapshot("01-school");Click(1090,475);break;
                case 5:Expect(s!.Seats,"open school directly");Click(488,242);probeStep=54;break;
                case 55:Expect(s!.Peer?.Id==4,"teacher name opens teacher memories");Click(1160,85);break;
                case 56:
                    Expect(view==Page.LifeLedger&&s!.Peer?.Id==4&&s.Visible.Length==3&&s.Rows!.Count>=2,"read a survivor's personal memories of the deceased teacher");
                    Snapshot("02-teacher");Click(469,278);probeStep=50;break;
                case 51:
                    Expect(s!.Seats&&world.Get(3)!.TeacherSince==0&&world.Get(2)!.TeacherSince==World.Year*2,"same-name school roster ordered by real dates");
                    Snapshot("18-ranks");Click(730,465);break;
                case 52:Expect(s!.Peer?.Id==2,"select classmate by rank");Snapshot("18b-junior");Click(1211,276);break;
                case 53:Expect(s!.Reverse&&s.Rows!.Count>0,"reverse on the diagram");Snapshot("18c-reverse");Click(1160,85);break;
                case 54:Search("lifeName","季晚舟");probeStep=5;break;
                case 6:
                    Expect(s!.Visible.Select(c=>c.Id).SequenceEqual([3,2])&&s.Visible.Select(c=>c.Title).SequenceEqual(["大师姐","三师妹"]),"same name, different ranks");
                    Snapshot("03-same");Click(259,390);break;
                case 7:
                    Expect(s!.Peer!.Id==2&&s.Rows!.All(i=>s.Owner.Mentions(i,2))&&s.Rows!.Count>0,"switch person and timeline together");
                    Search("lifeName","江芷兰");break;
                case 8:
                    Expect(s!.Visible.Single().Id==2,"find former name in contacts");
                    Snapshot("04-old-name");Click(913,344);break;
                case 9:
                    Expect(s!.Reverse&&s.Narrator(world).Id==2&&s.Rows!.Count>0&&s.Rows.All(i=>world.Get(2)!.Mentions(i,1)),"read the peer's own account");
                    Snapshot("05-reverse");Click(762,465);break;
                case 10:
                    Expect(s!.Detail>=0,"open event details");Snapshot("06-detail");Click(670,760);probeStep=60;break;
                case 61:
                    Expect(!s!.Relations&&s.Owner.Id==2&&s.Anchor>=0&&s.Rows!.Skip(index*LifePerPage).Take(LifePerPage).Contains(s.Anchor),
                        "move from the reverse account to the exact source in that person's life");
                    Snapshot("19-anchor");Press(Key.Escape);break;
                case 62:
                    Expect(s!.Reverse&&s.Detail>=0&&s.Search=="江芷兰","return to exact pair, perspective and event");
                    Press(Key.Escape);probeStep=10;break;
                case 11:Click(425,181);break;
                case 12:
                    Expect(s!.Circle==LifeCircle.Friend&&s.Visible.Length==2,"close friends only");
                    Click(287,330);break;
                case 13:
                    Expect(s!.Peer!.Id==5&&s.Rows!.Count>4,"selected friend and several pages");
                    Snapshot("07-friends");Click(1041,805);break;
                case 14:Expect(index==1,"page two");Click(271,395);break;
                case 15:
                    Expect(s!.Peer!.Id==6&&index==0&&s.Rows!.Count>0,"switch friends on page two; reset timeline");
                    Snapshot("08-switch");Press(Key.Escape);break;
                case 16:
                    Expect(view==Page.Game&&part==2&&bondTab==BondTab.School,"return to original relation section");Click(1089,344);break;
                case 17:Expect(part==1,"history sidebar");Snapshot("09-sidebar");Click(1346,397);break;
                case 18:
                    Expect(s!=null&&!s.Relations&&s.Chapters.Length>=4,"chapter list");Snapshot("10-chapters");Click(440,180);break;
                case 19:
                    Expect(s!.Kind==2&&s.Rows!.Count==3,"initial and two changed names, in order");
                    Snapshot("11-names");Click(781,540);break;
                case 20:
                    Expect(s!.Detail>=0&&s.Owner.LifeAt(s.Detail)?.Name=="谢青山","identity before last renaming");Snapshot("12-identity");Press(Key.Escape);break;
                case 21:
                    Search("lifeYear","4");break;
                case 22:
                    Expect(s!.Rows!.Count==1,"filter names by year");Press(Key.Escape);break;
                case 23:
                    Expect(view==Page.Game&&part==1,"return to sidebar");Press(Key.F,true);break;
                case 24:Search("peopleSearch","林衡");break;
                case 25:
                    Expect(cachedRows!.Single().Person?.Id==1,"roster finds living actor by alias");Snapshot("13-roster");
                    Press(Key.Escape);break;
                case 26:Press(Key.C);break;
                case 27:Search("peopleSearch","林衡");break;
                case 28:
                    Expect(cachedRows!.Count==2&&cachedRows.Exists(r=>r.Volume?.Id==7),"former name shared by a book and a living favorite");
                    Snapshot("14-books");Click(287,288);break;
                case 29:
                    Expect(view==Page.Story&&storyId==7&&storyText.Contains("林衡，"),"biography opens with original name");
                    Snapshot("15-story");Press(Key.Escape);break;
                case 30:
                    Expect(view==Page.Books&&filter=="林衡","return to previous book filter");Search("peopleSearch","白予安");break;
                case 31:
                    Expect(cachedRows!.Count==0,"unstarred dead person absent from books");OpenArchive();break;
                case 32:Click(453,254);break;
                case 33:Search("archiveName","林衡");break;
                case 34:
                    Expect(chronOptions!.Count==2&&chronOptions.All(v=>v.Id is 1 or 7),"chronicle chooser handles former names and book identities");
                    Snapshot("16-archive");Search("archiveName","#8");break;
                case 35:
                    Expect(chronOptions!.Count==0,"dead and unstarred ID blocked in archive");Search("archiveName","#1");break;
                case 36:
                    Expect(chronOptions!.Single().Id==1,"positive exact ID match");Click(375,271);break;
                case 37:Click(579,312);break;
                case 38:
                    Expect(openedEntry?.Person==1,"open person's historical event");Click(1145,719);break;
                case 39:
                    Expect(view==Page.LifeLedger&&s!.Year!=""&&s.Rows!.Count>0,"read only that year's life");
                    Snapshot("17-year");Press(Key.Escape);break;
                case 40:
                    Expect(view==Page.Chronicle&&openedEntry?.Person==1&&chronWho==1,"back to exact archive event");
                    Expect(savedState==Storage.Hash(world),"all browsing is read-only");
                    PrepareMemorialReview();break;
                case 41:
                    Expect(s!.Seats&&s.Peer?.Id==3,"deceased pupil keeps seat in the school");
                    Snapshot("24-memorial-school");Click(1160,85);break;
                case 42:
                    Expect(!s!.Seats&&s.Peer?.Id==3&&s.Visible.Any(c=>c.Id==3&&!c.Alive),"deceased pupil remains in contacts");
                    Snapshot("25-memorial-contacts");
                    string file=System.IO.Path.Combine(capture,"life-natural.wxs");
                    if(!File.Exists(file))goto case 75;
                    world=Storage.Read(file,rules);EnterWorld();Speed(0);toastLife=0;
                    var rich=world.People.OrderByDescending(p=>p.Family?.Children.Count??0).ThenByDescending(p=>p.History.Count).First();
                    Select(rich.Id);OpenLife(rich,relations:true,circle:LifeCircle.Family);
                    savedState=Storage.Hash(world);probeStep=70;break;
                case 71:
                    Expect(s!.Visible.All(c=>c.In(LifeCircle.Family))&&s.Visible.Length>0,"natural kin and guardians");
                    Snapshot("20-family");Search("lifeName","子女");break;
                case 72:
                    Expect(s!.Visible.Length==s.Owner.Family!.Children.Count,"retrieve all children through relationship search");
                    Snapshot("21-children");PickNaturalFriends();break;
                case 73:
                    Expect(s!.Rows!.Count>0,"naturally formed friendship");Snapshot("22-natural");Click(917,343);break;
                case 74:
                    Expect(s!.Reverse&&s.Rows!.Count>0&&Storage.Hash(world)==savedState,"natural reverse account with no simulation writes");
                    Snapshot("23-natural-reverse");goto case 75;
                case 75:
                    GD.Print("LIFE LEDGER COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("LIFE LEDGER FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void PickNaturalFriends(){
        var (owner,other)=(from p in world.People from id in p.Links.Keys
                           where world.IsCloseFriend(p,id)&&world.LifeSources(world.Get(id)!,p.Id).Any()
                           orderby world.LifeSources(p,id).Select(i=>p.History[i].Type).Distinct().Count() descending
                           select (p,id)).First();
        Select(owner.Id);OpenLife(owner,other,true,LifeCircle.Friend);
        GD.Print($"NATURAL pair={owner.Id}/{other} world year={world.Tick/World.Year}");
    }
}
