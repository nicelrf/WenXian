using WenXian.Sim;
using static WenXian.Sim.BodySlot;
using static WenXian.Sim.CareAction;

sealed class GearMatrixTests(Rules rules,string output) {
    string context="";
    int assertions,restores,attempts,misses,repairs,retired,transfers,trades;
    void Require(bool ok,string message){
        if(!ok)throw new InvalidOperationException($"{context}  {message}");
        assertions++;
    }
    World New(int seed)=>new(seed,0,rules,new(rules.Default){
        ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,["findWear"]=0,["insight"]=0
    });
    static Actor Add(World w,int rank,int style=0,int site=0){
        var a=w.SpawnOnLand(site);a.Stones=2000000;a.Until=World.Year*5;
        if(rank>0)w.PlanPath(a,style==Armory.Staff?Discipline.Spirit:Discipline.Body);
        for(int i=0;i<rank;i++)w.Promote(a,true);
        w.RefreshOffers(a);
        return a;
    }
    Wearable Acquire(World w,Actor a,Pattern d,bool gift=false){
        Require(w.AcquireWear(a,d,gift),"购入或天赐 "+d.Name);
        var piece=a.Wearing(d.Slot)!;
        Require(piece is {Wear:0,Grade:1,Attempts:0,Paid:0}&&piece.FirstOwner==a.Id,"新装备初值");
        return piece;
    }
    World Copy(World w){
        var copy=Storage.Decode(Storage.Encode(w),rules);
        Require(Storage.Hash(w)==Storage.Hash(copy),"存读不一致");
        restores++;
        return copy;
    }
    void Audit(World w){
        var serials=new HashSet<long>(w.SunkenWear);
        Require(serials.Count==w.SunkenWear.Count,"退役编号重复");
        foreach(var a in w.People){
            WearBonus sum=default;
            foreach(var i in a.Bag.AttireItems??[]){
                Require(serials.Add(i.Id)&&i.Id>0&&i.Id<=w.WearSeq,"重复或异常装备编号");
                Require(i.Equipped==(a.Wearing(i.Info.Slot)==i),"装备标志与部位不符");
                Require(i.Wear>=0&&i.Durability>=0&&i.Grade is >=1 and <=10,"磨损或阶数越界");
                if(!i.Equipped)continue;
                int Scale(int n)=>(int)Math.Round(n*(1m+1.4m*(i.Grade-1)/9),MidpointRounding.AwayFromZero);
                var b=i.Info.Bonus;
                sum+=new WearBonus(i.Broken?0:Scale(b.Attack),i.Broken?0:Scale(b.Defense),i.Broken?0:Scale(b.Mana),Scale(b.Months));
            }
            Require(a.Benefits==sum&&a.End==a.NaturalEnd+(long)sum.Months*World.Month,"合计属性或寿元漂移");
            Require(a.Spirit<=w.Stats(a).Spirit&&a.Available>=0,"灵力或余额越界");
        }
        foreach(var list in w.Estates.Values)foreach(var e in list)foreach(var i in e.Bag.AttireItems??[])
            Require(!i.Equipped&&serials.Add(i.Id),"遗物与随身重复");
        Require(serials.Count==w.WearSeq,"实物缺失");
    }
    void Raise(World w,Actor a,Wearable i,int target){
        for(int tries=0;i.Grade<target&&tries<100;tries++){
            int grade=i.Grade,cash=a.Stones,paid=i.Paid,wear=i.Wear,prior=i.Attempts;
            var q=w.QuoteCare(a,i,Upgrade);
            decimal rate=w.I("wearUpgrade")/100m;
            for(int j=1;j<grade;j++)rate*=1.2m;
            if(!i.Info.Myth)Require(q.Stones==(int)Math.Ceiling(w.WearPrice(i.Info)*rate),"逐阶取整错误");
            Require(w.ApplyCare(a,i,q,out _)&&cash-a.Stones==q.Stones&&i.Wear==wear&&i.Attempts==prior+1,"强化扣款、磨损或次数错误");
            attempts++;if(i.Grade==grade)misses++;
            Require(i.Grade==grade?i.Paid==paid:i.Grade==grade+1&&i.Paid==paid+q.Stones,"失手或实付错误");
            var state=w.State;
            Require(!w.ApplyCare(a,i,q,out _)&&state==w.State&&a.Stones==cash-q.Stones,"重复提交再次扣费或抽签");
        }
        Require(i.Grade==target,"未升到目标阶");
    }
    void Mend(World w,Actor a,Wearable i){
        var q=w.QuoteCare(a,i,Repair);var cash=a.Stones;var mana=a.Spirit;int g=i.Grade;
        if(!i.Info.Myth)Require(q.Stones==(int)Math.Ceiling(i.Wear*w.WearPrice(i.Info)*w.I("wearMend")/10000m),"维修报价");
        Require(w.ApplyCare(a,i,q,out _)&&i.Wear==0&&i.Grade==g&&a.Spirit==mana&&cash-a.Stones==q.Stones,"维修破坏状态");
        Require(!w.ApplyCare(a,i,q,out _)&&cash-a.Stones==q.Stones,"维修重复扣费");repairs++;
    }
    void Retire(World w,Actor a,Wearable i){
        var q=w.QuoteCare(a,i,Recycle);var cash=a.Stones;
        Require(w.ApplyCare(a,i,q,out _)&&!w.ApplyCare(a,i,q,out _)&&a.Stones-cash==q.Stones&&w.SunkenWear.Contains(i.Id),"回收重复或未记账");
        if(i.Source==WearSource.Gift||i.Broken)Require(q.Stones==0,"残件或天赐套现");
        if(i.SaleLimit>0)Require(q.Stones<i.SaleLimit,"回收价不低于成交价");
        retired++;
    }
    void Send(World w,Actor a,Actor b,Wearable i){
        var tuple=(i.Id,i.FirstOwner,i.Key,i.Grade,i.Wear,i.Attempts,i.Basis,i.Paid,i.SaleLimit);
        var quote=w.QuoteCare(a,i,Recycle);
        Require(!i.Equipped&&w.GiveWear(a,b,i)&&!w.GiveWear(a,b,i)&&!w.ApplyCare(a,i,quote,out _),"赠送或撤销旧确认失败");
        Require(!a.Bag.AttireItems!.Contains(i)&&b.Bag.AttireItems!.Contains(i)&&
            tuple==(i.Id,i.FirstOwner,i.Key,i.Grade,i.Wear,i.Attempts,i.Basis,i.Paid,i.SaleLimit),"赠送后实物重置");transfers++;
    }
    World.MarketLine Line(World w,Actor buyer,Pattern d){
        var rows=new List<World.MarketLine>();w.ReadMarket(buyer,rows);
        return rows.Single(x=>x.Product/32==Armory.MarketCode(d));
    }
    void Commission(){
        context="驭风法杖委托与著书";
        var w=New(418);
        w.Apply(rules,new(w.Config){["craftMonths"]=1,["craftTurns"]=2,["craftBase"]=100,["forgeWear"]=0});
        var a=Add(w,1,Armory.Staff);
        a.Shop.Forge.Skill=100;a.ManualWear=true;
        a.Bag.Sheets=a.Bag.Ink=2;
        var staff=Armory.Weapon(1,Armory.Staff);
        (a.Bag.Ore,a.Bag.Hide)=World.ForgeCost(staff);
        Require(w.CommissionWear(a,staff),"法杖委托失败");
        w.Advance(1);
        // An insight is pending before the smith reaches the bench.
        const Design pending=Design.WindNail;
        w.ForgeBooks[pending]=new(){Author=a.Id,Insight=w.Tick};
        w.ForgeDates[0]=w.Tick;
        w.Advance(World.Month-1);
        Require(a.Shop.Forge.Batch is {Done:1}&&a.Bag.Ore+a.Bag.Hide==0&&a.Bag.Ink==2,"首工时被著书占用");
        var copy=Copy(w);
        w.Advance((w.ForgeTurns(staff)-1)*World.Month);
        var piece=a.Bag.AttireItems!.Single();
        Require(piece.Key==staff.Key&&piece.Created==w.Tick&&piece.Source==WearSource.Crafted&&
            a.Shop.WearOrder==null&&w.ForgeBooks[pending].Written==0,"委托没按时完成");
        w.Advance(World.Month);
        copy.Advance(w.Tick-copy.Tick);
        Require(w.ForgeBooks[pending].Written==w.Tick&&a.Bag.Ink==1&&a.Bag.Sheets==1&&a.Bag.Drawings[(int)pending]==1&&
            Storage.Hash(w)==Storage.Hash(copy),"交货后未接续著书或续推分歧");
        Audit(Copy(w));
    }
    void SameDesign(int seed,int r,int style){
        context=$"同款交易 seed={seed} rank={r} style={style}";
        var w=New(seed);var maker=Add(w,r,style);var seller=Add(w,0);var buyer=Add(w,r,style);var rival=Add(w,r,style);
        var d=Armory.Weapon(r,style);
        var old=Acquire(w,buyer,d);w.FreeWear(buyer);
        var plain=Acquire(w,maker,d);w.ChangeWear(maker,plain);Send(w,maker,seller,plain);
        Require(!Line(w,buyer,d).Wanted,"同阶同款不应重复购买");
        var good=Acquire(w,maker,d);Raise(w,maker,good,6);good.Wear=15;
        Require(w.ChangeWear(maker,good),"卸下强化件");
        // The other copy stays on sale throughout the broken gift and repair.
        var mendFirst=Copy(w);
        var worker=mendFirst.Get(maker.Id)!;var vendor=mendFirst.Get(seller.Id)!;var client=mendFirst.Get(buyer.Id)!;
        var damaged=worker.Bag.AttireItems!.Single();
        damaged.Wear=damaged.Capacity;
        Send(mendFirst,worker,vendor,damaged);
        Require(Line(mendFirst,client,d) is {Total:1,Wanted:false}&&!mendFirst.SeekGoods(client,Armory.MarketCode(d)),
            "破损赠品被寄售或买走");
        Mend(mendFirst,vendor,damaged);
        Require(Line(mendFirst,client,d) is {Total:2,Wanted:true}&&mendFirst.SeekGoods(client,Armory.MarketCode(d))&&
            client.Wearing(Weapon)==damaged&&damaged.Grade==6&&damaged.Id==good.Id&&damaged.Wear==0&&
            vendor.Bag.AttireItems!.Single().Id==plain.Id,"修好后未上架或自主购买取错实物");
        trades++;Audit(Copy(mendFirst));
        Send(w,maker,seller,good);
        var offer=Line(w,buyer,d);
        Require(offer.Total==2&&offer.Wanted,"货架忽略同款强化实物，显示为「"+offer.Blocked+"」");
        var copy=Copy(w);
        int sellerCash=seller.Stones,buyerCash=buyer.Stones;
        Require(w.BuyPosted(buyer,offer.Product,offer.Price)&&buyer.Wearing(Weapon)==good&&seller.Bag.AttireItems!.Single()==plain&&
            !old.Equipped&&good.Wear==15&&good.Grade==6&&seller.Stones==sellerCash+offer.Price&&buyer.Stones==buyerCash-offer.Price,"买错实物或成交金额错误");
        trades++;
        Require(copy.BuyPosted(copy.Get(buyer.Id)!,offer.Product,offer.Price)&&Storage.Hash(copy)==Storage.Hash(w),"交易读回分歧");
        // The buyer's former weapon is now an additional offer under the same
        // product code. Verify its serial and withdraw it before buying the last original.
        var own=Line(w,buyer,d);
        Require(own.Total==2&&own.Mine==1&&buyer.Bag.AttireItems!.Contains(old)&&!old.Equipped&&
            w.SetConsignment(buyer,false),$"换下的一阶兵器未正确寄售，货架 {own.Total} 本人 {own.Mine}");
        var rest=Line(w,rival,d);
        Require(rest.Total==1&&!Line(w,buyer,d).Wanted,"撤单后库存或需求不符");
        Require(w.BuyPosted(rival,rest.Product,rest.Price)&&rival.Wearing(Weapon)==plain&&
            !w.BuyPosted(buyer,rest.Product,rest.Price)&&w.MarketAt(buyer.Site).Stock[Armory.MarketCode(d)]==0,"最后一件重复成交");trades++;
        Audit(Copy(w));
    }
    void GiftChain(int seed,int mode,StreamWriter report){
        int r=1+mode%4,style=mode%9;
        var w=New(seed);
        if(mode%3==1)w.Apply(rules,new(w.Config){["wearPrice"]=10,["wearUpgrade"]=1,["wearMend"]=1,["wearSalvage"]=50});
        if(mode%3==2)w.Apply(rules,new(w.Config){["wearPrice"]=500,["wearUpgrade"]=25,["wearMend"]=30,["wearSalvage"]=0});
        var owner=Add(w,r,style);var keeper=Add(w,0);var next=Add(w,r,style);var heir=Add(w,r,style);
        var remote=Add(w,r,style,1);
        keeper.ManualWear=true;
        for(int n=0;n<10;n++){
            var slot=(BodySlot)n;
            context=$"赠送 seed={seed} rank={r} slot={slot}";
            bool gift=(mode+n)%3==0;
            var d=n==0?Armory.Weapon(r,style):Armory.Get((mode+n)%2==0?r:0,slot,(Affinity)((mode+n)%4),mode%10);
            var item=Acquire(w,owner,d,gift);
            Raise(w,owner,item,1+(mode+n)%10);
            Require(!w.GiveWear(owner,next,item)&&w.ChangeWear(owner,item),"已穿戴装备被直接赠送");
            item.Wear=(mode+n)%4==0?item.Capacity:item.Capacity/3;
            Require(!w.GiveWear(owner,remote,item)&&!w.GiveWear(owner,owner,item),"异地或自赠");
            var forged=new Wearable{Id=item.Id,Key=item.Key};
            Require(!w.GiveWear(owner,keeper,forged)&&!w.ChangeWear(owner,forged)&&
                !w.ApplyCare(owner,forged,w.QuoteCare(owner,item,Recycle),out _),"伪造同编号实例通过校验");
            Send(w,owner,keeper,item);
            Require(!item.Equipped,"手动穿戴状态被自动替换");
            bool broken=item.Broken;
            if(broken)Require(!w.ApplyCare(keeper,item,w.QuoteCare(keeper,item,Upgrade),out _),"破损仍可强化");
            var former=w.QuoteCare(keeper,item,Repair);
            Send(w,keeper,next,item);
            Require(!w.ApplyCare(next,item,former,out _)&&item.Equipped!=broken,"转手后旧维修报价仍生效或误穿残件");
            if(n%2==0)Mend(w,next,item);
            report.WriteLine($"{seed},{r},{slot},{d.Name},{item.Id},{item.Source},{item.Grade},{broken},{item.Durability},{item.Paid}");
        }
        Audit(w);
        var originals=next.Bag.AttireItems!.ToDictionary(i=>i.Id,i=>(i.Grade,i.Wear,i.Basis,i.Paid,i.Attempts,i.FirstOwner,i.Source));
        var repeat=Copy(w);
        w.Die(next,"斗法",heir);repeat.Die(repeat.Get(next.Id)!,"斗法",repeat.Get(heir.Id)!);
        Require(Storage.Hash(w)==Storage.Hash(repeat),"继承读回结果不一致");
        Require(heir.Bag.AttireItems?.Count==10,"十件继承有丢失");
        foreach(var item in heir.Bag.AttireItems!.ToArray()){
            Require(originals[item.Id]==(item.Grade,item.Wear,item.Basis,item.Paid,item.Attempts,item.FirstOwner,item.Source),"继承重置实物");
            if(item.Equipped)Require(w.ChangeWear(heir,item),"继承件无法卸下");
            if(!item.Broken&&item.Wear>0)Mend(w,heir,item);
            Retire(w,heir,item);
        }
        Audit(w);
        var after=Copy(w);
        w.Advance(53);for(int n=0;n<53;n++)after.Advance(1);
        Require(Storage.Hash(after)==Storage.Hash(w)&&w.SunkenWear.Count==10,"回收后跨月重生或续推分歧");
    }
    void Repriced(int seed,int rank,int style){
        context=$"改价与先后顺序 seed={seed} rank={rank} style={style}";
        var w=New(seed);var seller=Add(w,0);var maker=Add(w,rank,style);var buyer=Add(w,rank,style);var rival=Add(w,rank,style);
        var d=Armory.Weapon(rank,style);var i=Acquire(w,maker,d);Raise(w,maker,i,4);
        w.ChangeWear(maker,i);i.Wear=77;Send(w,maker,seller,i);
        var first=Line(w,buyer,d);
        w.Apply(rules,new(w.Config){["wearPrice"]=10});
        var line=Line(w,buyer,d);
        Require(first.Price!=line.Price&&!w.BuyPosted(buyer,line.Product,first.Price),"改价后仍按旧价成交");
        int code=Armory.MarketCode(d);
        var recycleFirst=Copy(w);var holder=recycleFirst.Get(seller.Id)!;
        Retire(recycleFirst,holder,holder.Bag.AttireItems!.Single());
        Require(!recycleFirst.BuyPosted(recycleFirst.Get(buyer.Id)!,line.Product,line.Price)&&
            recycleFirst.MarketAt(buyer.Site).Stock[code]==0,"先回收后仍能买入");
        Audit(Copy(recycleFirst));
        var giftFirst=Copy(w);holder=giftFirst.Get(seller.Id)!;
        Send(giftFirst,holder,giftFirst.Get(rival.Id)!,holder.Bag.AttireItems!.Single());
        Require(!giftFirst.BuyPosted(giftFirst.Get(buyer.Id)!,line.Product,line.Price)&&giftFirst.MarketAt(buyer.Site).Stock[code]==0,
            "先赠送后仍能购买");
        Audit(Copy(giftFirst));
        var saleFirst=w.QuoteCare(seller,i,Recycle);
        int prior=buyer.Stones,receipt=seller.Stones;
        Require(w.BuyPosted(buyer,line.Product,line.Price)&&!w.BuyPosted(rival,line.Product,line.Price)&&
            !w.ApplyCare(seller,i,saleFirst,out _)&&!w.GiveWear(seller,rival,i)&&buyer.Stones==prior-line.Price&&
            seller.Stones==receipt+line.Price&&buyer.Wearing(Weapon)==i&&w.MarketAt(buyer.Site).Stock[code]==0,
            "成交后重复结算、转赠或库存异常");trades++;
        w.ChangeWear(buyer,i);Send(w,buyer,rival,i);
        w.ChangeWear(rival,i);
        w.Apply(rules,new(w.Config){["wearPrice"]=500,["wearSalvage"]=50});
        Require(i.SaleLimit==line.Price&&w.QuoteCare(rival,i,Recycle).Stones<line.Price,"转赠后套利");
        Retire(w,rival,i);Audit(Copy(w));
    }
    int rounds,contacts,wolfContacts,dodges,cracked,duels,spars,fatal,brokenBouts;
    void Fight(int seed,int r,int style,int mode,StreamWriter report){
        context=$"交战 seed={seed} rank={r} style={style} mode={mode}";
        var w=New(seed);
        int loss=mode switch{2=>100,4=>0,_=>4};
        w.Apply(rules,new(w.Config){
            ["wearLoss"]=loss,["duelForce"]=mode switch{1=>1,2=>100,_=>25},
            ["evadeWill"]=mode switch{1 or 2=>0,5=>100,_=>65}
        });
        int other=(style+r*2+mode)%9;
        var a=Add(w,r,style);var b=Add(w,r,other);
        a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=mode==5?92:22;
        a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
        var items=new List<(Wearable Item,int Side,int Start,int Grade)>();
        void Suit(Actor p,int side,int form){
            var weapon=Acquire(w,p,Armory.Weapon(r,form,(Affinity)((seed+side)%4)));
            Raise(w,p,weapon,1+(style+mode+side)%10);
            for(int n=1;n<10;n++){
                var slot=(BodySlot)n;
                var focus=(Affinity)((n+style+mode+side)%5);
                var piece=Acquire(w,p,Armory.Get(r,slot,focus,focus==Affinity.Myth?0:(n+seed+side)%10),focus==Affinity.Myth);
                if(n==3||n==9)Raise(w,p,piece,1+(n+mode+side)%10);
            }
            p.Spirit=w.Stats(p).Spirit;
            foreach(var i in p.Bag.AttireItems!){
                int remaining=mode switch{0=>i.Capacity,1=>1,2=>1+(int)(i.Id*57%190),3=>1,4=>1,_=>1+(int)(i.Id%3)*4};
                i.Wear=i.Capacity-remaining;
                items.Add((i,side,i.Wear,i.Grade));
            }
        }
        Suit(a,0,style);Suit(b,1,other);
        Audit(w);
        var motive=mode==3?DuelMotive.Spar:DuelMotive.Wealth;
        var duel=w.Challenge(a,b,motive)??throw new Exception(context+w.DuelBlock(a,b,motive));
        Require(w.QuoteCare(a,items[0].Item,Upgrade).Block!=""&&!w.ChangeWear(a,items[0].Item),"战中整备未锁定");
        w.Advance(1);
        var branch=Copy(w);
        var done=BattleClock.Finish(w,duel);
        branch.Advance(w.Tick-branch.Tick);
        Require(Storage.Hash(branch)==Storage.Hash(w),"交手结束后读档分支不一致");
        int[] hits=[0,0],casts=[0,0],wolfHits=[0,0];
        foreach(var shot in done.Rounds){
            int side=shot.SecondLeads?1:0;
            var blow=side==0?shot.Attack:shot.Reply;
            if(blow.Move==items[side*10].Item.Info.Name)casts[side]++;
            // HitFightWolf records the actual recipient in the round's guard note.
            // A bite that hits a cultivator still counts against their armour.
            if(!shot.Miss){
                var guard=blow.Guard;
                if(guard.StartsWith("灵狼",StringComparison.Ordinal)&&
                    (guard.EndsWith("受击",StringComparison.Ordinal)||guard.EndsWith("战死",StringComparison.Ordinal)||
                     guard.EndsWith("负伤退场",StringComparison.Ordinal))){
                    Require(blow.Loss==0&&!blow.Escaped,"灵狼受击却计入主人伤害");
                    wolfHits[1-side]++;
                }else hits[1-side]++;
            }
            if(shot.Dodged)dodges++;
        }
        int broken=0;
        foreach(var (i,side,initial,grade) in items){
            int count=i.Info.Slot==Weapon?casts[side]:hits[side];
            int expected=Math.Min(i.Capacity,initial+(mode==3?0:count*loss));
            Require(i.Grade==grade&&i.Wear==expected,$"战报逐件核算 {i.Info.Name} 应磨损 {expected} 实际 {i.Wear} 出招或受击 {count}");
            if(i.Broken)broken++;
        }
        Require(w.People.Sum(x=>x.History.Count(f=>f.Type==Deed.Equipment&&f.Text.Contains("在交战中破损")))<=broken,
            "破损重复记事");
        Audit(w);
        var after=Copy(w);
        foreach(var p in w.People)
            foreach(var i in p.Bag.AttireItems??[])if(i.Broken)Mend(w,p,i);
        foreach(var p in after.People)
            foreach(var i in p.Bag.AttireItems??[])if(i.Broken)
                Require(after.ApplyCare(p,i,after.QuoteCare(p,i,Repair),out _),"读档分支维修失败");
        w.Advance(7);for(int i=0;i<7;i++)after.Advance(1);
        Require(Storage.Hash(w)==Storage.Hash(after),"战后维修续推分歧");
        Audit(w);
        rounds+=done.Rounds.Count;contacts+=hits.Sum();wolfContacts+=wolfHits.Sum();duels++;cracked+=broken;
        if(done.Fallen!=0)fatal++;
        if(mode==3)spars++;
        if(broken>0)brokenBouts++;
        report.WriteLine($"{seed},{r},{mode},{items[0].Item.Info.Name},{items[10].Item.Info.Name},{motive},{loss},{done.Rounds.Count},{casts[0]},{casts[1]},{hits[0]},{hits[1]},{broken},{done.Fallen},{done.Winner},{wolfHits[0]},{wolfHits[1]}");
    }
    public void Run(int groups){
        Commission();
        Console.WriteLine("PASS 法杖委托优先、交货后继续著书及中途存读");
        using var report=new StreamWriter(Path.Combine(output,"对战逐场.csv"),false,new System.Text.UTF8Encoding(true)){AutoFlush=true};
        report.WriteLine("种子,境界序号,场景号,甲兵器,乙兵器,动机,单次损耗,出招数,甲用兵器,乙用兵器,甲受击,乙受击,破损件数,死亡编号,胜者编号,甲方灵狼受击,乙方灵狼受击");
        for(int i=0;i<groups;i++)SameDesign(418+i,1+i%4,i%9);
        Console.WriteLine("PASS 同款不同阶混售、赠送破损件、修复上架、自主匹配、余货及存档");
        using var chain=new StreamWriter(Path.Combine(output,"逐件转赠.csv"),false,new System.Text.UTF8Encoding(true)){AutoFlush=true};
        chain.WriteLine("种子,持有人境界,部位,名称,编号,来源,强化阶数,转赠时破损,继承前耐久,成功强化支出");
        for(int i=0;i<groups;i++){
            GiftChain(418+i,i,chain);
            Repriced(418+i,1+i%4,i%9);
        }
        Console.WriteLine("PASS 十部位转赠、破损与继承、旧报价、转赠后回收和买家竞争");
        for(int i=0;i<groups;i++){
            for(int r=1;r<=4;r++)for(int style=0;style<9;style++)Fight(418+i,r,style,i%6,report);
            Console.WriteLine($"PASS 种子 {418+i}  36 场");
        }
        Console.WriteLine($"PASS 对战 {duels} 场，切磋 {spars} 场，出招 {rounds} 次，修士受击 {contacts} 次，灵狼受击 {wolfContacts} 次，闪身躲避 {dodges} 次，发生破损 {brokenBouts} 场共 {cracked} 件，死亡 {fatal} 人");
        Console.WriteLine($"PASS 验证 {assertions} 次，存读 {restores} 次，强化 {attempts} 次，失手 {misses} 次，维修 {repairs} 次，赠送 {transfers} 次，交易 {trades} 次，回收 {retired} 次");
    }
}
