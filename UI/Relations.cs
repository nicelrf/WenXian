using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    enum BondTab { All, Heard, Enemies, Friends, Partner, School, Kin }
    static readonly (BondTab Tab,string Name,string Icon)[] bondTabs=[
        (BondTab.Enemies,"仇人","战争"),(BondTab.Friends,"挚友","挚友"),(BondTab.Partner,"道侣","道侣"),
        (BondTab.School,"师徒","卷宗"),(BondTab.Kin,"亲族","亲族")
    ];
    BondTab bondTab;
    readonly int[] bondPages=new int[3];
    readonly int[] bondTop=new int[3];
    BondList? bondList;

    // Derive current relationships from identity and live bonds. The biography
    // can still mention earlier ties that no longer qualify.
    sealed class BondList(Actor p){
        public Actor Owner=>p;
        public int[] All=[],Heard=[],Friends=[],Parents=[],Siblings=[],Children=[],Teacher=[],Pupils=[];
        public Dispute[] Pending=[],Ended=[];
        public int Partner,EnemyCount;
        public bool LivingPartner;
        int friendLike;
        long tick=-1,serial=-1;
        int[] classmates=[];
        public int[] Fellows(World w){
            if(p.Teacher==0)return [];
            var seats=w.PupilsOf(p.Teacher);
            if(classmates.Length+1!=seats.Count||classmates.Any(id=>!seats.Contains(id)))
                classmates=seats.Where(id=>id!=p.Id).ToArray();
            return classmates;
        }
        public void Read(World w){
            if(tick==w.Tick&&serial==w.Serial&&friendLike==w.I("friendLike"))return;
            tick=w.Tick;serial=w.Serial;friendLike=w.I("friendLike");
            var family=p.Family;
            Partner=family?.Mate??0;
            LivingPartner=Partner>0&&w.Get(Partner)!=null;
            Parents=family is {Father:>0}?[family.Father,family.Mother]:[];
            Siblings=Parents.SelectMany(id=>w.Families.TryGetValue(id,out var kin)?kin.Children:Enumerable.Empty<int>())
                .Where(id=>id!=p.Id).Distinct().OrderBy(id=>w.Get(id)==null).ThenBy(id=>id).ToArray();
            Children=family?.Children.OrderBy(id=>w.Get(id)==null).ToArray()??[];
            Teacher=p.Teacher>0?[p.Teacher]:[];
            Pupils=p.Pupils.OrderBy(id=>w.Get(id)==null).ToArray();
            var cases=p.Ties?.Cases;
            var serious=cases?.Where(d=>d.PersonalFeud&&d.Known<=w.Tick).ToArray()??[];
            Pending=serious.Where(d=>d.Active&&!p.KnowsDeath(d.Target)).OrderByDescending(d=>d.Known).ToArray();
            Ended=serious.Where(d=>!d.Active||p.KnowsDeath(d.Target)).OrderByDescending(d=>d.Closed).ToArray();
            EnemyCount=Pending.Select(d=>d.Target).Distinct().Count();
            Friends=p.Links.Keys.Where(id=>w.IsCloseFriend(p,id))
                .OrderByDescending(id=>Math.Min(p.Affinity(id),w.Get(id)!.Affinity(p.Id))).ThenBy(id=>id).ToArray();
            int Priority(int id){
                if(id==Partner||Parents.Contains(id)||Children.Contains(id)||id==p.Guardian||w.Get(id)?.Guardian==p.Id)return 0;
                if(id==p.Teacher||Pupils.Contains(id))return 1;
                return 2;
            }
            Heard=p.Heard?.OrderByDescending(x=>x.Value.Tick).ThenBy(x=>x.Key).Select(x=>x.Key).ToArray()??[];
            All=p.Links.Keys.Where(p.KnowsPerson).OrderBy(Priority).ThenByDescending(id=>p.Links[id].Like).ThenBy(id=>id).ToArray();
        }
        public int Count(BondTab tab)=>tab switch{
            BondTab.Enemies=>EnemyCount,BondTab.Friends=>Friends.Length,BondTab.Partner=>LivingPartner?1:0,
            BondTab.School=>Teacher.Length+Pupils.Length,BondTab.Kin=>Parents.Length+Siblings.Length+Children.Length,
            _=>All.Length
        };
    }

    void ShowBonds(BondTab tab=BondTab.All){
        part=2;index=0;bondTab=tab;Array.Clear(bondPages);
    }
    void TurnBondSection(int sign){
        if(pointer.Y<498||bondTab==BondTab.Partner)return;
        int slot=bondTab!=BondTab.Enemies&&pointer.Y>=bondTop[2]?2:pointer.Y>=bondTop[1]?1:0;
        bondPages[slot]=Math.Max(0,bondPages[slot]+sign);
    }
    void ProfileRelations(Actor p){
        if(bondList?.Owner!=p){
            bondList=new(p);
            ShowBonds();
        }
        var b=bondList;b.Read(world);
        const int x=DetailX,y=384;
        for(int i=0;i<bondTabs.Length;i++){
            var (tab,name,icon)=bondTabs[i];
            int left=x+i*87,n=b.Count(tab);
            bool on=bondTab==tab;
            // With no school records there is no list to inspect before choosing a pupil.
            bool choose=tab==BondTab.School&&n==0&&!p.Child;
            bool hot=Hit(left,y,82,64,()=>{
                if(choose)OpenTeaching(p);
                else ShowBonds(on?BondTab.All:tab);
            });
            Color accent=tab==BondTab.Enemies?red:tab==BondTab.Partner?ochre:jade;
            Color wash=on?celadon:hot?paperField:paperInset;
            SoftBox(left+2,y+1,78,62,wash,14);
            if(on){Line(left+19,y+62,44,accent);Rhombus(left+41,y+62,3,accent);}
            Emblem(icon,left+20,y+21,21,n>0||on||hot?accent:mute);
            T(left+35,y+28,name,18,hot||on?jade:ink,44,0,true);
            string count=choose?"择徒传法":n>0?n+" 人":tab==BondTab.Partner&&b.Partner>0?"已故":tab==BondTab.Partner&&p.Appointment!=null?"有约":
                tab==BondTab.Partner&&p.Beloved>0?"倾慕":tab==BondTab.Enemies&&b.Ended.Length>0?"已了结":"暂无";
            T(left+41,y+53,count,15,choose?jade:n>0?tab==BondTab.Enemies?red:jade:mute,78,1);
            if(hot&&!on)ProfileNote(name,tab switch{
                BondTab.Enemies=>"人数只计本人尚未了结的重怨，同一人只算一次。轻微纠葛和师门遗愿另见「恩怨与遗愿」。",
                BondTab.Friends=>$"双方好感都至少 {world.I("friendLike")} 点。师徒、同门、道侣、家人及有未了重怨或已经断交的人除外。",
                BondTab.Partner=>"查看意中人、再会之约与相逢往事。结缘后可查看共同住处、归期和子女。",
                BondTab.School=>choose?"尚无师承或弟子。点击可直接择徒，也可以只收徒，日后再传法。":
                    "人数包括师父与亲授弟子。同拜一位师父的同门另列。",
                _=>"父母、兄弟姐妹和子女，包含已故亲人。更早的祖辈可在「家谱与监护」中查询。"
            });
        }
        if(bondTab is BondTab.All or BondTab.Heard){
            bool hearsay=bondTab==BondTab.Heard;
            T(x,482,hearsay?$"听闻 {b.Heard.Length}":$"相识 {b.All.Length}",17,jade,82,0,true);
            if(b.Heard.Length>0||hearsay)
                Btn(x+152,458,62,33,hearsay?"‹ 相识":"听闻",()=>ShowBonds(hearsay?BondTab.All:BondTab.Heard),1,16);
        }
        else{
            bool back=Hit(x,457,76,35,()=>ShowBonds());
            T(x,481,"‹ 总览",17,back?ink:jade,76,0,true);
        }
        bool school=bondTab==BondTab.School&&p.Teacher>0&&world.SchoolRank(p.Teacher,p.Id)>0;
        Btn(x+76,458,73,33,school?"师门图":"查往事",()=>{
            OpenBondsLedger(p);
            if(school&&openedLife is {} sheet)ShowSchool(sheet);
        },1,16);
        Btn(DetailEnd-212,458,102,33,"家谱与监护",()=>ShowFamily(),3,16);
        Btn(DetailEnd-106,458,106,33,"恩怨与遗愿",()=>{part=5;index=0;},1,16);
        switch(bondTab){
            case BondTab.Enemies:
                if(b.Pending.Length+b.Ended.Length==0)BondEmpty("没有未了的深仇","失约和其他纠葛可在「恩怨与遗愿」里查看。");
                else{
                    bondTop[0]=501;bondTop[1]=545+68*Math.Min(2,b.Pending.Length);
                    FeudSection(p,b.Pending,0,"未了深仇");
                    FeudSection(p,b.Ended,1,"已了结的恩怨");
                }
                break;
            case BondTab.Partner:PartnerPanel(p,b.Partner);break;
            case BondTab.School:BondGroups(p,b.Teacher,b.Fellows(world),b.Pupils);break;
            case BondTab.Kin:BondGroups(p,b.Parents,b.Siblings,b.Children);break;
            default:{
                bool friends=bondTab==BondTab.Friends;
                if(bondTab==BondTab.Heard){
                    if(b.Heard.Length==0){BondEmpty("暂无传闻","当面交谈后，便会记入相识。");break;}
                    Pager(b.Heard.Length,6,DetailCenter,825);
                    for(int i=0;i<6&&index*6+i<b.Heard.Length;i++){
                        int id=b.Heard[index*6+i],left=x+i%2*220,top=504+i/2*106;
                        var h=p.Heard![id];
                        var kind=h.Kind switch{ReportKind.Warning=>"示警",ReportKind.Witness=>"指认",ReportKind.Raid=>"邀劫",_=>"师嘱"};
                        SoftBox(left,top,210,90,paperInset,14);
                        T(left+12,top+25,world.Who(id),18,ink,126,0,true);
                        T(left+196,top+25,kind,15,ochre,62,2);
                        T(left+12,top+51,"听"+world.Who(h.Source)+"说起",15,jade,190);
                        T(left+12,top+75,Lore.Date(h.Tick),15,mute,190);
                    }
                    break;
                }
                var ids=friends?b.Friends:b.All;
                if(ids.Length==0){
                    index=0;
                    if(friends)BondEmpty("尚无在世挚友",$"双方好感须达到 {world.I("friendLike")} 点，师门、道侣和家人除外。");
                    else BondEmpty("尚无相识","当面交谈后才算相识。");
                    break;
                }
                Pager(ids.Length,6,DetailCenter,825);
                for(int i=0;i<6&&index*6+i<ids.Length;i++){
                    int id=ids[index*6+i];
                    string role=friends?"挚友":ProfileBond(p,id);
                    BondTile(p,id,role,x+i%2*220,504+i/2*106,true);
                }
                break;
            }
        }
    }

    void BondEmpty(string title,string text){
        JadeDivider(DetailCenter-80,601,160);
        T(DetailCenter,653,title,23,ink,DetailWidth,1,true);
        T(DetailCenter,697,text,16,mute,DetailWidth,1);
    }
    bool BondHot(Actor p,int id,int x,int y,int width,int height){
        bool hot=ProfileHover(x,y,width,height);
        if(bondTab==BondTab.Friends||!world.Traceable(id))Hit(x,y,width,height,()=>OpenBondsLedger(p,id));
        else Hit(x,y,width,height,()=>Select(id));
        if(hot)ProfileKinNote(p,id);
        return hot;
    }
    void BondTile(Actor p,int id,string role,int x,int y,bool full){
        const int width=210;
        bool affinity=full&&bondTab==BondTab.Friends;
        int height=affinity?96:full?86:73;
        var q=world.Get(id);
        bool alive=q!=null;
        bool hot=BondHot(p,id,x,y,width,height);
        var tint=alive?jade:mute;
        Color baseColor=hot?celadon:paperInset;
        SoftBox(x,y,width,height,baseColor,14);
        string name=world.Who(id);
        Hit(x+width-104,y+34,104,height-34,()=>OpenBondsLedger(p,id));
        int middle=full&&!affinity?43:35;
        RelationFace(id,x+5,y+middle-29,48,58);
        int roleWidth=Math.Min(67,role.Length*15+2);
        T(x+56,y+middle-9,name,19,hot?jade:alive?ink:mute,140-roleWidth,0,true);
        T(x+width-8,y+middle-10,role,15,tint,roleWidth,2);
        var dispute=p.Ties?.Cases?.FirstOrDefault(d=>d.Target==id&&d.Active&&d.Known<=world.Tick);
        var memory=World.Owed(p,id);
        string? note=alive?dispute?.Title??memory?.Title:null;
        string state=(note??"往事")+"  ›";
        string realm=q==null?world.Traceable(id)&&world.Past.TryGetValue(id,out var d)?"已故 "+d.Age+" 岁":"已故":q.Child?"幼年":world.RealmName(q);
        int stateWidth=note==null?49:78;
        T(x+56,y+middle+19,realm,15,mute,141-stateWidth);
        T(x+width-8,y+middle+19,state,15,!alive?mute:dispute!=null?red:jade,stateWidth,2);
        if(!full)return;
        if(bondTab==BondTab.Friends&&q!=null){
            T(x+12,y+83,"本人好感",14,mute);
            T(x+71,y+83,p.Affinity(id).ToString(),16,ink,34,0,true);
            T(x+107,y+83,"对方",14,mute);
            T(x+140,y+83,q.Affinity(p.Id).ToString(),16,jade,39,0,true);
        }
        if(alive&&affinity)T(x+width-10,y+83,"›",18,hot?ink:jade,14,2);
    }
    int SectionPage(string title,int n,int slot,int y,int per=2,Actor? teacher=null){
        const int x=DetailX;
        int pages=Math.Max(1,(n+per-1)/per),page=bondPages[slot]=Math.Clamp(bondPages[slot],0,pages-1);
        int end=pages==1?DetailEnd:DetailEnd-144;
        string number=n>0?n+(bondTab==BondTab.Enemies?" 桩":" 人"):title=="父母"?"未记载":"暂无";
        T(x,y+24,title+"  ·  "+number,17,n>0?ink:mute,174,0,true);
        int start=x+178;
        if(teacher!=null){
            Btn(x+151,y+1,114,32,"择徒传法",()=>OpenTeaching(teacher),1,16);
            start=x+277;
        }
        Line(start,y+17,end-start,line);Rhombus(start,y+17,3.5f,jade);
        if(pages>1){
            T(DetailEnd-65,y+23,$"{page+1} / {pages}",15,mute,69,1);
            if(page>0)Btn(DetailEnd-133,y+2,32,28,"‹",()=>bondPages[slot]--,0,17);
            if(page+1<pages)Btn(DetailEnd-32,y+2,32,28,"›",()=>bondPages[slot]++,0,17);
        }
        return page*per;
    }
    void BondGroups(Actor p,int[] first,int[] middle,int[] last){
        bool kin=bondTab==BondTab.Kin;
        if(first.Length+middle.Length+last.Length==0){
            if(kin)BondEmpty("尚无亲族记录","监护人和祖辈可在「家谱与监护」中查阅。");
            else BondEmpty("尚无师承","拜师或收徒后，可在这里查看师门。");
            return;
        }
        // Empty sections keep just their headings. Use the spare rows for
        // siblings or children instead of sending a third child to page two.
        int a=first.Length>0?1:0,b=middle.Length>0?1:0,c=last.Length>0?1:0;
        while(a+b+c<3){
            int left=middle.Length-b*2,right=last.Length-c*2;
            if(left<=0&&right<=0)break;
            if(left>right)b++;else c++;
        }
        bondTop[0]=498;bondTop[1]=bondTop[0]+38+82*a;bondTop[2]=bondTop[1]+38+82*b;
        BondSection(p,0,kin?"父母":"师父",first,a);
        BondSection(p,1,kin?"兄弟姐妹":"同门",middle,b);
        BondSection(p,2,kin?"子女":"弟子",last,c);
    }
    void BondSection(Actor p,int slot,string title,int[] ids,int rows){
        int y=bondTop[slot],per=Math.Max(2,rows*2);
        int start=SectionPage(title,ids.Length,slot,y,per,bondTab==BondTab.School&&slot==2&&!p.Child?p:null);
        for(int i=0;i<per&&start+i<ids.Length;i++){
            int id=ids[start+i];
            string role=title switch{
                "父母"=>FamilyTitle(p,id)??title,
                "子女"=>world.ChildTitle(p,id),
                "兄弟姐妹"=>world.SiblingTitle(p,id),
                "同门" or "弟子"=>world.SchoolTitle(p,id),
                _=>title
            };
            BondTile(p,id,role,DetailX+i%2*220,y+36+82*(i/2),false);
        }
    }
    void FeudSection(Actor p,Dispute[] cases,int slot,string title){
        int y=bondTop[slot];
        int start=SectionPage(title,cases.Length,slot,y);
        if(cases.Length==0)return;
        for(int i=0;i<2&&start+i<cases.Length;i++){
            var d=cases[start+i];int top=y+36+i*68;
            bool hot=BondHot(p,d.Target,DetailX,top,DetailWidth,64);
            Fill(DetailX,top,DetailWidth,64,hot?celadon:new Color(ink,.04f));
            Fill(DetailX,top,3,64,slot==0?red:mute);
            RelationFace(d.Target,DetailX+8,top+4,46,56);
            T(DetailX+59,top+25,world.Who(d.Target),19,hot?jade:ink,155,0,true);
            T(DetailEnd-12,top+25,d.Title+"  ·  "+(d.Active&&slot==1?"已故":d.Status),16,slot==0?red:jade,198,2);
            string where=d.Cause==Offense.Blood?world.FeudDetail(p,d):world.Place(d.Site);
            T(DetailX+59,top+51,where,15,mute,200);
            T(DetailEnd-12,top+51,Date(slot==0||d.Closed==0?d.Known:d.Closed),15,mute,156,2);
        }
    }
    string LastMeeting(Actor p,int peer){
        var bond=p.Links.GetValueOrDefault(peer);
        if(bond is not {Meetings:>0})return bond?.ChildhoodMeetings>0?"儿时相识，成年后尚未重逢":"尚无相聚记录";
        return $"相聚 {bond.Meetings} 次   ·   上次在{Date(bond.LastMet)}";
    }
    string AppointmentLine(Rendezvous d)=>world.Tick<d.Due?
        (d.Postponed?"改约":"约定")+Date(d.Due)+"与"+world.Who(d.Peer)+"再会":
        "与"+world.Who(d.Peer)+"的约期已至，候至"+Date(d.Until);
    string Separation(Actor p,Actor q){
        var kin=p.Family!;
        if(!p.Moving&&!q.Moving&&p.Site==q.Site)return kin.StayUntil>world.Tick?
            "相聚中，打算住到"+Date(kin.StayUntil):"同在"+world.Place(p.Site);
        if(kin.LastTogether==0&&kin.Married>0)return "此刻分居两地";
        long m=(world.Tick-kin.LastTogether)/World.Month;
        string time=m<1?"不足一月":m<12?m+" 个月":m/12+" 年"+(m%12>0?" "+m%12+" 个月":"");
        return "已分别 "+time+(kin.ReturnBy==0?"":kin.ReturnBy>world.Tick?"   ·   约于"+Date(kin.ReturnBy)+"归家":"   ·   已过约定归期");
    }
    void PartnerPanel(Actor p,int mate){
        if(mate==0){
            if(world.Get(p.Beloved!=0?p.Beloved:p.Appointment?.Peer??0) is {} loved&&loved.Family?.Mate is not >0){
                var bond=p.Links.GetValueOrDefault(loved.Id);
                T(DetailCenter,551,p.Beloved>0?"心有所属  ·  尚未结缘":"相约再会",18,ink,DetailWidth,1,true);
                BondTile(p,loved.Id,p.Beloved>0?"意中人":"有约",DetailCenter-105,570,true);
                T(DetailCenter,686,$"好感 {bond?.Like??0}    ·    信任 {bond?.Trust??0}",16,ink,DetailWidth,1);
                T(DetailCenter,714,LastMeeting(p,loved.Id),16,mute,DetailWidth,1);
                JadeDivider(DetailCenter-114,741,228);
                if(p.Appointment is {} d){
                    T(DetailCenter,781,AppointmentLine(d),17,ink,DetailWidth,1,true);
                    T(DetailCenter,810,"相约于  "+world.Place(d.Site),16,ink,DetailWidth,1);
                }else{
                    string state=loved.Site==p.Site&&!loved.Moving&&!p.Moving?"此刻同在"+world.Place(p.Site):
                        world.CanMessage(p,loved.Site)?"虽隔两地，仍可传讯相邀":"相隔太远，传讯不及";
                    T(DetailCenter,785,state,17,ink,DetailWidth,1);
                }
            }else BondEmpty("尚无道侣",p.Child?"成年后方可结缘。":"游山、赶集、论道时，都有机会遇见意中人。");
            return;
        }
        int born=0,living=0;
        foreach(int id in p.Family!.Children)if(world.Families.TryGetValue(id,out var child)&&(child.Father==mate||child.Mother==mate)){
            born++;if(world.Get(id)!=null)living++;
        }
        bool alive=world.Get(mate)!=null;
        Emblem("道侣",DetailCenter,549,42,alive?new Color("f0b498"):mute);
        T(DetailCenter,596,Date(p.Family.Married)+"  ·  结缘",17,ink,DetailWidth,1,true);
        BondTile(p,mate,alive?"道侣":"已故道侣",DetailCenter-105,618,true);
        if(world.Get(mate) is {} companion){
            T(DetailCenter,730,p.Family.SharedSite>=0?"共同住处  ·  "+world.Place(p.Family.SharedSite):"尚待商议共同住处",16,ink,DetailWidth,1);
            T(DetailCenter,757,Separation(p,companion),16,jade,DetailWidth,1);
        }else T(DetailCenter,748,"道侣已逝，往事仍存",16,mute,DetailWidth,1);
        JadeDivider(DetailCenter-114,770,228);
        T(DetailCenter,798,$"共同子女  {born} 人   ·   在世  {living} 人",17,ink,DetailWidth,1,true);
        if(born>0)Btn(DetailCenter-68,815,136,37,"查看亲族",()=>ShowBonds(BondTab.Kin),1,17);
    }
}
