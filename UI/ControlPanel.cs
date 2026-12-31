using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void ChooseControl(Actor p,bool social=false){
        Open(Page.Possession);toastLife=0;
        sub=social&&!p.Child?1:0;
        visitId=world.Control is {TargetId:>0} c?c.TargetId:selected!=p.Id?selected:0;
        controlPeople=[];companions.Clear();choosingTerms=giftRecipient=0;
        if(sub!=0)FindControlPeople(p,"");
    }
    void FindControlPeople(Actor p,string value){
        filter=value;index=0;
        var key=value.Trim();
        controlPeople=world.People.Where(t=>t!=p&&(key==""||t.Name.Contains(key)||t.Id.ToString()==key))
            .OrderByDescending(t=>visitId==t.Id)
            .ThenByDescending(t=>p.Encounter!=null&&t.Encounter!=null)
            .ThenByDescending(t=>t.Site==p.Site)
            .ThenByDescending(t=>world.Area[t.Site]==world.Area[p.Site])
            .ThenBy(t=>world.Distance(p.Site,t.Site)).ThenBy(t=>t.Id).ToArray();
        if(controlPeople.All(t=>t.Id!=visitId))visitId=controlPeople.FirstOrDefault()?.Id??0;
    }
    void DrawControlPanel(){
        if(world.Get(world.PossessedId) is not {} p){Back();return;}
        Modal("附身  ·  "+p.Name,world.RealmName(p)+"　"+world.Place(p.Site)+"　·　"+world.ControlStatus(),115,50,1210,799);
        if(!p.Child){
            ArchiveTab(704,85,156,43,"修行与营生",()=>ChooseControl(p),sub==0||sub==4,18,"识海");
            ArchiveTab(870,85,156,43,"交往与交锋",()=>ChooseControl(p,true),sub==1,18,"挚友");
            ArchiveTab(1036,85,164,43,"同行与应援",()=>OpenCompany(p),sub==2,18,"亲族");
        }
        if(sub is 1 or 2 or 3){ControlVisitors(p);return;}
        ArchiveNight(150,184,286,622,true);
        if(PortraitFor(p,true,out _) is {} portrait){
            var size=portrait.GetSize();
            DrawTextureRectRegion(portrait,new(150,184,286,258),new(0,0,size.X,size.X*258/286));
        }else Emblem("识海",293,302,70,jade);
        Line(150,442,286,line);
        T(180,481,p.Name,25,jade,230,0,true);
        T(180,514,world.RealmName(p)+"  ·  "+Lore.Goals[p.Goal],17,mute,236);
        Emblem("灵石",193,549,23,jade);
        T(214,555,p.Stones.ToString("N0"),17,ink,90);
        T(408,555,"心情  "+p.Mood.ToString("0"),17,ink,105,2);
        Paragraph(180,593,"志向与心情暂时保留，收支、伤势与交情都会留下。",16,15,4,mute,7);
        CommandButton(181,720,224,43,"回到本人",()=>FocusControl(p),"回到地图并跟随本人。",false,18,"前往");
        void Row(int y,string title,string tip,params (string name,Action action)[] actions){
            string glyph=title switch{
                "修炼与调息" or "童年"=>"识海","行囊与功法"=>"储物","山野与宗门" or "游历"=>"山河",
                "行止"=>"飞行","寻访"=>"寻人","归家"=>"洞府","矿务"=>"灵石",_=>"宗门"
            };
            Emblem(glyph,490,y-7,26,jade);
            T(514,y,title,22,jade,262,0,true);
            T(1275,y,tip,15,mute,560,2);
            Line(475,y+17,801,line);
            int width=811/actions.Length;
            for(int k=0;k<actions.Length;k++)CommandButton(476+width*k,y+33,width-15,45,actions[k].name,actions[k].action,size:18);
        }
        (string,Action) WorkOrder(string name,Work action)=>(name,()=>OrderResult(world.ControlWork(action),"已下令 · "+name));
        (string,Action) Trade(string label,string action)=>(label,()=>OrderResult(world.ControlLivelihood(action),"已下令 · "+label));
        (string,Action) ViewAs(string label,Action show)=>(label,()=>{FocusControl(p);show();});
        if(p.Child){
            Row(243,"童年","跟随监护人，达到相应年龄才可启蒙和玩耍。",WorkOrder("歇息",Work.Rest),WorkOrder("吐纳",Work.Meditate),WorkOrder("玩耍",Work.Talk));
            T(476,411,"成年之后，可独自远行、谋生和结交同道。",19,mute,763);
            return;
        }
        CommandButton(181,660,224,45,sub==4?"返回修行与营生":"游历与事务",()=>sub=sub==4?0:4,"",true,18,"卷宗");
        if(sub==4){
            (string,Action) Daily(string name)=>(name,()=>{
                void Issue(){
                    string reason=world.ControlDaily(name);
                    if(reason=="")FocusControl(p);
                    OrderResult(reason,p.Encounter!=null?"遇到守矿修士，按 1 至 5 出招":p.Moving?world.ControlStatus():
                        name=="寻徒"?p.Why:"已安排 · "+name);
                }
                if(name=="离宗")Ask("离开当前宗门？将失去原有职分，腾出宗门住处。",Issue);
                else if(name=="夺矿")Ask("为本宗夺下此矿？可能与守矿修士交锋，得罪原矿主。",Issue);
                else if(name=="照料灵狼")Ask("照料灵狼一年？若有空位且满足结契条件，将消耗灵力补契。",Issue);
                else Issue();
            });
            Row(209,"游历","漫步会原路折返，云游自行择地。灵地依据本人见闻。",
                Daily("近郊漫步"),Daily("四方云游"),Daily("寻找灵地"),Daily(p.Hidden?"显露气息":"收敛气息"));
            Row(323,"寻访","寻徒须有功法可传。遗物、遗法抵达时再查验。",
                Daily("寻徒"),Daily("寻遗物"),Daily("寻遗法"),Daily("采药"),Daily("照料灵狼"));
            Row(437,"归家","选择要去的住处。道侣居所须双方已有共同住处。",
                Daily("回住处"),Daily("回洞府"),Daily("回山门"),Daily("道侣居所"));
            Row(551,"矿务","按已知消息寻找矿口。立旗、共采和夺矿须本人到场。",
                Daily("寻找矿口"),Trade("采矿","采矿"),Daily("立旗共采"),Daily("夺矿"));
            Row(665,"安居与门籍","迁居须先抵达新住处。宗主离宗前须传位。",
                Daily("迁居洞府"),Daily("迁居宗门"),Daily("离宗"));
            T(477,793,world.ControlBlock(),16,red,788);
            return;
        }
        Row(216,"修炼与调息","突破仍需满足修为、丹药与寿元条件。",WorkOrder("打坐",Work.Meditate),WorkOrder("歇息",Work.Rest),
            WorkOrder("静心",Work.Calm),WorkOrder("疗伤",Work.Heal),WorkOrder("闭关破境",Work.Retreat));
        Row(352,"行囊与功法","花费由本人承担。天赐请到「天道 → 赐予」。",
            ViewAs("储物袋",()=>OpenPouch()),ViewAs("换法",()=>Open(Page.School)),
            ViewAs("选择手艺",()=>OpenKit(KitPage.Workbench)),Trade("百工开工","百工"));
        var project=world.Funds.Find(f=>f.Founders.Contains(p.Id));
        Row(488,"山野与宗门","筑基可筹建，点募捐大棚查看专款或在场出资。",
            Trade("采矿","采矿"),Trade("交货","交货"),Trade("探遗","探遗"),("洞府",()=>OpenCaveOrders(p)),Trade("入宗","入宗"),project==null?Trade("筹建宗门","开宗"):ViewAs("筹资详情",()=>OpenFoundingDetail(project)));
        Row(625,"行止","WASD 或方向键移动，右键选目的地，空格起降。",
            ("停下",()=>OrderResult(world.ControlStop(),"已停下")),(FlightLabel(p),()=>FlightOrder(p)),("同行应援",()=>OpenCompany(p)),
            ViewAs("查看宗门",()=>OpenDynasty(world.MemberOf(p)?.Id??0)),ViewAs("查看生平",()=>part=1));
        string blocked=world.ControlBlock();
        T(477,772,blocked==""?"上排 1–5 出招，Q 选闪身方向，E 立即闪身。":blocked,16,blocked==""?jade:red,787);
    }
    void ControlVisitors(Actor p){
        Entry("control_people",filter,154,183,443,s=>FindControlPeople(p,s),18,17).PlaceholderText="搜索姓名或编号，优先显示身边的人";
        Pager(controlPeople.Length,8,375,772);
        int y=236;
        foreach(var t in controlPeople.Skip(index*8).Take(8)){
            bool picked=visitId==t.Id;
            bool hot=Hit(153,y,444,62,()=>{visitId=t.Id;choosingTerms=giftRecipient=0;});
            if(hot||picked)Fill(153,y,444,62,picked?celadon:new Color(jade,.07f));
            T(170,y+26,(sub==2&&companions.Contains(t)?"同行 · ":"")+t.Name,19,picked?jade:ink,218,0,true);
            T(579,y+25,t.Site==p.Site?"同地":world.Maps[world.Area[t.Site]].Name+"  ·  "+world.Distance(p.Site,t.Site)+" 里",15,mute,195,2);
            T(170,y+49,world.RealmName(t)+"  ·  "+(world.MemberOf(t)?.Name??"散修")+"  ·  "+CurrentDuty(t),15,mute,406);
            Line(153,y+62,444,line);y+=65;
        }
        if(world.Get(visitId) is not {} other){
            T(916,260,"没有相符的修士",21,mute,620,1);
            if(sub==2)CompanyActions(p,null);
            if(sub==3)CaveOrders(p,null);
            return;
        }
        ArchiveNight(630,183,656,157);
        DrawProfilePicture(PortraitFor(other,false,out _),643,188,110);
        T(776,237,other.Name,27,BarGold,291,0,true);
        T(776,279,world.Place(other.Site)+"　·　"+world.RealmName(other),17,BarWhite,285);
        T(776,314,"好感  "+p.Affinity(other.Id)+"　·　信任  "+(p.Links.GetValueOrDefault(other.Id)?.Trust??0),16,mute,285);
        Btn(1082,203,172,46,"前往此人",()=>{
            if(world.OnMap(other)<0){Notice("对方正在跨界");return;}
            string error=world.ControlMove(world.Area[other.Site],world.Cell(other.Site));
            if(error=="")FocusControl(p);
            OrderResult(error,"已动身，前往"+other.Name+"目前所在处");
        },4);
        Btn(1082,268,172,43,"查看此人",()=>Select(other.Id,true),5);
        if(sub==2){CompanyActions(p,other);return;}
        if(sub==3){CaveOrders(p,other);return;}
        void Social(int x,int cy,string label,Work w)=>Btn(x,cy,190,43,label,()=>OrderResult(world.ControlSocial(other,w),"已发出指令 · "+label),0,18);
        T(640,379,"交往",23,jade,225,0,true);
        T(1263,379,"当面交往须同地停步，对方可以拒绝。",16,mute,470,2);
        Line(640,392,623,line);
        Social(642,405,"论道",Work.Talk);Social(857,405,"亲手施救",Work.Aid);Social(1072,405,"结为道侣",Work.Court);
        Social(642,457,"拜师求教",Work.Learn);Social(857,457,"收徒授业",Work.Teach);Social(1072,457,"养育后代",Work.Raise);
        void Contact(string name)=>OrderResult(world.ControlContact(other,name),name+" · "+other.Name);
        Btn(642,510,146,43,"传讯拜访",()=>Contact("传讯拜访"),0,17);
        Btn(800,510,146,43,"告知见闻",()=>Contact("告知见闻"),0,17);
        Btn(958,510,146,43,"当面赠礼",()=>{OpenCompany(p,other);giftRecipient=other.Id;giftPage=0;},0,17);
        Btn(1116,510,146,43,"追问旧怨",()=>{
            if(world.ControlDispute(p,other) is not {} d){Notice("尚无可追问的旧怨，血仇另议");return;}
            Ask("当面向"+other.Name+"追问「"+d.Title+"」？追问无果可能断交。",()=>Contact("追问旧怨"));
        },0,17);
        T(640,605,"交锋",23,jade,225,0,true);
        T(1263,605,"自由攻击无需仇怨，可能结怨、负伤或身故。",16,mute,480,2);
        Line(640,623,623,line);
        Btn(642,641,146,47,"切磋",()=>Engage(p,other,DuelMotive.Spar),1);
        Btn(800,641,146,47,"争财",()=>Ask("向"+other.Name+"发起争财之战？双方可能受伤或身故。",()=>Engage(p,other,DuelMotive.Wealth)),2);
        Btn(958,641,146,47,"寻仇",()=>Ask("向"+other.Name+"发起寻仇之战？双方可能受伤或身故。",()=>Engage(p,other,DuelMotive.Blood)),2);
        Btn(1116,641,146,47,"选为目标",()=>{Open(Page.Game);MarkTarget(p,other);},2);
        if(p.Encounter!=null)Btn(641,724,621,48,"转向此敌",()=>{var result=world.PlayerTarget(p,other);if(result==""){world.Control!.TargetId=other.Id;world.Control.FreeCast=false;}OrderResult(result,"已选目标");},1);
        else Btn(641,724,621,48,"邀伴游山　·　召徒应约　·　传讯求援",()=>OpenCompany(p),1);
    }
    void Engage(Actor p,Actor other,DuelMotive motive){
        var err=world.PlayerChallenge(p,other,motive);
        if(err==""){world.Control!.TargetId=other.Id;world.Control.FreeCast=false;FocusControl(p);zoom=Math.Max(zoom,2.2f);}
        OrderResult(err,ControlCombatHint);
    }
}
