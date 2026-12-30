using System.Text;
using System.Text.Json.Serialization;
using static WenXian.Sim.Design;
namespace WenXian.Sim;

public sealed partial class World {
    [JsonIgnore] WardObserver? wardObserver;
    sealed class WardObserver:IDisposable {
        internal readonly StreamWriter Hits,Stock;
        readonly Dictionary<long,(string State,int Owner)> last=[];
        readonly HashSet<long> seen=[];
        internal WardObserver(string output){
            StreamWriter Open(string name)=>new(Path.Combine(output,name+".csv"),false,new UTF8Encoding(true)){AutoFlush=true};
            Hits=Open("hits");Stock=Open("stock");
            Hits.WriteLine("刻,编号,姓名,境界,场景,实耗战,防具,器号,槽位,已损比例,来势,攻防比,判定,抵挡,余灵,防具可用刻,预计损血比例");
            Stock.WriteLine("刻,器号,法器,持有人,姓名,状态");
        }
        public void Dispose(){Hits.Dispose();Stock.Dispose();}
        internal static bool Ward(Gear g)=>g.Info.Law!=null&&g.Info.Slot==GearSlot.Defense;
        internal void Note(World w,Gear g,int id,string who,string state){
            Stock.WriteLine($"{w.Tick},{g.Id},{g.Info.Name},{id},{who},{state}");
        }
        // Monthly ownership transitions, plus exact forging and impact events.
        internal void Snapshot(World w){
            seen.Clear();
            void Track(Gear g,int id,string name,string state){
                if(!Ward(g))return;
                seen.Add(g.Id);
                if(last.TryGetValue(g.Id,out var old)&&old==(state,id))return;
                last[g.Id]=(state,id);Note(w,g,id,name,state);
            }
            foreach(var p in w.People)foreach(var g in p.Bag.Gear)
                Track(g,p.Id,p.Name,g.Equipped?"佩戴":!Fits(p,g.Info)?"未达境":(p.Shop.Pinned&2)!=0?"锁定其他":"闲置");
            foreach(var s in w.Sects.Values)foreach(var g in s.Stock.Gear)Track(g,0,"宗门","公库");
            foreach(var (id,v) in last){
                if(seen.Contains(id)||v.State=="离袋")continue;
                Stock.WriteLine($"{w.Tick},{id},,{v.Owner},,离袋");last[id]=("离袋",0);
            }
        }
    }
    partial void AuditWardMade(Actor p,Gear gear,bool personal){
        if(wardObserver!=null&&WardObserver.Ward(gear))wardObserver.Note(this,gear,p.Id,p.Name,
            !personal?"公炉":gear.Equipped?"私炉即戴":"私炉未戴");
    }
    partial void AuditWardHit(Actor p,double incoming,double left,string used,bool commit,bool maySpend,CombatBody? trial,double threat){
        sampleHit?.Invoke(p,incoming,left,used);
        if(wardObserver is not {} watch)return;
        var worn=p.Bag.Worn(GearSlot.Defense);
        bool has=false;
        foreach(var g in p.Bag.Gear){
            if(!WardObserver.Ward(g))continue;
            has=true;Log(g);
        }
        if(!has)Log(null);
        void Log(Gear? g){
            var d=p.Encounter;
            string fight=d?.Title??"兽战";
            double loss=CombatLoss(p),ratio=incoming/(g==null||!Fits(p,g.Info)?Stats(p).Defense:RelicBasis(p,g.Tier).Defense);
            string reason=g==null?"无高阶防具":!g.Equipped?!Fits(p,g.Info)?"未达境":(p.Shop.Pinned&2)!=0?"手动锁槽":"未佩戴":
                !maySpend?"附身关闭":used==g.Info.Name?commit?"生效":"切磋生效":
                trial?.TrialWardUntil>Tick?"切磋冷却":g.Ready>Tick?"冷却":!ReadyToUse(p,g)?"无法补灵":
                g.Kind==TwinFish&&loss+threat<.5&&threat<.2?"未至半血且来势轻":g.Kind==Scales&&ratio<1.2?"未达重击":
                g.Kind==Cicada&&(!commit||d?.MeetPriority>0||d?.Chase!=null)?"禁脱身":
                g.Kind==Cicada&&loss+threat<.65?"未到危血":g.Kind==Cicada?"无退意":"其他";
            watch.Hits.WriteLine(FormattableString.Invariant($"{Tick},{p.Id},{p.Name},{p.Rank},{fight},{(commit?1:0)},{g?.Info.Name},{g?.Id},{worn?.Info.Name},{loss:F6},{incoming:F5},{ratio:F6},{reason},{(g?.Equipped==true?incoming-left:0):F5},{g?.Charge},{g?.Ready},{threat:F6}"));
        }
    }
}
