using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    int traitOrigin;
    int[] temperamentHistory=[];
    static readonly string[] qualities=["洞察","联想","记忆","感知","推演","决断","情义","共情"];
    void HeartAxesHint()=>Hint("人格八维  ·  处事习惯",
        "功法影响当下发挥，人格本身保持不变。点「感受与稳固」可看哪些事情更能触动此人。\n情义和共情的高低不代表善恶。分法时，还要看事先的约定和彼此的交情。");
    static string InbornName(Actor p)=>p.OriginTrait==""?"无":p.OriginTrait;
    void SeeTraits(){
        traitOrigin=index;
        Open(Page.Temperament);
    }
    void Temperament(){
        var p=world.Get(selected)!;
        Modal("人格与心性",p.Name+"     /     "+world.RealmName(p)+"   ·   "+p.Age(world.Tick)+" 岁     /     "+Location(p));
        Btn(445,103,125,39,sub==2?"返回心性":"感受与稳固",()=>{sub=sub==2?0:2;index=0;},sub==2?1:0);
        Btn(584,103,125,39,sub==1?"当前志向":"心性变迁",()=>{
            sub=sub==1?0:1;index=0;
            // Time is paused on this page. Keep offsets into 生平 for a direct jump to each event.
            if(sub==1)temperamentHistory=Enumerable.Range(0,p.History.Count).Reverse()
                .Where(i=>p.History[i].Type==Deed.Tempered).ToArray();
        },sub==1?1:0);
        Btn(723,103,97,39,"识海",SeeMind,3);
        const int x=256,r=1184,split=596;
        Panel(x,207,316,407,true);
        SealText(x+24,251,"人格八维",28,jade);
        T(x+289,249,Hearts[p.Type]+"   "+Types[p.Type],16,mute,153,2);
        for(int i=0;i<8;i++){
            int y=293+i*41,v=p.Values[i];
            T(x+24,y,qualities[i],17,ink);
            T(x+75,y,Dims[i],15,mute);
            Fill(x+109,y-10,136,6,line);
            Fill(x+109,y-10,136*v/100f,6,v>=70?jade:new Color("88b9a0"));
            T(x+289,y,v.ToString(),16,ink,41,2);
        }
        if(new Rect2(x,207,316,407).HasPoint(pointer))HeartAxesHint();
        if(sub==2){TemperamentResponse(p);return;}
        int count=p.NatureKeys.Length;
        int rowHeight=count switch{1=>84,2=>65,_=>55};
        int height=50+count*rowHeight+(count<3?37:0),baseY=207+height+49;
        Fill(split,207,r-split,height,celadon);
        Fill(split,207,4,height,jade);
        T(split+18,236,"心性",22,jade,-1,0,true);
        T(split+75,235,$"{count} / 3   ·   随经历改变",16,jade);
        T(r-16,235,$"偏好   人格 {100-world.NatureWeight}%   ·   心性 {world.NatureWeight}%",16,jade,300,2);
        for(int i=0;i<count;i++){
            int id=p.NatureKeys[i],top=249+i*rowHeight,y=top+(rowHeight-48)/2;
            var nature=World.Natures[id];
            string source=world.NatureSource(p,id);
            Line(split+17,top,r-split-34,new Color(jade,.18f));
            T(split+18,y+31,nature.Name,21,jade,72,0,true);
            T(split+98,y+17,source,15,mute,r-split-112);
            T(split+98,y+41,nature.Description,18,ink,r-split-112);
            if(ProfileHover(split,top,r-split,rowHeight))
                Hint("心性  ·  "+nature.Name,source+"\n"+nature.Description+"。"+
                    (sub==1?"":"\n点上方「心性变迁」可查前因后果。"));
        }
        if(count<3)T(split+18,207+height-16,"多项心性共同影响偏好，同向时加强，方向相反时相互抵消。",16,jade);
        T(split,baseY-18,"先天属性",21,jade,-1,0,true);
        Line(split,baseY-7,r-split,line);
        int topY=baseY+12;
        Fill(split,topY,112,51,paperInset);
        T(split+56,topY+33,InbornName(p),21,red,110,1,true);
        T(split+132,topY+33,p.OriginEffect,18,ink,r-split-144);
        if(ProfileHover(split,baseY,r-split,622-baseY))
            Hint("先天属性  ·  "+InbornName(p),p.Origin switch{
                Origin.Heaven=>$"天道投放入世，每境寿限增加 {p.ExtraLife} 年。\n增寿按入世时的数值计算，突破时不重复累加。",
                Origin.Visitor=>"从外界迁入，入世时已有一至三灵根。",
                _=>p.OriginEffect+"。"
            });
        Fill(x,634,r-x,152,paperInset);
        Fill(x,634,4,152,jade);
        if(sub==1){TemperamentEvents(p);return;}
        T(x+21,670,"当前志向",16,mute);T(x+114,671,p.Child?"尚未立志":Goals[p.Goal],21,jade,-1,0,true);
        T(x+226,670,p.Intent,16,ink,244);
        if(!p.Child&&ProfileHover(x+16,644,459,41))
            Hint("当前志向 · "+Goals[p.Goal],p.Intent+(p.GoalChangedAt>0?"。立于"+Date(p.GoalChangedAt)+"。":"。"));
        T(x+21,711,"眼下",16,mute);T(x+114,711,CurrentDuty(p),18,jade);
        Paragraph(x+114,742,p.Why,16,22,2,ink,5);
        Fill(x+484,650,1,117,new Color("bccbb4"));
        T(x+508,670,"牵挂",19,jade,-1,0,true);
        var concerns=world.Concerns(p).ToList();
        if(concerns.Count==0)T(x+508,714,"暂无未了之事",17,mute);
        else for(int i=0;i<Math.Min(4,concerns.Count);i++)
            T(x+508,697+25*i,"·  "+concerns[i],16,ink,402);
    }
    // Keep the old and new names together. If the cause is long, move the
    // number of experiences down to the second line along with the change.
    static string WrapHeartChange(string text,int columns){
        if(text.Length<=columns)return text;
        int split=text.LastIndexOf('，')+1;
        if(split>columns)split=text.LastIndexOf('（');
        return split>0&&split<=columns&&text.Length-split<=columns?text.Insert(split,"\n"):text;
    }
    void TemperamentEvents(Actor p){
        const int per=2;
        T(277,668,"心性变迁",21,jade,-1,0,true);
        if(temperamentHistory.Length==0){
            T(384,667,"尚无变化记录",16,mute);
            T(277,716,"入世时已有一至三种心性。重大经历或反复做出的选择，可能让心性转变。",17,ink);
            T(277,753,"每次转变都会记下年月和缘由，点击记录即可查看当时的生平。",17,ink);
            return;
        }
        T(384,667,$"共 {temperamentHistory.Length} 则   ·   新事在前，点击查看当时的生平",16,mute,483);
        if(temperamentHistory.Length>per)Pager(temperamentHistory.Length,per,1026,642);
        int top=681;
        foreach(int i in temperamentHistory.Skip(index*per).Take(per)){
            var e=p.History[i];
            bool hot=Hit(272,top,895,50,()=>{
                ShowLifeEvent(p,i);
            });
            if(hot){
                Fill(272,top,895,50,new Color(jade,.085f));
                if(e.Change?.Trace is {} t)
                    Hint("心性变迁  ·  "+Date(e.Tick),TraceLines(t)+
                        $"\n累计触动 {t.Total}，当时需 {t.Need}。\n点击查看生平。");
            }
            Line(277,top,887,line);
            T(277,top+28,Date(e.Tick),16,jade,172);
            Paragraph(455,top+(e.Text.Length>39?20:28),WrapHeartChange(e.Text,39),17,39,2,ink,5);
            T(1156,top+29,"›",22,jade,18,2);
            top+=50;
        }
    }

    static readonly (string Name,string Examples,string Axes)[] responses=[
        ("人情","救助、拒救、冰释前嫌","情义、共情、记忆"),
        ("信念","背约、诀别、放下旧仇","洞察、情义、推演"),
        ("见识","识破藏法、屡败后破境","推演、联想、洞察"),
        ("利害","分法、交矿款、置业","决断、推演、联想、记忆"),
        ("胜负","切磋、追击、强占修行地","感知、决断、共情")
    ];
    static string TraceLines(HeartTrace t){
        string LineFor(HeartMoment e){
            string when=$"{1+e.Tick/World.Year}年{1+e.Tick/World.Month%12}月";
            string label=$"{when}  {responses[(int)e.Field].Name} +{e.Gain}"+(e.Strength==2?"（重大）":"");
            return label+(label.Length+2+e.Cause.Length>23?"\n":"  ")+e.Cause;
        }
        int prior=t.Total-t.Moments.Sum(x=>x.Gain);
        return (prior>0?$"此前已积累 {prior} 点触动。\n":"")+string.Join("\n",t.Moments.Select(LineFor));
    }
    void TemperamentResponse(Actor p){
        int steady=world.Steadiness(p),need=world.HeartBase(p);
        bool full=p.NatureKeys.Length==3;
        Fill(596,207,588,90,celadon);
        Fill(596,207,4,90,jade);
        T(615,241,"心性稳固",22,jade,-1,0,true);
        T(731,241,steady.ToString(),22,jade);
        T(1166,240,"现有心性    "+p.Temper.Name,17,jade,356,2);
        T(615,276,$"转变需 {need} 点触动。三项已满又无冲突时，需 {need*2} 点。",17,ink);
        if(ProfileHover(596,207,588,90))Hint("心性稳固  ·  越高越难变",
            $"记忆、洞察、推演、决断越强，越容易坚持原有看法。联想和感知越强，越容易接受变化。\n门槛按稳固两倍的 {world.I("heartThreshold")}% 向上取整，最低 141 点。");
        T(615,330,"感受",17,mute);T(692,330,"常见经历",17,mute);
        T(998,330,"每次触动",17,mute);T(1164,330,"通常需",17,mute,88,2);
        for(int i=0;i<responses.Length;i++){
            int y=343+i*46;
            var row=responses[i];int gain=world.Feeling(p,(Experience)i);
            Line(611,y,552,line);
            T(615,y+30,row.Name,19,jade,-1,0,true);
            T(692,y+30,row.Examples,17,ink,248);
            Bar(941,y+19,73,gain/140f,gain>=100?jade:mute);
            T(1064,y+30,gain.ToString(),18,jade,48,2);
            T(1163,y+30,$"{(need+gain-1)/gain} 次",17,ink,78,2);
            if(ProfileHover(596,y,588,46))Hint("感受  ·  "+row.Name,
                $"受{row.Axes}影响。普通经历增加 {gain} 点触动，重大经历增加 {gain*2} 点。\n次数按同一方向从零积累估算。满三项又无冲突时需 {(need*2+gain-1)/gain} 次普通经历。");
        }
        Line(611,573,552,line);
        T(615,602,"按普通经历从零估算，重大经历触动翻倍。悬停查看八维影响。",16,mute,554);
        Fill(256,634,928,152,paperInset);Fill(256,634,4,152,jade);
        var pending=world.PendingHearts(p).OrderByDescending(m=>m.LastAt).ToArray();
        T(277,668,"尚未转变",21,jade,-1,0,true);
        T(397,667,$"普通 {world.I("heartYears")} 年，重大 {world.I("heartMajorYears")} 年。逐件计时，反向经历中断。",16,mute,470);
        if(pending.Length==0){
            T(277,714,"目前没有正在积累的经历。已经形成的心性不会随时间自行消退。",17,ink);
            T(277,752,"点「心性变迁」，悬停在过往记录上可查看当时的触动和转变门槛。",17,ink);
            return;
        }
        if(pending.Length>2)Pager(pending.Length,2,1026,642);
        int top=681;
        foreach(var m in pending.Skip(index*2).Take(2)){
            int threshold=world.HeartNeed(p,m.Kind);
            string title=World.Natures[m.Kind].Name;
            string cause=m.Trace?.Moments[^1].Cause??m.FirstCause;
            Line(277,top,887,line);
            T(277,top+31,"趋向"+title,18,jade,-1,0,true);
            Bar(374,top+21,94,(float)m.Total/threshold,jade);
            T(483,top+31,$"{m.Total} / {threshold}",17,jade);
            T(604,top+31,$"{m.Events} 次",16,mute);
            T(673,top+31,Date(m.LastAt),16,mute,155);
            T(830,top+31,cause,17,ink,334);
            if(ProfileHover(272,top,895,50))Hint("趋向"+title+"  ·  尚未改变",
                (m.Trace is {} t?TraceLines(t)+"\n最早到期于"+Date(t.Moments.Min(world.HeartExpiry)):$"{Date(m.Since)}起，{m.FirstCause}。")+"\n"+
                (m.Total>=threshold?"下次相关经历时再判断。":$"还差 {threshold-m.Total} 点触动。")+
                (full&&threshold>need?"三项已满且无冲突，所需触动翻倍。":""));
            top+=50;
        }
    }
}
