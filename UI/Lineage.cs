using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    // While the book is open the world is paused. Index this one technique once,
    // keeping old names and branches out of the normal map drawing loop.
    Page lawOrigin=Page.Library;
    int lawOriginIndex,lawOriginTab,lawGeneration,lawMode,lawFocus;
    int[] lawGenerations=[];
    readonly Dictionary<int,List<Transmission>> lawBranches=new();
    readonly Dictionary<int,(int generation,int offset)> lawPositions=new();
    readonly List<Transmission> interruptions=new(),holders=new();
    readonly List<Actor> studying=new();
    readonly HashSet<int> lawBooks=new();
    void SeeLaw(Law f,int focus=0){
        schoolSearch=filter;lawOriginTab=sub;
        lawOrigin=view is Page.Cultivation or Page.Game or Page.School?view:Page.Library;lawOriginIndex=index;
        lawId=f.Id;lawMode=0;lawFocus=0;
        lawBranches.Clear();lawPositions.Clear();interruptions.Clear();holders.Clear();studying.Clear();lawBooks.Clear();
        foreach(var row in f.Lineage){
            if(row.Kind==Succession.Lost||interruptions.LastOrDefault()?.Kind==Succession.Lost)interruptions.Add(row);
            if(row.Kind==Succession.Lost)continue;
            if(!lawBranches.TryGetValue(row.Generation,out var list))lawBranches[row.Generation]=list=new();
            lawPositions.Add(row.Person,(row.Generation,list.Count));list.Add(row);
            if(world.Get(row.Person)!=null)holders.Add(row);
        }
        foreach(var book in world.Books)if(lawPositions.ContainsKey(book.Id))lawBooks.Add(book.Id);
        foreach(var p in world.People)if(p.Studying(lawId)!=null||p.Act==Work.Learn&&p.Pending==lawId)studying.Add(p);
        lawGenerations=lawBranches.Keys.OrderBy(k=>k==0?int.MaxValue:k).ToArray();
        lawGeneration=0;
        Open(Page.Law);
        if(focus>0)FocusHeir(focus);
    }
    void FocusHeir(int id){
        if(!lawPositions.TryGetValue(id,out var pos))return;
        lawGeneration=Array.IndexOf(lawGenerations,pos.generation);
        lawMode=0;lawFocus=id;index=pos.offset/6;
    }
    void LawMode(int mode){lawMode=mode;index=lawFocus=0;}
    void LawPage(){
        var f=world.Laws[lawId];var founder=f.Lineage[0];
        string origin=$"{f.Category}   ·   {Date(f.Born)}   ·   {world.Place(f.Site)}   ·   {founder.Name}{f.Origin}而悟";
        Modal("《"+f.Name+"》",origin,170,65,1100,770);
        void MeasureOfArt(int x,int width,string name,string value,Godot.Color color){
            T(x,212,name,15,mute);
            T(x+51,214,value,19,color,width-54,0,true);
            Fill(x+width-7,195,1,23,line);
        }
        MeasureOfArt(211,136,"境界",Ranks[f.Need],ink);
        MeasureOfArt(354,209,"增益",f.BenefitText,jade);
        if(f.TimedStudy)MeasureOfArt(569,301,"研习",world.StudyYears(f)+" 年"+(f.PrivateTeaching?" · 师徒私授":""),jade);
        else if(!f.HasFixedGain){
            MeasureOfArt(569,132,"亲和",Dims[f.Up],jade);
            MeasureOfArt(707,166,"抑制",Dims[f.Down]+" "+f.Cost+"%",red);
        }
        T(884,213,"条件  "+f.Requirement,16,ink,339);
        string where=f.Holders==0?f.PrivateTeaching?(studying.Count>0?$"尚无在世传人  ·  {studying.Count} 人研习中":"最后一名传人身故，此法已绝传"):
            (!f.RuinOpen?"遗迹已寻回，尚待学成":"遗迹位于"+world.Place(f.Shrine)+(f.ShrineRoute!=""?" · 身故于"+f.ShrineRoute:""))+$"  ·  {studying.Count} 人研习中":
            $"历代 {lawPositions.Count} 人掌握   ·   在世 {f.Holders} 人   ·   {studying.Count} 人研习中";
        T(211,255,$"第{f.Id+1}卷   ·   "+where,17,ink,1015);
        Btn(981,91,180,38,"查此法编年",()=>OpenArchive(law:f.Id));
        Line(208,279,1024,line);
        string[] modes=["传承谱系","在世传人","断绝与重现","研习中",f.HasFixedGain?"属性加成":"招式"];
        for(int i=0;i<modes.Length;i++){
            int mode=i;
            Btn(210+129*i,298,119,39,modes[i],()=>LawMode(mode),lawMode==i?1:0);
        }
        if(lawMode==4){
            if(f.HasFixedGain)T(221,407,"运转全效 · "+f.BenefitText,21,jade,842);
            else ArtSkills(f);
            return;
        }
        int gen=lawGenerations[lawGeneration];
        if(lawMode==0){
            if(lawGeneration>0)Btn(861,298,96,38,"上一代",()=>{lawGeneration--;LawMode(0);});
            T(1040,324,gen==0?"世次未详":"第 "+gen+" 代",19,ink,146,1);
            if(lawGeneration+1<lawGenerations.Length)Btn(1122,298,104,38,"下一代",()=>{lawGeneration++;LawMode(0);});
        }
        string tip=lawMode switch{
            0=>"按实际授法者分代。点「溯源」查看上一位传人，遗迹续传只表示承接同一门功法。",
            1=>"包含暂时停运的修士。点「谱中定位」查看对应传承。",
            2=>f.PrivateTeaching?"初悟功法不留遗迹。已经听完面授的弟子仍可自行研习。":"最后一位掌握者身故，留下遗迹。后来者承接原法，仍可向上追溯。",
            _=>"按每人实际研习时间累计。中断保留进度，学成时才记入传承谱系。"
        };
        T(213,374,tip,16,mute,990);
        var rows=lawMode switch{1=>holders,2=>interruptions,_=>lawBranches[gen]};
        int count=lawMode==3?studying.Count:rows.Count;
        Pager(count,6,720,769);
        if(count==0)T(720,542,lawMode switch{1=>"当世已无掌握者，尚待后人寻回。",2=>"此法未曾断绝。",_=>"眼下无人正在研习此法。"},19,mute,820,1);
        for(int i=0;i<6&&index*6+i<count;i++){
            int y=396+i*60;
            if(lawMode==3){
                var a=studying[index*6+i];
                T(224,y+35,a.Name,18,ink,178);
                var course=a.Studying(lawId);
                T(411,y+35,course!=null?StudyOrigin(course):"随"+world.Who(a.Focus)+"研习",17,jade,266);
                T(690,y+35,course!=null?StudyStatus(a,course):world.Place(a.Site),16,mute,134);
                T(830,y+35,course!=null?StudyProgress(course):$"尚余 {(a.Until-world.Tick+World.Month-1)/World.Month} 个月",16,mute,294);
                Btn(1140,y+9,78,36,"查看",()=>Select(a.Id));Line(218,y+59,1000,line);continue;
            }
            var row=rows[index*6+i];
            int id=row.Person;var person=world.Get(id);
            if(id!=0&&id==lawFocus)Fill(210,y,1018,58,celadon);
            else if(i%2==0)Fill(210,y,1018,58,new Godot.Color("ede8d748"));
            Fill(210,y,2,59,line);
            Rhombus(211,y+27,4,person==null?mute:jade);
            bool lost=row.Kind==Succession.Lost;
            string name=id==0?"传人失考":row.Name;
            T(224,y+25,Short(name,9),18,ink,182);
            T(224,y+47,id==0?"旧卷":(person==null?"已故":!person.Slotted(f.Id)?"已藏":person.Suspended?.Contains(f.Id)==true?"停运":"在世")+"  ·  "+id,14,mute,169);
            string originName=Short(row.SourceName,9);
            string from=row.Kind switch{
                Succession.Founder=>"自悟创法",Succession.PersonalCopy=>"随身抄本  ·  "+originName,Succession.SectLibrary=>"藏书阁  ·  "+originName,Succession.Treasury=>"宝阁抄本  ·  "+originName,Succession.Lesson=>"师授  ·  "+originName,
                Succession.Ruin=>row.Source==0?"遗迹重现":"承遗  ·  "+originName,
                Succession.Lost=>f.PrivateTeaching?"传承中断，不留遗迹":"传承中断，留下遗迹",Succession.Soul=>"夺舍转生  ·  "+originName,
                Succession.Shared=>row.Receipt is {Partner:>0} r?"共参  ·  "+world.Who(r.Partner):"分享  ·  "+originName,
                Succession.Restored=>"补还  ·  "+originName,_=>"旧卷未详"
            };
            T(408,y+34,from,17,lost?red:jade,267);
            T(692,y+25,row.Tick<0?"年月未详":Date(row.Tick),16,ink,226);
            string place=row.Site<0?"地点未详":world.Place(row.Site);
            T(692,y+47,place,14,mute,242);
            if(row.Receipt is {} receipt&&Hit(406,y,518,58,()=>FocusHeir(id)))
                Hint(f.Name,"累计研习 "+StudySpan(row.StudyTicks)+(row.StudyTicks<receipt.Years*World.Year?"，受天道点拨学成。":"，学满入谱。"));
            if(lawMode!=0&&id>0)Btn(980,y+10,139,36,"谱中定位",()=>FocusHeir(id),0,15);
            else if(row.Source>0)Btn(1028,y+10,91,36,"溯源",()=>FocusHeir(row.Source),0,15);
            if(person!=null||lawBooks.Contains(id))Btn(1140,y+10,78,36,person!=null?"查看":"读传",()=>Select(id));
            Line(218,y+59,1000,line);
        }
        T(1215,794,$"本栏共 {count} 条",16,mute,198,2);
    }
}
