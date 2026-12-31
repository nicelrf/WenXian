using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Pastimes do not consume an adult decision or replace the birthday deadline.
public enum Pastime : byte { None, Play, Chat, Read, Breathe }

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public Pastime Pastime;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Playmate;
    string ChildAction()=>Pastime switch {
        Pastime.Play=>"玩耍",Pastime.Chat=>"聊天",Pastime.Read=>"读书",Pastime.Breathe=>"吐纳",
        _=>Guardian==0?"待监护":"幼年"
    };
}

public sealed partial class World {
    public const int FriendsAfter=3;
    public const int MeetWalk=Month/5;
    public static bool WalkingToPlay(double frame)=>frame%Month is <MeetWalk or >=Month-MeetWalk;
    readonly List<(int site,uint order,Actor child)> playGroup=new();
    bool CanTutor(Actor p,Actor g)=>!g.Moving&&g.Pilot==null&&g.Water==null&&p.Water==null&&!g.Devil&&
        g.Act is not (Work.Heal or Work.Retreat)&&p.Age(Tick)>=I("tutorAge")&&CanMeditateHere(p);
    public string ChildhoodDetail(Actor p)=>p.Playmate!=0&&WalkingToPlay(Tick)
        ?Tick%Month<MeetWalk?"去找"+Who(p.Playmate)+"玩":"与"+Who(p.Playmate)+"道别，回到监护人身边"
        :p.Pastime switch {
        Pastime.Play=>p.Playmate==0?"在监护人附近练习踢毽子":"和"+Who(p.Playmate)+"一起踢毽子",
        Pastime.Chat=>"和"+Who(p.Playmate)+"聊起山中见闻",
        Pastime.Read=>"捧着一本启蒙书，逐字辨认",
        Pastime.Breathe=>"随"+Who(p.Guardian)+"静坐吐纳",
        _=>p.Guardian==0?"留在当地，等待监护":"在"+Who(p.Guardian)+"身边歇息"
    };
    bool ValidPastime(Actor p){
        if(!Enum.IsDefined(p.Pastime))return false;
        if(p.Pastime==Pastime.None)return p.Playmate==0;
        if(Get(p.Guardian) is not {Moving:false,Pilot:null})return false;
        if(p.Playmate==0)return p.Pastime!=Pastime.Chat;
        return p.Pastime is Pastime.Chat or Pastime.Play&&Get(p.Playmate) is {Child:true} q&&p!=q&&
            q.Site==p.Site&&q.Playmate==p.Id&&q.Pastime==p.Pastime&&
            (Tick%Month<MeetWalk||p.Links.GetValueOrDefault(q.Id)?.ChildhoodMeetings>0);
    }
    void EndPastime(Actor p){
        if(p.Playmate!=0&&Get(p.Playmate) is {} q&&q.Playmate==p.Id){
            q.Playmate=0;q.Pastime=Pastime.None;
        }
        p.Playmate=0;p.Pastime=Pastime.None;
    }
    void ChildrenAtHome(){
        playGroup.Clear();
        var month=(int)(Tick/Month);
        int age=I("playAge"),chance=I("playChance");
        foreach(var p in People){
            if(!p.Child)continue;
            if(IsPossessed(p)){
                if(Get(p.Guardian) is not {Moving:false,Pilot:null} parent||
                    p.Pastime==Pastime.Breathe&&!CanMeditateHere(p)||
                    p.Pastime is Pastime.Play or Pastime.Chat&&!CanPlayHere(p,parent))EndPastime(p);
                else if(p.Pastime is Pastime.Play or Pastime.Chat){
                    p.Playmate=0;p.Pastime=Pastime.Play;
                    playGroup.Add((p.Site,IdentityRoll(Seed,p.Id,month+17000),p));
                }
                continue;
            }
            p.Pastime=Pastime.None;p.Playmate=0;
            if(Get(p.Guardian) is not {Moving:false,Water:null,Pilot:null} g||DirectWalking(g))continue;
            uint roll=IdentityRoll(Seed,p.Id,month+7000);
            bool school=p.Age(Tick)>=I("tutorAge");
            if(school&&CanTutor(p,g)&&C("tutorRate")>0&&roll%100<PersonalChance(100d/3,p,Work.Meditate))p.Pastime=Pastime.Breathe;
            else if(school&&roll%2==0)p.Pastime=Pastime.Read;
            else if(p.Age(Tick)>=age&&roll%4!=0&&CanPlayHere(p,g))p.Pastime=Pastime.Play;
            if(p.Age(Tick)>=age&&roll/100%100<PersonalChance(chance,p,Work.Talk))
                playGroup.Add((p.Site,IdentityRoll(Seed,p.Id,month+17000),p));
        }
        // Shuffle locally, inspect a bounded number of neighbours and stay on clear ground.
        playGroup.Sort(static (a,b)=>a.site!=b.site?a.site.CompareTo(b.site):
            a.order!=b.order?a.order.CompareTo(b.order):a.child.Id.CompareTo(b.child.Id));
        for(int i=0;i<playGroup.Count;i++){
            var (site,order,a)=playGroup[i];
            if(a.Playmate!=0)continue;
            for(int j=i+1;j<playGroup.Count&&j<=i+8&&playGroup[j].site==site;j++){
                var b=playGroup[j].child;
                if(b.Playmate!=0||!CanMeetNearby(a,b))continue;
                a.Pastime=b.Pastime=(order&1)==0?Pastime.Play:Pastime.Chat;
                a.Playmate=b.Id;b.Playmate=a.Id;
                break;
            }
        }
        playGroup.Clear();
    }
    static int PlaySide(Actor a,Actor b,Actor g,Actor h)=>g.X==h.X?(a.Id<b.Id?-1:1):g.X<h.X?-1:1;
    static (double x,double y) Playground(Actor g,Actor h,int side)=>
        ((g.X+h.X)*.5+side*17,(g.Y+h.Y)*.5+17+side*5);
    bool CanMeetNearby(Actor a,Actor b){
        if(Get(a.Guardian) is not {Moving:false} g||Get(b.Guardian) is not {Moving:false} h)return false;
        int map=Area[a.Site];
        var region=Maps[map];
        int u=region.CellAt(g.X,g.Y),v=region.CellAt(h.X,h.Y);
        if(!region.Land(u)||!region.Land(v))return false;
        int side=PlaySide(a,b,g,h);
        var (x,y)=Playground(g,h,side);var (ox,oy)=Playground(g,h,-side);
        int first=region.CellAt(x,y),second=region.CellAt(ox,oy);
        var start=Beside(a,g,new Motion(g.X,g.Y,g.Facing));
        var end=Beside(b,h,new Motion(h.X,h.Y,h.Facing));
        return AllowsLeisure(a,map,x,y)&&AllowsLeisure(b,map,ox,oy)&&
            GroundClear(map,start.X,start.Y,x,y)&&GroundClear(map,end.X,end.Y,ox,oy)&&
            region.LandSegment(start.X,start.Y,x,y)&&region.LandSegment(end.X,end.Y,ox,oy)&&
            region.ClearPatch(u,first)&&
            region.ClearPatch(first,second)&&region.ClearPatch(second,v);
    }
    void MeetPlaymates(){
        // Grant the encounter only after both have reached the meeting point.
        foreach(var p in People)if(p.Playmate>p.Id&&Get(p.Playmate) is {} q){
            if(!CanMeetNearby(p,q)){EndPastime(p);continue;}
            MeetChild(p,q);
        }
    }
    void MeetChild(Actor p,Actor q){
        bool introduced=!p.KnowsPerson(q.Id);
        if(introduced&&!Converse(p,q)){EndPastime(p);return;}
        RecordChildMeeting(p,q,introduced);
        RecordChildMeeting(q,p,introduced);
    }
    void RecordChildMeeting(Actor p,Actor q,bool introduced){
        var bond=Link(p,q);
        if(bond.ChildhoodMeetings>=FriendsAfter)return;
        bond.ChildhoodMeetings++;
        bond.Like=Math.Min(100,bond.Like+5);bond.Trust=Math.Min(100,bond.Trust+3);
        bool game=p.Pastime==Pastime.Play;
        if(bond.ChildhoodMeetings==1){
            FactOf(p,Deed.Meet,"在"+Place(p.Site)+"与"+q.Name+(introduced?"互通姓名，":"")+(game?"一道踢毽子":"闲聊山中见闻"),q.Id,personal:true);
            Think(p,game?q.Name+"教我用脚背接住毽子，果然能多踢两下。":q.Name+"说，山那边的云上住着仙人。");
        }else if(bond.ChildhoodMeetings==FriendsAfter){
            FactOf(p,Deed.Ally,"与"+q.Name+"结为儿时好友",q.Id,personal:true,tag:FactTag.ChildhoodFriend);
            Think(p,"和"+q.Name+"说好了，明日还在这里见。");
        }
    }
    // Only adults enter the visit and invitation system.
    void RememberPlaymates(Actor p){
        foreach(var (id,bond) in p.Links){
            if(bond.Talked==null||bond.ChildhoodMeetings<FriendsAfter||Get(id) is not {Child:false} q)continue;
            if(p.Friend==0||p.Affinity(p.Friend)<bond.Like)p.Friend=q.Id;
            if(q.Friend==0||q.Affinity(q.Friend)<q.Affinity(p.Id))q.Friend=p.Id;
            if(EligiblePair(p,q)){ReconsiderInterest(p,q);ReconsiderInterest(q,p);}
        }
    }
}
