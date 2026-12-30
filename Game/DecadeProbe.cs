using Godot;
using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    // Optional regression run. Capture files, camera plan and start save are isolated
    // from the player's save root. Simulation time comes from normal _Process frames.
    Decade? decade;
    sealed class Decade(long start,string folder) : IDisposable {
        public readonly long End=start+10*World.Year;
        public readonly Queue<(int At,int Id,Work Node,int Tab)> Plan=new();
        public Work Hover;
        public long Shot=-1;
        public ulong Clock;
        public int Frames,Count,Drawn,Forced,Idle,SeaFrames,Errors;
        public long Checks,Meditating;
        public readonly StreamWriter Shots=new(System.IO.Path.Combine(folder,"screens.tsv"));
        public readonly StreamWriter Choices=new(System.IO.Path.Combine(folder,"choices.tsv"));
        public readonly StreamWriter Mail=new(System.IO.Path.Combine(folder,"mail.tsv"));
        readonly Dictionary<int,(Invitation plan,double xp)> waiting=new();
        public int Sent,Delayed,Departures,StudyMonths;
        readonly HashSet<int> claimed=new();
        public void Dispose(){Shots.Dispose();Choices.Dispose();Mail.Dispose();}
        static Work Active(Actor p)=>p.Act==Rejoin?Stroll:p.Act==Arrive?Rest:p.Act;
        public void CheckDisplay(Actor p,MindFrame f){
            SeaFrames++;
            if(f.Choice!=Active(p))Errors++;
        }
        public void CheckTick(World w){
            claimed.Clear();
            foreach(var p in w.People){
                Checks++;if(p.Act==Meditate)Meditating++;
                var f=p.Mind.Recent.FirstOrDefault();
                if(p.Until<=w.Tick||Active(p)!=Rest&&f?.Choice!=Active(p))Errors++;
                if(waiting.TryGetValue(p.Id,out var old)&&w.Tick%World.Month==0){
                    StudyMonths++;
                    if(p.Rank<4&&p.Xp<=old.xp)Errors++;
                    Mail.WriteLine($"{w.Tick-start}\t{p.Id}\t{p.Name}\t{old.plan.Study}\t{w.Who(old.plan.Host)}\t{old.xp:F5}\t{p.Xp:F5}");
                }
                if(p.Corresponding||p.OnDuty){
                    if(p.Plan is not {} m||p.Moving)Errors++;
                    else{
                        waiting[p.Id]=(m,p.Xp);
                        if(p.Corresponding&&p.Since==w.Tick){if(m.Depart==0)Sent++;else Delayed++;}
                    }
                }else waiting.Remove(p.Id);
                if(p.Mind.Request is {} q&&(w.Get(q.Helper)?.Alert!=q||p.Act!=Heal||p.Mind.Tended))Errors++;
                if(p.Alert is {} r&&(w.Get(r.Patient)?.Mind.Request!=r||r.Delivered>w.Tick&&p.Act==Aid&&p.VisitWho==r.Patient))Errors++;
                if(p.Invitation is {Extra:false} msg&&(w.Get(msg.Host)?.Incoming!=msg||msg.Guest!=p.Id))Errors++;
                if(p.Incoming is {} incoming&&(w.Get(incoming.Guest)?.Invitation!=incoming||p.Moving&&incoming.Purpose==Visit))Errors++;
                if(p.Moving){
                    var (x,y)=w.Where(p);
                    if(!double.IsFinite(x)||!double.IsFinite(y))Errors++;
                    if(p.Act==Aid&&!claimed.Add(p.VisitWho))Errors++;
                }
                if(f==null||f.Tick!=w.Tick)continue;
                Count++;
                if(f.Choice==Keep)Departures++;
                int tier=0;
                foreach(var k in Mind.Nodes)if(f.Available(k))tier=Math.Max(tier,f.Priority[(int)k]);
                Work expected=Rest;
                if(f.Draw>=0){
                    Drawn++;
                    double total=0,sum=0;
                    foreach(var k in Mind.Nodes)if(f.Priority[(int)k]==tier&&f.Available(k))total+=f.Weight[(int)k];
                    foreach(var k in Mind.Nodes){
                        if(f.Priority[(int)k]!=tier||!f.Available(k))continue;
                        sum+=f.Weight[(int)k];
                        if(sum>f.Draw*total/1_000_000d){expected=k;break;}
                    }
                    if(expected!=f.Choice||f.Wait[(int)f.Choice]!=0||!f.Available(f.Choice))Errors++;
                }else if(f.Draw==-1)Forced++;
                else {Idle++;if(f.Choice!=Rest||tier!=0)Errors++;}
                Choices.WriteLine($"{w.Tick-start}\t{p.Id}\t{p.Name}\t{Actions[(int)f.Choice]}\t{f.Priority[(int)f.Choice]}\t{tier}\t{f.Draw}\t{expected}\t{p.Action()}\t{p.Why}");
            }
            if((w.Tick-start)%World.Year==0){
                Choices.Flush();
                GD.Print($"YEAR {(w.Tick-start)/World.Year} tick={w.Tick} decisions={Count} errors={Errors}");
            }
        }
    }
    void DecadeTest(){
        try{
            if(decade==null){
                world=Storage.Read(System.IO.Path.Combine(capture,"before.wxs"),rules);
                EnterWorld();Speed(0);toastLife=0;pointer=new(1400,70);
                decade=new Decade(world.Tick,capture);
                decade.Choices.WriteLine("tick\tid\tname\tchoice\tpriority\ttop\troll\trecomputed\tact\twhy");
                decade.Shots.WriteLine("tick\tid\tname\tact\tview\tfile");
                decade.Mail.WriteLine("tick\tid\tname\tstudy\thost\tprior\txp");
                foreach(string line in File.ReadLines(System.IO.Path.Combine(capture,"camera.tsv"))){
                    var row=line.Split('\t');
                    decade.Plan.Enqueue((int.Parse(row[0]),int.Parse(row[1]),Enum.Parse<Work>(row[2]),row.Length>3?int.Parse(row[3]):0));
                }
                GD.Print($"START seed={world.Seed} tick={world.Tick} actors={world.People.Count} hash={Storage.Hash(world)}");
                QueueRedraw();return;
            }
            var d=decade;
            if(++d.Frames<12)return;
            if(d.Frames==12){Press(Key.Key5);carry=0;d.Clock=Time.GetTicksUsec();}
            long t=world.Tick-d.End+10*World.Year;
            if(world.Tick==d.End){
                double elapsed=(Time.GetTicksUsec()-d.Clock)/1000000d;
                Speed(0);seaRunning=false;d.Dispose();decade=null;
                GD.Print($"END tick={world.Tick} actors={world.People.Count} hash={Storage.Hash(world)}");
                GD.Print($"MAIL sent={d.Sent} rescheduled={d.Delayed} departures={d.Departures} studyMonths={d.StudyMonths}");
                GD.Print($"RESULT seconds={elapsed:F3} speed=5 checks={d.Checks} meditating={d.Meditating} frames={d.Frames-11} sea={d.SeaFrames} choices={d.Count} draws={d.Drawn} forced={d.Forced} idle={d.Idle} errors={d.Errors}");
                GD.Print("DECADE COMPLETE");running=false;GetTree().Quit(d.Errors==0?0:2);return;
            }
            if(d.Shot>=0&&t-d.Shot>=6){
                if(world.Get(selected) is {} a){
                    string file=$"t{t:0000}-{selected}-{view}";
                    Snapshot(file);
                    d.Shots.WriteLine($"{t}\t{a.Id}\t{a.Name}\t{a.Action()}\t{view}\t{file}.png");
                    d.Shots.Flush();
                }
                d.Shot=-1;
            }
            if(d.Shot<0&&d.Plan.TryPeek(out var s)&&t>=s.At){
                d.Plan.Dequeue();
                if(world.Get(s.Id)!=null){
                    Select(s.Id);toastLife=0;pointer=new(1400,70);
                    if(s.Node!=Rest){Press(Key.N);Press(Key.Space);seaPick=s.Node;}else part=s.Tab;
                    d.Hover=s.Node;d.Shot=t;QueueRedraw();
                }
            }
            if(view==Page.Sea&&d.Shot>=0&&t>d.Shot)
                pointer=seaCorner+weave.Spot[(int)d.Hover];
            if(!(view==Page.Game&&speed==5||view==Page.Sea&&seaRunning&&resume==5))
                throw new Exception("Expected uninterrupted 5x playback");
        }catch(Exception ex){
            GD.PrintErr("DECADE FAILED ",ex);decade?.Dispose();decade=null;
            running=false;Speed(0);seaRunning=false;GetTree().Quit(2);
        }
    }
}
