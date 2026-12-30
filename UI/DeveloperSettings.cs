using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    const int SectionY=158,SectionHeight=49,ToolsY=622;
    static int TopicsPerPage(RuleSection section)=>section.Title=="修炼与境界"?11:10;
    bool BrowsingTopics=>!review&&!presetTools&&!SearchingRules&&group=="";
    int RulePageSize=>review||SearchingRules?SettingsPerPage:group==MoveGroup?4:
        group!=LawGroup&&ruleTopics[group].Items.Count==7?7:SettingsPerPage;

    void DeveloperSettings(){
        Panel(76,46,1288,808);
        var edits=Changes();
        var pending=new Dictionary<string,int>();
        foreach(var r in edits){
            var topic=topicByRule[r.Id];
            pending[topic.Title]=pending.GetValueOrDefault(topic.Title)+1;
        }
        RuleNavigation(pending);
        RuleHeading();
        string error="";Rule? wrong=null;
        if(edits.Count>0)try{_=CheckDraft();}catch(Exception e){
            error=e.Message;
            if(e.Data["rules"] is string[] keys)wrong=edits.FirstOrDefault(r=>keys.Contains(r.Id));
        }
        if(BrowsingTopics)TopicDirectory(pending);
        else if(presetTools&&!review&&!SearchingRules)PresetPanel();
        else RuleList(review?edits:VisibleRules(),wrong,error);
        DraftBar(edits,error,wrong);
    }
    void RuleNavigation(Dictionary<string,int> pending){
        Fill(84,54,244,792,paperInset);
        SealText(206,110,"开发者设置",34,jade,220,1);
        T(206,140,setup?"新建世界":"当前世界",16,mute,190,1);
        Line(103,154,206,new Color(jade,.36f));
        int y=SectionY;
        foreach(var section in ruleSections){
            int count=section.Topics.Sum(t=>pending.GetValueOrDefault(t.Title));
            NavigationItem(y,section.Title,section.Icon,!review&&!presetTools&&!SearchingRules&&section==currentSection,
                count,()=>BrowseSection(section));
            y+=SectionHeight;
        }
        Line(103,609,206,new Color(jade,.36f));
        NavigationItem(ToolsY,"预设与恢复","存档",presetTools&&!review&&!SearchingRules,0,OpenPresetTools);
        Btn(106,714,200,44,"返回游戏设置",()=>ShowSettingsTab(SettingsTab.General),4,17);
        string back=settingsOrigin switch{
            Page.Home=>"返回主菜单",Page.Sea=>"返回识海",Page.Cultivation=>"返回兼修",_=>"返回世界"
        };
        Btn(106,775,200,44,back,CloseSettings,5,17);
    }
    void NavigationItem(int y,string title,string icon,bool active,int count,Action action){
        bool hot=Hit(93,y,226,SectionHeight,action);
        if(active||hot){
            SoftBox(96,y+2,220,SectionHeight-4,new Color(jade,active?.17f:.075f),14);
            SoftBox(99,y+13,3,SectionHeight-26,active?jade:mute,2);
        }
        Emblem(icon,122,y+24,23,active?jade:mute);
        T(148,y+31,title,19,active?jade:ink,126,0,active);
        if(count>0)T(305,y+30,$"+{count}",16,jade,53,2);
        else if(active)Emblem("前往",296,y+24,16,jade);
    }
    void RuleHeading(){
        var size=sunrise.GetSize();
        DrawTextureRectRegion(sunrise,new(328,54,1027,118),new(0,size.Y*.33f,size.X,size.Y*.28f),new Color(1,1,1,.125f));
        bool search=SearchingRules;
        string title=review?"核对改动":search?"搜索结果":presetTools?"预设与恢复":group==""?currentSection.Title:
            pinnedSkill is Skill skill?World.SkillName(skill)+" · 本门":pinnedLaw!=null?"本门功法":group;
        int left=360;
        if(!review&&!search&&!presetTools&&group!=""){
            Btn(358,82,112,39,pinnedLaw!=null?"全部功法":"返回分类",()=>BackInRules(),0,16);
            left=491;
        }
        T(left,113,title,31,ink,810-left,0,true);
        if(review)Btn(1196,79,136,40,"继续编辑",ResumeRules);
        else{
            Emblem("寻人",870,101,24,jade);
            Entry("query",filter,896,81,search?342:429,SearchRules,40,17).PlaceholderText="搜索全部规则，如「元婴突破」「火球术」";
            if(search)Btn(1249,81,76,38,"清空",ClearRuleSearch);
        }
        string info=review?"只列出本次改动。点击名称返回编辑，也可逐项撤回。":
            search?$"共找到 {VisibleRules().Count:N0} 项   ·   "+SearchUsage(VisibleRules().Skip(index*SettingsPerPage).Take(SettingsPerPage)):
            presetTools?"通用预设、撤回和恢复默认值都在这里。":
            group==""?"选择要调整的内容，或直接搜索规则名称。":
            pinnedLaw!=null?$"《{pinnedLaw.Name}》第{pinnedLaw.Id+1}卷 · {pinnedLaw.Lineage[0].Name}所创 · 在世 {pinnedLaw.Holders} 人。只影响本门及后传。":
            group==LawGroup?"按卷号与创始人区分同名功法。点招式名单独调整，点「本门数值」查看整卷。":
            group==MoveGroup?setup?"仅影响之后新建世界的同名招式。":"同名招式共用，已有独立数值的功法保持不变。":
            $"{currentSection.Title}   /   {group}    ·    {ruleTopics[group].Items.Count} 项";
        T(361,151,info,16,mute,965);
        Line(354,173,974,line);Rhombus(354,173,3,red);
    }
    static Rect2 TopicRect(int slot,RuleSection section){
        int count=section.Topics.Count;
        if(section.Title=="修炼与境界"){
            if(slot>=6)return new(356+(slot-6)*197,558,183,114);
            return new(356+slot%2*493,190+slot/2*106,478,92);
        }
        int step=count<=6?142:count<=8?120:104;
        int start=count<=6?211:count<=8?197:188;
        return new(356+slot%2*493,start+slot/2*step,478,step-14);
    }
    void TopicDirectory(Dictionary<string,int> pending){
        var list=currentSection.Topics;
        int per=TopicsPerPage(currentSection);
        Pager(list.Count,per,849,686);
        bool ranks=currentSection.Title=="修炼与境界"&&index==0;
        if(ranks){
            T(358,533,"各境界",21,ink,-1,0,true);
            T(452,533,"按当前境界查看寿限、行路速度与冲关条件",16,mute);
        }
        int slot=0;
        foreach(var topic in list.Skip(index*per).Take(per)){
            var rect=TopicRect(slot++,currentSection);
            float x=rect.Position.X,y=rect.Position.Y,w=rect.Size.X,h=rect.Size.Y,cy=y+h/2;
            bool hot=Hit(x,y,w,h,()=>SetGroup(topic.Title));
            int changed=pending.GetValueOrDefault(topic.Title);
            SoftBox(x+3,y+2,w-6,h-4,hot?jade:line,14);
            SoftBox(x+4,y+3,w-8,h-6,hot?celadon:paperField,13);
            if(hot||changed>0)SoftBox(x+7,y+15,4,h-30,hot?jade:new Color("b17c37"),2);
            if(ranks&&slot>6){
                T(x+w/2,cy-5,topic.Title,25,hot?jade:ink,w-12,1,true);
                T(x+w/2,cy+26,changed>0?$"{changed} 项待应用":topic.Summary,16,changed>0?red:mute,w-10,1);
                continue;
            }
            Rhombus(x+22,cy-13,4,changed>0?red:line);
            T(x+39,cy-6,topic.Title,22,hot?jade:ink,312,0,true);
            T(x+39,cy+23,topic.Summary,16,mute,378);
            if(changed>0)T(x+w-54,cy-7,$"{changed} 项待应用",15,red,116,2);
            Emblem("前往",x+w-29,cy,20,hot?jade:new Color("809487"));
        }
    }
    void PresetPanel(){
        T(365,234,"通用预设",24,ink,-1,0,true);
        T(365,272,"保存或载入世界通用规则。单卷功法随世界存档保留。",17,mute,929);
        Entry("preset",presetName,365,300,398,s=>presetName=s,18,17).PlaceholderText="预设名称";
        Btn(783,298,147,42,"导入预设",Import);
        Btn(946,298,147,42,"导出预设",Export,1);
        Btn(1109,298,175,42,"打开预设目录",()=>{var dir=Path.Combine(saveRoot,"presets");Directory.CreateDirectory(dir);OS.ShellOpen(dir);});
        T(365,373,"导入后可核对每项改动。导出同名预设时会保留上一份备份。",16,mute,914);
        Line(360,411,959,line);
        T(365,466,"撤回上次修改",22,ink,-1,0,true);
        var prior=setup?previousSetup:previousConfig;
        T(365,504,prior==null?"暂无可以撤回的修改。":"将上一次应用前的数值填回草稿，确认后生效。",17,mute);
        if(prior!=null)Btn(1096,454,188,44,"撤回上次修改",()=>{
            if(Changes().Any(r=>prior.ContainsKey(r.Id)))Ask("有同一项目尚未应用的草稿，确认覆盖这些项目？",()=>UndoLast(prior));
            else UndoLast(prior);
        });
        Line(360,548,959,line);
        T(365,605,"恢复默认值",22,red,-1,0,true);
        T(365,643,setup?"恢复之后新建世界的全部规则。":"恢复本世全部规则及逐卷数值，取消本门独立值。",17,mute,684);
        Btn(1096,593,188,44,"全部恢复默认",()=>Ask(setup?"将新世界规则的默认值填入草稿？":
            "将本世全部规则和逐卷功法恢复默认，取消本门独立值？将先填入草稿。",()=>{
            foreach(var r in rows)ResetValue(r);
            ReviewRules();
        }),2,17);
    }
    void DraftBar(List<Rule> edits,string error,Rule? wrong){
        Line(354,731,974,line);
        if(edits.Count==0){
            Emblem("指南",379,785,23,jade);
            T(405,792,setup?"仅影响本次启动后新建的世界。普通游玩建议保留默认值。":
                "修改规则可能影响当前世界的平衡。建议先另存一卷。",17,mute,905);
            return;
        }
        T(362,773,$"{edits.Count} 项待应用",20,error==""?jade:red,-1,0,true);
        T(362,806,error!=""?error:setup?"仅影响之后新建的世界。":"确认应用后才会改变当前世界。",16,error==""?mute:red,616);
        Btn(1008,758,130,44,"放弃草稿",DiscardRuleChanges);
        Btn(1150,758,172,44,error!=""?"定位问题":review?"确认应用":"核对改动",()=>{
            if(error!=""){if(wrong!=null)JumpTo(wrong);Notice(error);return;}
            if(!review)ReviewRules();
            else if(!setup&&edits.Any(r=>r.Id is "life0" or "life1" or "life2" or "life3" or "life4"))
                Ask($"当前 {world.People.Count} 人已定寿限不变，仅新生、投放或晋入相应境界时按新值计算。确认应用？",Commit);
            else Commit();
        },1,18);
    }
}
