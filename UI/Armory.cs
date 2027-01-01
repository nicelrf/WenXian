using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    static string BowCaption(BowSpec bow)=>$"蓄{bow.Seconds:0.0}秒  射{bow.Range}步  威力{bow.PowerPercent}%";
    enum WearView { Catalogue, Sets, Owned }
    WearView wearView;
    BodySlot wearSlot;
    Affinity wearFocus;
    int wearRank;
    string wearSearch="",wearMessage="";
    Pattern[] wearResults=[];
    readonly List<Wearable> wearList=new();
    bool oneSlot;
    long selectedWear;
    void OwnedGrid(Actor p){
        T(550,167,oneSlot?"随身 · "+Armory.Slots[(int)wearSlot]:"随身装备",26,jade,180,0,true);
        if(oneSlot)Btn(746,139,148,37,"全部随身装备",()=>ListOwned(p,false),1);
        int per=wearGrid.Capacity;
        Pager(wearList.Count,per,1207,140);
        int start=index*per,shown=Math.Min(per,wearList.Count-start);
        if(shown==0){
            T(948,502,"暂无随身装备",20,mute,730,1);
            DrawWearTotals(p,null,null);
            if(wearMessage!="")T(548,800,wearMessage,15,jade,802);
            return;
        }
        int current=wearList.FindIndex(start,shown,g=>g.Id==selectedWear);
        if(current<0)current=start;
        var item=wearList[current];selectedWear=item.Id;
        T(549,212,"勾选标记为已穿戴，感叹号表示破损。悬停可比较同部位装备。",17,mute,793);
        Wearable? preview=null;
        for(int slot=0;slot<per;slot++){
            if(slot>=shown)break;
            var piece=wearList[start+slot];
            if(ItemSlot(wearGrid,slot,piece.Info.Name,1,current==start+slot,false,
                ()=>{selectedWear=piece.Id;wearMessage="";},piece.Equipped,piece.Broken)){
                preview=piece;
                Hint(piece.Info.Name,$"{Ranks[piece.Info.Rank]} · {piece.Grade}阶 · 耐久 {piece.Durability}/{piece.Capacity}\n"+
                    WearSummary(piece.Bonus)+$"\n编号 {piece.Id} · "+(piece.Equipped?"已穿戴":"随身"));
            }
        }
        preview??=item;
        DrawWearTotals(p,preview.Equipped?null:preview.Info,preview.Equipped?null:preview.Bonus);
        var d=item.Info;
        string stop=world.ChangeBlock(p,d.Slot,item.Equipped?null:d,item.Equipped?null:item);
        Line(543,658,812,line);
        T(548,694,d.Name,23,d.Myth?red:ink,226,0,true);
        T(781,693,$"{Ranks[d.Rank]} · {item.Grade}阶   耐久 {item.Durability}/{item.Capacity}",17,item.Durability*10<item.Capacity*3?red:jade,315);
        T(548,729,WearSummary(item.Bonus),17,jade,545);
        T(548,762,$"{Armory.Origins[(int)item.Source]} · {(item.Source==WearSource.Crafted?"制作者":"初主")} {world.Who(item.FirstOwner)} · 编号 {item.Id}",16,mute,545);
        string detail=p.Child?"成年后方可穿戴":stop!=""?stop:item.Equipped?"已穿戴":
            p.Wearing(d.Slot) is {} prior?"穿上将替换 "+prior.Info.Name:"随身";
        if(d.Slot==BodySlot.Weapon&&stop!=Armory.Restriction(d))detail+="  ·  "+Armory.Restriction(d);
        if(!p.Child){
            Btn(1104,672,116,43,"整备",()=>OpenCare(item),item.Broken?3:1,17);
            if(stop=="")Btn(1233,672,116,43,item.Equipped?"卸下":"穿上",()=>TogglePiece(p,item),0,17);
            if(!item.Equipped)Btn(1233,727,116,40,"赠予",()=>OpenGift(p,item));
            if(d.Slot==BodySlot.Weapon)Btn(1104,727,116,40,"试招",()=>StartDemonstration(d));
        }
        T(548,799,detail,16,ink,802);
        if(wearMessage!="")T(548,829,wearMessage,16,jade,802);
    }
    void ListOwned(Actor p,bool single){
        oneSlot=single;index=0;wearList.Clear();
        if(p.Bag.AttireItems==null)return;
        foreach(var piece in p.Bag.AttireItems)
            if(!single||piece.Info.Slot==wearSlot)wearList.Add(piece);
        wearList.Sort(static (a,b)=>{
            int worn=b.Equipped.CompareTo(a.Equipped);
            return worn!=0?worn:b.Key!=a.Key?b.Key.CompareTo(a.Key):a.Id.CompareTo(b.Id);
        });
    }
    void OpenArmory(){
        if(world.Get(selected) is not {} p){Notice("先选中一位修士，再按 F7 查看装备");return;}
        demonstration=null;Open(Page.Armory);toastLife=0;
        wearRank=p.Rank;wearFocus=Affinity.Attack;wearSlot=p.Rank==0||p.Path==Discipline.Spell?BodySlot.Crown:BodySlot.Weapon;
        ShowWear(WearView.Catalogue);
    }
    void ShowWear(WearView mode){
        presenting=null;giftChoices=[];carePiece=null;
        wearView=mode;index=0;wearSearch=wearMessage="";wearResults=[];
        if(mode==WearView.Owned)ListOwned(world.Get(selected)!,false);
        ResetFields();
    }
    void SearchWear(string query){
        wearSearch=query;index=0;wearMessage="";
        string key=query.Trim();
        wearResults=key==""?[]:Armory.All.Where(d=>d.Name.Contains(key)||
            d.Myth&&Armory.Sets[d.Rank].Contains(key)||Armory.Slots[(int)d.Slot].Contains(key)||
            d.Slot==BodySlot.Weapon&&(ArmNames[d.Style]==key||Armory.Restriction(d).Contains(key))).ToArray();
    }
    void PieceIcon(BodySlot slot,Pattern? item,int x,int y,int height,Pattern? placeholder=null){
        Color tone=item==null?new Color("a5bfaf83"):Colors.White;
        if(slot==BodySlot.Weapon){
            var weapon=item??placeholder??Armory.Weapon(1,0,Affinity.Mana);
            armArt.Draw(DrawingCanvas,WeaponArt.Slot(weapon),x,y,height,tint:tone);
        }else DrawStamp(PanelStamp.Wear(slot,item),x,y,height,tone);
    }
    static string WearStat(WearBonus b,int n)=>n switch{
        0=>b.Attack==0?"—":$"{b.Attack/100d:0.##}%",
        1=>b.Defense==0?"—":$"{b.Defense/100d:0.##}%",
        2=>b.Mana==0?"—":$"{b.Mana:N0}",
        _=>b.Months==0?"—":b.LifeText
    };
    static string WearSummary(WearBonus b){
        string result="";
        for(int i=0;i<4;i++){
            var stat=WearStat(b,i);
            if(stat!="—")result+=(result.Length==0?"":"   ")+"攻防灵寿"[i]+"+"+stat;
        }
        return result;
    }
    void TogglePiece(Actor p,Wearable item){
        var d=item.Info;bool takeOff=item.Equipped;
        string stop=world.ChangeBlock(p,d.Slot,takeOff?null:d,takeOff?null:item);
        wearMessage=stop!=""?stop:world.ChangeWear(p,item)?(takeOff?"卸下":"穿上")+d.Name+"，已改为手动穿戴":"未能换装";
    }
    void ArmoryPage(Actor p){
        if(carePiece is {} piece){CarePage(p,piece);return;}
        if(presenting is {} present){GiftPage(p,present);return;}
        Panel(38,28,1364,844,true);
        Fill(517,116,863,731,page);
        T(76,88,"装备栏",34,jade,139,0,true);
        T(225,86,p.Name,23,ink,158,0,true);
        T(483,85,world.RealmName(p),17,mute,105,2);
        void Tab(int i,WearView mode,string text)=>Btn(543+i*135,54,126,42,text,()=>ShowWear(mode),
            wearView==mode&&wearSearch==""?4:5,17);
        Tab(0,WearView.Catalogue,"常规图鉴");
        Tab(1,WearView.Sets,"神话套装");
        Tab(2,WearView.Owned,$"随身 · {p.Bag.AttireItems?.Count??0}");
        T(960,81,"搜全册",16,mute);
        Entry("wear",wearSearch,1023,56,160,SearchWear,16,16);
        if(wearSearch!="")Btn(1188,56,40,38,"×",()=>ShowWear(wearView),5,20);
        Btn(1242,54,118,42,"返回  ·  Esc",Back,5);
        var rule=line;
        Line(76,116,410,rule);
        T(76,153,"穿戴部位",20,ink,156,0,true);
        T(484,152,(p.Reserved>0?"可用 ":"")+$"{p.Available:N0} 灵石",17,jade,218,2);
        string hint="";
        for(int i=0;i<10;i++){
            int x=74+(i%2)*212,y=174+i/2*83;
            var slot=(BodySlot)i;
            var worn=p.Wearing(slot);var d=worn?.Info;
            bool hot=Hit(x,y,202,73,()=>{
                wearSlot=slot;
                if(wearView==WearView.Owned&&wearSearch=="")ListOwned(p,true);
                else ShowWear(WearView.Catalogue);
            });
            bool active=(wearView==WearView.Catalogue||wearView==WearView.Owned&&oneSlot)&&slot==wearSlot&&wearSearch=="";
            SoftBox(x,y,202,73,active||hot?celadon:paperInset,16);
            if(active)SoftBox(x+2,y+21,3,31,jade,1);
            if(slot!=BodySlot.Weapon||d!=null||p.Path==Discipline.Body)PieceIcon(slot,d,x+30,y+37,62);
            else if(p.Path==Discipline.Spirit)PieceIcon(slot,null,x+30,y+37,62,Armory.Weapon(1,Armory.Staff,Affinity.Mana));
            else T(x+30,y+44,"—",21,mute,44,1);
            T(x+60,y+25,Armory.Slots[i]+(d==null?"":" · "+Ranks[d.Rank]),15,mute,103);
            T(x+60,y+55,d?.Name??(i!=0?"空位":p.Rank==0?"筑基后择道":p.Path==Discipline.Spell?"空手掐诀":p.Path==Discipline.Spirit?"仅限法杖":"体修兵器"),18,d==null?mute:d.Myth?jade:ink,worn?.Broken==true?92:138,0,true);
            if(worn!=null){
                Btn(x+166,y+5,31,26,"卸",()=>TogglePiece(p,worn),5,14);
                Bar(x+60,y+62,132,(float)worn.Durability/worn.Capacity,worn.Durability*10<worn.Capacity*3?red:jade);
                if(worn.Broken)T(x+175,y+54,"破损",14,red,42,1);
                if(hot)hint=$"{worn.Grade}阶 · 耐久 {worn.Durability}/{worn.Capacity}  "+WearSummary(worn.Bonus);
            }
        }
        Pattern? compare=null;WearBonus? previewBonus=null;
        if(p.ManualWear)Btn(341,595,144,36,"恢复自动择装",()=>{
            wearMessage=world.FreeWear(p)?"修士将自行挑选随身装备":"暂不能换装";
        },5,16);
        else T(484,620,p.Child?"成年后启用":"修士自动择装",16,mute,178,2);
        Line(76,641,410,rule);
        Line(76,741,410,rule);
        T(76,771,compare!=null?"查看 "+compare.Name+" 的单件属性，与此部位现有装备对比。":hint!=""?hint:wearView==WearView.Owned?"点击部位筛选随身装备，点「卸」取下。":"悬停右侧装备比较属性，点击「卸」收入随身。",15,ink,410);
        var forge=p.Shop.Forge;
        T(76,803,$"炼器熟练度  {forge.Skill} / 100      玄铁 {p.Bag.Ore}    兽皮 {p.Bag.Hide}",16,mute,409);
        string work=forge.Batch is {} b?$"{(p.Shop.Job==Vocation.Forge?"在制":"暂停")} · {b.Name}   {b.Done}/{b.Total} 工时":
            p.Shop.WearOrder is int key?"待打造 · "+Armory.All[key].Name:"常规装备可由本人打造";
        T(76,833,work,16,jade,288);
        if(!p.Child)Btn(367,810,116,32,"查看百工",()=>{Back();OpenKit(KitPage.Workbench);},5,15);

        bool search=wearSearch.Trim()!="";
        bool myth=!search&&wearView==WearView.Sets;
        if(!search&&wearView==WearView.Owned){OwnedGrid(p);return;}
        var bag=p.Bag.AttireItems;
        var options=myth?Armory.Set(wearRank).ToArray():Armory.Choices(wearRank,wearSlot,wearFocus);
        int count=search?wearResults.Length:options.Count;
        int pages=Math.Max(1,(count+9)/10);
        index=Math.Clamp(index,0,pages-1);
        if(search){
            T(550,167,"检索全册",26,jade,180,0,true);
            T(549,212,$"找到 {count} 件  ·  橙色为神话装备，右上角清除搜索。",17,mute,793);
            if(pages>1)Pager(count,10,1207,140);
        }else{
            T(548,163,myth?"五境神话":Armory.Slots[(int)wearSlot]+"图鉴",24,jade,168,0,true);
            for(int n=0;n<5;n++){
                int r=n;
                Btn(763+n*120,134,112,38,Ranks[r]+(r>p.Rank?" · 未达":""),()=>{
                    wearRank=r;wearMessage="";
                },r==wearRank?1:0,16);
            }
            if(myth){
                int on=0,available=options.Count(d=>Armory.Allows(p,d));
                for(int s=0;s<10;s++)if(p.Wearing((BodySlot)s)?.Info is {Myth:true} d&&d.Rank==wearRank)on++;
                T(548,213,Armory.Sets[wearRank]+"   "+on+" / "+available,21,red,236,0,true);
                T(804,211,wearRank==0?"炼气套装不含武器":available==options.Count?"含适用武器":"仅计适用部件，武器栏不变",16,mute,277);
                string stop=world.SetBlock(p,wearRank);
                if(stop!=""||on==available)T(1352,210,on==available?"已穿齐此套":stop,16,jade,286,2);
                else Btn(1085,183,267,40,"天赐并穿上适用部件",()=>{
                    wearMessage=world.GrantSet(p,wearRank)?"已穿上「"+Armory.Sets[wearRank]+"」适用部件，换下的装备已收好。":"当前无法穿上此套装备";
                },2,17);
            }else{
                T(548,211,"主属性",17,mute,150);
                for(int n=0;n<4;n++){
                    var f=(Affinity)n;
                    Btn(763+n*150,184,142,38,Armory.Focuses[n],()=>{wearFocus=f;wearMessage="";},wearFocus==f?1:0,17);
                }
            }
        }
        Fill(540,237,817,37,paperInset);
        T(558,262,"名称",16,ink);
        bool showTrial=false,weaponPage=!search&&!myth&&wearSlot==BodySlot.Weapon;
        T(735,262,search?"境界":weaponPage?"流派":"部位",16,ink);
        int StatX(int i)=>i switch{0=>820,1=>897,2=>983,_=>1088};
        for(int i=0;i<4;i++)T(StatX(i),262,i==2?"灵力上限":Armory.Focuses[i],15,ink,106,1);
        T(1255,262,"穿戴与获取",16,ink,178,1);
        string hover="";
        if(count==0)T(948,502,search?"全册中没有相符的装备。":"炼气期使用法器和符箓。选上方「筑基」或更高境界查看兵器。",20,mute,730,1);
        for(int j=0;j<10&&index*10+j<count;j++){
            int at=index*10+j,y=276+50*j;
            Wearable? held=null;
            var d=search?wearResults[at]:options[at];
            if(bag!=null)held=p.Wearing(d.Slot) is {} w&&w.Key==d.Key?w:bag.Find(g=>g.Key==d.Key);
            bool on=held?.Equipped==true;
            bool hot=new Rect2(540,y,817,50).HasPoint(pointer);
            if(hot||on)Fill(540,y,817,49,on?celadon:paperInset);
            else if(j%2==0)Fill(540,y,817,49,new Color(line,.13f));
            if(hot)Fill(540,y+1,3,47,jade);
            else if(d.Myth)Fill(540,y+9,3,31,red);
            Line(540,y+49,817,line);
            PieceIcon(d.Slot,d,565,y+24,47);
            bool arrow=d.Slot==BodySlot.Weapon&&d.Style==Armory.Bow;
            int titleY=y+(arrow?20:31);
            if(!p.Child&&d.Slot==BodySlot.Weapon){
                if(!showTrial)T(608,262,"点武器试招",14,jade);
                showTrial=true;
                bool showing=Hit(540,y,188,49,()=>StartDemonstration(d));
                Line(590,titleY+5,Math.Min(130,Measure(d.Name,18)),showing?red:mute);
            }
            T(590,titleY,d.Name,18,d.Myth?red:ink,136,0,true);
            string category=search?Ranks[d.Rank]:weaponPage?d.Style==Armory.Staff?"灵修":"体修":Armory.Slots[(int)d.Slot];
            T(751,titleY-1,category,15,mute,62,1);
            if(arrow)T(590,y+42,BowCaption(BowSpec.For(d)),14,d.Myth?red:jade,204);
            var effect=held?.Bonus??d.Bonus;
            for(int n=0;n<4;n++)T(StatX(n),y+30,WearStat(effect,n),15,
                d.Myth?red:n==(int)d.Focus?jade:mute,n==3?119:n==2?98:80,1);
            string stop=world.ChangeBlock(p,d.Slot,on?null:d,on?null:held);
            if(hot){
                if(!on){compare=d;previewBonus=effect;}
                hover=held!=null?$"{d.Name} · {held.Grade}阶 · 耐久 {held.Durability}/{held.Capacity} · {Armory.Origins[(int)held.Source]} · {(held.Source==WearSource.Crafted?"制作者":"初主")} {world.Who(held.FirstOwner)} · 编号 {held.Id}":
                    $"{Ranks[d.Rank]} · {Armory.Slots[(int)d.Slot]}  /  "+(d.Myth?"神话 · "+Armory.Sets[d.Rank]:"主"+Armory.Focuses[(int)d.Focus]);
                if(stop==""&&!on&&p.Wearing(d.Slot) is {} prior)hover+="    将替换 "+prior.Info.Name;
                if(d.Slot==BodySlot.Weapon&&stop!=Armory.Restriction(d))hover+="   ·   "+Armory.Restriction(d);
                if(stop!="")hover+="   ·   "+stop;
            }
            void ForgeButton(int x,int width,bool wearable){
                bool active=forge.Batch?.WearKey==d.Key&&p.Shop.Job==Vocation.Forge;
                bool ordered=p.Shop.WearOrder==d.Key;
                if(hot&&pointer.X>=1154){
                    string block=world.ForgeBlock(p,d);
                    var (ore,hide)=World.ForgeCost(d);
                    string status=ordered?"点击待制取消安排":block!=""?block:
                        !wearable?"制成后收入随身，可转赠":(p.Shop.Job==Vocation.Forge?"":"转为炼器师，")+"缺料时尝试购入";
                    hover=active?$"{d.Name}  ·  已投料，完成 {forge.Batch!.Done}/{forge.Batch.Total} 工时":
                        $"{d.Name}  ·  玄铁 {ore}   兽皮 {hide}   {world.ForgeTurns(d)} 工时   成功率 {world.ForgeChance(p,d)}%    "+status;
                    int price=world.WearPrice(d);
                    if(wearable&&price>p.Available&&pointer.X<1246)hover+=$"   购入还差 {price-p.Available} 石";
                }
                Btn(x,y+8,width,33,active?"在制":ordered?"待制":"打造",()=>{
                    if(active){wearMessage="已开工，进入百工可停工或查看进度。";return;}
                    if(ordered){if(world.CancelCommission(p))wearMessage="已取消指定打造，恢复自主选材。";return;}
                    string block=world.ForgeBlock(p,d);
                    if(block!=""){wearMessage=block;return;}
                    if(world.CommissionWear(p,d))wearMessage="已安排打造"+d.Name+"。"+(wearable?
                        "修士抵达此地后会择机开工，已投料的旧件优先完成。":"此兵器本人无法穿戴，制成后收入随身。");
                },active||ordered?3:0,15);
            }
            if(stop!=""&&!p.Child&&d.Slot==BodySlot.Weapon&&d.Rank<=p.Rank&&p.Encounter==null&&!Armory.Allows(p,d)){
                T(1220,y+30,stop,15,mute,130,1);
                if(!d.Myth&&held==null)ForgeButton(1291,61,false);
            }
            else if(stop!="")T(1261,y+30,d.Rank>p.Rank?"须达"+Ranks[d.Rank]:p.Child?"成年后穿戴":p.Encounter!=null?"交手中":stop.StartsWith("靠此")?"续命中":stop,15,mute,178,1);
            else if(held!=null)Btn(1181,y+8,169,33,on?"已穿戴  ·  卸下":"随身  ·  穿上",()=>TogglePiece(p,held),on?0:1,15);
            else{
                void Obtain(bool gift){
                    int price=world.WearPrice(d);
                    wearMessage=world.AcquireWear(p,d,gift)?(gift?"天赐":$"花费 {price} 灵石，购入")+d.Name+"并穿上，已改为手动穿戴。":"未能取得";
                }
                if(!d.Myth){
                    int price=world.WearPrice(d);
                    if(price<=p.Available)Btn(1155,y+8,87,33,$"购 {price} 石",()=>Obtain(false),1,14);
                    else T(1198,y+30,$"{price} 石",15,mute,87,1);
                    ForgeButton(1247,50,true);
                }
                Btn(d.Myth?1181:1302,y+8,d.Myth?169:48,33,d.Myth?"天赐并穿上":"天赐",()=>Obtain(true),d.Myth?2:0,15);
            }
        }
        DrawWearTotals(p,compare,previewBonus);
        string tip=p.Child?"未成年可保管遗物，成年后方可穿戴。":p.Encounter!=null?"交手和追逃途中暂不能换装。":
            showTrial?"体修用刀枪等兵器，灵修用法杖，法修空手掐诀。在「随身」中点「整备」强化、维修或回收。":
            "购入、天赐可直接穿上。悬停看打造用料和工时。在「随身」中点「整备」强化、维修或回收。";
        if(wearMessage!="")T(548,800,wearMessage,15,jade,802);
        T(548,wearMessage==""?817:831,hover!=""?hover:tip,16,hover!=""?ink:jade,802);
    }
    // Compare effective attributes, including different copies of the same design.
    void DrawWearTotals(Actor p,Pattern? preview,WearBonus? previewBonus){
        var old=preview==null?null:p.Wearing(preview.Slot);
        bool comparing=preview!=null;
        T(76,623,comparing?"同部位对比":"穿戴合计",21,jade,146,0,true);
        if(comparing)T(199,622,old?.Info.Name??"空位",16,mute,131);
        var before=comparing?old?.Bonus??default:p.Benefits;
        var after=previewBonus??before;
        for(int i=0;i<4;i++){
            int x=76+i%2*211,y=667+i/2*47;
            T(x,y,i==2?"灵力上限":Armory.Focuses[i],15,mute);
            var s=WearStat(before,i);
            T(x+195,y,comparing||s=="—"?s:"+"+s,17,comparing?mute:jade,125,2);
            if(!comparing)continue;
            var delta=after-before;
            int diff=i switch{0=>delta.Attack,1=>delta.Defense,2=>delta.Mana,_=>delta.Months};
            string next=WearStat(after,i);
            var color=diff==0?mute:diff>0?jade:red;
            string label=diff==0?"相同":diff>0?"提升":"降低";
            T(x,y+20,label,14,color);
            T(x+195,y+20,"→  "+next,16,color,145,2);
        }
    }
}
