using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void RealmTest(){
        if(++captureFrame%4!=0)return;
        try{
            if(!World.SecretRealmsEnabled){DormantRealmTest();return;}
            switch(++probeStep){
                case 1:{
                    const int w=96,c=48*w+48;
                    world=new World(418,0,rules,new(rules.Default){["realmStone"]=100,["realmRisk"]=12},
                        [Region.Generate(56,0,w,w,pixels:Enumerable.Repeat((byte)1,w*w).ToArray())]);
                    EnterWorld();Speed(0);
                    for(int i=0;i<10;i++){
                        var a=world.SpawnAt(0,c,new BirthPlan{Roots=1});
                        for(int j=0;j<3;j++)world.Promote(a,true);
                        a.Until=15*World.Month;
                    }
                    Select(1);toastLife=0;break;
                }
                case 2:Click(355,191);break;
                case 3:Expect(view==Page.Realm,"open realm panel from HUD");Snapshot("quiet");Click(1088,751);break;
                case 4:Expect(world.Realm is {Tier:2,Armory:true},"open high armory gate");Snapshot("opened");Click(1088,456);break;
                case 5:
                    Expect(world.Get(1)!.InRealm,"start trial at gate");
                    for(int j=2;j<=6;j++)world.SeekRealm(world.Get(j)!);
                    world.Advance(51);toastLife=0;break;
                case 6:Snapshot("roster");Click(946,451);break;
                case 7:
                    Expect(!world.Realm!.Trials[1].Ward,"turn off spiritual ward");Click(946,451);break;
                case 8:
                    Expect(world.Realm!.Trials[1].Ward,"turn ward back on");
                    Click(469,216);break;
                case 9:
                    Expect(sub==1,"participant list");Snapshot("participants");world.Advance(99);
                    realmFocus=world.Realm!.Trials.Values.First(t=>t.Stone>0).Person;
                    Click(609,215);break;
                case 10:Snapshot("stones");Click(530,470);break;
                case 11:Expect(view==Page.Confirm,"confirm mending");Snapshot("confirm");Click(941,540);break;
                case 12:
                    Expect(world.Mendings.Count==1&&world.Get(realmFocus)!.Roots==3,"mend one root using one sky stone");
                    world.Advance(300);toastLife=0;Click(755,215);break;
                case 13:
                    Expect(sub==3&&world.Realm==null&&world.RealmRecords.Count==1,"closed round in archive");
                    Snapshot("history");Click(1080,338);break;
                case 14:
                    Expect(view==Page.Game&&speed==0,"locate ruins without unpausing");
                    GD.Print("REALM UI COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
    void DormantRealmTest(){
        switch(++probeStep){
            case 1:
                FieldStage(23);Artisan(Crop,31,76);
                world.Advance(World.Month);Speed(0);labels=true;toastLife=0;
                break;
            case 2:
                Expect(world.Realm==null&&world.RealmNumber==0&&painted.All(x=>x.Item.Mark==null),"no gate on a populated map");
                OpenRealm();Expect(view==Page.Game,"realm page disabled");
                Snapshot("map");Click(715,844);break;
            case 3:
                Expect(view==Page.Wars,"wars button fills the HUD gap");Press(Key.Escape);break;
            case 4:Press(Key.F8);break;
            case 5:
                Expect(view==Page.Dynasty,"F8 without a sect");Snapshot("empty-court");Click(962,109);break;
            case 6:
                Expect(view==Page.Chronicle,"court archive link");Snapshot("history");Press(Key.Escape);break;
            case 7:Open(Page.Game);Press(Key.F3);break;
            case 8:
                if(!AtRuleEditor())break;
                Expect(view==Page.Settings&&!rows.Any(r=>r.Id.StartsWith("realm"))&&
                    !SettingsGroups().Contains("秘境与机缘"),"disabled rules absent from settings and search");
                Snapshot("settings");
                var rule=rows.First(r=>r.Id=="risk");
                SetValue(rule,Current(rule)==rule.Max?rule.Min:rule.Max);
                var cfg=CheckDraft();
                Expect(cfg[rule.Id]!=Current(rule)&&cfg["realmYears"]==world.C("realmYears"),"other settings remain editable");
                Commit();Expect(world.C(rule.Id)==cfg[rule.Id],"apply edited settings");
                Load("courts");toastLife=0;break;
            case 9:
                Expect(view==Page.Game&&world.Campaigns.Count==1&&world.Realm==null&&world.RealmNumber==0&&world.People.All(p=>!p.InRealm),
                    "battle preview opens without a gate or hidden visitors");
                Snapshot("battle");Press(Key.F8);break;
            case 10:
                Expect(view==Page.Dynasty&&world.Sects.Count>0,"F8 with sects");Snapshot("court");
                GD.Print("REALM DISABLED UI COMPLETE");running=false;GetTree().Quit();break;
        }
    }
}
