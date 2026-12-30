using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void HistoryTest(){
        if(++captureFrame%6!=0)return;
        void Search(string key,string query){
            int slot=fieldKeys.IndexOf(key);
            Expect(slot>=0&&fields[slot].Visible,"visible search field "+key);
            fields[slot].Text=query;
            fields[slot].EmitSignal(LineEdit.SignalName.TextChanged,query);
        }
        try{
            switch(++probeStep){
                case 1:
                    RestoreWorld(Storage.Read(System.IO.Path.Combine(capture,"timeline.wxs"),rules),"timeline");
                    Speed(0);toastLife=0;
                    simStart=world.Tick;
                    break;
                case 2:
                    Expect(view==Page.Game&&world.People.Count>3000&&world.Maps.Length==3,"large three-world save");
                    Snapshot("world");
                    Press(Key.R);break;
                case 3:
                    Expect(view==Page.Game&&speed==0,"removed R action");
                    Click(1190,846);break;
                case 4:
                    Expect(view==Page.Game,"old bottom-right area no longer opens the archive");
                    if(selected!=0)Press(Key.Escape);
                    break;
                case 5:
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    var all=world.Chronicle().ToArray();
                    GD.Print($"HISTORY tick={world.Tick} people={world.People.Count} size={all.Length} milliseconds={timer.Elapsed.TotalMilliseconds:F3}");
                    var samples=new List<double>();
                    for(int i=0;i<30;i++){
                        timer.Restart();
                        var rows=world.Chronicle().ToList();
                        samples.Add(timer.Elapsed.TotalMilliseconds);
                    }
                    samples.Sort();GD.Print($"HISTORY queries=30 median={samples[15]:F3}ms p95={samples[28]:F3}ms max={samples[29]:F3}ms");
                    GD.Print("HISTORY ",string.Join(" ",all.GroupBy(e=>e.Category).Select(g=>g.Key+"="+g.Count())));
                    File.WriteAllLines(System.IO.Path.Combine(capture,"events.tsv"),all.Select(e=>$"{e.Tick}\t{Lore.Date(e.Tick)}\t{e.Category}\t{e.Person}\t{e.Court}\t{e.Peer}\t{e.Text}"));
                    Click(565,844);break;
                case 6:
                    Expect(view==Page.Chronicle&&MajorView&&foundEntries is {Count:>8}&&foundEntries.All(e=>e.Category is not ("" or "细记")&&
                        !e.Text.Contains("自发成集")&&!e.Text.Contains("开辟一级洞府")),"default historical milestones");
                    Snapshot("chronicle");Click(641,315);break;
                case 7:
                    Expect(openedEntry!=null,"select a fact");Snapshot("detail");Press(Key.Escape);break;
                case 8:
                    Click(815,799);break;
                case 9:
                    Expect(index==1&&openedEntry==null,"next page");Snapshot("second");
                    Search("archiveKeyword","结丹");break;
                case 10:
                    Expect(index==0&&foundEntries is {Count:>0}&&foundEntries.All(e=>e.Text.Contains("结丹")),"find recorded advancements");
                    Snapshot("rank");Click(1140,99);break;
                case 11:
                    Click(1197,795);break;
                case 12:
                    Expect(chronOldest&&foundEntries![0].Tick==chronSource![^1].Tick,"oldest first");
                    Snapshot("oldest");Search("archiveYear","197");break;
                case 13:
                    Expect(chronYear=="197"&&foundEntries!.Count==world.Chronicle().Count(e=>e.Tick/World.Year+1==197)&&
                        foundEntries.All(e=>e.Tick/World.Year+1==197),"year 197 includes quiet years");
                    Snapshot("year197");Search("archiveYear","184");probeStep=30;break;
                case 31:
                    Expect(foundEntries is {Count:>0}&&foundEntries.All(e=>e.Tick/World.Year+1==184),"year 184");
                    Snapshot("year184");Search("archiveKeyword","裴氏仙宗");break;
                case 32:
                    Expect(foundEntries!=null&&foundEntries.Select(e=>e.Category).SequenceEqual(new[]{"宣战","陨落","继位","战果"})&&
                        foundEntries[1].Person==2631&&foundEntries[1].Second==world.Past[2631].Killer&&
                        foundEntries[0].Campaign==foundEntries[3].Campaign&&foundEntries[3].Text.Contains("守方出战者全部阵亡")&&
                        world.Annals.All(e=>e.War is not {} w||w.LostB!=w.Defenders||!e.Text.Contains("击退来敌")),
                        "year 184 war, death, succession and result");
                    Snapshot("succession");Click(675,374);break;
                case 33:
                    Expect(openedEntry?.Category=="陨落"&&openedEntry.Text.Contains("周映真"),"chief death and killer");
                    Snapshot("passing");Press(Key.Escape);break;
                case 34:
                    Click(1140,99);probeStep=13;break;
                case 14:
                    Click(1203,251);break;
                case 15:
                    Expect(chronKind=="功法"&&foundEntries!.Count>world.Laws.Count,"detailed transmission search");
                    Snapshot("lineage");Click(848,248);break;
                case 16:
                    Expect(MajorView&&world.Tick==simStart&&foundEntries!.Count==world.Chronicle().Count(),"back to unaltered timeline");
                    Press(Key.Escape);break;
                case 17:
                    Expect(view==Page.Game&&world.Tick==simStart,"archive closes to map");
                    GD.Print("HISTORY COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
}
