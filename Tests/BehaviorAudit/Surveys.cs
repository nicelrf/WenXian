using System.Text;
using System.Text.Json;

namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        World Natural(int seed,int size,int maps,int population,bool mountains){
            var terrain=Enumerable.Range(0,maps).Select(i=>Region.Generate(seed,i,size,size)).ToArray();
            return new World(seed,population,rules,maps:terrain,greatWild:mountains);
        }
        void Verify(){
            RunCase("SELF","专项判定与空样本保护",()=>{
                var matrix=new[]{new[]{Passed},new[]{Review},new[]{Error,Passed},new[]{Error,Missing},Array.Empty<string>()}
                    .Select(row=>new{row,code=ExitCode(row.Select(s=>new Result("check","",s,"",[])).ToList())}).ToArray();
                Record(matrix);
                var w=Field();
                var a=Person(w,2000);var b=Person(w,2000);
                var log=new BehaviorLog();
                log.CheckMonth(w);
                Require(log.errors.Count==0,"独立人物被误报为关系异常");
                // Deliberately malformed, isolated test object, never advanced or saved.
                a.TalkWith=b.Id;
                log.CheckMonth(w);log.CheckMonth(w);
                Require(log.errors.Count==1&&log.errors.GetValueOrDefault("论道双方记录不符")==1,"漏检了缺半边的论道或对同一人重复报错");
                Record(new{negativeControl=log.errors});
                Require(matrix.Select(t=>t.code).SequenceEqual(new[]{0,0,1,2,2}),"退出码不符合约定");
                Conclude(Passed,"复核不判错，已有错误不会被后续通过覆盖，缺样本或检查故障返回 2。");
            });
            RunCase("REPLAY","同种子记录开关及同版本存读续推",()=>{
                const int seed=7403;
                var ordinary=Natural(seed,96,2,32,true);
                var observed=Natural(seed,96,2,32,true);
                var replay=Storage.Decode(Storage.Encode(ordinary),rules);
                var log=new BehaviorLog(detailed:true);
                observed.watching=log;
                var panel=new MindFrame();int sampled=0;
                foreach(int target in new[]{0,1,50,311,600,901,1200}){
                    ordinary.Advance(target-ordinary.Tick);
                    while(observed.Tick<target){
                        observed.Advance(Math.Min(Month-observed.Tick%Month,target-observed.Tick));
                        if(observed.Tick%Month==0)log.CheckMonth(observed);
                    }
                    replay.Advance(target-replay.Tick);
                    foreach(var p in observed.People){
                        _=observed.MotionAt(p,.37);
                        if(!p.Child){observed.Observe(p,panel);sampled++;}
                    }
                    var hash=Storage.Hash(ordinary);var recorded=Storage.Hash(observed);var reload=Storage.Hash(replay);
                    Record(new{seed,target,hash,recorded,reload,ordinary.State,recording=observed.State,loaded=replay.State,ordinary.Serial,sampled});
                    Require(hash==recorded&&ordinary.State==observed.State&&ordinary.Serial==observed.Serial,"开启观测后世界状态、序号或随机序列变化");
                    Require(hash==reload&&ordinary.State==replay.State&&ordinary.Serial==replay.Serial,"同版存读后世界状态或随机序列不同");
                    if(target==311){Snapshot(replay,"mid");replay=Storage.Read(Path.Combine(output,current+"-mid.wxs"),rules);}
                }
                Require(sampled>0&&log.Decisions>0&&log.Complete&&log.errors.Count==0,"对照没有真实选择记录或有断链");
                Conclude(Passed,"7 个时刻逐一对比世界摘要、事件序号和随机状态，含坐标插值、脑图读取和 311 刻落盘读回。");
            });
        }
        void Surveys(){
            int size=Number("size",128,Region.MinSize,Region.MaxSize);
            int maps=Number("maps",2,1,5);
            int population=Number("population",72,1,10000);
            int years=Number("years",12,1,10000);
            bool great=Number("great",1,0,1)!=0;
            var seeds=options.GetValueOrDefault("--seeds","418,714").Split(',').Select(int.Parse).ToArray();
            Require(seeds.All(s=>s>=0)&&seeds.Length==seeds.Distinct().Count(),"种子必须非负且不重复");
            foreach(int seed in seeds)RunCase("WORLD-"+seed,$"自然模拟 {seed}",()=>{
                string path=Path.Combine(output,current);
                Directory.CreateDirectory(path);
                var w=Natural(seed,size,maps,population,great);
                var initial=Storage.Hash(w);
                using var stream=new StreamWriter(Path.Combine(path,"events.jsonl"),false,new UTF8Encoding(false));
                var log=w.watching=new BehaviorLog(stream,focus);
                Record(new{seed,size,maps,great,population,years,initial,focus});
                for(int i=1;i<=years;i++){
                    for(int month=0;month<12;month++){
                        w.Advance(Month);
                        log.CheckMonth(w);
                    }
                    if(i%10==0)Console.WriteLine($"  种子 {seed}，已到第 {i} 年，在世 {w.People.Count} 人");
                }
                log.FinishObservation(w);
                stream.Flush();
                log.WriteCoverage(w,path);
                var data=log.Summary();
                var ending=Storage.Hash(w);
                File.WriteAllText(Path.Combine(path,"coverage.json"),JsonSerializer.Serialize(data,json));
                Record(new{data,w.Tick,w.State,ending,alive=w.People.Count,dead=w.Past.Count});
                Record(SavedJourneys.Review(w,path,focus,json));
                Require(log.Complete&&log.Decisions!=0,"缺失选矿过程或没有脑图决策");
                if(focus.HasValue)Require(log.Found(focus.Value),"该人物没有可回放的行动记录");
                if(log.errors.Count!=0)Conclude(Error,string.Join("，",log.errors.Keys));
                else if(log.signals.Count!=0)Conclude(Review,string.Join("，",log.signals.Keys));
                else Conclude(Observed,"已记录观察分母及选择和结算，未触发项另列。");
            });
        }
    }
}
