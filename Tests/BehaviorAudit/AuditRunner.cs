using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace WenXian.Sim;

public sealed partial class World {
    // Runs exclusively via --behavior-audit. A failed observation precondition is
    // a broken/missing check (2), never evidence against a character (1).
    internal sealed partial class BehaviorAudit {
        readonly Rules rules;
        readonly string output;
        readonly Dictionary<string,string> options;
        readonly List<Result> results=[];
        readonly HashSet<string> registered=new(StringComparer.Ordinal);
        readonly List<object> evidence=[];
        static readonly JsonSerializerOptions json=new(){
            WriteIndented=true,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        internal static readonly JsonSerializerOptions compact=new(json){WriteIndented=false};
        record Result(string Id,string Name,string Status,string Detail,object[] Evidence);
        class Gap(string message):Exception(message);
        string status="",detail="",current="",mode="";
        int? focus;
        const string Error="错误",Review="复核",Passed="通过",Missing="未完成",Observed="已记录";
        BehaviorAudit(Rules settings,string folder,Dictionary<string,string> args){
            rules=settings;output=folder;options=args;
        }
        internal static int Run(Rules rules,string[] args){
            try{
                var parsed=args.Select(a=>a.Split('=',2)).ToDictionary(t=>t[0],t=>t.Length==2?t[1]:"",StringComparer.Ordinal);
                var root=parsed.GetValueOrDefault("--out",Environment.CurrentDirectory);
                var path=Path.Combine(root,"behavior-audit");
                if(Directory.Exists(path)&&Directory.EnumerateFileSystemEntries(path).Any())
                    path+="-"+Guid.NewGuid().ToString("N")[..8];
                Directory.CreateDirectory(path);
                Console.WriteLine("修士行为专项  "+Path.GetFullPath(path));
                return new BehaviorAudit(rules,path,parsed).Execute();
            }catch(Exception e){Console.Error.WriteLine("专项未完成  "+e);return 2;}
        }
        int Number(string key,int fallback,int min,int max){
            if(!options.TryGetValue("--"+key,out var raw))return fallback;
            if(!int.TryParse(raw,NumberStyles.Integer,CultureInfo.InvariantCulture,out int n)||n<min||n>max)
                throw new Gap($"--{key} 需要 {min} 至 {max} 的整数");
            return n;
        }
        int Execute(){
            try{
                mode=options.GetValueOrDefault("--mode","all");
                Require(mode is "all" or "cases" or "survey" or "verify" or "save" or "regression" or "compare","--mode 需要 all / cases / survey / verify / save / regression / compare");
                Require(options["--behavior-audit"]=="","无需为 --behavior-audit 指定值");
                var allowed=new HashSet<string>{"--out","--mode","--behavior-audit"};
                if(mode=="cases")allowed.Add("--case");
                if(mode=="compare")allowed.UnionWith(["--focus","--seed","--at","--population","--size","--maps","--great","--limit"]);
                if(mode=="save")allowed.UnionWith(["--save-file","--focus"]);
                if(mode is "all" or "survey")allowed.UnionWith(["--focus","--years","--population","--size","--maps","--seeds","--great"]);
                if(mode=="regression")allowed.Add("--group");
                foreach(string k in options.Keys)Require(allowed.Contains(k),"当前模式不接受 "+k);
                if(options.ContainsKey("--focus"))focus=Number("focus",0,1,int.MaxValue);
                if(options.ContainsKey("--case"))Require(options["--case"].Length>0,"--case 不能为空");
                if(mode is "all" or "verify" or "survey")Verify();
                if(mode is "all" or "cases"){
                    ResourceCases();LifeCases();RelationshipCases();FieldCases();PowerCases();OpportunityCases();
                    if(options.TryGetValue("--case",out var filter))
                        foreach(var id in filter.Split(','))Require(registered.Contains(id),"没有这个场景 "+id);
                }
                if(mode is "all" or "survey"){
                    Require(results.Where(r=>r.Id is "SELF" or "REPLAY").Count(r=>r.Status==Passed)==2,"观察自检未通过，不能采用自然模拟统计");
                    Surveys();
                }
                if(mode=="compare")RunCase("COMPARE","同一时刻的备选矿实际行程",CompareMines);
                if(mode=="save")RunCase("SAVE","核对同版存档的生平和跨界记录",ReadSave);
                if(mode=="regression")Regression();
                Require(results.Count!=0,"没有执行任何场景");
            }catch(Exception e){results.Add(new("RUN","运行条件",Missing,Describe(e),[]));}
            var exit=ExitCode(results);
            var digest=Fingerprints();
            var file=Path.Combine(output,"summary.json");
            File.WriteAllText(file,JsonSerializer.Serialize(new{
                mode,exit,scope=options.Where(kv=>kv.Key is not ("--out" or "--save-file")).ToDictionary(),digest,
                totals=results.GroupBy(r=>r.Status).ToDictionary(g=>g.Key,g=>g.Count()),results
            },json));
            var report=new StringBuilder("# 《问仙》修士行为专项\n\n");
            report.AppendLine($"模式 {mode}，退出码 {exit}。0 表示本次执行无明确错误，1 表示发现明确错误，2 表示检查未完成。");
            report.AppendLine("复核项仅提示调查方向。统计分母、参数和逐案证据见 [summary.json](summary.json)。场景编号可用 --mode=cases --case=编号 单独重跑。");
            report.AppendLine("\n| 编号 | 场景 | 判定 | 依据 |\n|---|---|---|---|");
            foreach(var r in results)report.AppendLine($"| {r.Id} | {r.Name} | {r.Status} | {r.Detail.Split('\n')[0].Replace("|","／")} |");
            foreach(var r in results.Where(t=>t.Id.StartsWith("WORLD-")&&File.Exists(Path.Combine(output,t.Id,"coverage.md"))))
                report.AppendLine($"\n[{r.Name} 的覆盖情况、人物和时刻]({r.Id}/coverage.md)");
            if(mode=="save"&&File.Exists(Path.Combine(output,"actor.json")))report.AppendLine("\n[焦点人物的跨界、生平和现有矿讯](actor.json)");
            File.WriteAllText(Path.Combine(output,"report.md"),report.ToString());
            Console.WriteLine($"专项 {results.Count} 项，明确错误 {results.Count(r=>r.Status==Error)}，复核 {results.Count(r=>r.Status==Review)}，未完成 {results.Count(r=>r.Status==Missing)}。退出码 {exit}");
            return exit;
        }
        static int ExitCode(List<Result> rows)=>rows.Count==0||rows.Any(r=>r.Status==Missing)?2:rows.Any(r=>r.Status==Error)?1:0;
        static string Describe(Exception e)=>e is Gap?e.Message:e.ToString();
        static string Sha(string file){
            using var source=File.OpenRead(file);
            return Convert.ToHexString(SHA256.HashData(source));
        }
        static object Fingerprints(){
            var assembly=typeof(World).Assembly;
            return new{module=assembly.ManifestModule.ModuleVersionId,assembly=Sha(assembly.Location),
                rules=Sha(Path.Combine(AppContext.BaseDirectory,"rules.json")),runtime=Environment.Version.ToString(),
                ticksPerYear=Year,ticksPerMonth=Month};
        }
        void RunCase(string id,string name,Action check){
            Require(registered.Add(id),"场景编号重复 "+id);
            if(options.TryGetValue("--case",out var filter)&&!filter.Split(',').Contains(id))return;
            current=id;status="";detail="";evidence.Clear();
            try{
                check();
                Require(status!=""&&evidence.Count>0,"缺少结论或证据");
            }catch(Exception e){status=Missing;detail=Describe(e);}
            var result=new Result(id,name,status,detail,evidence.ToArray());
            results.Add(result);
            Console.WriteLine($"[{status}] {id} {name}  {detail.Split('\n')[0]}");
        }
        void Record(object item)=>evidence.Add(JsonSerializer.SerializeToElement(item,compact));
        void Conclude(string outcome,string why){status=outcome;detail=why;}
        void Test(bool violation,string failed,string ok)=>Conclude(violation?Error:Passed,violation?failed:ok);
        void Inspect(bool suspect,string why,string ok)=>Conclude(suspect?Review:Passed,suspect?why:ok);
        static void Require([DoesNotReturnIf(false)] bool ok,string note){if(!ok)throw new Gap(note);}
        void Snapshot(World w,string name){
            var filename=current+"-"+name+".wxs";
            Storage.Write(Path.Combine(output,filename),w);
            Record(new{filename,w.Tick,w.Seed,w.State});
        }
        void ReadSave(){
            Require(options.TryGetValue("--save-file",out var path)&&File.Exists(path),"--save-file 需要一个可读的同版本 .wxs 文件");
            string digest=Sha(path);
            var w=Storage.Read(path,rules);
            Record(new{sha256=digest});
            Record(SavedJourneys.Review(w,output,focus,json));
            Require(Sha(path)==digest,"读档期间源文件发生变化，请使用固定副本");
            Conclude(Observed,"存档仅提供历史证据。出洞清单见 receipts.jsonl，往返见 journeys.jsonl。");
        }
    }
}
