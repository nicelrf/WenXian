using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int LeanYears;
}

public sealed partial class World {
    // Only use this for experiences with several credible readings. Choose one direction
    // before scoring the event. Never roll a second time or inspect world-wide prevalence.
    const int Ni=0,Ne=1,Si=2,Se=3,Ti=4,Te=5,Fi=6,Fe=7;
    static string Reading(Actor p,params ReadOnlySpan<(int first,int second,string name)> options){
        int highest=-1;string answer="";
        foreach(var (first,second,name) in options){
            int score=p.Values[first]+p.Values[second];
            if(score>highest){answer=name;highest=score;}
        }
        return answer;
    }
    void NewHousehold(Actor p,Actor mate,bool proposed){
        var past=PastOf(p);var tie=past.With(mate.Id);
        // A declaration alone is ordinary. Shared history can make this a turning point.
        (string heart,string why,int weight)=
            tie.Forgiven?(Reading(p,(Fe,Si,"宽厚"),(Ni,Fi,"真诚"),(Ne,Se,"洒脱"),(Te,Ti,"平和")),"化解旧怨后，",2):
            tie.SavedBy+tie.Helped>0?(Reading(p,(Si,Fi,"重情"),(Se,Te,"忠义"),(Fe,Ne,"善良"),(Ni,Ti,"守信")),
                tie.SavedBy>0?"受其救助后，":"亲手相救后，",2):
            past.LostMate>0?(Reading(p,(Si,Fe,"知足"),(Fi,Ni,"重情"),(Ne,Se,"洒脱"),(Ti,Te,"平和")),"丧偶后再遇知己，",2):
            tie.Visits>=3?(Reading(p,(Si,Te,"守信"),(Ni,Fi,"真诚"),(Ne,Fe,"重情"),(Ti,Se,"坦荡")),"多次相访后，",2):
            proposed?(Reading(p,(Fi,Fe,"真诚"),(Se,Ne,"坦荡"),(Te,Si,"守信"),(Ni,Ti,"执着")),"主动表明心意，",1):
            (Reading(p,(Fe,Ni,"重情"),(Fi,Si,"知足"),(Ti,Ne,"平和"),(Se,Te,"坦荡")),"应允心意，",1);
        Shape(p,Experience.Bond,heart,why+"与"+mate.Name+"结为道侣",weight,mate.Id);
    }
    void NewParent(Actor p,Actor child,bool guardian){
        bool first=p.Family!.Children.Count==1;
        string heart=!first?Reading(p,(Ti,Te,"公正"),(Fe,Si,"仁慈"),(Ni,Fi,"重情"),(Ne,Se,"慷慨")):
            guardian?Reading(p,(Fi,Si,"重情"),(Fe,Ni,"无私"),(Si,Te,"质朴"),(Ne,Ti,"独立"),(Se,Te,"进取")):
            Reading(p,(Se,Fi,"知足"),(Ne,Fe,"善良"),(Ti,Si,"质朴"),(Te,Ni,"进取"),(Si,Fe,"重情"));
        Shape(p,Experience.Bond,heart,(first?"初为人"+(Woman(p.Id)?"母":"父")+"，迎来":"家中再添孩子")+child.Name+(guardian?"，接下照料之责":""),2,child.Id);
    }
    void LostFamily(Actor p,Actor lost,string relation){
        string heart=Reading(p,(Fi,Si,"重情"),(Fe,Se,"仁慈"),(Ni,Ti,"深沉"),(Ne,Ti,"淡泊"),(Ni,Te,"独立"));
        Shape(p,Experience.Bond,heart,"痛失"+relation+lost.Name,2,lost.Id);
    }
    void TakingPupils(Actor teacher,Actor pupil){
        string heart=teacher.Pupils.Count>1
            ?Reading(teacher,(Ti,Te,"公正"),(Ni,Fi,"仁慈"),(Ne,Fe,"慷慨"),(Si,Fe,"善良"))
            :Reading(teacher,(Ni,Te,"进取"),(Si,Fi,"忠义"),(Ne,Ti,"谦和"),(Se,Fe,"善良"));
        Shape(teacher,Experience.Conviction,heart,"亲自收下弟子"+pupil.Name,other:pupil.Id);
        Shape(pupil,Experience.Conviction,Reading(pupil,(Si,Fe,"顺从"),(Ni,Fi,"忠义"),(Ti,Ne,"谦和"),(Se,Te,"依附")),
            "拜"+teacher.Name+"为师",other:teacher.Id);
    }
    void LessonLearned(Actor teacher,Actor pupil,Law law){
        // An earlier instance of favoritism was already recorded at the start of that lesson.
        bool favored=teacher.History.Any(e=>e.Type==Deed.Partiality&&e.Art==law.Id&&e.Tick>=Tick-I("lesson")*Month);
        if(!favored){
            bool last=teacher.Left(Tick)<=I("legacy");
            string heart=last?"无私":Reading(teacher,(Fe,Fi,"慷慨"),(Ni,Te,"忠义"),(Ti,Si,"公正"),(Ne,Se,"坦荡"));
            Shape(teacher,Experience.Conviction,heart,"将《"+law.Name+"》传给"+pupil.Name,last?2:1,pupil.Id);
        }
        if(!law.TimedStudy)PupilLearned(pupil,law,teacher.Id);
    }
    void PupilLearned(Actor pupil,Law law,int teacher){
        var lesson=Reading(pupil,(Si,Fi,"忠义"),(Fe,Si,"顺从"),(Ti,Ne,"谦和"),(Ni,Te,"进取"));
        Shape(pupil,Experience.Discovery,lesson,"从"+Who(teacher)+"学成《"+law.Name+"》",other:teacher);
    }
    void NewInsight(Actor p,Law law){
        string change=law.Kind switch{
            1=>Reading(p,(Ne,Se,"洒脱"),(Ni,Ti,"独立"),(Fi,Te,"桀骜")),
            2=>Reading(p,(Si,Fi,"忍让"),(Se,Te,"刚烈"),(Ti,Ni,"执着")),
            3=>Reading(p,(Fe,Ne,"谦和"),(Si,Fi,"真诚"),(Se,Ti,"坦荡"),(Ni,Te,"进取")),
            _=>Reading(p,(Ni,Ti,"独立"),(Si,Te,"执着"),(Fi,Ne,"淡泊"),(Se,Fe,"平和"))
        };
        Shape(p,Experience.Discovery,change,"因"+law.Origin+"悟出《"+law.Name+"》",2);
    }
    void CostlyVisit(Actor p,Actor peer){
        bool across=Area[p.Home]!=Area[peer.Site];
        bool late=p.Left(Tick)<=I("legacy");
        bool hard=p.Xp>=Need(p)*.88&&p.Rank<4||late;
        if(HasNature(p,"寡信")||across||hard){
            string why=across?"在异界践约探望":late?"余寿不多仍践约探望":hard?"临近破境仍践约探望":"如约赶来探望";
            Shape(p,Experience.Conviction,"守信",why+peer.Name,other:peer.Id);
        }
    }
    void SettledGrudge(Actor p,Actor peer,Dispute d,bool face){
        bool old=Tick-d.Known>=Year;
        string change=HasNature(p,"狭隘")?"宽厚":
            face&&d.Cause is Offense.Assault or Offense.Robbery?"平和":
            !face&&old&&HasNature(p,"执着")?"洒脱":
            d.Cause!=Offense.Absence?"宽厚":
            face?Reading(p,(Fe,Si,"宽厚"),(Fi,Ni,"真诚"),(Ne,Se,"平和"),(Ti,Te,"圆滑")):
            Reading(p,(Ne,Se,"洒脱"),(Ni,Ti,"淡泊"),(Si,Te,"忍让"),(Fi,Fe,"宽厚"));
        Shape(p,d.Cause==Offense.Blood||old?Experience.Conviction:Experience.Bond,change,
            (face?"当面言和，放下与":"放下与")+peer.Name+"的"+d.Title+"之怨",d.Severity>=3?2:1,peer.Id);
    }
    void Survived(Actor p){
        var change=Reading(p,(Te,Se,"刚烈"),(Ti,Ni,"深沉"),(Si,Fi,"独立"),(Fe,Ne,"平和"));
        Shape(p,Experience.Contest,change,"重伤后独自养伤至痊愈",2);
    }
    void AnnualPurse(Actor p){
        if(p.Stones!=0){p.LeanYears=0;return;}
        if(p.LeanYears<0||++p.LeanYears<I("heartPoverty"))return;
        string heart=Reading(p,(Ni,Te,"进取"),(Ti,Si,"吝啬"),(Fi,Ne,"知足"),(Fe,Si,"质朴"),
            (Se,Te,"贪婪"),(Ti,Ne,"独立"));
        Shape(p,Experience.Interest,heart,$"连续{p.LeanYears}年领灵石前身无分文",2);
        p.LeanYears=-1; // Already counted. A better year ends this episode.
    }
    void Windfall(Actor p,int amount,string source,int other){
        if(amount<I("heartWindfall")||amount<=p.Stones-amount)return;
        string heart=Reading(p,(Se,Te,"贪婪"),(Si,Fi,"知足"),(Ni,Ti,"淡泊"),(Fe,Ne,"洒脱"),(Si,Te,"安逸"),(Ti,Se,"进取"));
        Shape(p,Experience.Interest,heart,source+"，骤得"+amount+"枚灵石",2,other);
    }
}
