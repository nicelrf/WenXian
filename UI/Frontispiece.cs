using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main
{
    CanvasTexture? menuArt;
    static int HomeX(int i,bool active)=>720+(2*i-(active?5:4))*103;
    void Home(){
        hits.Clear();
        SealText(712,252,"问仙",180,ink,410,1);
        SoftBox(899,206,31,54,red,7);
        SealText(914,228,"山",20,white,28,1);
        SealText(914,250,"海",20,white,28,1);
        int i=0;
        void MenuLink(int icon,string text,Action action,string detail=""){
            bool first=i==0;
            int x=HomeX(i++,live);
            bool hot=Hit(x-87,672,174,154,action);
            int cy=721-(hot?4:0);
            var color=hot||first?jade:ink;
            var sheet=menuArt??=LoadItemSheet("Frontispiece.png");
            float d=sheet.GetWidth()/3f;
            float side=icon switch{0=>114,2=>94,3=>98,4=>96,_=>103};
            if(hot)side+=5*InkSpread(x,672);
            DrawTextureRectRegion(sheet,new(x-side/2,cy-side/2,side,side),new(icon%3*d,icon/3*d,d,d));
            T(x,cy+81,text,26,color,164,1,true);
            if(hot){
                float span=76*InkSpread(x,672);
                Line(x-span/2,cy+96,span,jade);
            }
            if(detail!="")T(x,855,detail,16,mute,184,1);
        }
        MenuLink(live?5:0,live?"返回世界":"创 世",()=>{if(live)Open(Page.Game);else BeginCreation();},live?$"太初 {1+world.Tick/World.Year} 年":"");
        if(live)MenuLink(0,"另创世界",BeginCreation);
        MenuLink(1,live?"存档与读取":"读取存档",()=>Open(Page.Saves));
        bool customStart=setupUnlimitedPopulation||setupConfig.Any(kv=>rules.Default[kv.Key]!=kv.Value);
        MenuLink(2,"游戏设置",()=>Open(Page.Settings),customStart?"自定义开局":"");
        MenuLink(3,"操作指南",()=>Open(Page.Help));
        MenuLink(4,"退出游戏",()=>Ask(live?"保存当前世界至「退出存档」并退出游戏？":"确定退出游戏？",()=>{
            if(live)RequestSave("exit",quitAfterSave:true);
            else GetTree().Quit();
        }));
    }

    int helpSection;
    static readonly (string title,string icon,(string key,string name,string desc)[] rows)[] guide=[
        ("观世入门","山河",[
            ("P","投放修士","在草地、林地或山谷点击或拖动。选「定制一人」可指定人格、八维和 1 至 3 种相容的心性。投放的修士都有「天道诞生」。"),
            ("空格","时日流转","旁观时暂停或继续。数字 1 至 5 调速，也可在游戏设置提高上限，随后从地图顶栏选 10 倍或 20 倍速。打开名录等面板时暂停。"),
            ("WASD","观察地图","未附身时可用 WASD 移动镜头。拖动地图平移，滚轮缩放，Home 回全景。双击修士或建筑查看，F2 展开地图工具。"),
            ("M · Tab","诸界同游","打开八方舆图，或依次切换地图。结丹后可沿正东、正南、正西、正北遁空跨界，斜向须中转。"),
            ("B","地形画笔","按 Ctrl+Z 撤销，右键结束。淹没建筑会损毁，落水可能溺亡。"),
            ("F3","设置与存档","画面和音乐自动保存。世界规则在「开发者设置」中。点顶栏三横线存读档或返回主菜单。F5 快存，F9 读取快存。")]),
        ("修士行藏","名录",[
            ("Ctrl+F","寻访修士","可搜「人格 INTJ」「心性 善良」或「先天属性 他乡客」。点近况的人格或心性，在「感受与稳固」看经历积累，在「心性变迁」查年月、缘由与生平。"),
            ("N","识海与心声","点心念看缘由或干预，悬停算式看分项。偏好默认由人格（MBTI 与八维）占六成，心性合计占四成。回看决断可查当时的心性。再按 N 返回。"),
            ("C","收藏与传记","初入元婴时自动收藏。在世时可查生平，身故时仍在收藏中的修士会留下传记。可搜曾用名。在「生平」查阅篇章，在「关系」查往事、切换双方所记。"),
            ("K","山河图志","双击地名或把鼠标移到一处山水按 K，查看地貌、改名和沿革。F2 可开关地名，山川志仍可查在地人数。"),
            ("Shift + 左键","指引行路","选中空闲修士，在本界指定可通行的陆地，抵达后自行折返。受阻时可能需要飞行。"),
            ("天道","赐物与传法","在「赐予」点选灵石或宝物，再确认数量。筑基丹不可天赐。点开储物袋里的秘籍可「瞬间学习」。在「关系 → 师徒」择徒传法，在「功法」页点「参悟新功法」。")]),
        ("宗门与百工","宗门",[
            ("山野见闻","察看山川","查看本界洞府、矿脉和领地。点「山野物产」查看玄铁、兽皮、纸墨和符笔的来源。在「山野妖兽」悬停可查踪迹与猎获。"),
            ("F8","宗门风云","在「外交」查往来或派使送礼。若是为求和而送礼，收下可解一桩旧怨。点「附庸与纳贡」查契约、纳贡与求援。"),
            ("世界编年","追溯旧事","按人物、宗门或功法回看历史。战事只留下宣战与战果。"),
            ("F7","查看装备","点「随身」→「整备」查耐久、强化或维修，卸下后可回收。炼气用法器和符箓。筑基后体修可持八类兵器，灵修用法杖，法修空手掐诀。"),
            ("F4","交易行","地图下方点「交易行」浏览各界挂单，选修士可买入或管理寄售。点「储物袋」研读、抄录、炼化、佩戴法器和补灵。悬停看自留、愿售和留赠的理由。炼器制符在「百工」。"),
            ("T","天道宝阁","点图标选货，确认后赐予或花修士的灵石代购。在「管理货架」中改价、改余量、上下架或按品类停售。关闭宝阁后仍可天赐，也可在交易行买卖寄售物品。")]),
        ("天道与附身","识海",[
            ("I","自定义信息","选中修士，按 I 或打开「天道 → 自定义信息」。可编辑修为与寿元、人格与志向、心性和人际关系。改境界在「修为与寿元」选择境界后应用并确认，附身时也可编辑本人。"),
            ("F","附身与退出","点选修士后按 F 附身或退出。按 0 暂停或继续，按 F10 开关人物详情。"),
            ("WASD · 右键","行走与飞行","WASD 或方向键走位。右键点地赶路，按住改向，退格键停步。空格起降，选飞行方式时按列表数字。飞行中右键选落点，M 查方位，L 回本人。"),
            ("H · J · O","行事与交往","H 安排行动。单击修士选定目标，J 交往，O 论道。对方应邀才会停步，随后你会走近对方。"),
            ("1–5","主动出招","按键盘上排 1–5 或点招式图标施放。招式按鼠标方向或落点施放。实战可能伤及旁人，打空也有消耗。按 X 换招。"),
            ("Q · E","临阵走位","战中右键点敌人连击，点地或用 WASD 走位，退格键停步。Q 后点方向或按 E 朝鼠标闪身，Z 撤离。")]),
        ("临阵与斗法","战争",[
            ("V","追踪战事","查看正在进行和已经结束的战争。追踪前线后，拖动或缩放可解除跟随。"),
            ("F6","观战与止戈","查看交手者、招式和追逃。切磋与生死斗后果各异，留意气血与交战余时。"),
            ("右键","调度战场","双击选中交战者，再右键点敌人转火，点同门支援，点自己恢复自主。"),
            ("Q · E","指引闪身","按 Q 后点选方向，Esc 取消。按 E 朝鼠标闪身。暂停时也可下令。"),
            ("宗战","行军与回援","途中遭遇即交战，败者可求援。追逃与交锋结束后，攻方还须驻守据点。"),
            ("血仇","追查证言","从人物属性进入「血仇与伤残」，查看亲见或听闻的死讯。附身后可以按具体案件寻仇或放下。")]),
        ("入山与问药","山河",[
            ("创世","十万大山","每次创世自动生成十万大山，独占一方。山中只有妖兽常住，初代修士和他乡客都在人界入世。"),
            ("Y","择地入山","十万大山全境同名。按 Y 查看兽巢的险度和坐标。可走界门入山，结丹后也可遁空。"),
            ("左键 · E","斩妖与撤离","靠近兽巢可拾遗材。妖兽蓄势时右键移出红圈，或按 E 闪身。左键攻击，点「撤离还界」踏上归途。"),
            ("U","药庐与采药","须亲自走到灵植旁。十万大山外围有青露灵芝、赤霞灵果，溪谷有乌金灵砂，深山藏血参、灵髓和青木心。伴生珍材随灵植再生，带回人界可寄售。"),
            ("丹方","炼丹与用药","选方备足材料，开炉时扣料，守火直至成丹。药材、妖材和丹药也能带回人界交易或存入宗门库房。"),
            ("复原丹","伤残与调养","经脉、肺腑或腿筋受损后，静养能减轻影响。服复原丹可治旧患，新伤仍须休养。人界的续脉方也可炼出复原丹。")])
    ];
    void Help(){
        Modal("操作指南","点选左侧主题查看操作。游戏中按 F1 可随时查阅。",130,66,1180,768);
        Fill(157,201,222,598,paperInset);
        SealText(268,278,"山中须知",31,jade,202,1);
        for(int i=0;i<guide.Length;i++){
            int n=i,y=321+i*78;
            bool selected=i==helpSection;
            bool hot=Hit(157,y,222,70,()=>helpSection=n);
            if(selected||hot)SoftBox(163,y+3,210,64,selected?celadon:paperField,17);
            if(selected)SoftBox(164,y+17,3,36,jade,1);
            Emblem(guide[i].icon,198,y+35,29,selected?jade:mute);
            T(228,y+42,guide[i].title,20,selected?jade:ink,135,0,true);
        }
        T(268,307,"Esc   返回",16,mute,200,1);
        int row=0;
        foreach(var (key,name,desc) in guide[helpSection].rows){
            int y=204+row++*99;
            SoftBox(406,y+15,130,43,celadon,19);
            T(471,y+44,key,18,jade,124,1);
            T(561,y+28,name,21,ink,520,0,true);
            Paragraph(561,y+58,desc,17,40,2,mute,7);
            Line(407,y+92,865,line);
        }
    }
    void Confirm(){
        Panel(390,300,660,300);
        T(428,360,"确认操作",27,ink,-1,0,true);
        Line(426,383,586,line);
        Paragraph(430,423,dialogText,19,29,3,ink);
        T(428,544,"Esc   取消",16,mute);
        Btn(714,515,130,43,"取消",Back);
        Btn(860,515,145,43,"确认",()=>{var accept=decision;decision=null;view=previous;accept?.Invoke();},2,18);
    }
}
