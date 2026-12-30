using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    string schoolSearch="";
    void SchoolPage(Actor p){
        bool wolves=sub==1,books=sub==2,study=sub==3;
        Modal(p.Name+"  ·  "+(wolves?"随行灵狼":books?"秘籍":study?"功法研习":"所学功法"),
            study?"面授、小憩和打坐时累计研习，每次一门。换卷或中断保留进度，学满后才能运转和传授。":
            books?"天阶秘籍由天道宝阁赐卷，符合条件后自动研习。体修可选一门主修，附身交战按 X 切换神通。":
            wolves?"灵狼平时隐去，交战时现身。停运唤狼功法时，已结契的灵狼休战，重新运转后仍可出战。":
            $"已学 {p.Arts.Count} 门，藏卷仍可传授。主修全效，辅修各取 {world.I("sub")}%。藏卷不产生增益或心魔压力。",
            146,52,1148,796);
        Btn(184,182,124,39,"全部所学",()=>Open(Page.School),sub==0?1:0);
        if(p.Path==Discipline.Spirit)Btn(408,182,85,39,"灵狼",()=>{Open(Page.School);sub=1;},wolves?1:0);
        Btn(318,182,82,39,"秘籍",()=>{Open(Page.School);sub=2;},books?1:0);
        if(wolves){WolfPage(p);return;}
        if(books){SecretPage(p);return;}
        Btn(503,182,112,39,"研习中 "+(p.Studies?.Count??0),()=>{Open(Page.School);sub=3;},study?1:0);
        if(study){StudyPage(p);return;}
        Entry("artSearch",filter,625,182,240,v=>{filter=v;index=0;},24).PlaceholderText="功法名、品级、流派或招式";
        T(1080,209,p.ManualArts?"已锁定搭配":"优先本门高品功法",16,mute,218,2);
        Btn(1096,182,157,39,p.ManualArts?"恢复自动搭配":"锁定当前搭配",()=>{
            if(p.ManualArts)world.AutoArts(p);else p.ManualArts=true;
        },p.ManualArts?0:1);
        var ids=string.IsNullOrWhiteSpace(filter)?p.Arts:p.Arts.Where(id=>{
            var f=world.Laws[id];return (f.Name+f.Category+f.SkillNames).Contains(filter.Trim());
        }).ToList();
        Pager(ids.Count,6,720,778);
        if(ids.Count==0)T(720,483,p.Arts.Count==0?"尚未习得功法。筑基择道时可习得初悟功法。":"没有相符的功法。",19,mute,800,1);
        for(int i=0;i<6&&index*6+i<ids.Count;i++){
            int y=246+i*84,id=ids[index*6+i],at=p.Arts.IndexOf(id,0,p.Slots);
            var f=world.Laws[id];bool paused=p.Suspended?.Contains(id)==true;
            if(at>=0)at+=p.LawOffset;
            bool hot=Hit(181,y,682,80,()=>SeeLaw(f,p.Id));
            if(at>=0||hot)Fill(181,y,1077,80,hot?new Color("ece2ca"):celadon);
            var tone=paused?red:at<0?mute:at==0?new Color("954026"):jade;
            Fill(181,y+2,4,76,tone);
            Fill(197,y+13,51,27,tone);
            T(222,y+33,at<0?"藏卷":paused?"停运":at==0?"主修":"辅"+CN(at),16,white,47,1,true);
            ItemIcon(f.Name,272,y+26,38,true);
            T(296,y+34,f.Name,20,ink,233,0,true);
            string detail=f.HasFixedGain||f.PrivateTeaching?f.Category:f.Category+"  ·  "+Ranks[f.Need]+"  ·  "+f.BenefitText;
            T(197,y+63,detail,15,mute,328);
            if(hot)Hint(f.Name,(at<0?"藏卷不产生增益。":paused?"功法已停运。":at==0?"主修按全效计算。":$"辅修取 {world.I("sub")}%。")+"\n"+f.Summary()+"。点击查看传承详情。");
            T(535,y+33,f.HasFixedGain?f.BenefitText:f.SkillNames,17,ink,328);
            T(535,y+62,f.PrivateTeaching?"师徒私授":paused?"已停运":!f.Active(p)&&at>=0?"待生效，需"+f.Requirement:"运转条件  ·  "+f.Requirement,15,mute,331);
            for(int j=0;j<p.Slots+p.LawOffset;j++){
                int slot=j;string label=j==0?"主修":j==1?"辅一":"辅二";
                Btn(880+89*j,y+22,80,36,at==j&&paused?"恢复":label,()=>{
                    if(world.EquipArt(p,id,slot))Notice("已设为"+label+"，自动搭配已锁定");
                },at==j&&!paused?1:0);
            }
            Btn(1154,y+22,91,36,"详情",()=>SeeLaw(f,p.Id));
            Line(181,y+81,1077,line);
        }
        T(193,801,p.LawOffset>0?"主修《"+World.BookOf(p.MainSecret).Name+"》 · 点主修可换回普通功法":"点击主修、辅一或辅二可调换位置。",15,mute,365);
        T(1246,801,"共 "+ids.Count+" 门",16,mute,214,2);
    }
    void ArtSkills(Law f){
        T(214,381,$"{f.Category}  ·  共 {f.Skills.Length} 式     "+(f.Basic?"法修、灵修可学":f.School==Discipline.None?"各流派通用":"仅限"+World.PathName(f.School)),18,jade);
        for(int i=0;i<f.Skills.Length;i++){
            int y=404+i*82;Skill s=f.Skills[i];
            Fill(214,y,1008,74,i==0?celadon:new Color("f6efdb"));
            T(238,y+45,CN(i+1),17,mute);
            T(295,y+47,World.SkillName(s),22,jade,170,0,true);
            T(458,y+45,world.SkillText(f,s),17,ink,740);
        }
        if(f.School!=Discipline.None&&world.Get(selected) is {} p&&p.Arts.Contains(f.Id)){
            string title=World.SkillName(f.Skills[0]);
            string current=!f.Active(p)?$"{p.Name}当前未运转本门。":
                world.SchoolStrike(p,false,title) is {Source:>=0} hit?
                    $"{p.Name}当前施展{title}，采用第{hit.Source+1}卷《{world.Laws[hit.Source].Name}》  ·  折算威力 {hit.Power:0.##}  ·  耗灵 {hit.Mana:0.###}":
                    $"{p.Name}当前无法施展{title}，请核对灵力、主辅修与出战条件。";
            T(214,752,current,17,jade,988);
        }
        T(214,777,"按主修列出基础效果。实战还会折算辅修与增益，同招取灵力足够的最强一式，威力相同优先省灵。",16,mute,988);
    }
    void WolfPage(Actor p){
        var pack=p.Wolves!;int cap=world.PackLimit(p);
        T(513,209,$"随行 {pack.Count} 只    ·    出战上限 {cap} 只    ·    阵亡 {p.WolfSerial-pack.Count} 只",18,jade,542);
        T(1250,209,$"当前灵力 {p.Spirit:0.#}",17,ink,199,2);
        T(190,264,$"随行每 {world.I("wolfYears")} 年升一级，最高十级。遇袭由首狼护主，每月恢复 5% 气血。",17,mute,1013);
        Pager(pack.Count,5,720,784);
        for(int i=0;i<5&&index*5+i<pack.Count;i++){
            int at=index*5+i,y=293+i*83;var wolf=pack[at];
            double full=world.WolfHealth(p,wolf);
            Fill(184,y,1068,74,at==0?celadon:new Color("f6efdb"));
            T(204,y+46,wolf.Name(p.Id),23,ink,93,0,true);
            T(305,y+44,$"第 {wolf.Number} 契",16,mute,126);
            T(449,y+44,$"{wolf.Level} 级",20,jade);
            T(568,y+43,$"随行 {(world.Tick-wolf.Born)/World.Month} 月",17,mute,190);
            T(776,y+32,$"气血  {StatNumber(full*wolf.Health)} / {StatNumber(full)}",16,ink,318);
            Bar(776,y+48,297,(float)wolf.Health,jade);
            T(1222,y+43,at>=cap?"随行休战":at==0?"领群护主":"随群出战",17,at>=cap?mute:jade,124,2);
        }
        if(pack.Count==0)T(720,484,"狼群已尽，静候重结灵契。",20,mute,515,1);
        int months=(int)Math.Max(0,(p.NextWolf-world.Tick+World.Month-1)/World.Month);
        string next=cap==0?"需运转唤狼功法":pack.Count>=cap?"狼群已满":p.Devil?"待神志复明":months>0?$"还需 {months} 个月":p.Spirit<world.I("wolfCost")?"等待恢复灵力":"下月可结契";
        T(192,720,$"{(World.HasStaff(p)?"已持法杖":"持法杖后")} · 猎妖时灵狼自行扑咬，举杖耗 {world.I("staffCost")} 灵力，增伤 {world.I("staffBoost")}% 或为最虚弱的灵狼恢复 {world.I("staffHeal")}% 气血。",17,mute,1033);
        T(192,752,$"每隔 {world.I("wolfMonths")} 个月可消耗 {world.I("wolfCost")} 灵力召来一只新狼。{next}。",17,jade,1033);
    }
}
