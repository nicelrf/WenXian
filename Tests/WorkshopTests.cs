using WenXian.Sim;
using static WenXian.Sim.World;

static class WorkshopTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New(bool crossWorld=false)=>new(418,0,rules,new(rules.Default){["visitors"]=0,["insight"]=0,["shopChance"]=0,
            ["artisanRate"]=0,["craftMonths"]=1,["craftBase"]=100,["sectChance"]=0},maps:crossWorld?[Region.Generate(418,0,128,128),Region.Generate(418,1,128,128)]:null);
        World Round(World a)=>Storage.Decode(Storage.Encode(a),rules);
        bool Reject(World a){try{Round(a);return false;}catch(InvalidDataException){return true;}}
        var w=New();var p=w.SpawnOnLand();p.Until=Year*4;
        bool Give(Actor a,Design d,int tier=0,int quality=0){
            string key=$"gear.{(int)d}.{tier}.{quality}";
            return w.SetOffer(key,new(0))&&w.BuyTreasure(a,key);
        }
        var needle=p.Bag.Gear.Single();
        check(p.Path==Discipline.None&&p.Spirit==0&&w.StrikeWithKit(p)?.Kind==AttackKind.Artifact&&needle.Charge==75&&
            w.StrikeWithKit(p)?.Kind==AttackKind.Talisman&&p.Bag.Papers.Count==0&&w.StrikeWithKit(p)==null,
            "qi pays with stored charge then one paper only, no unarmed fallback");
        w.Advance(Month);
        check(needle.Charge==79&&w.Recharge(p,needle)&&p.Stones==9&&needle.Charge==100&&!w.Recharge(p,needle)&&p.Stones==9,
            "passive qi recovery and one-stone manual cap");
        needle.Charge=0;p.Stones=0;
        check(w.StrikeWithKit(p)==null&&needle.Charge==0,"no charge, money or papers means no attack");
        p.Stones=1;
        check(w.StrikeWithKit(p)!=null&&needle.Charge==15&&p.Stones==0&&p.Spirit==0,"automatic emergency recharge with no personal mana");
        check(Give(p,Design.Shield)&&Give(p,Design.Dome)&&Give(p,Design.Mirror)&&w.GiveSword(p)&&w.GiveBoat(p)&&
            p.Bag.Gear.Count(g=>g.Equipped)==2&&p.Sword>0&&p.Boat>0&&w.Wear(p,needle)&&
            p.Bag.Worn(GearSlot.Attack)==needle&&p.Bag.Gear.Count(g=>g.Equipped)==2,"two exclusive slots independent of two flight objects");
        check(w.DefendWithKit(p,.25).Remaining==0&&p.Bag.Worn(GearSlot.Defense)!.Charge==75&&
            p.Bag.Gear.Single(g=>g.Kind==Design.Dome).Charge==100,"stop once blocked, no unused assist debit");
        check(Give(p,Design.Escape)&&w.DefendWithKit(p,800).Remaining==0&&p.Bag.Papers.Count==0,"one escape paper used on heavy blow");
        check(!Give(p,Design.Shield,1),"no advanced artifact listings");
        w.AutoEquip(p);
        check(p.Bag.Worn(GearSlot.Attack)!.Kind==Design.Mirror&&Storage.Hash(w)==Storage.Hash(Round(w)),"automatic best gear and cooldown replay");
        foreach(var path in new[]{Discipline.Spell,Discipline.Spirit,Discipline.Body}){
            w=New();p=w.SpawnOnLand();w.PlanPath(p,path);w.Promote(p,true);
            check(Give(p,Design.Pin5,0,3)&&Give(p,Design.Charm5,0,3)&&p.Bag.Gear.Count(g=>g.Equipped)==2&&
                p.Bag.Worn(GearSlot.Defense)!.Capacity==130&&Storage.Hash(Round(w))==Storage.Hash(w),"two independent relics "+path);
        }
        w=New();p=w.SpawnOnLand();p.Until=Year*3;
        check(w.Commission(p,Design.Shield),"take a craft order");
        w.Advance(Month);var replay=Round(w);
        w.Advance(3*Month);replay.Advance(3*Month);
        check(p.Shop.Knows(Design.Shield)&&p.Shop.Forge.Made==1&&p.Shop.Forge.Skill>0&&p.Shop.Order==null&&
            p.Bag.Ore==0&&p.Bag.Hide==0&&p.Bag.Drawings[(int)Design.Shield]==1&&
            p.Bag.Worn(GearSlot.Defense)?.Maker==p.Id&&Storage.Hash(w)==Storage.Hash(replay),"research, material cost, forging, auto equip and mid-study replay");
        w.Commission(p,Design.Spring);w.Advance(4*Month);
        check(p.Shop.Scribe.Made==1&&p.Shop.Forge.Made==1&&p.Bag.Sheets==0&&p.Bag.Ink==0&&p.Bag.Brushes==1&&
            p.Bag.Papers.Any(s=>s.Kind==Design.Spring&&s.Count==2),"second vocation retains first, two physical seals per batch");
        w.Commission(p,Design.Fire);w.Advance(5*Month);
        check(p.Shop.Scribe.Made==2,"gather supplies before resuming production");
        w=New();p=w.SpawnOnLand();p.Until=Year*5;
        check(w.Catalogue().Count(e=>e.Key.StartsWith("gear.")&&!e.Value.GiftOnly)==389&&
            w.Catalogue().Count(e=>e.Key.StartsWith("gear.")&&e.Value.GiftOnly)==48&&
            !w.Catalogue().ContainsKey("gear.plan."+(int)Design.WindNail),"389 existing listings, twelve gift-only relics in four grades and no forge books");
        string product="gear.2.0.0";w.SetOffer(product,new(3,1,false));
        var before=Storage.Hash(w);
        check(!w.BuyTreasure(p,product)&&Storage.Hash(w)==before,"delisted gear cannot be delivered");
        w.SetOffer(product,new(3,1));
        check(w.BuyTreasure(p,product)&&p.Stones==7&&!w.BuyTreasure(p,product)&&p.Bag.Gear.Count==2&&
            Round(w).Offers[product].Remaining==0,"treasury debits, stock and gear once");
        w.SetOffer("gear.plan.2",new(0));w.BuyTreasure(p,"gear.plan.2");w.Commission(p,Design.Shield);
        w.Advance(Month);check(p.Shop.Knows(Design.Shield)&&p.Bag.Drawings[2]==1,"a drawing skips the research wait");
        w=New();p=w.SpawnOnLand();p.Until=Year*5;
        w.Apply(rules,new(w.Config){["shopChance"]=100});
        w.SetOffer(PillKey,new(250,0));w.SetOffer(product,new(8,1));w.Advance(Year);
        check(p.Bag.Worn(GearSlot.Defense)?.Kind==Design.Shield&&p.Stones==2&&w.Offers[product].Remaining==0,
            "autonomous heavenly purchase uses live price and finite stock");
        w=New(crossWorld:true);p=w.SpawnOnLand();var q=w.SpawnOnLand();
        var remote=w.SpawnAt(1,w.Maps[1].FindLand(64*128+64));
        check(w.MarketOf(p)==w.MarketOf(q)&&w.MarketOf(p)!=w.MarketOf(remote),"traders are in two distinct worlds");
        Give(p,Design.Shield);Give(p,Design.Shield);
        var surplus=p.Bag.Gear.Last();surplus.Charge=23;
        q.Stones=remote.Stones=100;int total=p.Stones+q.Stones;w.RefreshOffers(p);
        check(!w.SeekGoods(remote,(int)Design.Shield)&&w.SeekGoods(q,(int)Design.Shield)&&q.Bag.Worn(GearSlot.Defense)==surplus&&surplus.Charge==23&&
            !p.Bag.Gear.Contains(surplus)&&q.Stones+p.Stones==total&&q.Shop.Spent==p.Shop.Revenue&&q.Shop.Spent>0,"local transfer preserves identity, energy and money");
        var market=new Exchange{Traders=40};market.Stock[0]=1;int rare=market.Quote(0,250);
        market.Stock[0]=100;
        check(rare==2750&&market.Quote(0,250)==75,"scarce and abundant prices are not fixed");
        w.GiveSword(p);w.GiveSword(q);w.GiveBoat(p);w.GiveBoat(q);
        int sword=p.Sword,boat=p.Boat;Give(p,Design.Ward,2,3);
        p.Bag.Drawings[1]=1;p.Bag.Ore=7;var first=p.Bag.Gear[0];first.Charge=17;
        w.Die(p,"试验",q);w.Die(p,"重复",q);
        check(p.Bag.Gear.Count==0&&p.Stones==0&&p.Sword==0&&p.Boat==0&&w.Estates.Count==0&&q.Bag.Gear.Contains(first)&&
            first.Charge==17&&q.Bag.Drawings[1]==1&&q.Bag.Ore==9&&q.Bag.Swords.Contains(sword)&&q.Bag.Boats.Contains(boat)&&
            q.Bag.Papers.Any(s=>s.Kind==Design.Ward&&s.Quality==3&&s.Tier==2)&&q.Stones==total&&q.Bag.Gear.Count(g=>g.Equipped)==2,
            "killer takes all gear, flight spares, materials, drawings, money and papers once");
        check(Storage.Hash(w)==Storage.Hash(Round(w)),"loot survives reload");
        q.Bag.Swords.Add(q.Sword);check(Reject(w),"reject duplicate flight serial across spare and active gear");q.Bag.Swords.RemoveAt(1);
        first.Charge=101;check(Reject(w),"reject malformed stored charge");first.Charge=17;
        q.Bag.Gear.Add(first);check(Reject(w),"reject shared artifact serial");q.Bag.Gear.RemoveAt(q.Bag.Gear.Count-1);
        w.Die(q,"寿尽");w=Round(w);
        var heir=w.SpawnOnLand();var drop=w.FindEstate(heir)!;
        check(!w.TakeEstate(w.Get(remote.Id)!,drop)&&w.TakeEstate(heir,drop)&&!w.TakeEstate(heir,drop)&&
            heir.Bag.Swords.Count==1&&heir.Bag.Boats.Count==1&&heir.Stones==total+10,"unowned estate survives save, no remote or repeat claim");
        w=New();p=w.SpawnOnLand();q=w.SpawnOnLand();w.Die(p,"寿尽");w.Advance(Month);
        check(q.Stones==20&&w.Estates.Count==0,"autonomous collection at a settlement");
        w=new World(418,150,rules);w.Advance(12*Year);
        replay=Round(w);w.Advance(4*Year);replay.Advance(4*Year);
        int forged=w.People.Sum(a=>a.Shop.Forge.Made),scribed=w.People.Sum(a=>a.Shop.Scribe.Made),sales=w.People.Sum(a=>a.Shop.Sales);
        check(forged>0&&scribed>0&&sales>0&&Storage.Hash(w)==Storage.Hash(replay),
            $"16 years seed 418, living makers forged {forged}, drew {scribed} batches, sold {sales} lots; identical continued save");
    }
}
