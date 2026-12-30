using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    static string StudySpan(int ticks){
        if(ticks==0)return "0 月";
        int years=ticks/World.Year,months=ticks%World.Year/World.Month,tail=ticks%World.Month;
        return (years>0?years+" 年":"")+(months>0?months+" 月":"")+(tail>0?tail+" 刻":"");
    }
    static string StudyProgress(ArtStudy item)=>$"已学 {StudySpan(item.Spent)} / {item.Receipt.Years} 年";
    string StudyStatus(Actor p,ArtStudy item){
        if(!world.Qualified(p,world.Laws[item.Law]))return "条件不符";
        if(world.CurrentStudy(p)==item)return item.NeedsTeacher?"面授中":"研习中";
        if(item.NeedsTeacher)return "面授中断";
        return world.CurrentStudy(p)==null?"待静修":"待续读";
    }
    string StudyOrigin(ArtStudy c)=>c.Kind switch{
        Succession.Lesson=>"师授 · "+world.Who(c.Source),
        Succession.PersonalCopy=>world.Who(c.Source)+"的抄本",
        Succession.Ruin=>"遗迹 · "+world.Place(c.Receipt.Site),
        Succession.Shared=>"与"+world.Who(c.Receipt.Partner)+"共参",
        Succession.Restored=>world.Who(c.Source)+"补授",
        Succession.SectLibrary=>"藏书阁 · "+world.Who(c.Source)+"抄",
        _=>"天道宝阁"
    };
    void StudyPage(Actor p){
        int total=p.Studies?.Count??0;
        T(1247,209,"按顺序研习，面授优先。点「先读」可换卷。",16,mute,597,2);
        Pager(total,6,720,778);
        if(total==0)T(720,483,"尚无研习中的功法。可随师受业，或从行囊、藏书阁取卷研读。",18,mute,948,1);
        for(int i=0;i<6&&index*6+i<total;i++){
            int row=index*6+i,y=246+i*84;
            var item=p.Studies![row];var f=world.Laws[item.Law];
            bool active=world.CurrentStudy(p)==item;
            if(active)Fill(181,y,1077,80,celadon);
            Fill(181,y+2,4,76,active?jade:mute);
            ItemIcon(f.Name,215,y+25,37,true);
            T(237,y+33,f.Name,20,ink,231,0,true);
            T(203,y+62,f.Category+"  ·  "+(f.HasFixedGain?f.BenefitText:f.SkillNames),15,mute,265);
            T(481,y+32,StudyProgress(item),17,jade,234);
            Bar(481,y+46,222,(float)item.Spent/item.Required,jade);
            T(726,y+32,StudyStatus(p,item),17,active?jade:ink,180);
            T(726,y+62,StudyOrigin(item),15,mute,180);
            if(world.InstantArtBlock(p,item)=="")
                Btn(917,y+22,105,36,"瞬间学习",()=>LearnNow(p,f.Name,()=>world.InstantArt(p,item)),1,16);
            if(row>0&&!item.NeedsTeacher&&world.Qualified(p,f))
                Btn(1033,y+22,99,36,"先读",()=>{if(world.PrioritizeStudy(p,f.Id))index=0;});
            Btn(1143,y+22,99,36,"传承",()=>{SeeLaw(f);LawMode(3);});
            Line(181,y+81,1077,line);
        }
        T(192,801,"面授中断后，可再向师父求教。公开功法也可另取同一门的抄本续读。",15,mute,512);
    }
}
