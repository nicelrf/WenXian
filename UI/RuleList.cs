using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    bool NamedRulePages=>!SearchingRules&&!review&&group is MoveGroup or "理财性格";
    void RuleList(List<Rule> visible,Rule? wrong,string error){
        int per=RulePageSize;
        bool search=SearchingRules&&!review;
        bool pinned=pinnedLaw!=null&&!review&&!search;
        if(!review&&!search){
            string restore=pinned?pinnedSkill!=null?"此招跟随通用":"本门恢复默认":
                group==LawGroup?"全部功法恢复默认":group==MoveGroup?"全部招式恢复默认":"本类恢复默认";
            Btn(358,677,160,37,restore,()=>{
                string scope=pinned?$"第{pinnedLaw!.Id+1}卷的{(pinnedSkill!=null?"这一招":"本门功法")}":$"「{group}」";
                Ask($"将{scope}的 {visible.Count} 项恢复默认？将先填入草稿，核对后生效。",()=>{
                    foreach(var r in visible)ResetValue(r);
                    ReviewRules();
                });
            });
            if(group==LawGroup&&!pinned){RuleBookDirectory();return;}
        }
        RulePager(visible,per);
        if(visible.Count==0){
            T(841,387,review?"尚无改动":"未找到相关规则",24,ink,684,1,true);
            T(841,431,review?"点「继续编辑」返回。":"试试「寿限」「飞行恢复」或「采矿收益」。",17,mute,684,1);
            return;
        }
        int top=NamedRulePages?231:per==7?195:204;
        int height=NamedRulePages?72:per==7?66:76;
        (Law Book,Skill? Move)? lastFocus=null;
        foreach(var r in visible.Skip(index*per).Take(per)){
            bool local=lawFields.TryGetValue(r.Id,out var binding);
            bool individual=local&&binding.IsSkill;
            bool canFocus=local&&!review&&(!pinned||individual&&pinnedSkill==null);
            if(canFocus){
                (Law,Skill?) target=(binding.Book,individual?SkillRules.Owners[binding.Key]:null);
                canFocus=target!=lastFocus;lastFocus=target;
            }
            string raw=DraftOf(r);
            bool valid=Valid(r,raw,out double v),issue=!valid||wrong==r,dirty=Changed(r);
            bool hot=new Rect2(354,top,973,height-1).HasPoint(pointer);
            if(dirty||hot)SoftBox(357,top+2,967,height-5,issue?new Color("f7ddd2"):hot?new Color(celadon,.68f):new Color("f4e9cc"),14);
            if(dirty)SoftBox(361,top+13,4,height-26,issue?red:new Color("ba8742"),2);
            string caption=(local&&(!pinned||review)?"《"+binding.Book.Name+"》":"")+RuleLabel(r);
            string context=!valid?$"范围 {r.Min} – {r.Max}，步长 {r.Step}":issue?error:RuleContext(r);
            if((search||review)&&!local&&!breakthroughLabels.ContainsKey(r.Id))context=topicByRule[r.Id].Title+"  ·  "+context;
            T(372,top+30,caption,20,issue?red:ink,review?480:canFocus?312:361,0,true);
            T(372,top+58,context,16,issue?red:mute,review?475:canFocus?309:370);
            if(canFocus)Btn(689,top+35,87,31,individual?"查看此招":"查看本门",
                ()=>FocusLawRules(binding.Book,individual?SkillRules.Owners[binding.Key]:null),0,15);
            double current=Current(r);
            string baseline=individual?"随通用 "+draft[binding.Key]+r.Unit:"默认 "+r.Value+r.Unit;
            if(review){
                T(924,top+45,current+r.Unit,18,mute,134,1);
                T(1021,top+45,"→",21,jade,40,1);
                T(1130,top+45,raw+r.Unit,20,valid?jade:red,156,1,true);
                Hit(354,top,886,height-1,()=>JumpTo(r));
                Btn(1250,top+18,71,38,"撤回",()=>DropChange(r),0,16);
            }else{
                double number=valid?v:current;
                RuleSlider(r,top,number);
                string note=dirty?"当前 "+current+r.Unit:baseline;
                T(877,top+59,note,15,dirty?jade:mute,187,1);
                Btn(998,top+18,36,38,"−",()=>SetValue(r,number-r.Step),0,19);
                Entry("v"+r.Id,raw,1042,top+18,119,s=>SetRaw(r,s),12,18);
                if(dirty)Fill(1042,top+56,119,2,issue?red:jade);
                Btn(1169,top+18,36,38,"+",()=>SetValue(r,number+r.Step),0,19);
                T(1212,top+44,r.Unit,15,mute,49);
                if(individual?draft.ContainsKey(r.Id):!valid||Math.Abs(v-r.Value)>.0000001)
                    Btn(1262,top+18,63,38,individual?"跟随":"还原",()=>ResetValue(r),0,15);
            }
            if(hot&&pointer.X<982)Hint(caption,RuleHelp(r)+"\n"+baseline+"  ·  当前 "+current+r.Unit);
            Line(357,top+height-1,966,line);top+=height;
        }
        if(pinned&&pinnedSkill is Skill move&&visible.Count<=4&&visible.All(r=>Valid(r,DraftOf(r),out _)))
            SkillDraftPreview(pinnedLaw!,move);
    }
    void RuleSlider(Rule r,int top,double value){
        const float x=796,w=160;
        float y=top+26;
        float t=(float)Math.Clamp((value-r.Min)/(r.Max-r.Min),0,1);
        Fill(x,y-2,w,4,line);Fill(x,y-2,w*t,4,jade);
        DrawCircle(new(x+t*w,y),8,jade,true,-1,true);
        DrawCircle(new(x+t*w,y),3,white,true,-1,true);
        Hit(x-9,y-15,w+18,30,()=>{
            foreach(var edit in fields)edit.ReleaseFocus();
            slide=at=>SetValue(r,r.Min+Math.Round(Math.Clamp((at-x)/w,0,1)*(r.Max-r.Min)/r.Step)*r.Step);
            slide(pointer.X);
        });
    }
    void RulePager(List<Rule> list,int per){
        int pages=Math.Max(1,(list.Count+per-1)/per);
        index=Math.Clamp(index,0,pages-1);
        if(!NamedRulePages||pages>11){Pager(list.Count,per,846,677);return;}
        int width=978/pages;
        for(int i=0;i<pages;i++){
            int page=i,x=356+i*width;
            var first=list[page*per];
            string title=group=="理财性格"?
                first.Label.Split(' ')[0]+" / "+list[Math.Min((page+1)*per,list.Count)-1].Label.Split(' ')[0]:
                SkillRules.Owners[first.Id] switch{
                    Skill.Ward=>"术法增益",Skill.PackBond=>"灵狼增益",Skill.Iron=>"体修增益",
                    var skill=>World.SkillName(skill)
                };
            Btn(x,184,width-6,36,title,()=>{index=page;ResetFields();},i==index?1:0,16);
            if(ProfileHover(x,184,width-6,36))Hint(title,string.Join("、",list.Skip(page*per).Take(per).Select(r=>r.Label)));
        }
    }
    void SkillDraftPreview(Law law,Skill move){
        double Proposed(string key){
            var row=ruleIndex["@"+law.Id+"."+key];
            Valid(row,DraftOf(row),out double x);return x;
        }
        SoftBox(357,532,964,102,new Color(celadon,.55f),14);
        T(378,569,"主修预览",18,jade,104,0,true);
        T(481,569,world.SkillText(law,move,Proposed),18,ink,812);
        string timing=SkillRules.For(move).All.Length==4?"出招时结算威力与耗灵，射程和冷却在蓄势时确定。":
            move==Skill.Ward?"下次护体时结算抵挡与耗灵。":"下次计算此效果时生效，同招只取最强一份。";
        T(378,607,$"{law.Category}  ·  按当前草稿计算，未计辅修和其他增益。{timing}",15,mute,927);
    }
}
