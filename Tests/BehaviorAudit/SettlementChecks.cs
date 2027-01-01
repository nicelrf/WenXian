namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class BehaviorLog {
        // Check reciprocal references only once the tick has finished. Transient
        // half-written pairs inside a callback are not simulation failures.
        readonly Dictionary<Work,long> occupied=[];
        readonly Dictionary<Work,HashSet<int>> participantsByWork=[];
        readonly Dictionary<string,int> examined=[];
        readonly HashSet<(string Code,int Id)> reported=[];
        long personMonths;
        int checkpoints;
        internal void CheckMonth(World w){
            checkpoints++;
            foreach(var p in w.People){
                personMonths++;
                occupied[p.Act]=occupied.GetValueOrDefault(p.Act)+1;
                if(!participantsByWork.TryGetValue(p.Act,out var people))participantsByWork[p.Act]=people=[];
                people.Add(p.Id);
                void Pair(string label,bool valid,int target){
                    Add(examined,label);
                    if(!valid&&reported.Add((label,p.Id)))
                        Flag(w,p,label,new{target,act=p.Act.ToString(),p.Site,p.Why,p.Since,p.Until},true);
                }
                if(p.TalkWith!=0)Pair("论道双方记录不符",w.PairedTalk(p,w.Get(p.TalkWith)),p.TalkWith);
                if(p.Guardian>0)Pair("监护人失联或不在同地",w.Get(p.Guardian) is {Child:false} guardian&&
                    guardian.Wards?.Contains(p)==true&&guardian.Site==p.Site,p.Guardian);
                if(p.Appointment is {} date){
                    var q=w.Get(date.Peer);
                    bool valid=q?.Appointment==date with{Peer=p.Id}||q==null&&w.Past.ContainsKey(date.Peer)&&!p.KnowsDeath(date.Peer);
                    Pair("双方再会约定不符",valid,date.Peer);
                }
                if(p.Party is {} o)Pair("同行队伍与成员记录不符",w.Outings.Contains(o)&&o.Members.Contains(p.Id),o.Leader);
                if(p.QueueMine>=0)Pair("登记矿位与队列不符",w.Mines.TryGetValue(p.QueueMine,out var q)&&q.Queue.Contains(p.Id)&&p.InMine<0,p.QueueMine);
                if(p.InMine>=0)Pair("所在矿洞与工班不符",w.Mines.TryGetValue(p.InMine,out var v)&&v.Workers.Contains(p.Id),p.InMine);
                if(p.Cave>=0)Pair("私有洞府与产权不符",w.Caves.GetValueOrDefault(p.Cave)?.Owner==p.Id,p.Cave);
            }
        }
        object Settlements()=>new{personMonths,checkpoints,examined,
            work=Enum.GetValues<Work>().ToDictionary(k=>k.ToString(),k=>new{
                months=occupied.GetValueOrDefault(k),people=participantsByWork.GetValueOrDefault(k)?.Count??0})};
    }
}
