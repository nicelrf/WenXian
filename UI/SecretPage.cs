using Godot;
using WenXian.Sim;
using static WenXian.Sim.SecretArt;
namespace WenXian.Game;

public partial class Main {
    void SecretPage(Actor p){
        var mate=world.Get(p.Family?.Mate??0);
        T(516,209,$"天阶秘籍    ·    悟透 {World.Manuscripts.Count(b=>p.Knows(b.Art))} 门    ·    研习中 {p.Manuals?.Reading?.Count??0} 门",17,jade,520);
        Btn(1090,182,166,39,"天道宝阁  ›",()=>OpenTreasury("秘籍"),1);
        for(int i=0;i<World.Manuscripts.Length;i++){
            var book=World.Manuscripts[i];var art=book.Art;
            int y=237+i*77;
            bool learned=p.Knows(art),primary=p.MainSecret==art;
            var course=p.Reading(art);
            long count=p.Bag.CopiesOf(art);
            var tone=primary?red:learned?jade:course!=null?new Color("876126"):mute;
            Fill(182,y,1075,73,primary?new Color("f3e2cc"):learned?celadon:new Color("f5efdc"));
            Fill(182,y,4,73,tone);
            ItemIcon(book.Name,211,y+36,45);
            T(235,y+30,book.Name,19,ink,131,0,true);
            string state=primary?"主修":learned?"已悟透":course!=null?"研习中":count>0?"已藏卷":"未得卷";
            T(235,y+56,state+(count==0?"":"  ·  "+count.ToString("N0")+" 卷"),15,tone,131);
            T(371,y+29,book.Requirement+"    ·    "+(art==Lovers?"先后各 15 年":world.StudyYears(p,art)+" 年")+
                (book.Cooldown>0?$"    ·    持续 10 秒    冷却 {book.Cooldown} 秒":""),16,tone,661);
            T(371,y+56,book.Detail,16,ink,667);
            string status="";
            if(!learned&&(course!=null||count>0)&&world.SecretBlock(p,art,instant:true)==""){
                if(course!=null){
                    double span=course.Due-course.Started;
                    T(1144,y+20,StudyTimeLeft(course.Due-world.Tick),15,jade,192,1);
                    Bar(1060,y+25,169,(float)((world.Tick-course.Started)/span),jade);
                }
                // A paired course can pass to the other reader without transferring a physical copy.
                if(count>0)Btn(1061,y+(course==null?17:36),168,course==null?39:32,"在储物袋中查看",()=>OpenHeldManual(p,art),1,16);
                else Btn(1061,y+36,168,32,"瞬间学习",()=>LearnSecretNow(p,book),1,16);
            }else if(learned&&art is Swords or Giant&&p.Path==Discipline.Body){
                Btn(1061,y+17,168,39,primary?"卸下主修":"设为主修",()=>{
                    if(!world.SelectSecret(p,primary?None:art))Notice("交战中或武器正在续命，暂不能换法");
                    else Notice(primary?"已恢复普通主修":"已主修《"+book.Name+"》");
                },primary?2:1,16);
            }else{
                if(learned){
                    long remain=world.SecretReady(p,art)-world.Tick;
                    status=art switch{
                        Yin=>p.Manuals!.Mark>0?"阴印 · "+world.Who(p.Manuals.Mark):"余寿十年择徒",
                        Lovers=>world.DualPractice(p)?$"双修中  ×{world.DualRate(p):0.#}":mate==null?"尚无道侣":mate.Knows(Lovers)?"可与道侣双修":"待道侣学成",
                        Waves=>world.RidingWave(p)?"踏浪遁行中":"临水运转",
                        _=>world.CombatSecret(p)!=art?"修途或灵根不符":remain>0?$"冷却 {remain/10d:0.0} 秒":"临阵施展"
                    };
                }else if(art==Lovers&&mate?.Reading(Lovers)!=null)status="待道侣传卷";
                else if(count>0||course!=null)status="待条件满足";
                else if(world.SecretBlock(p,art)!="")status="未合条件";
                if(status!="")T(1142,y+43,status,16,tone,190,1);
                else Btn(1061,y+17,168,39,"前往宝阁",()=>OpenTreasury(book.Name),0,16);
            }
            if(ProfileHover(183,y,849,73))Hint(book.Name,book.Text+"。"+
                (art==Yin?"成功继承前身识海、心性、功法与生平，合并行囊，旧缘尽断。":"重复收卷不会缩短研习时间。"));
        }
        T(190,808,"秘籍卷册可在同地交易，也可获赠。双修需道侣双方同地打坐，神通冷却从施展时起算。",16,mute,984);
    }
}
