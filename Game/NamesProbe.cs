using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    int namesTarget,namesCell;
    string namesOld="";
    void NamesProbe(){
        if(++captureFrame%5!=0)return;
        void TextField(int i,string value){
            fields[i].Text=value;fields[i].EmitSignal(LineEdit.SignalName.TextChanged,value);
        }
        try{
            switch(++probeStep){
                case 1:{
                    var remote=Region.Generate(984,1,192,192);
                    world=new World(984,0,rules,new(rules.Default){["visitors"]=0},[Region.Generate(984,0,320,320),remote],greatWild:true);
                    seed=984;EnterWorld();Speed(0);toastLife=0;break;
                }
                case 2:
                    Expect(geoVisible>0&&geoVisible<=6,"overview shows a limited set of region names");
                    Snapshot("overview");Press(Key.F2);break;
                case 3:Snapshot("tools");Click(528,207);break;
                case 4:
                    Expect(view==Page.GeoAtlas&&geoRows!.Count>0&&geoPreview!=null,"open from F2 and draw real preview");
                    Snapshot("atlas");Click(387,249);break;
                case 5:
                    Expect(geoCategory==2&&geoRows!.Count>0,"mountains and forests");
                    namesOld=geoRow!.Text;namesTarget=geoRow.Feature!.Id;namesCell=geoRow.Cell;
                    Snapshot("forest");TextField(1,"十万大山");break;
                case 6:Click(1043,532);break;
                case 7:
                    Expect(geoWarning!=""&&geoRow!.Text==namesOld&&world.GeoEdits.Count==0,"do not shadow a world");
                    TextField(1,"暮鹤听泉");break;
                case 8:Click(1053,533);break;
                case 9:
                    Expect(geoRow?.Feature?.Name=="暮鹤听泉"&&geoRow.Feature.Id==namesTarget,"commit player name");
                    toastLife=0;TextField(0,namesOld);break;
                case 10:
                    Expect(geoRows!.Count==1&&geoRow?.Feature?.Id==namesTarget,"search old name");
                    Snapshot("old-name");Click(595,254);break;
                case 11:
                    Expect(geoCategory==4&&geoRow?.Change?.After=="暮鹤听泉","open dated history");
                    Snapshot("history");Click(1204,534);break;
                case 12:
                    Expect(view==Page.Game&&current==0&&geoPin==namesCell&&camera==MapPoint(world.Maps[0],namesCell),
                        "locate without creating an address");
                    Snapshot("locate");pointer=new(720,450);Press(Key.K);break;
                case 13:
                    Expect(view==Page.GeoAtlas&&geoRow?.Feature?.Id==namesTarget,"K targets terrain under pointer");
                    savedState=Storage.Hash(world);Click(443,191);break;
                case 14:
                    Expect(geoMap==1&&geoRow?.Map==1,"browse other world without switching camera");
                    Snapshot("other-world");Click(1190,534);break;
                case 15:
                    Expect(current==1&&view==Page.Game&&Storage.Hash(world)==savedState,"cross-map camera only");
                    SwitchMap(0);Press(Key.F2);break;
                case 16:Click(537,154);break;
                case 17:Expect(!labels&&geoVisible==0,"label switch hides names");Click(539,154);break;
                case 18:Expect(labels&&geoVisible>0,"labels restored");Press(Key.F2);break;
                case 19:
                    var rect=mapLabelBounds[^1];var p=rect.GetCenter();
                    DoubleClick(p.X,p.Y);break;
                case 20:
                    Expect(view==Page.GeoAtlas,"double-click name");
                    Press(Key.Escape);break;
                case 21:
                    savedState=Storage.Hash(world);Press(Key.F5);break;
                case 22:Load("quick");break;
                case 23:
                    Expect(Storage.Hash(world)==savedState&&world.GeoAt(0,namesCell)?.Name=="暮鹤听泉","quick save and reload");
                    current=0;zoom=Fit(world.Maps[0])*3.2f;toastLife=0;break;
                case 24:
                    Expect(geoVisible>0&&geoVisible<=10,"regional and local labels share a bounded view when zoomed");
                    Snapshot("local");pointer=CellScreen(world.Maps[0],namesCell);Press(Key.K);break;
                case 25:
                    Expect(geoRow?.Feature?.Id==namesTarget,"lookup after loading");
                    Click(1095,630);break;
                case 26:
                    Expect(view==Page.Chronicle&&foundEntries?.Count==1&&foundEntries[0].Landmark!=null,"related history shows name change");
                    Snapshot("chronicle");Click(551,312);break;
                case 27:
                    Expect(openedEntry?.Landmark?.Cell==namesCell,"chronicle retains original label anchor");
                    Snapshot("entry");Click(294,653);break;
                case 28:
                    Expect(view==Page.GeoAtlas&&geoHistoryId==namesTarget&&geoRows?.Count==1,"chronicle to this feature's history");
                    Click(1081,631);break;
                case 29:Click(550,312);break;
                case 30:Click(1140,247);break;
                case 31:
                    Expect(view==Page.Game&&current==0&&geoPin==namesCell,"return to historical point");
                    savedState=Storage.Hash(world);Press(Key.K);break;
                case 32:Click(187,191);break;
                case 33:TextField(0,"十万大山");break;
                case 34:
                    Expect(geoMap==-1&&geoRows?.Count==1&&geoRow is {Map:2,Text:"十万大山",Feature:null,Change:null}
                        &&!fields[1].Visible,"one read-only mountain result across all realms");
                    Snapshot("mountain-search");Click(1190,534);break;
                case 35:
                    Expect(current==world.GreatWildMap&&view==Page.Game&&labels&&geoVisible==0,"no local labels at full extent");
                    Snapshot("mountain-map");Press(Key.K);break;
                case 36:
                    Expect(geoMap==world.GreatWildMap&&geoRows?.Count==1&&geoPreview!=null&&!fields[1].Visible,"K opens a realm overview");
                    Snapshot("mountain-atlas");Click(755,533);break;
                case 37:Expect(view==Page.GreatWild,"open dens from atlas");Click(388,195);break;
                case 38:Click(378,438);break;
                case 39:
                    Expect(wildPick==8,"guardian by depth and coordinates");Snapshot("mountain-dens");Click(897,138);break;
                case 40:
                    Expect(mountainGateList&&Storage.Hash(world)==savedState,"mountain views leave the simulation unchanged");
                    Snapshot("mountain-gates");Press(Key.Escape);break;
                case 41:Press(Key.K);break;
                case 42:Click(925,532);break;
                case 43:
                    Expect(view==Page.GreatWild&&mountainGateList,"open gates from the mountain overview");
                    break;
                default:
                    GD.Print("NAMES UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("NAMES UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
