using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    Fund? foundingDetail;
    string foundingFee="";
    bool foundingWithdraw;
    int ledgerPage;
    void OpenFoundingDetail(Fund f){
        OpenField(4,f.Assembly?.Site??f.Site);
        foundingDetail=f;foundingWithdraw=false;ledgerPage=0;
        var viewer=world.Get(world.PossessedId);
        foundingFee=Math.Min(f.Short,Math.Min(250,viewer?.Available??250)).ToString();
    }
    void FoundingDetail(Fund f){
        Btn(1027,262,135,36,"返回筹资列表",()=>OpenField(4),0,16);
        if(!world.Funds.Contains(f)){
            T(288,333,"这次筹建已经结束",20,mute,660);
            return;
        }
        var viewer=world.Get(world.PossessedId);
        var meeting=f.Assembly;
        string stage=f.Short==0?"已筹足 · 待开山":f.PublicCall?"开山募捐大会":meeting!=null?"正在前往会址":f.Held?"已收摊 · 继续筹建":"筹备募捐大会";
        T(288,291,stage,24,jade,516,0,true);
        void LocateFounding(int site){Open(Page.Game);selected=0;Locate(site);zoom=1.85f;}
        if(meeting!=null)Btn(865,262,140,36,"定位会址",()=>LocateFounding(meeting.Site),1,16);
        Btn(708,262,140,36,"定位山门",()=>LocateFounding(f.Site),0,16);
        T(288,331,$"发起人  {world.Who(f.Organizer==0?f.Leader:f.Organizer)}    ·    主事  {world.Who(f.Leader)}    ·    预定山门  {world.Place(f.Site)}",17,ink,872);
        T(288,365,meeting!=null?"会址  "+world.Place(meeting.Site):"创始人  "+string.Join("、",f.Founders.Select(world.Who)),17,mute,870);
        int raised=World.FoundingCost-f.Short;
        T(288,409,$"已筹 {raised:N0} / {World.FoundingCost:N0} 枚灵石",21,ink,520,0,true);
        T(1153,409,$"尚缺 {f.Short:N0} 枚",19,jade,290,2);
        Bar(288,421,865,(float)raised/World.FoundingCost,jade);
        T(288,470,$"实收捐款  {f.Received:N0} 枚",19,jade,370,0,true);
        T(730,470,$"认缴  {raised-f.Received:N0} 枚    ·    合伙人 {f.PartnerCount}/{World.PublicPartnerLimit}",19,jade,420,0,true);
        var gifts=f.Gifts.GroupBy(g=>g.Person).Select(g=>(g.Key,g.Sum(d=>d.Amount))).ToList();
        var promises=f.Promises.GroupBy(d=>d.Person).Select(g=>(g.Key,g.Sum(d=>d.Fee))).ToList();
        int pages=Math.Max(1,(Math.Max(gifts.Count,promises.Count)+3)/4);
        ledgerPage=Math.Clamp(ledgerPage,0,pages-1);
        if(pages>1){
            Btn(528,607,91,34,"上页",()=>ledgerPage=Math.Max(0,ledgerPage-1),0,15);
            T(720,630,$"名录  {ledgerPage+1} / {pages}",16,mute,180,1);
            Btn(821,607,91,34,"下页",()=>ledgerPage=Math.Min(pages-1,ledgerPage+1),0,15);
        }
        void Ledger(int x,List<(int person,int amount)> list,string empty){
            if(list.Count==0)T(x,511,empty,16,mute,404);
            for(int i=0;i<Math.Min(list.Count-4*ledgerPage,4);i++){
                (int id,int sum)=list[i+4*ledgerPage];
                T(x,509+i*29,world.Who(id)+(x==730?(f.Founders.Contains(id)?"  ·  创始人":f.Promises.Any(p=>p.Person==id&&p.Partner)?"  ·  合伙人":"  ·  亲友"):""),16,ink,275);
                T(x+390,509+i*29,$"{sum:N0} 枚",16,mute,108,2);
            }
        }
        Ledger(288,gifts,"尚无人捐助");Ledger(730,promises,"尚无人认缴");
        T(288,665,"捐款当场交付，专用于建宗。只有取消筹建才退还。",16,mute,860);
        T(288,695,"合资五十枚起，余缺不足五十可补足。开山前可撤回，落成后交割并入宗获住处。",16,mute,870);
        if(viewer==null){
            T(288,751,"附身成年修士后，可亲赴棚前捐助或合资。",17,jade,830);return;
        }
        if(f.Founders.Contains(viewer.Id)){
            Btn(288,725,203,42,foundingWithdraw?(f.Founders.Count==1?"确认取消并退款":"确认退出筹建"):"退出筹建",()=>{
                if(!foundingWithdraw){foundingWithdraw=true;return;}
                world.Withdraw(f,viewer);OpenField(4);Notice("已退出筹建");
            });
            if(meeting?.Host==viewer.Id&&meeting.Open)
                Btn(879,725,274,42,"收摊并补款 "+Math.Min(f.Short,viewer.Available)+" 枚",()=>Notice(world.PackAssembly(f,viewer)?"已收摊，筹资进度保留":"无法收摊"),1);
            else if(meeting==null&&f.Short>0&&viewer.Id==f.Organizer)
                Btn(952,725,201,42,"择地举办大会",()=>Notice(world.PublishFoundingCall(f,viewer)?"已择地筹办":"暂未找到合适场地或正忙"),1);
            else if(f.Short==0&&viewer.Id==f.Leader){
                if(viewer.Site!=f.Site&&!viewer.Moving)
                    Btn(952,725,201,42,"亲赴山门",()=>OrderResult(world.ControlMove(world.Area[f.Site],world.Cell(f.Site)),"前往预定山门"),1);
                else Btn(952,725,201,42,"在山门开宗",()=>Notice(world.CompleteFund(f)?"开宗礼成":"请主事亲赴可建的山门"),1);
            }
            if(f.Held&&meeting==null&&viewer.Id==f.Organizer&&f.Short>0&&viewer.Available>=f.Short)
                Btn(689,725,237,42,"补足余款 "+f.Short+" 枚",()=>Notice(world.PledgeTo(f,viewer,f.Short)?"已预留余款":"可用灵石不足"),1);
            return;
        }
        var own=f.Promises.Find(d=>d.Person==viewer.Id&&d.Partner);
        if(own!=null){
            T(288,752,$"{viewer.Name}已认缴 {own.Fee:N0} 枚，尚未交割",17,ink,610);
            Btn(991,725,166,42,"撤回认缴",()=>{world.Withdraw(f,viewer);Notice("已解除灵石预留");});
            return;
        }
        string problem=world.FoundingVisitBlock(f,viewer);
        if(problem!=""){
            T(288,752,problem,17,mute,660);
            if(meeting is {Open:true}&&!viewer.Moving&&!viewer.Child)
                Btn(952,725,201,42,"亲赴大会",()=>{
                    if(!world.TravelToAssembly(f,viewer)){Notice("暂时无法出发，请查看事务与路线");return;}
                    Open(Page.Game);Select(viewer.Id,true);Notice("正赶赴大会，到场后点击大棚出资");
                },1);
            return;
        }
        string blocked=world.PublicPartnershipBlock(f,viewer);
        T(288,752,$"{viewer.Name}可用 {viewer.Available:N0} 枚",17,ink,260);
        Entry("foundingFee",foundingFee,550,724,130,v=>foundingFee=v,4);
        bool Current()=>world.PossessedId==viewer.Id&&meeting==f.Assembly;
        Btn(706,725,190,42,"无偿捐助",()=>{
            int before=f.Received;
            if(Current()&&int.TryParse(foundingFee,out int n)&&world.DonateFounding(f,viewer,n))Notice($"已交付 {f.Received-before} 枚建宗专款");
            else Notice("请在大会期间亲自到场，捐款一枚起，不超过余款与缺口");
        },1);
        if(blocked=="")Btn(918,725,235,42,"合资入宗",()=>{
            if(Current()&&int.TryParse(foundingFee,out int n)&&world.JoinFoundingCall(f,viewer,n))Notice($"已预留 {n} 枚，开山时交割");
            else Notice("请核对会场、认缴金额与缺口");
        },1);
        else T(918,752,blocked,15,mute,240);
    }
}
