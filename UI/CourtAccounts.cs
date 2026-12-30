using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main {
    string FiscalLine(Sect s)=>world.Austerity(s)?
        $"全员服役（宗主除外） · 尚缺 {world.I("courtFloor")-s.Stones:N0}":
        $"照常发俸 · 公库 {s.Stones:N0} 灵石";
    void DirectRoster(Sect s){
        string status=s.Roster.Count<world.I("directSize")?"人数不足，暂缓选拔":"单灵根优先，空缺由宗主、长老举荐";
        T(466,322,$"在席 {s.Direct.Count} / {(s.Seats==0?"未定":s.Seats)}    ·    满 {world.I("directSize")} 人选拔    ·    "+status,17,jade,813);
        int y=345;
        Pager(s.Direct.Count,6,875,754);
        foreach(var (id,seat) in s.Direct.Skip(index*6).Take(6)){
            var q=world.Get(id)!;
            Btn(467,y+6,150,39,q.Name,()=>Select(q.Id),1,17);
            T(635,y+31,Date(seat.Tick),16,mute,170);
            T(811,y+31,seat.Reason,16,ink,222);
            Btn(1040,y+6,109,39,"经办",()=>{steward=q.Id;AtHall(2);},1,17);
            if(s.Leader>0)Btn(1158,y+6,117,39,"废去亲传",()=>Ask("由宗主废去"+q.Name+"的亲传之位？其已有私产保留。",()=>{
                Notice(world.DismissDirect(s,q)?"已降为普通弟子":"职分已变");index=0;
            }),2,16);
            Line(466,y+56,812,line);y+=64;
        }
        if(s.Direct.Count==0)T(875,508,"目前没有在任亲传",18,mute,810,1);
    }
    void CourtHistory(Queue<CourtNote> notes,string empty){
        Pager(notes.Count,7,875,754);
        int y=315;
        foreach(var n in notes.Reverse().Skip(index*7).Take(7)){
            T(475,y+31,Date(n.Tick),16,mute,155);
            T(638,y+31,n.Name,17,jade,143);
            T(791,y+31,n.Text,16,ink,492);
            Line(466,y+51,812,line);y+=57;
        }
        if(notes.Count==0)T(880,511,empty,18,mute,780,1);
    }
    void CourtAccountsPage(Sect s){
        ArchiveNight(149,246,302,549,true);
        ItemIcon("灵石",190,282,40);
        T(216,289,"公库灵石",18,mute);
        T(174,337,$"{s.Stones:N0} 枚",30,world.Austerity(s)?red:jade,260,0,true);
        void Pair(int y,string name,long value){
            T(174,y,name,16,mute);
            T(423,y,value.ToString("N0"),18,name=="尚欠年俸"&&value>0?red:ink,149,2);
        }
        Line(174,356,250,line);
        Pair(388,"历年收入",s.Income);Pair(421,"历年支出",s.Expense);
        Pair(454,"营建预留",world.CourtReserve(s));Pair(487,"营建工钱",s.ConstructionPaid);
        Pair(520,"百工工钱",s.LabourPaid);Pair(553,"上次发俸",s.Distributed);
        Pair(586,"尚欠年俸",s.Due.Values.Sum());Pair(619,"当前可分",world.RegularBudget(s));
        Line(174,642,250,line);
        T(174,678,world.Austerity(s)?"强制服役 · 停俸不补":s.Leader==0?"宗主空缺，暂停发俸":!s.Has(Hall.Store)?"库房损毁":"正常服役与分俸",17,jade,252);
        T(174,714,$"服役门槛 {world.I("courtFloor"):N0} 灵石",16,mute,252);
        T(174,753,$"长老 {world.I("elderPay")} · 亲传另加 {world.I("directPay")}",16,mute,252);
        HallModes("灵石收支","领用与生产","应付欠俸");
        if(hallMode==1){CourtHistory(s.Ledger,"尚无申请、领用或生产记录");return;}
        if(hallMode==2){
            int top=314;Pager(s.Due.Count,7,875,754);
            foreach(var (id,n) in s.Due.Skip(index*7).Take(7)){
                if(world.Get(id)!=null&&Hit(471,top,263,47,()=>Select(id)))Fill(471,top,263,47,celadon);
                T(480,top+34,world.Who(id),19,jade,240,0,true);
                T(817,top+34,$"尚欠 {n:N0} 灵石",17,red,388);
                Line(477,top+50,787,line);top+=56;
            }
            if(s.Due.Count==0)T(875,510,"当前没有欠俸",18,mute,803,1);
            return;
        }
        Fill(484,299,805,43,celadon);
        T(490,326,"日期",16,mute);T(663,326,"事由",16,mute);T(844,326,"经手人",16,mute);
        T(1125,326,"收支",16,mute,111,2);T(1280,326,"结余",16,mute,137,2);
        Line(484,342,804,line);Pager(s.Accounts.Count,7,885,754);
        int y=344;
        foreach(var e in s.Accounts.Reverse().Skip(index*7).Take(7)){
            T(490,y+34,Date(e.Tick),16,mute,167);T(663,y+34,e.Reason,17,ink,171);
            T(844,y+34,e.Name==""?"—":e.Name,17,ink,158);
            T(1125,y+34,e.Change.ToString("+#,0;-#,0"),17,e.Change>0?jade:red,111,2);
            T(1280,y+34,e.Balance.ToString("N0"),17,ink,145,2);
            Line(484,y+51,804,line);y+=53;
        }
        if(s.Accounts.Count==0)T(885,525,"尚无灵石出入库房",19,mute,752,1);
    }
}
