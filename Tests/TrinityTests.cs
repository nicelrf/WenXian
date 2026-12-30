using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.BodySlot;

static class TrinityTests {
    static bool Close(double x,double y)=>Math.Abs(x-y)<1e-7;
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Make()=>new(418,0,rules,new(rules.Default){["visitors"]=0,["insight"]=0,["shopChance"]=0,
            ["artisanRate"]=0,["sectChance"]=0,["evadeWill"]=0,["concede"]=0,["findWear"]=0});
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Reject(World w){try{Load(w);return false;}catch(InvalidDataException){return true;}}
        Actor MakePerson(World w,Discipline path=Discipline.None){
            var p=w.SpawnOnLand();p.Until=Year;p.Stones=5000;
            if(path!=Discipline.None){w.PlanPath(p,path);w.Promote(p,true);}
            return p;
        }
        var designs=Formula.Relics.Values.Where(d=>Formula.All[(int)d].Law==null).ToArray();
        var book=designs.Select(d=>Formula.All[(int)d]).ToList();
        check(book.Count==40&&book.Count(f=>f.Slot==GearSlot.Attack)==20&&book.Count(f=>f.Slot==GearSlot.Defense)==20&&
            book.GroupBy(f=>f.Form).All(g=>g.Count()==5)&&book.All(f=>f.MaxTier==0),"40 named qi relics in eight families");
        var z=Make();
        File.WriteAllLines(Path.Combine(output,"炼气法器全录.csv"),
            (from f in book from q in Enumerable.Range(0,4)
            select $"{f.Name},{Formula.Slots[(int)f.Slot]},{f.Effect},{Formula.Grades[q]},{f.Power(q)},{f.Capacity(q)},{f.Expense(q,z.I("gearCost"))}").Prepend("名称,法器类别,表现,品质,固定威力,储灵上限,单次消耗"),new System.Text.UTF8Encoding(true));
        foreach(var d in designs){
            var f=Formula.All[(int)d];
            for(int q=0;q<4;q++){
                var w=Make();var a=MakePerson(w);a.Bag.Papers.Clear();
                string key=$"gear.{(int)d}.0.{q}";
                if(!w.BuyTreasure(a,key)||w.BuyTreasure(a,$"gear.{(int)d}.1.{q}"))throw new Exception(key);
                var g=a.Bag.Gear.Last();int cost=w.GearCost(g);
                if(!w.Wear(a,g)||g.Charge!=g.Capacity||q>0&&g.FixedPower<=f.Power(q-1))throw new Exception(key);
                for(int rank=0;rank<=4;rank++){
                    if(rank==1)w.PlanPath(a,Discipline.Spell);
                    if(rank>0){w.Promote(a,true);w.GrantSet(a,rank);}
                    g.Ready=0;g.Charge=g.Capacity;
                    double result=f.Slot==GearSlot.Attack?w.StrikeWithKit(a)!.Value.Power:100-w.DefendWithKit(a,100).Remaining;
                    if(!Close(result*w.I("duelForce"),g.FixedPower)||g.Charge!=g.Capacity-cost||g.Ready!=w.Tick+Month)
                        throw new Exception($"{key}, rank {rank}, {result}, {g.Charge}");
                }
            }
        }
        check(true,"all 160 variants use the same stated points and charge at five ranks with different sets");
        var sim=Make();var qi=MakePerson(sim);
        foreach(var d in designs)if(!sim.BuyTreasure(qi,$"gear.{(int)d}.0.3"))throw new Exception(d.ToString());
        var bag=qi.Bag.Gear;
        check(bag.Count==41&&bag.Count(g=>g.Equipped)==2&&bag.Where(g=>g.Equipped).Select(g=>g.Info.Slot).Distinct().Count()==2&&
            Load(sim).Get(qi.Id)!.Bag.Gear.Count==41,"one attack and one defense, reserves persist");
        var charged=bag.First(g=>g.Capacity>100);
        charged.Charge++;check(Reject(sim),"charge above the quality-specific maximum rejected");charged.Charge--;
        charged.Tier=1;check(Reject(sim),"non-qi relic rejected");charged.Tier=0;
        check(!sim.AcquireWear(qi,Armory.Weapon(1,0),true)&&sim.GrantSet(qi,0)&&qi.Wearing(Weapon)==null&&
            qi.Bag.AttireItems!.Count==9,"qi can equip all nine non-weapon slots");
        sim=Make();var body=MakePerson(sim,Discipline.Body);var mage=MakePerson(sim,Discipline.Spell);
        var spirit=MakePerson(sim,Discipline.Spirit);
        foreach(var def in Armory.Choices(1,Weapon,Affinity.Attack)){
            bool staff=def.Style==Armory.Staff;
            if(sim.AcquireWear(mage,def,true)||sim.AcquireWear(body,def,true)==staff||sim.AcquireWear(spirit,def,true)!=staff)
                throw new Exception(def.Name);
            if(!staff&&(sim.PreviewStrike(body).Name!=def.Name||sim.FightingStats(body).Damage<=sim.Stats(body).Damage))
                throw new Exception("body attack "+def.Name);
        }
        check(World.HasStaff(spirit)&&sim.GrantSet(mage,1)&&mage.Wearing(Weapon)==null&&mage.Bag.AttireItems!.Count==9,
            "all nine style restrictions hold, including gifts and partial sets");
        var staffPiece=spirit.Wearing(Weapon)!;
        int valid=staffPiece.Key;staffPiece.Key=Armory.Weapon(1,Armory.Gloves).Key;
        check(Reject(sim),"cannot restore gloves on a spirit cultivator");staffPiece.Key=valid;
        var wolf=spirit.Wolves![1];
        double boosted=sim.WolfHealth(spirit,wolf)/sim.Stats(spirit).Defense;
        sim.ChangeWear(spirit,staffPiece);
        check(Close(boosted,sim.WolfHealth(spirit,wolf)/sim.Stats(spirit).Defense*1.15),"staff raises guard health independently of armor");
        sim.ChangeWear(spirit,staffPiece);spirit.Spirit=0;
        check(sim.PreviewStrike(spirit).Name==staffPiece.Info.Name,"generic attack preview remains available outside active duels");
        mage.Spirit=0;mage.Bag.Papers.Clear();
        check(sim.PreviewSchool(mage)==null&&sim.PreviewStrike(mage).Name=="玄铁针","exhausted caster switches to qi relic");
        mage.Bag.Gear.Clear();sim.RefreshOffers(mage);
        check(sim.PreviewStrike(mage).Power==0,"no free spell after the kit runs dry");
        mage.Bag.AddPaper(Design.Fire,0,0);
        check(sim.PreviewStrike(mage).Name=="火球符","paper remains an independent consumable");
        sim=Make();spirit=MakePerson(sim,Discipline.Spirit);body=MakePerson(sim,Discipline.Body);
        sim.AcquireWear(spirit,Armory.Weapon(1,Armory.Staff),true);
        spirit.Wolves![0].Health=.64;wolf=spirit.Wolves[1];wolf.Health=.25;
        double mana=spirit.Spirit;
        var duel=sim.Challenge(spirit,body,DuelMotive.Wealth)!;
        duel.Live!.B.Ready=duel.Live.Deadline;
        var caster=duel.Live!.A;
        for(int i=0;i<16&&caster.HealRelease==0;i++)sim.Advance(1);
        check(caster.HealRelease>sim.Tick&&caster.HealWolf==wolf.Number&&caster.Cast==null&&spirit.Spirit==mana-8,
            "one call cost, then staff targets the weakest wolf before spending on support");
        var clone=Load(sim);long steps=caster.HealRelease-sim.Tick;
        sim.Advance(steps);clone.Advance(steps);
        check(Close(wolf.Health,.6)&&Close(spirit.Spirit,mana-16)&&caster.LastHeal==sim.Tick&&caster.HealRelease==0&&
            Storage.Hash(sim)==Storage.Hash(clone),"healing consumes eight once, heals 35 percent and survives reload");
        sim=Make();spirit=MakePerson(sim,Discipline.Spirit);body=MakePerson(sim,Discipline.Body);
        sim.AcquireWear(spirit,Armory.Weapon(1,Armory.Staff),true);spirit.Wolves![1].Health=.25;mana=spirit.Spirit;
        duel=sim.Challenge(spirit,body,DuelMotive.Wealth)!;
        duel.Live!.B.Ready=duel.Live.Deadline;caster=duel.Live.A;
        for(int i=0;i<16&&caster.HealRelease==0;i++)sim.Advance(1);
        spirit.Wolves.RemoveAt(1);sim.Advance(caster.HealRelease-sim.Tick);
        check(spirit.Spirit==mana-8&&caster.LastHeal==0&&spirit.Wolves.Count==1&&caster.Pack?.Wolves.Count==1,
            "a dead target cannot be revived, charged for or summoned again");
        sim=Make();body=MakePerson(sim,Discipline.Body);mage=MakePerson(sim,Discipline.Spell);
        var buyer=MakePerson(sim,Discipline.Body);
        var bow=Armory.Weapon(1,Armory.Bow);sim.AcquireWear(body,bow,true);
        var item=body.Wearing(Weapon)!;sim.ChangeWear(body,item);
        check(sim.GiveWear(body,mage,item)&&!item.Equipped&&mage.Wearing(Weapon)==null,"an incompatible gift stays in the bag");
        var lines=new List<MarketLine>();sim.ReadMarket(buyer,lines);
        var ask=lines.Single(l=>l.Name==bow.Name);int coins=mage.Stones+buyer.Stones;
        check(ask.Wanted&&sim.BuyPosted(buyer,ask.Product,ask.Price)&&buyer.Wearing(Weapon)==item&&
            !mage.Bag.AttireItems!.Contains(item)&&mage.Stones+buyer.Stones==coins&&!sim.BuyPosted(buyer,ask.Product,ask.Price)&&
            Storage.Hash(sim)==Storage.Hash(Load(sim)),"buy posted weapon once with original serial, price and loadout preserved");
    }
}
