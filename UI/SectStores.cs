using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    enum StockType { Item, Pill, Stones }
    record StockRow(string Title,string Detail,string Action,Func<bool>? Move,bool Withdraw=false,long Count=1,StockType Type=StockType.Item);
    (string Name,string Detail)? storeSelection;
    void StoreSlots(Sect s,Actor? p,List<StockRow> rows,string block,bool issue){
        int per=hallGrid.Capacity;
        Pager(rows.Count,per,875,754);
        int start=index*per,shown=Math.Min(per,rows.Count-start);
        if(shown==0){
            storeSelection=null;
            T(875,509,"此处暂无物品",20,mute,770,1);return;
        }
        int current=rows.FindIndex(start,shown,r=>storeSelection==(r.Title,r.Detail));
        if(current<0)current=start;
        var row=rows[current];
        storeSelection=(row.Title,row.Detail);
        for(int j=0;j<per;j++){
            if(j>=shown)break;
            var item=rows[start+j];
            if(ItemSlot(hallGrid,j,item.Title,item.Count,current==start+j,false,()=>storeSelection=(item.Title,item.Detail)))
                Hint(item.Title+"  × "+item.Count.ToString("N0"),item.Detail);
        }
        Line(467,680,814,line);
        T(470,706,row.Title+"  × "+row.Count.ToString("N0"),19,ink,364,0,true);
        T(470,733,row.Detail,16,mute,366);
        void Transfer(string label,Func<bool>? move,int x,int width){
            if(move==null){T(x+width/2,718,label,16,jade,width,1);return;}
            Btn(x,690,width,42,label,()=>{
                if(block!=""){Notice(block);return;}
                bool ok=move();
                Notice(ok?row.Title+"  ·  "+label+"成功":issue&&p!=null&&s.Elders.Contains(p.Id)?"本次未获准或条件不足，请查公账":"当前条件不符，无法办理");
            },block==""?1:0);
        }
        if(row.Type==StockType.Stones&&row.Move!=null&&s.WildCourt&&p!=null){
            long limit=issue?Math.Min(world.Spendable(s),int.MaxValue-p.Stones):p.Available;
            long first=Math.Min(issue?world.Spendable(s):p.Available,10);
            var amounts=new long[]{100,1000,limit}.Distinct().Where(n=>n>first&&n<=limit).ToArray();
            int x=1278-108*(1+amounts.Length);
            Transfer(row.Action,row.Move,x,101);
            foreach(long n in amounts){
                x+=108;
                string verb=issue?s.Elders.Contains(p.Id)?"申请":"领取":"存入";
                Transfer(verb+(n==limit?"全部":n.ToString()),()=>world.MoveMaterial(s,p,5,!issue,n),x,101);
            }
        }else{
            if(issue&&row.Type==StockType.Pill)Transfer(p!=null&&s.Elders.Contains(p.Id)?"申请并炼化":"领用并炼化",()=>world.IssuePills(s,p!),953,150);
            Transfer(row.Action,row.Move,1124,151);
        }
    }
    void StockRows(Sect s,Actor? p,string hint,List<StockRow> rows){
        bool issue=hallTab==2&&hallMode==0;
        string block=issue?world.WithdrawalBlock(s,p):world.StockBlock(s,p);
        if(block!=""&&rows.Any(r=>r.Withdraw)&&world.WithdrawalBlock(s,p)=="")hint="在外可远程领用实物，研读与交存须本人回宗。";
        else if(block!="")hint=block;
        T(466,322,hint,16,block==""?mute:red,815);
        if(hallTab==2&&hallMode is 0 or 1){StoreSlots(s,p,rows,block,issue);return;}
        Pager(rows.Count,6,875,754);
        if(rows.Count==0)T(875,509,"此处暂无物品",20,mute,770,1);
        int y=342;
        foreach(var row in rows.Skip(index*6).Take(6)){
            int inset=ItemIcon(row.Title,488,y+29,44)?45:0;
            T(468+inset,y+34,Short(row.Title,17),19,ink,336-inset,0,true);
            T(816,y+33,Short(row.Detail,18),16,mute,306);
            string denied=row.Withdraw?world.WithdrawalBlock(s,p):block;
            if(row.Move!=null)Btn(1124,y+9,151,37,row.Action,()=>{
                if(denied!=""){Notice(denied);return;}
                bool ok=row.Move();
                Notice(ok?row.Title+"  ·  "+row.Action+"成功":(issue||row.Withdraw)&&p!=null&&s.Elders.Contains(p.Id)?"本次未获准或条件不足，请查公账":"当前条件不符，无法办理");
            },denied==""?1:0);
            else T(1200,y+34,row.Action,16,jade,152,1);
            Line(466,y+60,812,line);y+=66;
        }
    }
    void StorePage(Sect s,Actor? p){
        HallModes("库房领用","行囊入库","回收遗物");
        List<StockRow> rows=new();
        if(hallMode==2){
            if(world.Estates.TryGetValue(s.Site,out var drops))foreach(var e in drops){
                if(World.NoLooseGoods(e)&&e.Bag.Copies.Count==0&&e.Bag.Drawings.All(n=>n==0))continue;
                bool noShelf=!s.Has(Hall.Library)&&(e.Bag.Copies.Count>0||e.Bag.Drawings.Any(n=>n>0)),locked=noShelf&&World.NoLooseGoods(e);
                rows.Add(new(world.Who(e.Owner)+"的遗物",noShelf?"图谱与抄本留在原地":$"法器 {e.Bag.Gear.Count} 件  灵石 {e.Stones} 枚",
                    locked?"待藏书阁落成":"回收入宗",locked?null:()=>world.Reclaim(s,p!,e)));
            }
            StockRows(s,p,"图谱和抄本归阁，穿戴装备与放不下的丹药留在原地，可由修士个人拾取。",rows);return;
        }
        bool deposit=hallMode==1;
        var b=deposit?p?.Bag:s.Stock;
        bool ask=!deposit&&p!=null&&s.Elders.Contains(p.Id);
        string action=deposit?"存入":ask?"申请":"领取";
        int pills=deposit?p?.Bag.Pills??0:s.Pills;
        if(pills>0)rows.Add(new("筑基丹","单颗可随身交易，炼化按灵根领用",action+"一颗",()=>world.MovePill(s,p!,deposit),Count:pills,Type:StockType.Pill));
        if(b!=null){
            if(b.Medicines is {Count:>0} meds)
                foreach(var batch in meds.GroupBy(u=>(u.Kind,u.Maker,u.Map,u.Cell,u.Tick,u.Formula))){
                    var drug=batch.First();
                    rows.Add(new(Medicine.Names[drug.Kind],"#"+drug.Id+" · "+world.DrugSource(drug),action+"一份",
                        ()=>world.MoveDrug(s,p!,drug,deposit),!deposit,batch.Count()));
                }
            string[] names=["玄铁","兽皮","符纸","灵墨","符笔","灵石","木料"];
            long[] counts=[b.Ore,b.Hide,b.Sheets,b.Ink,b.Brushes,deposit?p!.Available:s.Stones,b.Timber];
            for(int i=0;i<counts.Length;i++){
                if(counts[i]==0)continue;
                if(i==5&&!deposit&&p!=null&&(world.WithdrawalBlock(s,p,true)!=""||s.WildCourt&&world.Spendable(s)==0)){
                    rows.Add(new("灵石","公库灵石",s.Direct.ContainsKey(p.Id)?"仅限实物":"暂无可领",null,Count:counts[i]));continue;
                }
                int k=i;long n=Math.Min(i==5&&!deposit&&s.WildCourt?world.Spendable(s):counts[i],i is 5 or 6?10:1);
                string detail=i==5?(deposit?"已扣除个人预留":$"可用 {world.Spendable(s):N0}，已扣预留"):deposit?"行囊材料":"公库材料";
                rows.Add(new(names[i],detail,action+" "+n,()=>world.MoveMaterial(s,p!,k,deposit,n),Count:counts[i],Type:i==5?StockType.Stones:StockType.Item));
            }
            if(s.WildCourt&&b.AttireItems is {} pieces)foreach(var item in pieces)if(!item.Equipped)
                rows.Add(new(item.Info.Name,$"{Lore.Ranks[item.Info.Rank]} · {(item.Info.Slot==BodySlot.Weapon?Armory.Restriction(item.Info):Armory.Slots[(int)item.Info.Slot])}   #{item.Id}",action,()=>world.MoveWear(s,p!,item,deposit)));
            if(s.WildCourt&&b.SkyStones is {} gems)foreach(long id in gems)
                rows.Add(new("补天石","编号 "+id,action,()=>world.MoveSkyStone(s,p!,id,deposit)));
            foreach(var g in b.Gear)if(!g.Equipped)
                rows.Add(new(g.Title,$"编号 {g.Id}  储灵 {g.Charge}/{g.Capacity}",action,()=>world.MoveGear(s,p!,g,deposit)));
            foreach(var stack in b.Papers)
                rows.Add(new(stack.Title,"成叠存取",action+"整叠",()=>world.MovePaper(s,p!,stack,deposit),Count:stack.Count));
            foreach(bool boat in new[]{false,true})foreach(int id in boat?b.Boats:b.Swords)
                rows.Add(new(boat?"渡云舟":"青锋剑","编号 "+id,action,()=>world.MoveFlight(s,p!,id,boat,deposit)));
        }
        StockRows(s,p,deposit?"仅列随身材料与闲置物品。图纸、符谱和秘籍请交藏书阁。":ask&&world.Get(s.Leader) is {} leader?$"宗主 {leader.Name} · {Lore.Types[leader.Type]} · {leader.Temper.Name}   同意意愿 {world.Approval(leader)}% · 驳回后 {world.I("requestWait")} 个月再请":p!=null&&s.Direct.ContainsKey(p.Id)?"亲传可远程领取实物，不能领取公库灵石。":"公产不参与交易。单颗领取后归个人，亦可直接领取整份炼化。",rows);
    }
    void ShelvesPage(Sect s,Actor? p){
        HallModes("藏本","抄录秘籍","图谱","收录本传");
        List<StockRow> rows=new();
        if(hallMode==0){
            if(s.Formation is {} f){
                string state=f.Grade==0?"布阵中":f.Alive==0?"已破阵":world.ArrayActive(s)?"战时封阵":"聚灵中";
                rows.Add(new("宗门大阵 · "+(f.Grade==0?f.Project:f.Grade)+"阶  "+state,"装置 "+f.Alive+"/4  修炼 ×"+f.Yield.ToString("0.00")+(f.Rooted?"  青木阵心":""),
                    f.Project>0?(world.WarOf(s)==null?"营建余":"停工余")+f.Months+"月":"减伤 "+world.ArrayReduction(s).ToString("0.#%"),null));
            }
            foreach(var entry in s.ArrayLibrary.Values){
                var v=entry.Book;
                rows.Add(new("《"+v.Title+"》","献书 · "+world.Who(entry.Donor),
                    entry.Due==0?"已结清":"欠"+world.Who(entry.Creditor)+entry.Due+"石",null));
            }
            if(p?.Bag.Arrays!=null)foreach(var v in p.Bag.Arrays){
                bool known=s.ArrayLibrary.ContainsKey(v.Grade);
                rows.Add(new("《"+v.Title+"》",(v.Copy?"随身抄本":"随身原本")+" · 酬"+v.Price+"石",
                    known?"已有同阶":v.Copied&&!v.Copy?"抄录已满":"献书入阁",
                    known||v.Copied&&!v.Copy?null:()=>world.DonateArray(p,s,v)));
            }
            foreach(var (id,copyist) in s.Scrolls){
                bool knows=p?.Arts.Contains(id)==true,can=p!=null&&world.CanStudy(p,world.Laws[id]);
                rows.Add(new("《"+world.Laws[id].Name+"》","抄录人  "+world.Who(copyist),knows?"已习得":can?"研读":p?.Studying(id)!=null?"研习中":"流派或境界不合",
                    can?()=>world.StudyScroll(s,p!,id):null));
            }
            foreach(var copy in s.Stock.Copies)
                rows.Add(new("《"+world.Laws[copy.Law].Name+"》","可领取的实物抄本","领一卷",()=>world.MoveCopy(s,p!,copy,false),true));
            if(p!=null)foreach(var copy in p.Bag.Copies)
                rows.Add(new("《"+world.Laws[copy.Law].Name+"》","个人随身抄本","存一卷",()=>world.MoveCopy(s,p,copy,true)));
            foreach(int id in s.Biographies)rows.Add(new("《"+world.Who(id)+"传》","人物本传","阅读",()=>{Select(id);return true;}));
        }else if(hallMode==1&&p!=null){
            foreach(int id in p.Arts){
                var law=world.Laws[id];
                if(law.PrivateTeaching)continue;
                bool has=s.Scrolls.ContainsKey(id);
                bool canCopy=!has&&law.CopiesLeft>0;
                string detail=law.Category+$"  ·  余 {law.CopiesLeft}/{Law.CopyLimit} 次";
                rows.Add(new("《"+law.Name+"》",detail,has?"已有藏本":canCopy?"抄录入阁":"抄录已满",canCopy?()=>world.CopyScroll(s,p,id):null));
            }
        }else if(hallMode==2){
            for(int i=0;i<Formula.All.Length;i++){
                var d=(Design)i;string name=ForgeLaw.Is(d)?Formula.PlanNames[i]:Formula.All[i].Name+(i<(int)Design.Fire?"图纸":"符谱");
                if(s.Drawings[i]>0)rows.Add(new(name,"阁藏  "+s.Drawings[i],"领一卷",()=>world.MoveDrawing(s,p!,d,false),true));
                if(p!=null&&p.Bag.Drawings[i]>0)rows.Add(new(name,"随身  "+p.Bag.Drawings[i],"存一卷",()=>world.MoveDrawing(s,p,d,true)));
            }
        }else if(hallMode==3)foreach(var b in world.Books){
            var d=world.Past[b.Id];bool has=s.Biographies.Contains(d.Id);
            rows.Add(new("《"+d.Name+"传》","享年 "+d.Age+" 岁",has?"已有藏本":"收录入阁",has?null:()=>world.CopyBook(s,p!,d.Id)));
        }
        StockRows(s,p,hallMode==0?"每阶阵法只收一卷抄本。宗门择阶布阵，欠酬由公库分次补付。":"本传取自已立传的故人。秘籍可由所学者抄录，按境界和流派研读。",rows);
    }
    void ForgePage(Sect s,Actor? p){
        T(467,285,$"库内玄铁 {s.Stock.Ore}    兽皮 {s.Stock.Hide}",21,jade,806);
        T(467,325,s.Orders.Count==0?$"公库备料，每工时 {world.I("courtWage")} 灵石，制成后入库。玄铁针为入门图样。":
            string.Join("　",s.Orders.Take(3).Select(e=>$"{world.Who(e.Key)} · {e.Value.Name} {e.Value.Done}/{e.Value.Total}")),16,mute,818);
        Pager(Formula.Relics.Count,6,875,754);
        int y=347;
        foreach(var d in Formula.Relics.Values.Order().Skip(index*6).Take(6)){
            var f=Formula.All[(int)d];string why=world.SectForgeBlock(s,p,d);
            ItemIcon(f.Name,485,y+24,44);
            T(509,y+32,f.Name,19,ink,108,0,true);
            T(622,y+32,f.Law is {} recipe?p?.Shop.Knows(d)==true?$"炉费 {recipe.Fee} · 详见锻造法":"须研读锻造法":$"玄铁 {World.BatchCost(d)}  兽皮 1",16,mute,178);
            T(803,y+32,why==""?$"成功率 {world.MakeChance(p!,d)}%":why,15,why==""?jade:mute,321);
            Btn(1134,y+5,140,38,"开炉炼器",()=>{
                if(why!=""){Notice(why);return;}
                Notice(world.SectForge(s,p!,d)?s.WildCourt?"已备料，等待百工工时":s.Stock.Gear[^1].Title+"已入库":"未能开炉");
            },why==""?1:0);
            Line(466,y+55,810,line);y+=65;
        }
    }
    void AlchemyPage(Sect s,Actor? p){
        if(s.WildCourt){
            HallModes("筑基丹","公炉炼丹");
            if(hallMode==1){CourtMedicinePage(s,p);return;}
        }
        string why=world.ForgeBlock(s);var leader=world.Get(s.Leader);
        int titleY=s.WildCourt?315:293;
        ItemIcon("筑基丹",491,titleY-11,44);
        T(522,titleY,"筑基丹",29,ink,546,0,true);
        T(469,350,$"库房  {s.Pills} / {world.I("sectStock")} 颗",23,jade,-1,0,true);
        Bar(469,377,797,s.Pills/(float)world.I("sectStock"),jade);
        T(469,436,$"每年尝试一炉，宗主出资 {world.I("pillCost")} 灵石。私款不足时可从公库支取。",18,ink);
        T(469,482,leader==null?"宗主空缺":$"宗主 {leader.Name}    ·    持有 {leader.Stones:N0} 灵石",18,mute);
        T(469,533,why==""?"可开炉，成丹将直接存入本宗库房。":why,18,why==""?jade:red);
        Btn(469,568,250,49,"炼制一颗",()=>Notice(world.ForgePill(s)?"筑基丹已入库":why),why==""?1:0,19);
        if(p!=null&&p.Rank==0)Btn(740,568,285,49,"领用 "+world.PillCount(p)+" 颗并炼化",()=>{
            if(world.IssuePills(s,p)){Select(p.Id);Notice("已领取筑基丹，开始炼化");}
            else Notice(world.WithdrawalBlock(s,p) is {Length:>0} msg?msg:"请检查丹药数、余寿、本人状态与审批记录");
        });
        T(469,697,"亲传可按灵根领丹炼化，普通弟子没有领用权限。",16,mute,816);
    }
    void CourtMedicinePage(Sect s,Actor? p){
        var brewer=s.Roster.Select(world.Get).FirstOrDefault(q=>q?.Furnace?.Court==s.Id);
        string status=brewer?.Furnace is {} job?$"{brewer.Name}正在炼制，{Lore.Date(job.Due)}出炉":
            "从库房取药材，完炉后成丹入库。";
        T(467,320,status,17,jade,812);
        Pager(Medicine.Recipes.Length,6,875,754);
        int y=341;
        for(int i=index*6;i<Math.Min((index+1)*6,Medicine.Recipes.Length);i++){
            int recipe=i;
            var formula=Medicine.Recipes[i];
            string issue=world.CourtBrewBlock(s,p,i);
            ItemIcon(Medicine.Names[formula.Product],489,y+23,43);
            T(518,y+33,formula.Name,18,ink,158);
            T(680,y+33,issue==""?string.Join("、",formula.Inputs.Select(k=>Medicine.Names[k.Kind]+" × "+k.Count)):issue,
                16,issue==""?jade:mute,445);
            Btn(1135,y+5,142,37,"用公库药材",()=>{
                var result=world.BrewCourtMedicine(s,p,recipe);
                Notice(result==""?"已备料开炉":result);
            },issue==""?1:0,16);
            Line(467,y+53,812,line);y+=61;
        }
    }
}
