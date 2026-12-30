using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    int chosenLaw,lawSheet;
    readonly List<int> lessonArts=[];
    readonly List<(Actor Person,string Reason)> candidates=[];
    void OpenTeaching(Actor teacher){
        if(teacher.Child)return;
        if(selected!=teacher.Id)Select(teacher.Id);
        Open(Page.Teaching);toastLife=0;
        lessonArts.Clear();
        lessonArts.AddRange(teacher.Arts.OrderBy(id=>world.Laws[id].Holders));
        lawSheet=0;
        ChooseLesson(teacher,lessonArts.FirstOrDefault(-1));
    }
    void ChooseLesson(Actor teacher,int id){
        chosenLaw=id;index=0;candidates.Clear();
        if(id<0)sub=0;
        foreach(var p in world.People){
            if(p==teacher||p.Child||p.Teacher!=0&&p.Teacher!=teacher.Id)continue;
            if(id<0&&p.Teacher!=0)continue;
            if(p.Teacher!=teacher.Id&&p.Site!=teacher.Site)continue;
            if(sub==1&&p.Teacher!=teacher.Id||sub==2&&p.Teacher!=0)continue;
            if(filter.Length>0&&!(p.Name+world.RealmName(p)+world.Place(p.Site)+World.PathName(p.Path)).Contains(filter.Trim()))continue;
            candidates.Add((p,world.LessonBlock(teacher,p,id)));
        }
        candidates.Sort((a,b)=>{
            int order=(a.Reason!="").CompareTo(b.Reason!="");
            if(order==0)order=b.Person.Teacher.CompareTo(a.Person.Teacher);
            if(order==0)order=b.Person.Star.CompareTo(a.Person.Star);
            if(order==0)order=teacher.Affinity(b.Person.Id).CompareTo(teacher.Affinity(a.Person.Id));
            return order!=0?order:a.Person.Id.CompareTo(b.Person.Id);
        });
    }
    void ArrangeLesson(Actor teacher,Actor pupil){
        int id=chosenLaw;
        string title=id<0?"":"《"+world.Laws[id].Name+"》";
        string relation=pupil.Teacher==0?"收"+pupil.Name+"为徒":"为弟子"+pupil.Name+"授业";
        string term="本次只结师徒，不传功法。";
        if(id>=0){
            var law=world.Laws[id];var item=pupil.Studying(id);
            int face=world.LessonLength(pupil,law);
            int need=item!=null?item.Required-item.Spent:law.TimedStudy?world.StudyYears(law)*World.Year:face;
            term=title+"面授 "+StudySpan(face)+"。"+(need>face?"计入尚需研习的 "+StudySpan(need)+"，其余可自修。":"学满后入谱。")+
                (teacher.End<=world.Tick+face||pupil.End<=world.Tick+need?"当前余寿恐怕不足。":"");
        }
        Ask("由天道牵线，让"+teacher.Name+relation+"？"+term,()=>{
            if(!world.GuideLesson(teacher,pupil,id)){
                Notice("师徒或授业条件已变，请重新选择");ChooseLesson(teacher,id);return;
            }
            Speed(0);Select(teacher.Id);
            Notice(id<0?"已收"+pupil.Name+"为徒":pupil.Name+"开始研习"+title+(world.PossessedId==0?"，空格继续":"，按 0 继续"));
        });
    }
    void TeachingPage(Actor teacher){
        bool canTeach=lessonArts.Count>0;
        Modal("择徒传法",canTeach?"先选功法，再选传人。新徒须在同一地点，已有弟子可以再授其他功法。":
            "选择同地尚未拜师的修士，先结为师徒。学得功法后可再来传授。",90,48,1260,804);
        string status=world.TeachingStatus(teacher);
        Fill(124,174,1190,77,paperInset);
        T(146,206,teacher.Name+"  ·  "+world.RealmName(teacher)+"  ·  "+Location(teacher),21,jade,723,0,true);
        string trade=teacher.Shop.Job==Vocation.None?"":"   ·   拜师时有机会兼习"+Formula.Jobs[(int)teacher.Shop.Job][..2];
        T(146,234,"余寿 "+teacher.Left(world.Tick)+" 年   ·   门下 "+teacher.Pupils.Count+" 人   ·   面授至多 "+world.I("lesson")+" 个月"+trade,16,mute,770);
        T(1290,220,status==""?canTeach?"可收徒授业":"可收徒":"师父"+status,19,ink,342,2);
        T(130,297,"所学  "+teacher.Arts.Count+" 门",20,ink,204,0,true);
        if(canTeach)Btn(369,271,142,38,"只收徒",()=>ChooseLesson(teacher,-1),chosenLaw<0?1:0);
        if(chosenLaw<0||teacher.Pupils.Count==0)T(552,297,"同地无师",20,ink,350,0,true);
        else{
            string[] modes=["全部","已有弟子","同地无师"];
            for(int i=0;i<modes.Length;i++){
                int n=i;
                Btn(547+i*121,271,112,38,modes[i],()=>{sub=n;ChooseLesson(teacher,chosenLaw);},sub==n?1:0);
            }
        }
        Entry("lessonName",filter,940,271,374,v=>{filter=v;ChooseLesson(teacher,chosenLaw);},20).PlaceholderText="查姓名、地点、境界或流派";
        Line(124,326,1190,line);
        if(lessonArts.Count==0)Paragraph(137,383,"尚未悟道。可以先结师徒，学有所成后再来传法。",17,20,3,mute);
        int y=338;
        foreach(int id in lessonArts.Skip(lawSheet*5).Take(5)){
            var f=world.Laws[id];
            bool hot=Hit(125,y,390,77,()=>ChooseLesson(teacher,id));
            if(id==chosenLaw||hot)Fill(125,y,390,77,id==chosenLaw?celadon:new Color("f0eddc"));
            if(id==chosenLaw)Fill(125,y,4,77,jade);
            ItemIcon(f.Name,153,y+23,39,true);
            T(177,y+31,Short(f.Name,13),20,jade,217,0,true);
            T(500,y+30,f.Holders==1?"仅存一人":f.Holders+" 人掌握",15,f.Holders==1?red:mute,113,2);
            T(141,y+60,f.Category+"  ·  "+(f.TimedStudy?"研习 "+world.StudyYears(f)+" 年":Ranks[f.Need]+"起")+"  ·  "+Short(f.SkillNames,10),15,mute,364);
            Line(128,y+79,384,line);y+=83;
        }
        int pages=Math.Max(1,(lessonArts.Count+4)/5);
        if(lawSheet>0)Btn(134,778,90,38,"前五门",()=>lawSheet--);
        if(pages>1)T(322,802,$"{lawSheet+1} / {pages}",16,ink,90,1);
        if(lawSheet+1<pages)Btn(423,778,90,38,"后五门",()=>lawSheet++);
        Pager(candidates.Count,5,915,778);
        if(candidates.Count==0){
            T(928,488,"暂无符合条件的人",23,ink,643,1,true);
            T(928,529,"可换个地点寻徒，或等候弟子归来。",17,mute,675,1);
        }
        y=338;
        foreach(var (p,reason) in candidates.Skip(index*5).Take(5)){
            bool own=p.Teacher==teacher.Id;
            T(556,y+31,(p.Star?"★ ":"")+p.Name,19,ink,213,0,true);
            T(763,y+30,world.RealmName(p)+(p.Rank>0?"  ·  "+World.PathName(p.Path):"")+"  ·  "+p.Age(world.Tick)+" 岁",16,jade,290);
            T(557,y+60,(own?"门下弟子":"尚未拜师")+"   ·   "+world.Place(p.Site)+"   ·   "+RootText(p.Roots)+"灵根   ·   好感 "+teacher.Affinity(p.Id),15,mute,525);
            if(reason!="")T(1299,y+45,reason,16,mute,199,2);
            else Btn(1114,y+18,193,42,chosenLaw<0?"只收徒":own?"授予此法":"收徒并传法",()=>ArrangeLesson(teacher,p),1,17);
            Line(549,y+79,763,line);y+=83;
        }
        T(556,802,"共 "+candidates.Count+" 人",15,mute,180);
        T(1309,802,chosenLaw<0?"本次只收徒":"传《"+Short(world.Laws[chosenLaw].Name,11)+"》",16,jade,250,2);
    }
}
