using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Lives outlast actors. Keep the minimum ancestry needed even for unstarred deaths.
// The reverse child index is derived from these immutable parent ids, never from names.
public sealed class Kin {
    public int Father,Mother,Mate,ExtraYears;
    public long Married,LastBirth;
    public int SharedSite=-1;
    public long LastTogether,StayUntil,ReturnBy;
    [JsonIgnore] public List<int> Children=new();
}

public sealed partial class World {
    public Dictionary<int,Kin> Families=new();
    Kin FamilyOf(Actor a)=>a.Family??=Families[a.Id]=new Kin();
    public bool Woman(int id)=>ChosenSex.TryGetValue(id,out bool woman)?woman:Female(Seed,id);
    public int[] Ancestors(int id,int depth){
        if(depth is <1 or >4)throw new ArgumentOutOfRangeException(nameof(depth));
        int[] level=[id];
        for(int i=0;i<depth;i++){
            var next=new List<int>();
            foreach(int person in level)if(Families.TryGetValue(person,out var k)&&k.Father!=0){
                next.Add(k.Father);next.Add(k.Mother);
            }
            level=next.Distinct().ToArray();
        }
        return level;
    }
    int TraceKin(int id,Span<int> chain){
        int first=0,n=0;
        chain[n++]=id;
        for(int depth=0;depth<4&&first<n;depth++){
            int end=n;
            for(;first<end;first++)if(Families.TryGetValue(chain[first],out var k)&&k.Father!=0){
                chain[n++]=k.Father;chain[n++]=k.Mother;
            }
        }
        return n;
    }
    public bool Related(int a,int b){
        if(a<=0||b<=0)return false;
        if(a==b)return true;
        if(!Families.ContainsKey(a)&&!Families.ContainsKey(b))return false;
        Span<int> left=stackalloc int[31],right=stackalloc int[31];
        int n=TraceKin(a,left),m=TraceKin(b,right);
        for(int i=0;i<n;i++)if(right[..m].Contains(left[i]))return true;
        // Only direct descent is forbidden beyond the fourth generation. Parents always
        // have lower permanent ids. Avoid revisiting converging branches of a pedigree.
        int younger=Math.Max(a,b),older=Math.Min(a,b);
        return IsAncestor(older,younger);
    }
    bool IsAncestor(int ancestor,int person){
        if(!Families.TryGetValue(person,out var root)||root.Father==0)return false;
        if(Math.Max(root.Father,root.Mother)<ancestor)return false;
        var open=new Stack<int>();var seen=new HashSet<int>();
        open.Push(person);
        while(open.TryPop(out int id)){
            if(id==ancestor)return true;
            if(id<ancestor||!seen.Add(id)||!Families.TryGetValue(id,out var k)||k.Father==0)continue;
            open.Push(k.Father);open.Push(k.Mother);
        }
        return false;
    }
    public double FamilyFactor(){
        double percent=100d*People.Count/PopulationLimit;
        if(!UnlimitedPopulation&&percent>=100)return 0;
        double low=C("sparse");
        if(percent<low)return 1+C("sparseBoost")/100*(1-percent/low);
        if(UnlimitedPopulation)return 1;
        double high=C("crowded");
        return percent<=high?1:(100-percent)/(100-high);
    }
    public long NextChild(Kin k)=>k.LastBirth==0?k.Married+I("firstChild")*Year:
        k.LastBirth+(I("birthGap")+k.ExtraYears)*Year;
    int Crowding(int site){
        var map=Maps[Area[site]];
        int cells=map.LandSize(Cell(site)),residents=People.Count(p=>!p.Moving&&SameLand(site,p.Site));
        return Math.Min(I("densityMax"),(int)(residents*100L/Math.Max(1,cells)/I("densityStep"))*I("densityYears"));
    }
    bool Fond(Actor p,Actor q)=>p.Links.TryGetValue(q.Id,out var link)&&link.Talked!=null&&link.Like>=I("fond")&&link.Trust>=I("trustPair");
    bool AvailableForFamily(Actor p)=>Free(p)&&p.Plan==null&&p.Alert==null&&p.End>Tick&&
        p.Act is not (Court or Raise or Calm or Revenge or Reconcile);
    Inhibit FamilyBlock(Actor a,Actor? b,Work k){
        if(k==Raise&&IsGreatWild(Area[a.Site]))return Inhibit.NoGround;
        if(a.Child||b?.Child==true)return Inhibit.Young;
        if(k==Court&&a.Family?.Mate>0)return Inhibit.AlreadyPaired;
        if(k==Raise&&a.Family?.Mate is not >0)return Inhibit.NoPair;
        if(b==null||b==a)return k==Raise?a.KnowsDeath(a.Family!.Mate)?Inhibit.Bereaved:Inhibit.Apart:Inhibit.NoPair;
        if(k==Court&&!Fond(a,b))return Inhibit.NoPair;
        if(k==Raise&&(a.Family?.Mate!=b.Id||b.Family?.Mate!=a.Id))return Inhibit.NoPair;
        if(PopulationFull)return Inhibit.Full;
        if(k==Raise&&Tick<NextChild(a.Family!))return Inhibit.FamilyWait;
        if(!InConversation(a,b))return k==Raise?Inhibit.NotTogether:a.Appointment?.Peer==b.Id?
            Inhibit.Appointed:CanMessage(a,b.Site)?Inhibit.Apart:Inhibit.Unreachable;
        if(k==Court&&(b.Family?.Mate>0||b.Teacher==a.Id||a.Teacher==b.Id))return Inhibit.NoPair;
        if(a.Moving||Solitary(a)||Solitary(b)||a.Act is Heal or Retreat or Aid or Learn or Teach||a.Plan!=null||a.Alert!=null||!AvailableForFamily(b)||b.TalkWith!=0)return Inhibit.Busy;
        if(Shuns(a,b.Id)||Shuns(b,a.Id))return Inhibit.Distrust;
        if(Woman(a.Id)==Woman(b.Id)||k==Court&&Related(a.Id,b.Id))return Inhibit.Kinship;
        return Inhibit.Open;
    }
    void FamilyChoices(Actor a,MindFrame f){
        bool paired=a.Family?.Mate>0;
        var k=paired?Raise:Court;
        Put(f,paired?Court:Raise,0,paired?Inhibit.AlreadyPaired:Inhibit.NoPair);
        int id=paired?a.Family!.Mate:a.Beloved;
        if(id==0){Put(f,k,0,Inhibit.NoPair);return;}
        var b=Get(id);
        var stop=FamilyBlock(a,b,k);
        if(stop!=Inhibit.Open){Put(f,k,0,stop);return;}
        f.CompanionId=id;
        double weight=paired?C("raise")/(1+a.Family!.Children.Count):C("court");
        if(!paired&&a.Links.TryGetValue(id,out var bond))weight*=1+Math.Min(4,bond.Meetings)/2d;
        weight*=FamilyFactor()*(1+a.Affinity(id)/100d);
        Put(f,k,weight);
    }
    bool Agrees(Actor p,Actor other,Work k){
        if(!Receptive(p,k)||k==Court&&!Fond(p,other))return false;
        double desire=C(k==Court?"consent":"consentChild");
        if(desire==0)return false;
        var link=p.Links[other.Id];
        double affinity=(link.Like+link.Trust)/200d;
        double interest=.8*affinity
            +(p.Mind.Bias[(int)k]==1?C("mindHeart")/100:0);
        return Chance(PersonalChance(Odds(desire,interest),p,k));
    }
    void ChooseFamily(Actor a,MindFrame f){
        var k=f.Choice;
        var b=Get(f.CompanionId);
        if(b==null||FamilyBlock(a,b,k)!=Inhibit.Open||k==Raise&&Related(a.Id,b.Id)){
            WaitAfter(a,k,Inhibit.Gone,"未能相聚，暂缓家事");return;
        }
        if(!Agrees(b,a,k)){
            string reason=k==Court?"向"+b.Name+"表明心意，未获应允":"与"+b.Name+"商量育子，决定暂缓";
            if(k==Court){
                FactOf(a,Deed.Proposal,reason,b.Id);FactOf(b,Deed.Proposal,"婉拒"+a.Name+"的心意",a.Id);
                ForgetInterest(a,b.Id);CancelDate(a,b.Id);
                React(a,"既然心意不同，便不再勉强。");React(b,"我还没有与"+a.Name+"相伴一生的打算。");
                Shape(a,Experience.Bond,Reading(a,(Ne,Se,"洒脱"),(Ti,Ni,"深沉"),(Fi,Fe,"真诚"),(Si,Te,"忍让")),
                    "向"+b.Name+"表明心意，未获应允",other:b.Id);
            }else React(a,"两个人都想好了，再添个孩子也不迟。");
            Defer(a,k,Inhibit.Declined,Tick+Math.Max(1,(int)coolMonths[(int)k])*Month);
            Halt(a,reason);
            if(k==Court)ShowMoment(Gesture.Decline,a,b);
            return;
        }
        if(k==Court){
            Marry(a,b,true);Marry(b,a);
            MakeHome(a,b);
            CourtEncounter(a,b,$"{a.Name}与{b.Name}结为道侣",8);
            Set(a,Court,Month,"两情相悦，与"+b.Name+"结为道侣");
            ShowMoment(Gesture.Couple,a,b);
        }else{
            var child=NewChild(a,b);
            Set(a,Raise,Month,"与"+b.Name+"一同照看新生的"+child.Name);
            ShowMoment(Gesture.Newborn,a,b);
        }
        // The other person answered in place. Keep their existing work and decision.
        b.Mind.Ready[(int)k]=Tick+coolMonths[(int)k]*Month;
        Reward(a,k);
    }
    void Marry(Actor p,Actor q,bool proposed=false){
        var k=FamilyOf(p);k.Mate=q.Id;k.Married=Tick;p.Beloved=0;
        FactOf(p,Deed.Marriage,"与"+q.Name+"在"+Place(p.Site)+"结为道侣",q.Id);
        Change(p,I("pairJoy"));TurningPoint(p,VoiceTopic.Marriage,q.Name,q.Id);
        NewHousehold(p,q,proposed);
        if(!Wild&&p.Home!=p.Site&&MemberOf(p)==null){
            p.Home=p.Site;p.Journey=0;
            FactOf(p,Deed.Move,"与道侣定居"+Place(p.Home),q.Id);
        }
    }
    Actor NewChild(Actor a,Actor b){
        var mother=Woman(a.Id)?a:b;var father=mother==a?b:a;
        int extra=Crowding(a.Site);
        var child=Spawn(a.Site,-1,SurnameOf(father.Name));
        var kin=FamilyOf(child);kin.Father=father.Id;kin.Mother=mother.Id;
        var clothes=ParentsDress(a,b); // a is assigned as the first guardian below.
        child.BirthDress=clothes.Code;
        string title=Woman(child.Id)?"女":"子";
        string source=clothes.Parent==father?"父":"母";
        FactOf(child,Deed.Birth,$"生于{Place(a.Site)}，父{father.Name}，母{mother.Name}，生来心性为{child.Temper.Name}。衣着随{source}，身穿{OutfitOf(child).Title}",father.Id,also:mother.Id);
        void Parent(Actor p,Actor q){
            var k=p.Family!;k.LastBirth=Tick;k.ExtraYears=extra;k.Children.Add(child.Id);
            Link(child,p);Link(p,child);
            FactOf(p,Deed.Child,"与"+q.Name+"育有一"+title+"，取名"+child.Name,child.Id,also:q.Id);
            Change(p,I("birthJoy"));TurningPoint(p,VoiceTopic.ChildBorn,child.Name);
            NewParent(p,child,p==a);
        }
        Parent(a,b);Parent(b,a);
        Assign(child,a);
        TeachSurveys(father,child,"在家听父亲");
        TeachSurveys(mother,child,"在家听母亲");
        return child;
    }
}
