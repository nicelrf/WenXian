using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    static string StatNumber(double v)=>v>=1e16?v.ToString("0.#####E+0"):v.ToString("#,0.###");
    string FlightAmount(Actor p,Way way,bool maximum=false){
        int cap=world.FlightCapacity(p,way);
        double left=world.FlightLeft(p,way);
        if(p.Pilot is {} f&&p.Mode==way){cap=f.Capacity;left=f.Remaining;}
        if(cap==int.MaxValue)return "不限";
        string amount=left is >0 and <.1?"<0.1":left.ToString("0.#");
        return amount+(maximum?"/"+cap:"")+(way==Way.Escape?"里":"格");
    }
    string FlightSummary(Actor p){
        string escape=p.Rank>=2?"遁空 "+FlightAmount(p,Way.Escape,true):"尚不能遁空";
        string tools=p.Sword>0&&p.Boat>0?world.I("swordRange")==world.I("boatRange")?
            "剑舟共用 "+FlightAmount(p,Way.Sword,true):
            "剑 "+FlightAmount(p,Way.Sword)+"  舟 "+FlightAmount(p,Way.Boat):
            p.Sword>0?"青锋剑 "+FlightAmount(p,Way.Sword,true):p.Boat>0?"渡云舟 "+FlightAmount(p,Way.Boat,true):"无飞行工具";
        return escape+"  ·  "+tools;
    }
    string FlightHint(Actor p)=>$"在地面每年恢复 {world.FlightPerYear(p)} 格，飞行和悬停时不恢复。飞剑与飞舟共用消耗，遁术单独恢复，一里按一格算。";
    string CultivationGoal(Actor p)=>p.Rank==4?"化神已成，修为不再累积。":p.Xp>=world.Need(p)?p.Rank==3&&p.Roots!=31?"五行尚缺，未能冲击化神":"修为已满，下一境为"+Ranks[p.Rank+1]:
        $"{(world.StageTarget(p)==world.Need(p)?"距冲关":"距下一小境界")}还需 {world.StageTarget(p)-p.Xp:#,0.##} 点修为";
    void ProfileProgress(Actor p){
        const int x=DetailX,w=DetailWidth,end=DetailEnd,y=DetailY;
        var stats=world.FightingStats(p);
        bool peak=p.Rank==4;
        T(x,y+40,"修行",22,jade,-1,0,true);
        T(x+61,y+38,peak?World.PathName(p.Path):$"转化 ×{world.C("conversion"+p.Rank)}  ·  打坐 {world.Rate(p):#,0.#} 点 / 年",15,mute,w-204);
        Btn(end-132,y+13,132,36,"血仇与伤残",OpenFate,p.DisabledByWound?2:0,16);
        string goal=CultivationGoal(p);
        T(x,y+73,goal,17,ink,w);
        Line(x,y+89,w,line);
        // Keep the same three places for comparison across realms. Hovering
        // a large number gives the unabridged value used by the simulation.
        static string Brief(double value)=>value switch{
            >=1e16=>value.ToString("0.##E+0"),>=1e12=>(value/1e12).ToString("0.##")+"万亿",
            >=1e8=>(value/1e8).ToString("0.##")+"亿",>=1e5=>(value/1e4).ToString("0.##")+"万",
            _=>value.ToString("#,0.###")
        };
        void Stat(int n,string name,double value,string condition=""){
            int center=x+71+n*144;
            bool hot=ProfileHover(center-70,y+96,140,88);
            var tone=condition==""?ink:red;
            if(hot){
                Fill(center-70,y+96,140,88,celadon);
                ProfileNote(name,value.ToString("#,0.###"),condition);
            }
            if(n>0)Fill(center-72,y+103,1,65,line);
            T(center,y+117,name,16,mute,138,1);
            T(center,y+150,Brief(value),22,tone,138,1,true);
            if(condition!="")T(center,y+174,condition,15,red,138,1);
        }
        Stat(0,"血量上限",stats.Health,p.SevereWound?"重伤":p.Act==Work.Heal?"负伤":"");
        Stat(1,p.Path==Discipline.Body?"炼体伤害":"基础伤害",stats.Damage,p.DisabledByWound?$"伤残 −{world.I("disabilityLoss")}%":"");
        Stat(2,p.Path==Discipline.Body?"炼体防御":"基础防御",stats.Defense);
        void Gauge(int baseline,string label,double amount,double cap,Color tone,string state=""){
            T(x,baseline,label,16,mute);
            if(cap<=0){T(end,baseline,"穿戴聚灵装备或筑基后开启",16,mute,w-49,2);return;}
            string text=(state==""?"":state+"   ")+Brief(amount)+" / "+Brief(cap);
            int bw=Math.Clamp(w-(int)Measure(text,16)-68,64,179);
            Bar(x+49,baseline-9,bw,(float)(amount/cap),tone);
            T(end,baseline,text,16,tone,w-62-bw,2);
            if(ProfileHover(x,baseline-22,w,30))
                ProfileNote(label,$"当前 {amount:#,0.###}，上限 {cap:#,0.###}。",state);
        }
        Gauge(y+201,"体力",world.Stamina(p),stats.Stamina,p.Fatigue>=.8?red:jade,world.PaceLabel(p));
        Gauge(y+238,"灵力",p.Spirit,stats.Spirit,jade);
        Line(x,y+261,w,line);
        T(x,y+293,FlightSummary(p),16,ink,w);
        if(ProfileHover(x,y+266,w,34))ProfileNote("飞行余程",FlightHint(p));
        T(x,y+322,"传讯    "+world.ReachText(p.Rank),16,mute,w-158);
        if(p.Sword>0&&p.Boat>0)
            Btn(end-147,y+301,147,29,p.PreferBoat?"优先飞舟  ⇄":"优先飞剑  ⇄",()=>p.PreferBoat=!p.PreferBoat,0,15);
        Fill(x-6,y+340,w+12,148,celadon);
        var selectedPath=p.Rank==0?p.PlannedPath:p.Path;
        if(p.Rank==0){
            T(x+8,y+369,"筑基择道",20,jade,-1,0,true);
            T(end-8,y+368,"炼气期可更改，筑基时生效",15,mute,w-136,2);
            for(int i=0;i<4;i++){
                var choice=(Discipline)i;
                Btn(x+8+i*105,y+381,98,35,i==0?"修士自选":World.PathName(choice),()=>{
                    if(world.PlanPath(p,choice))Notice(choice==Discipline.None?"筑基时由修士自行择道":"已预选"+World.PathName(choice));
                },choice==selectedPath?1:0);
            }
            T(x+8,y+442,"炼气期不持兵器，靠法器和符箓迎敌。",16,ink,w-12);
        }else{
            T(x+8,y+376,World.PathName(p.Path),24,jade,-1,0,true);
            T(x+8,y+416,"仍可使用符箓。炼气法器威力不随境界提升。",16,ink,w-16);
        }
        string detail=selectedPath switch{
            Discipline.Spell=>"法修空手掐诀。灵力耗尽可用器符或退避。",
            Discipline.Spirit=>"灵修只持法杖，猎妖时指挥灵狼围攻，举杖增伤或疗伤。",
            Discipline.Body=>"体修淬炼肉身，可用刀枪剑戟、斧锤、弓和拳套。",
            _=>"修士将在筑基时自行选择法修、灵修或体修。"
        };
        T(x+8,y+472,detail,16,jade,w-16);
    }
}
