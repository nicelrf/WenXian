using static WenXian.Sim.Lore;

namespace WenXian.Sim;

[Flags]
public enum LifeCircle { All=0,Partner=1,Family=2,School=4,Friend=8,Feud=16 }

public sealed record LifeContact(int Id,string Title,LifeCircle Circles,bool Alive,int Count,long First,long Latest){
    public bool In(LifeCircle circle)=>circle==LifeCircle.All||Circles.HasFlag(circle);
}

public sealed partial class World {
    int TeacherOf(int id)=>Get(id)?.Teacher??Past.GetValueOrDefault(id)?.Master??0;
    public IReadOnlyList<int> PupilsOf(int teacher){
        if(Get(teacher) is {} p)return p.Pupils;
        return Past.GetValueOrDefault(teacher)?.Pupils??[];
    }
    public int SchoolRank(int master,int id){
        var list=PupilsOf(master);
        for(int i=0;i<list.Count;i++)if(list[i]==id)return i+1;
        return 0;
    }
    public string SchoolTitle(Actor from,int id){
        if(id==from.Teacher)return "师父";
        int rank=from.Pupils.IndexOf(id)+1;
        if(rank>0)return (rank==1?"大":CN(rank))+"徒弟";
        if(from.Teacher==0||TeacherOf(id)!=from.Teacher||from.Id==id)return "";
        int self=SchoolRank(from.Teacher,from.Id),peer=SchoolRank(from.Teacher,id);
        if(self==0||peer==0)return "同门";
        return (peer==1?"大":CN(peer))+(Woman(id)?peer<self?"师姐":"师妹":peer<self?"师兄":"师弟");
    }
    public string SiblingTitle(Actor p,int id)=>Woman(id)?id<p.Id?"姐姐":"妹妹":id<p.Id?"哥哥":"弟弟";
    public string ChildTitle(Actor p,int id){
        bool woman=Woman(id);
        int n=0;
        if(p.Family!=null)foreach(int child in p.Family.Children){
            if(Woman(child)==woman)n++;
            if(child==id)break;
        }
        return (n==1?"长":CN(n))+(woman?"女":"子");
    }

    // Derive only the selected person's neighbourhood when opening the paused
    // ledger. No all-world graph, sorting of the graveyard, or text parsing.
    public LifeContact[] LifeContacts(Actor p){
        if(Get(p.Id)!=p)return [];
        var rows=new Dictionary<int,(string title,LifeCircle circles)>();
        var facts=new Dictionary<int,(int count,long first,long last)>();
        void Include(int id,string label="",LifeCircle circle=LifeCircle.All){
            if(id==p.Id||!KnownId(id))return;
            if(!rows.TryGetValue(id,out var item)){rows[id]=(label,circle);return;}
            if(label.Length>0&&!item.title.Contains(label,StringComparison.Ordinal))
                item.title=item.title==""?label:item.title+" · "+label;
            rows[id]=(item.title,item.circles|circle);
        }
        void Note(int id,long t){
            if(id<=0||id==p.Id)return;
            if(facts.TryGetValue(id,out var row))facts[id]=(row.count+1,row.first,t);
            else {facts[id]=(1,t,t);Include(id);}
        }
        Include(p.Family?.Mate??0,"道侣",LifeCircle.Partner);
        Include(p.Teacher,"师父",LifeCircle.School);
        foreach(int id in PupilsOf(p.Teacher))Include(id,SchoolTitle(p,id),LifeCircle.School);
        foreach(int id in p.Pupils)Include(id,SchoolTitle(p,id),LifeCircle.School);

        if(p.Family is {} k){
            Include(k.Father,"父亲",LifeCircle.Family);
            Include(k.Mother,"母亲",LifeCircle.Family);
            foreach(int parent in new[]{k.Father,k.Mother})if(Families.TryGetValue(parent,out var kin))
                foreach(int id in kin.Children)Include(id,SiblingTitle(p,id),LifeCircle.Family);
            int sons=0,daughters=0;
            foreach(int id in k.Children){
                bool woman=Woman(id);int n=woman?++daughters:++sons;
                Include(id,(n==1?"长":CN(n))+(woman?"女":"子"),LifeCircle.Family);
            }
            // Name deep branches through the relative whose grandparents
            // they are. Maternal branches can occur on either parent's side.
            void Trace(int person,int depth,bool maternal,string branch){
                if(depth>4||!Families.TryGetValue(person,out var relatives)||relatives.Father==0)return;
                string name=(depth==2?"":(depth==3?"曾祖辈":"高祖辈")+" · "+branch+"的")+(maternal?"外祖":"祖");
                Include(relatives.Father,name+"父",LifeCircle.Family);
                Include(relatives.Mother,name+"母",LifeCircle.Family);
                string next=depth==2?maternal?"母亲":"父亲":branch=="母亲"?maternal?"外祖母":"外祖父":maternal?"祖母":"祖父";
                Trace(relatives.Father,depth+1,false,next);
                Trace(relatives.Mother,depth+1,true,next);
            }
            Trace(k.Father,2,false,"");Trace(k.Mother,2,true,"");
            void Descend(int person,int depth,bool viaDaughter){
                if(depth>4||!Families.TryGetValue(person,out var relatives))return;
                foreach(int id in relatives.Children){
                    string name=depth==2?(viaDaughter?"外孙":"孙"):depth==3?"曾孙":"玄孙";
                    Include(id,name+(Woman(id)?"女":viaDaughter&&depth==2?"":"子"),LifeCircle.Family);
                    Descend(id,depth+1,Woman(id));
                }
            }
            foreach(int child in k.Children)Descend(child,2,Woman(child));
        }
        Include(p.Guardian,"监护人",LifeCircle.Family);
        if(p.Wards!=null)foreach(var a in p.Wards)Include(a.Id,"受护人",LifeCircle.Family);
        foreach(var (id,bond) in p.Links){
            if(IsCloseFriend(p,id))Include(id,"挚友",LifeCircle.Friend);
            else Include(id,bond.ChildhoodMeetings>=FriendsAfter?"儿时好友":"");
            if(bond.Memories is {Count:>0} memories){
                if(Owed(p,id) is {} due)Include(id,due.Title,LifeCircle.Feud);
                else if(memories.Any(m=>m.Kind!=Grace.Absence))Include(id,"已报恩",LifeCircle.Feud);
                if(memories.Any(m=>m.Kind==Grace.Absence)&&p.Ties?.Cases?.Any(d=>d.Target==id&&d.Cause==Offense.Absence)!=true)
                    Include(id,memories.Any(m=>m.Kind==Grace.Absence&&m.Returned==0)?"失约":"失约已解",LifeCircle.Feud);
            }
        }
        if(p.Heard!=null)foreach(int id in p.Heard.Keys)Include(id,"听说过");
        if(p.Ties?.Cases!=null)foreach(var d in p.Ties.Cases){
            if(d.Known>Tick)continue;
            string state=d.Master>0?"师嘱":d.State==Response.Severed?"断交":
                d.Active&&!p.KnowsDeath(d.Target)?d.PersonalFeud?"仇人":d.Cause==Offense.Absence?"失约":"纠葛":
                d.Cause==Offense.Absence?d.State is Response.Forgiven or Response.Paid?"失约已解":"曾失约":"旧怨";
            Include(d.Target,state,LifeCircle.Feud);
        }
        for(int i=0;i<p.History.Count;i++){
            var e=p.History[i];
            Note(e.Other,e.Tick);
            if(p.LifePeers?.GetValueOrDefault(i) is {} peers)foreach(int id in peers)Note(id,e.Tick);
        }
        return rows.Select(pair=>{
            int id=pair.Key;
            var (title,circles)=pair.Value;
            var seen=facts.GetValueOrDefault(id);
            if(title=="")title=p.KnowsPerson(id)?p.Friend==id?"好友":"相识":"往事所及";
            return new LifeContact(id,title,circles,Get(id)!=null,seen.count,seen.first,seen.last);
        }).ToArray();
    }

    // The other direction is a separate query, including personal decisions
    // and reported news only if they occur in that person's own account.
    public IEnumerable<int> LifeSources(Actor narrator,int other=0,int start=0,int end=int.MaxValue){
        if(Get(narrator.Id)!=narrator)yield break;
        int stop=Math.Min(end,narrator.History.Count);
        for(int i=Math.Max(0,start);i<stop;i++)
            if(other==0||narrator.Mentions(i,other))yield return i;
    }
}
