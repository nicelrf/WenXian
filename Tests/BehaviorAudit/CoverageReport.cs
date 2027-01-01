using System.Text;

namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class BehaviorLog {
        internal void WriteCoverage(World w,string directory){
            var report=new StringBuilder($"# 种子 {w.Seed} 的修士行为记录\n\n");
            report.AppendLine($"截至第 {w.Tick/Year} 年，共观察到 {sampled.Count} 人的行动设置、{seen} 次自主决策、{checkpoints} 次月末核对。");
            report.AppendLine("每项计数的单位不同。0 表示没有观察到，不能据此判定行为正确。小憩也可能在等候、做工或采矿，云游可能是差事或归家。");
            report.AppendLine("\n## 需要回看的人和时刻\n");
            report.AppendLine("同一次选矿可能命中多条。每类最多列前三个例子。可用人物编号和刻在 [事件记录](events.jsonl) 里回看同一件事。");
            foreach(var (verdict,table) in new[]{("错误",errors),("动机复核",signals)})
                foreach(var (code,count) in table){
                    var ids=examples
                        .Where(r=>r.GetProperty("code").GetString()==code)
                        .Select(r=>r.GetProperty("who").GetProperty("Id").GetInt32()+" 号 @ "+r.GetProperty("Tick").GetInt64()+" 刻");
                    report.AppendLine($"- **{verdict}**　{code}，{count} 次。{string.Join("、",ids)}。");
                }
            if(errors.Count+signals.Count==0)report.AppendLine("本次没有命中筛选条件。");
            report.AppendLine("\n## 行动与脑图\n");
            report.AppendLine("行动按 Set 调用次数计。月末人数按永久编号去重。可选与选中只计自主抽选，横线表示该行动没有独立脑图节点。");
            report.AppendLine("\n| 行动 | 设置次数 | 月末人数 | 累计人月 | 脑图可选 | 脑图选中 |\n|---|---:|---:|---:|---:|---:|");
            foreach(var k in Enum.GetValues<Work>()){
                string Count(Dictionary<Work,int> d)=>Mind.Nodes.Contains(k)?d.GetValueOrDefault(k).ToString():"—";
                report.AppendLine($"| {Lore.Actions[(int)k]} {k} | {starts.GetValueOrDefault(k)} | {participantsByWork.GetValueOrDefault(k)?.Count??0} | {occupied.GetValueOrDefault(k)} | {Count(open)} | {Count(choices)} |");
            }
            report.AppendLine("\n## 选矿与结算\n");
            report.AppendLine($"记录到 {orders} 次评估，{chosen} 次选中矿口。{raised} 次还有更高品的可评分矿。共串起 {hires} 条任务，其中 {settled} 条有个人结算结果。");
            report.AppendLine("按人物编号和出发刻找 ore-trip。self 为自行选择，duty 为强制服役期间选矿，order 为指派，order-guard 为驻守，order-seize 为争矿。未关联到来源的登记单列。门人按到库领薪计，散修按出洞扣分成后计，送缴和回家可能另需时间。");
            report.AppendLine("\n| 结果 | 次数 |\n|---|---:|");
            foreach(var (key,n) in endings)report.AppendLine($"| {key} | {n} |");
            report.AppendLine("\n## 结伴\n\n| 类型 | 发信 | 有人同意的应答批次 | 中途散队或结束同行 | 开战 | 文娱 |\n|---|---:|---:|---:|---:|---:|");
            foreach(var kind in Enum.GetValues<OutingKind>()){
                int Step(string step)=>parties.GetValueOrDefault(kind+"/"+step);
                report.AppendLine($"| {kind} | {Step("sent")} | {social.GetValueOrDefault(kind+"/joined")} | {Step("disbanded")} | {Step("engaged")} | {Step("leisure")} |");
            }
            report.AppendLine("\n同一个队伍按事件 details.id 关联。发信不等于应邀，入山正常收队也记作解散。更多分母、志向、行为结算、月末核对与未触发项见 [完整统计](coverage.json)。");
            File.WriteAllText(Path.Combine(directory,"coverage.md"),report.ToString());
        }
    }
}
