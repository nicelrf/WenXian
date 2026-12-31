using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void StoneGrantTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            void TypeNumber(string digits){
                int field=view==Page.Treasury?used-1:0;
                Expect(fields[field].HasFocus()&&(EditingStones||view==Page.Treasury),"custom amount focused");
                foreach(char digit in digits){
                    var code=(Key)((int)Key.Key0+digit-'0');
                    foreach(bool down in new[]{true,false})
                        GetViewport().PushInput(new InputEventKey{Keycode=code,PhysicalKeycode=code,Unicode=digit,Pressed=down},true);
                }
                Expect(fields[field].Text==digits&&speed==0,$"number keys only edit the amount ({fields[field].Text}, speed {speed})");
            }
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);zoom=2.15f;
                    p=world.SpawnOnLand(0,new BirthPlan{Name="沈闻雪",Woman=true,Roots=1,Goal=0});
                    world.SpawnOnLand(1);p.Stones=16;Select(1);toastLife=0;break;
                case 2:Click(1364,343);break;
                case 3:
                    Expect(part==HeavenPart&&Inspecting&&used==0&&p.Stones==16,"open menu without gifts");
                    Snapshot("heaven");Click(1100,425);probeStep=72;break;
                case 73:Expect(part==GrantPart&&p.Stones==16&&used==0,"no quantities on grant panel");Snapshot("grants");Click(1120,476);break;
                case 74:Expect(stoneDraft=="1"&&p.Stones==16,"select stones, default one");Click(1030,570);break;
                case 75:TypeNumber("999");Press(Key.Escape);break;
                case 76:
                    Expect(part==GrantPart&&p.Stones==16,"escape closes amount without granting");
                    Expect(!fields[0].Visible&&fields[0].Text==""&&stoneDraft=="","escape while typing discards draft");
                    Click(1120,476);probeStep=3;break;
                case 4:Expect(stoneDraft=="1","reopen at one");Snapshot("stone");Click(1320,570);break;
                case 5:Expect(p.Stones==17&&used==0,"explicitly grant one");Click(1120,476);break;
                case 6:Click(1140,570);break;
                case 7:Expect(p.Stones==17&&stoneDraft=="10","select ten without granting");Click(1320,570);break;
                case 8:Expect(p.Stones==27,"confirmed ten");Click(1120,476);break;
                case 9:Click(1220,570);break;
                case 10:Expect(p.Stones==27&&stoneDraft=="100","select 100");Click(1320,570);break;
                case 11:Expect(p.Stones==127,"confirmed one hundred");Snapshot("credited");Click(1120,476);break;
                case 12:Click(1030,568);break;
                case 13:TypeNumber("351");break;
                case 14:Snapshot("custom");Press(Key.Enter);probeStep=210;break;
                case 211:
                    Expect(p.Stones==478&&!EditingStones&&stoneDraft=="","enter credits once and clears the field");
                    Click(1120,476);break;
                case 212:Click(1030,568);break;
                case 213:TypeNumber("27");Click(1353,568);break;
                case 214:
                    Expect(p.Stones==505&&world.Get(2)!.Stones==world.I("purse"),"custom button credits only the selected person");
                    Click(1120,476);break;
                case 215:Click(1030,568);break;
                case 216:TypeNumber("0");Press(Key.Enter);break;
                case 217:
                    Expect(p.Stones==505&&p.History.Count(e=>e.Tag==FactTag.HeavenGrant)==5,"zero blocked without a biography entry");
                    Click(1088,341);probeStep=14;break;
                case 15:
                    Expect(part==1&&!fullLife&&!fields[0].Visible&&IsMilestone(p.History[^1]),"grants visible in life events");
                    toastLife=0;break;
                case 16:Snapshot("history");Click(1364,343);break;
                case 17:if(!AtGrants())break;Click(1327,742);break;
                case 18:Expect(view==Page.Armory&&selected==1,"equipment route");Click(1326,300);break;
                case 19:
                    Expect(p.Wearing(BodySlot.Crown)!=null&&p.Stones==505,"gifted equipment costs no stones");
                    Press(Key.Escape);break;
                case 20:Expect(part==GrantPart&&Inspecting&&selected==1,"catalogue returns to intervention");Click(1120,476);probeStep=217;break;
                case 218:Click(1030,568);probeStep=20;break;
                case 21:TypeNumber("888");Select(2);break;
                case 22:Click(1364,343);break;
                case 23:if(!AtGrants())break;
                    Expect(selected==2&&part==GrantPart&&stoneDraft==""&&fields[0].Text=="","no draft carried to another person");
                    Click(1353,568);break;
                case 24:
                    Expect(p.Stones==505&&world.Get(2)!.Stones==world.I("purse"),"empty input cannot award stones");
                    savedState=Storage.Hash(world);Press(Key.F5);break;
                case 25:Load("quick");break;
                case 26:
                    Expect(p.Stones==505&&Storage.Hash(world)==savedState,"quick save and load preserve grants");
                    var author=world.Get(2)!;
                    world.PlanPath(author,Discipline.Spirit);world.Promote(author,true);
                    Expect(world.Awaken(author,true),"create a current manuscript");
                    p.Stones=0;world.SetOffer(World.PillKey,new Offer(250,0,false));
                    Select(1);Speed(0);toastLife=0;break;
                case 27:Click(1364,343);break;
                case 28:if(!AtGrants())break;Click(1018,686);break;
                case 29:
                    Expect(p.Bag.Pills==0&&view==Page.Treasury&&treasureFilter=="材料","materials replace the pill grant");
                    Press(Key.Escape);probeStep=218;break;
                case 219:Click(1183,686);probeStep=29;break;
                case 30:
                    Expect(view==Page.Treasury&&shelf.All(t=>t.Category.EndsWith("法器")),"direct relic filter");
                    Snapshot("relics");ClickTreasurySlot(3);probeStep=100;break;
                case 101:Expect(giftAmount=="1","single item by default");Click(620,795);probeStep=30;break;
                case 31:
                    Expect(p.Bag.Gear.Count==2&&p.Bag.Gear[^1] is {Kind:Design.Needle,Quality:1},"exact quality gifted from the list");
                    Press(Key.Escape);break;
                case 32:Expect(part==GrantPart&&Inspecting,"treasury returns to interventions");Click(1330,686);break;
                case 33:
                    Expect(view==Page.Treasury&&shelf.All(t=>t.Category=="符箓"),"direct paper filter");
                    ClickTreasurySlot(3);probeStep=101;break;
                case 102:Click(425,795);probeStep=219;break;
                case 220:Expect(giftAmount=="10","ten talismans selected");Click(620,795);probeStep=33;break;
                case 34:
                    Expect(p.Bag.Papers.Any(t=>t.Kind==Design.Fire&&t.Quality==3&&t.Tier==0&&t.Count==10),"ten exact talismans");
                    Snapshot("papers");Press(Key.Escape);break;
                case 35:Click(1336,800);break;
                case 36:
                    Expect(view==Page.Treasury&&shelf.Length==world.Catalogue().Count,"all items shown");
                    Snapshot("catalogue");ClickTreasurySlot(0);break;
                case 37:
                    Expect(used==1&&p.Bag.Pills==0&&!p.Refining&&world.PillOffer==new Offer(250,0,false),"no direct pill grant");
                    Click(990,100);break;
                case 38:Expect(shelf.Length==1&&shelf[0].Category=="功法抄本","select manuscript");ClickTreasurySlot(0);probeStep=220;break;
                case 221:Click(620,795);probeStep=38;break;
                case 39:
                    Expect(p.Bag.Copies.Count==1&&p.Arts.Count==0,"unlearned manuscript in bag");
                    Snapshot("manuscript");Press(Key.Escape);break;
                case 40:Press(Key.T);break;
                case 41:Click(1183,100);break;
                case 42:Expect(shelf.Length==15&&shelf[4].Category=="工具","materials include brushes and mountain goods");ClickTreasurySlot(4);probeStep=102;break;
                case 103:Click(425,795);probeStep=221;break;
                case 222:Click(620,795);probeStep=42;break;
                case 43:
                    Expect(p.Bag.Brushes==11&&p.Stones==0&&world.Sales.Count==0,"normal treasury shortcut also grants at zero balance");
                    Press(Key.Escape);break;
                case 44:Click(1090,343);break;
                case 45:
                    Expect(part==1&&IsMilestone(p.History[^1]),"heavenly gifts recorded in history");
                    toastLife=0;break;
                case 46:Snapshot("gift-history");savedState=Storage.Hash(world);Press(Key.F5);break;
                case 47:Load("quick");break;
                case 48:
                    Expect(Storage.Hash(world)==savedState,"all gifted items survive quick save and load");
                    Select(1);Speed(0);Press(Key.T);break;
                case 49:Click(1183,100);break;
                case 50:ClickTreasurySlot(4);break;
                case 51:Click(499,795);break;
                case 52:
                    Expect(giftAmount=="100"&&p.Bag.Brushes==11,"100 is a quantity selection, not an immediate grant");
                    Click(280,796);probeStep=222;break;
                case 223:TypeNumber("37");Press(Key.Enter);break;
                case 224:
                    Expect(p.Bag.Brushes==48&&giftAmount==""&&p.Bag.Pills==0,$"exact brush quantity with Enter (held {p.Bag.Brushes}, draft {giftAmount}, pills {p.Bag.Pills})");
                    Click(801,99);probeStep=52;break;
                case 53:ClickTreasurySlot(3);break;
                case 54:
                    Expect(focusItem?.Key=="gear.40.0.3","pick exact talisman by icon");
                    Click(280,791);break;
                case 55:TypeNumber("123");toastLife=0;break;
                case 56:Snapshot("custom-quantity");Click(623,798);break;
                case 57:
                    Expect(World.TreasureHeld(p,"gear.40.0.3")==133&&giftAmount==""&&p.History[^1].Text.EndsWith("× 123"),
                        "button grants exact custom quantity with one biography entry");
                    Snapshot("custom-received");ClickTreasurySlot(3);probeStep=224;break;
                case 225:Click(280,797);probeStep=57;break;
                case 58:TypeNumber("0");Press(Key.Enter);break;
                case 59:
                    Expect(World.TreasureHeld(p,"gear.40.0.3")==133,"zero blocked");
                    ClickTreasurySlot(1);break;
                case 60:
                    Expect(giftAmount=="1"&&fields[used-1].Text=="1","item change resets quantity");
                    Click(713,101);break;
                case 61:ClickTreasurySlot(3);break;
                case 62:Click(280,796);break;
                case 63:TypeNumber("7");Press(Key.Enter);break;
                case 64:
                    Expect(World.TreasureHeld(p,"gear.0.0.1")==8&&p.Bag.Gear.Select(g=>g.Id).Distinct().Count()==9,
                        "seven separately serialized relics issued with immediate Enter");
                    ClickTreasurySlot(0);probeStep=103;break;
                case 104:Click(425,795);probeStep=225;break;
                case 226:Click(620,795);probeStep=64;break;
                case 65:
                    Expect(p.Sword>0&&p.Bag.Swords.Count==9&&p.Stones==0&&world.Sales.Count==0,"quick ten works for flight items");
                    ClickTreasurySlot(3);probeStep=226;break;
                case 227:Click(280,797);probeStep=65;break;
                case 66:TypeNumber("10001");Press(Key.Enter);break;
                case 67:
                    Expect(World.TreasureHeld(p,"gear.0.0.1")==8&&p.Bag.Gear.Count==9,"oversize custom batch blocked in full");
                    Click(655,746);break;
                case 68:
                    Expect(index==1&&focusItem==shelf[treasuryGrid.Capacity]&&giftAmount=="","page change cannot send old amount to a hidden row");
                    Press(Key.Escape);break;
                case 69:savedState=Storage.Hash(world);Press(Key.F5);break;
                case 70:Load("quick");break;
                case 71:
                    Expect(Storage.Hash(world)==savedState&&p.Bag.Pills==0&&p.Bag.Brushes==48&&World.TreasureHeld(p,"gear.40.0.3")==133,
                        "custom grants survive save and load");
                    world.Advance(1);
                    Expect(!p.Refining&&p.Bag.Pills==0&&world.Sold==0,"no pill created during grants");
                    Select(p.Id);part=index=0;toastLife=0;break;
                case 72:
                    Snapshot("after-grants");
                    GD.Print("GRANT STONES COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("GRANT STONES FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
