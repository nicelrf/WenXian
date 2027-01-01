using System.Text.Json;
namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        // Change only personal mine news in disposable copies of the same
        // pre-decision state. Never force a route, result, wage or success.
        void CompareMines(){
            int seed=Number("seed",714,0,int.MaxValue);
            int size=Number("size",192,Region.MinSize,Region.MaxSize);
            int maps=Number("maps",2,1,5);
            int pop=Number("population",150,1,10000);
            int until=Number("limit",2*Year,1,100*Year);
            int at=Number("at",78952,1,int.MaxValue);
            int id=focus??191;
            bool great=Number("great",1,0,1)!=0;
            var original=Natural(seed,size,maps,pop,great);
            original.Advance(at-1);
            Require(original.Get(id)!=null,"起点没有焦点修士");
            Snapshot(original,"before");
            var saved=Storage.Encode(original);
            var hash=Storage.Hash(original);
            Record(new{seed,size,maps,pop,great,at,id,until,hash});
            var runs=new List<(int site,int? income,long? elapsed)>();
            BehaviorLog.OreChoice Trial(int? restrict){
                var w=Storage.Decode(saved,rules);
                Require(Storage.Hash(w)==hash,"对照起点未能同版无损回读");
                var p=w.Get(id)!;
                if(restrict!=null)foreach(int key in p.Prospects.Keys.Where(k=>k!=restrict).ToArray())p.Prospects.Remove(key);
                var log=w.watching=new BehaviorLog(focus:id){Capture=true};
                w.Advance(1);
                var choice=log.FocusedChoice;
                Require(choice?.Selected!=null&&choice.Tick==at,"目标时刻没有发起有效选矿");
                Require(restrict==null||choice.Selected==restrict,"单独保留消息后未选中目标，不能作同条件比较");
                int site=choice.Selected.Value;
                while(log.PaidAt==null&&w.Tick<at+until&&w.Get(id)!=null&&
                    (p.TaskMine==site||p.QueueMine==site||p.InMine==site||p.Cargo.Any(c=>c.Mine==site)))w.Advance(1);
                long? elapsed=log.PaidAt-at;
                var mine=w.Mines[site];
                string trail="trace-"+(restrict?.ToString()??"actual")+".json";
                File.WriteAllText(Path.Combine(output,trail),JsonSerializer.Serialize(log.Timeline,json));
                Record(new{restrict,site,mine.Grade,choice,log.Exit,log.PaidAt,log.Income,elapsed,ended=w.Tick,trail,
                    yearRate=elapsed>0?log.Income*(double)Year/elapsed:null,p.Xp,p.Stones,alive=w.Get(id)!=null});
                runs.Add((site,log.Income,elapsed));
                return choice;
            }
            var baseline=Trial(null);
            var options=baseline.Options.Where(t=>t.Step=="scored").ToArray();
            Require(options.Length>1,"没有同时可评分的备选矿");
            foreach(var t in options)if(t.News.Site!=baseline.Selected)Trial(t.News.Site);
            var chosen=runs[0];
            Require(chosen.income.HasValue&&chosen.elapsed>0&&runs.Skip(1).Any(t=>t.income.HasValue&&t.elapsed>0),
                "未观察到可比的两次实际交割，保留中断轨迹供排查");
            bool better=runs.Skip(1).Any(t=>t.income>chosen.income&&t.elapsed>0&&t.income*chosen.elapsed>chosen.income*t.elapsed);
            Inspect(better,"同档分支里另有更高实领和单位时间收益。只改变矿讯，分支后世界可不同，不表明出发时能预知结果。",
                "已结算的分支未同时超过原选择的实领和单位时间收益。");
        }
    }
}
