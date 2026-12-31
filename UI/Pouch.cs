using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    int pouchGroup;
    bool copyWriting;
    static readonly string[] pouchTabs=["全部","丹药","器物","符箓","图谱","书卷","材料"];
    readonly record struct PouchRow(int Group,string Name,string Note,Holding Decision,bool Fixed,
        Gear? Gear=null,Manuscript? Copy=null,int Drug=-1,ArrayBook? Volume=null,SecretArt Manual=SecretArt.None,Design? Plan=null){
        public bool SplitStock=>Drug>=0||Group==6&&!Fixed||Decision.ForGift>0;
    }
    static string StockIntent(Holding plan)=>$"自留 {plan.Kept:N0}    愿售 {plan.Offered:N0}    留赠 {plan.ForGift:N0}";
    static string StockMotive(Actor p,Holding plan){
        string reason=plan.Reason;
        if(p.Withhold&&(plan.Selling||plan.ForGift>0))reason+="\n寄售和见面赠礼已暂停。";
        else if(plan.ForGift>0)reason+="\n留赠的物品等见面后再酌情相送。";
        return reason;
    }
    readonly List<PouchRow> pouchRows=new();
    void OpenPouch(int group=0){
        part=9;index=0;pouchGroup=group;copyWriting=false;pouchSelection=null;
    }
    void GatherPouch(Actor p){
        var b=p.Bag;var view=world.Appraise(p);
        pouchRows.Clear();
        void Add(int group,string name,string note,Holding decision,bool bound=false,Gear? gear=null,Manuscript? copy=null,Design? plan=null){
            if(decision.Count>0&&(pouchGroup==0||pouchGroup==group))
                pouchRows.Add(new(group,name,note,decision,bound,gear,copy,Plan:plan));
        }
        Add(1,"筑基丹",p.Refining?"已服足一份，余丹在囊":p.Rank==0?$"筑基需 {world.PillCount(p)} 颗":"筑基用丹药",view.Pills());
        if(b.Medicines is {Count:>0})for(int k=0;k<Medicine.Count;k++){
            int group=k<Medicine.Spring?6:1;
            if(pouchGroup!=0&&pouchGroup!=group)continue;
            if(world.MedicineStock(p,k) is {Count:>0} plan)
                pouchRows.Add(new(group,Medicine.Names[k],Medicine.Notes[k],plan,false,Drug:k));
        }
        if(b.Arrays!=null&&pouchGroup is 0 or 5)foreach(var v in b.Arrays){
            bool listed=world.ArrayOffer(p,v);
            string note=(v.Copy?"抄本":v.Copied?"原本 · 已抄":"原本 · 可抄一次")+" · "+v.Price+" 灵石";
            pouchRows.Add(new(5,"《"+v.Title+"》",note,new(1,listed?0:1,listed?"已在本界交易行寄售":"可在本宗藏书阁查看贡献条件"),false,Volume:v));
        }
        if(b.SecretCopies!=null&&pouchGroup is 0 or 5)foreach(var book in World.Manuscripts){
            long count=b.CopiesOf(book.Art);
            if(count==0)continue;
            long offered=world.OfferedManuals(p,book.Art);
            string state=p.Reading(book.Art)!=null?"研习中":p.Knows(book.Art)?"已悟透":"待研习";
            pouchRows.Add(new(5,"《"+book.Name+"》卷册","天阶秘籍 · "+state,
                new(count,count-offered,offered>0?"余卷可寄售":"留待研习或传承"),false,Manual:book.Art));
        }
        // Reading a copy credits its actual scribe. Keep different sources selectable.
        if(b.Copies.Count>0&&(pouchGroup is 0 or 5))foreach(var copies in b.Copies.GroupBy(c=>c.Law)){
            var law=world.Laws[copies.Key];
            var plan=view.Copies(copies.Key,copies.Count());
            // A stack shares a scribe. Kept copies follow the original order, even
            // if the same scribe's copies are interleaved with other people's.
            var bySource=copies.Select((item,position)=>(item,position)).GroupBy(r=>r.item.Source);
            foreach(var stack in bySource)
                Add(5,"《"+law.Name+"》",law.Category+" · "+world.Who(stack.Key)+"抄",
                    new(stack.Count(),stack.LongCount(r=>r.position<plan.Kept),plan.Reason),copy:stack.First().item);
        }
        if(pouchGroup is 0 or 2){
            // Worn pieces first, in slot order. Each physical item appears just once.
            void Piece(Gear g){
                string effect=g.Info.Law!=null?g.Info.Effect+$" · 储灵 {g.Charge}/{g.Capacity}":(g.Info.Slot==GearSlot.Attack?"伤害":"抵挡")+$" {g.FixedPower} · 储灵 {g.Charge}/{g.Capacity}";
                Add(2,g.Title,effect,view.Equipment(g),g.Equipped,g);
            }
            for(int i=0;i<2;i++)if(b.Worn((GearSlot)i) is {} worn)Piece(worn);
            foreach(var g in b.Gear)if(!g.Equipped)Piece(g);
            Add(2,"青锋剑","飞剑 · "+world.I("swordRange")+" 格",view.Flight(false));
            Add(2,"渡云舟","飞舟 · "+world.I("boatRange")+" 格",view.Flight(true));
        }
        foreach(var stack in b.Papers)
            Add(3,stack.Title,Formula.All[(int)stack.Kind].Effect,view.Paper(stack));
        for(int i=0;i<b.Drawings.Length;i++){
            if(b.Drawings[i]==0)continue;
            var f=Formula.All[i];
            Add(4,f.Law!=null?Formula.PlanNames[i]:f.Name+(f.Job==Vocation.Scribe?"符谱":"图纸"),f.Job==Vocation.Scribe?"制符":"炼器",
                view.Drawing((Design)i,b.Drawings[i]),plan:(Design)i);
        }
        if(b.SkyStones is {Count:>0} stones)
            Add(6,"补天石",World.SecretRealmsEnabled?"每枚补一灵根":"暂不可用",
                new(stones.Count,stones.Count,World.SecretRealmsEnabled?"在秘境页可补根或赠予同地修士":"已保存在行囊中"),true);
        if(pouchGroup is 0 or 6)for(int i=0;i<Exchange.SupplyCount;i++)
            Add(6,World.SupplyNames[i],i<2?"炼器":i==4?"制符":"制符与抄录",world.SupplyStock(p,i));
        Add(6,"木料","宗门营建用材",new(b.Timber,b.Timber,"可带去营建或存入宗门库房"),true);
    }
    void PouchSeal(float x,float y){
        Vector2 At(int dx,int dy)=>new(x+dx,y+dy);
        DrawCircle(At(0,0),19,jade);
        var silk=new Color("ead49a");
        DrawColoredPolygon([At(-6,-12),At(0,-10),At(6,-12),At(4,-6),At(-4,-6)],silk);
        DrawColoredPolygon([At(-4,-4),At(4,-4),At(10,3),At(9,8),At(5,11),At(-5,11),At(-9,8),At(-10,3)],silk);
        DrawPolyline([At(-11,-2),At(-5,-5),At(5,-5),At(12,-1),At(12,6)],new Color("c98257"),1.7f,true);
        DrawCircle(At(0,4),3.4f,jade);DrawRect(new Rect2(At(-1,3),new(2,2)),silk);
    }
    static int PouchPerPage=>bagGrid.Capacity;
    const int CopyPerPage=5;
    PouchRow? pouchSelection;
    static bool SameStack(PouchRow a,PouchRow b)=>a.Group==b.Group&&a.Name==b.Name&&
        a.Gear==b.Gear&&a.Volume==b.Volume&&a.Copy?.Law==b.Copy?.Law&&a.Copy?.Source==b.Copy?.Source;
    static string PouchCaption(Actor p,PouchRow row){
        if(row.Gear is {Equipped:true} gear)
            return ((p.Shop.Pinned&(1<<(int)gear.Info.Slot))!=0?"指定佩戴":"已佩戴")+" · "+row.Note;
        return row.SplitStock&&!p.Child?StockIntent(row.Decision):row.Note;
    }
    void PouchHint(Actor p,PouchRow row){
        var plan=row.Decision;
        string details;
        if(row.Gear is {} g){
            details=PouchCaption(p,row)+"\n"+g.Info.Effect+" · "+plan.Reason+
                $"\n每次消耗 {world.GearCost(g)} 点储灵\n每月恢复 {world.I("gearRegen")} 点\n1 灵石可补 {world.I("stoneCharge")} 点";
            if(g.Ready>world.Tick)details+=$"\n冷却至{Date(g.Ready)}";
            if(g.Maker!=0)details+=$"\n由{world.Who(g.Maker)}炼制";
        }else details=row.Note+"。\n"+(row.SplitStock?StockMotive(p,plan):plan.Reason);
        string division=row.Fixed||p.Child?"":row.SplitStock?StockIntent(plan):$"留用 {plan.Kept:N0}    愿售 {plan.Offered:N0}";
        if(division.Length>21&&Measure(division,15)>302){
            details+=$"\n自留 {plan.Kept}\n愿售 {plan.Offered}";
            if(row.SplitStock)details+=$"\n留赠 {plan.ForGift}";
            division="";
        }
        ProfileNote(row.Name, $"共 {plan.Count:N0}    "+details,division,11);
    }
    void ProfilePouch(Actor p){
        const int x=DetailX,y=DetailY,end=DetailEnd,w=DetailWidth;
        PouchSeal(x+21,y+33);
        T(x+49,y+42,copyWriting?"抄录所学":"储物袋",24,jade,-1,0,true);
        if(copyWriting){
            Btn(end-99,y+15,99,35,"返回储物袋",()=>OpenPouch(5),0,16);
            CopyArts(p);return;
        }
        GatherPouch(p);
        if(!p.Child){
            Btn(end-302,y+15,81,35,"药庐 U",()=>OpenMedicine(p),0,16);
            if(world.Wild&&pouchGroup==6)Btn(end-213,y+15,116,35,"山野物产",()=>OpenProduce(p),0,16);
            if(p.Shop.Pinned!=0&&pouchGroup is 0 or 2)
                Btn(end-213,y+15,116,35,"自动佩戴",()=>{
                    Notice(world.AutoEquip(p)?"攻防法器已恢复自动择优":"交战时无法更换法器");
                },0,16);
            if(p.Arts.Count>0)
                Btn(end-88,y+15,88,35,"抄录所学",()=>{copyWriting=true;index=0;},0,16);
        }
        if(pouchGroup==0&&pouchRows.Count==0){
            index=0;
            Line(x,y+66,w,line);
            T(DetailCenter,y+253,"储物袋中暂无物品",18,mute,w,1);
            return;
        }
        for(int i=0;i<pouchTabs.Length;i++){
            int group=i,left=x+i*62;
            bool on=pouchGroup==i,hot=Hit(left,y+62,58,40,()=>OpenPouch(group));
            T(left+29,y+89,pouchTabs[i],17,on?jade:hot?jade:mute,58,1,true);
            if(on)Fill(left+7,y+101,44,2,jade);
        }
        Line(x,y+104,w,line);
        Pager(pouchRows.Count,PouchPerPage,DetailCenter,829);
        if(pouchRows.Count==0){
            pouchSelection=null;
            T(DetailCenter,y+260,"暂无这类物品",18,mute,w,1);return;
        }
        PouchRow? active=null;
        for(int slot=0;slot<PouchPerPage;slot++){
            int i=index*PouchPerPage+slot;
            if(i>=pouchRows.Count)break;
            var row=pouchRows[i];
            bool chosen=pouchSelection is {} old&&SameStack(old,row);
            if(chosen)active=row;
            if(ItemSlot(bagGrid,slot,row.Name,row.Decision.Count,chosen,true,()=>{
                pouchSelection=row;
                if(IsPouchBook(row))InspectPouchBook(p,row);
            },row.Gear?.Equipped==true))PouchHint(p,row);
        }
        // Rebind to the current stack after a sale or a change of equipment.
        pouchSelection=active;
        if(active is not {} item)return;
        Line(x,774,w,line);
        T(x+3,797,item.Name+"  × "+item.Decision.Count.ToString("N0"),18,ink,306,0,true);
        T(x+3,820,PouchCaption(p,item),15,mute,310);
        if(!p.Child)PouchAction(p,item,782);
    }
    void PouchAction(Actor p,PouchRow row,int y){
        const int end=DetailEnd;
        void ActionButton(string caption,Action run)=>Btn(end-109,y,109,38,caption,run,1,16);
        void State(string text)=>T(end-7,y+25,text,16,mute,105,2);
        if(row.Manual!=SecretArt.None||row.Plan!=null){
            ActionButton(row.Plan!=null?"查看图谱":"查看秘籍",()=>InspectPouchBook(p,row));
        }else if(row.Volume is {} v){
            if(world.MemberOf(p) is {} court&&world.CanDonateArray(p,court,v))
                ActionButton("献书",()=>Notice(world.DonateArray(p,court,v)?"阵法书已入阁，酬金见公账":"暂不可献书"));
            else if(!v.Copied)ActionButton("誊抄",()=>Notice(world.CopyArray(p,v)?"誊抄一卷，已收入储物袋":"当前无法誊抄"));
            else State(v.Copy?"抄本":"已誊抄");
        }else if(row.Drug>=0){
            ActionButton(row.Group==1?"查药服用":"查药材",()=>OpenMedicine(p,2,drug:row.Drug));
        }else if(row.Group==1&&p.Rank==0){
            if(p.Refining){State("炼化中");return;}
            if(world.MissingPills(p)>0){State($"缺 {world.MissingPills(p)} 颗");return;}
            ActionButton("炼化",()=>{
                if(world.UsePills(p)){part=index=0;Notice("已服用随身筑基丹");}
                else Notice(world.MissingPills(p)>0?"随身丹药不足，请先补齐":world.PillBlock(p));
            });
        }else if(row.Copy is {} copy){
            var law=world.Laws[copy.Law];
            if(p.Arts.Contains(law.Id))State("已习得");
            else if(p.Studying(law.Id) is {NeedsTeacher:false})State("研习中");
            else if(!world.CanStudy(p,law))State("暂不可学");
            else ActionButton("研读",()=>{
                if(!world.ReadCopy(p,copy)){Notice("须本人空闲、未学过且符合流派和境界");return;}
                Notice(law.TimedStudy?"已开始研习《"+law.Name+"》":"已习得"+law.Name);
            });
        }else if(row.Gear is {} g){
            if(g.Equipped){
                if(g.Charge<g.Capacity)ActionButton("补灵 · 1 石",()=>Notice(world.Recharge(p,g)?"已补充法器储灵":"灵石不足或储灵已满"));
            }else if(!World.Fits(p,g.Info))State(g.Info.Limit);
            else ActionButton("佩戴",()=>Notice(world.Wear(p,g)?"已指定"+g.Info.Name:"暂时无法佩戴"));
        }
    }
    void CopyArts(Actor p){
        const int x=DetailX,y=DetailY,end=DetailEnd;
        var b=p.Bag;
        T(x,y+90,"每卷耗一纸一墨",17,mute);
        T(end,y+90,$"符纸 {b.Sheets}    灵墨 {b.Ink}",17,ink,245,2);
        Line(x,y+104,DetailWidth,line);
        Pager(p.Arts.Count,CopyPerPage,DetailCenter,829);
        if(p.Arts.Count==0)T(DetailCenter,y+260,"尚未学会功法",17,mute,DetailWidth,1);
        for(int i=index*CopyPerPage;i<Math.Min(p.Arts.Count,(index+1)*CopyPerPage);i++){
            int top=y+111+i%CopyPerPage*68;
            int id=p.Arts[i];var law=world.Laws[id];
            ItemIcon(law.Name,x+19,top+33,45,true);
            T(x+42,top+27,"《"+law.Name+"》",19,ink,267,0,true);
            T(x+49,top+51,law.Category+(law.PrivateTeaching?"":$"  ·  余 {law.CopiesLeft}/{Law.CopyLimit} 次"),15,mute,259);
            if(law.PrivateTeaching)T(end,top+39,"师徒私授",16,mute,109,2);
            else if(law.CopiesLeft==0)T(end,top+39,"抄录已满",16,mute,109,2);
            else Btn(end-109,top+14,109,38,"抄一卷",()=>{
                if(!world.WriteCopy(p,id)){Notice("需在地点闲时，备好一纸一墨");return;}
                OpenPouch(5);
                GatherPouch(p);
                int slot=pouchRows.FindIndex(r=>r.Copy is {} c&&c.Law==id&&c.Source==p.Id);
                if(slot>=0){index=slot/PouchPerPage;pouchSelection=pouchRows[slot];}
                Notice("抄本已收入储物袋");
            },1,16);
            Line(x,top+66,DetailWidth,line);
        }
    }
}
