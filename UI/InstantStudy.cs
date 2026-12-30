using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    static string StudyTimeLeft(long ticks)=>"还需 "+StudySpan((int)ticks);
    void LearnNow(Actor p,string title,Func<string> learn){
        if(selected!=p.Id||world.Get(p.Id)!=p)return;
        string block=learn();
        Notice(block==""?$"{p.Name}已学会《{title}》":block);
    }
    void LearnSecretNow(Actor p,SecretBook book)=>LearnNow(p,book.Name,()=>world.InstantSecret(p,book.Art));

    const int PouchBookPart=13;
    PouchRow pouchBook;
    int pouchBookOwner,pouchBookPage;
    bool IsPouchBook(PouchRow row)=>row.Manual!=SecretArt.None||row.Plan!=null||
        row.Copy is {} copy&&world.Laws[copy.Law] is {TimedStudy:true,PrivateTeaching:false};
    void InspectPouchBook(Actor p,PouchRow row){
        if(world.Get(selected)!=p||!IsPouchBook(row))return;
        pouchBookOwner=p.Id;pouchBook=row;pouchBookPage=index;
        part=PouchBookPart;index=0;
    }
    void ReturnToPouch(){
        part=9;index=pouchBookPage;pouchBook=default;hits.Clear();
    }
    void OpenHeldManual(Actor p,SecretArt art){
        if(world.Get(selected)!=p||p.Bag.CopiesOf(art)<=0)return;
        if(part==GrantPart)LeaveHeavenSection();
        Open(Page.Game);OpenPouch(5);GatherPouch(p);
        int slot=pouchRows.FindIndex(row=>row.Manual==art);
        if(slot<0)return;
        index=slot/PouchPerPage;
        InspectPouchBook(p,pouchRows[slot]);
    }
    void ProfilePouchBook(Actor p){
        const int x=DetailX,w=DetailWidth;
        var row=pouchBook;
        SealText(x,415,"储物袋",25,jade);
        Btn(DetailEnd-144,386,144,39,"‹ 返回储物袋",ReturnToPouch,0,17);
        JadeDivider(x,440,w);
        string title,kind,detail,status,block;
        Func<string> learn;
        if(row.Manual!=SecretArt.None){
            var art=row.Manual;var book=World.BookOf(art);
            title=book.Name;kind=book.GradeName+"   ·   "+p.Bag.CopiesOf(art)+" 卷";
            detail=book.Detail+"。"+(book.Cooldown>0?$"持续 10 秒，冷却 {book.Cooldown} 秒。":"");
            status=p.Knows(art)?(p.MainSecret==art?"已悟透   ·   当前主修":"已悟透"):p.Reading(art) is {} c?"研习中   ·   "+StudyTimeLeft(c.Due-world.Tick):"通常需研习 "+world.StudyYears(p,art)+" 年";
            block=p.Bag.CopiesOf(art)==0?"此卷已不在储物袋中":world.SecretBlock(p,art,instant:true);
            if(block==book.Requirement)block="尚未满足修习条件";
            learn=()=>p.Bag.CopiesOf(art)>0?world.InstantSecret(p,art):"此卷已不在储物袋中";
            T(x+5,571,book.Requirement,18,jade,w-10);
            Btn(x,805,183,48,"查看全部秘籍",()=>{Open(Page.School);sub=2;},0,17);
        }else if(row.Plan is {} d){
            var recipe=Formula.All[(int)d];
            title=row.Name;kind=Formula.Jobs[(int)recipe.Job]+"图谱";
            detail=recipe.Effect;status="学成后保留图谱";
            block=world.InstantDesignBlock(p,d);
            learn=()=>world.InstantDesign(p,d);
        }else if(row.Copy is {} copy){
            var f=world.Laws[copy.Law];
            title=f.Name;kind=f.Category+"   ·   "+world.Who(copy.Source)+"抄";
            detail=f.HasFixedGain?f.BenefitText:f.SkillNames;
            if(p.Studying(f.Id) is {} item&&(!item.NeedsTeacher||p.Act==Work.Learn&&p.Pending==f.Id)){
                status=StudyTimeLeft(item.Required-item.Spent)+"，不再消耗抄本";
                block=world.InstantArtBlock(p,item);
                learn=()=>world.InstantArt(p,item);
            }else{
                status="从抄本学成会消耗一卷";
                block=p.Arts.Contains(f.Id)?"已习得":!p.Bag.Copies.Contains(copy)?"此卷已不在储物袋中":
                    !world.CanStudy(p,f)?"境界或流派不符":!World.OpenShop(p)?"须空闲时读卷":"";
                learn=()=>world.InstantCopy(p,copy);
            }
        }else{ReturnToPouch();return;}
        if(p.Child)block="成年后方可研习";
        else if(row.Copy is {} scroll&&p.Bag.Copies.Contains(scroll)&&world.CanStudy(p,world.Laws[scroll.Law]))
            Btn(x,805,161,48,"研读",()=>{
                if(pouchBookOwner!=p.Id||pouchBook!=row)return;
                if(!world.ReadCopy(p,scroll)){Notice("须本人空闲、未学过且符合流派和境界");return;}
                ReturnToPouch();Notice("已开始研习《"+title+"》");
            },1,17);
        ItemIcon(title,x+38,495,76,row.Copy!=null);
        T(x+88,491,title,24,ink,w-92,0,true);
        T(x+88,526,kind,17,mute,w-92);
        Paragraph(x+5,row.Manual!=SecretArt.None?612:578,detail,18,22,4,ink,8);
        Line(x,718,w,line);
        T(x+5,753,status,18,jade,w-10);
        if(block==""){
            T(x+5,783,"只跳过这一本的研习时间。",16,mute,w-10);
            Btn(DetailEnd-226,805,226,48,"瞬间学习",()=>{
                if(part==PouchBookPart&&pouchBookOwner==p.Id&&row==pouchBook)LearnNow(p,title,learn);
            },4,19);
        }else if(row.Manual==SecretArt.None||!p.Knows(row.Manual))
            T(DetailEnd,836,block,17,mute,w-194,2,true);
    }
}
