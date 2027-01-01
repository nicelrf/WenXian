using static WenXian.Sim.Medicine;

namespace WenXian.Sim;

public sealed partial class World {
    // The chosen prescription is a reservation, not authority to buy without
    // funds. On possession the owner can still buy off-plan at the posted price.
    public bool ReserveMedicine(Actor p,int recipe){
        if(!HasKit(p)||(uint)recipe>=Recipes.Length||p.Furnace!=null)return false;
        p.SavedRecipe=p.SavedRecipe==recipe+1?0:recipe+1;
        RefreshOffers(p);return true;
    }
    bool Herbalist(Actor p)=>IdentityRoll(Seed,p.Id,65914)%100<18;
    int DesiredRecipe(Actor p){
        if(p.SavedRecipe>0)return p.SavedRecipe-1;
        var b=p.Bag;
        if(b.Doses(BloodRoot)>0&&NeedsRestoring(p)&&b.Doses(Restore)==0)return RootRecipe;
        if(NeedsRestoring(p)&&b.Doses(Restore)==0)return HasIngredients(p,6)?6:3;
        if(b.Medicines is {Count:>0}&&b.Medicines.Exists(static m=>m.Kind is Lingzhi or SunFruit)){
            if(b.Doses(Lingzhi)>0&&ReserveMountainDose(p,Lingzhi))return WantsLingzhiHealing(p)?HealRecipe:DewRecipe;
            if(b.Doses(SunFruit)>0&&ReserveMountainDose(p,SunFruit))return FruitRecipe;
        }
        if(b.Doses(Restore)==0&&HasIngredients(p,6))return 6;
        if(b.Doses(Marrow)==0&&b.Doses(Bone)>0&&b.Doses(Blood)>0)return 5;
        if(p.Stress>=30&&b.Doses(CalmDraught)==0)return 4;
        if(p.InjuryUntil>Tick&&b.Doses(Spring)+b.Doses(Marrow)==0)return HasIngredients(p,5)?5:0;
        if(p.Rank>0&&p.Spirit<Stats(p).Spirit*.45&&b.Doses(SpiritDraught)==0)return 1;
        if(!p.FaceKept&&p.LifeShare(Tick)>=.5&&b.Doses(Evergreen)==0)return 2;
        if(b.Doses(Spring)+b.Doses(Marrow)==0)return 0;
        if(Herbalist(p)){

            if(b.Doses(Spring)<2)return 0;
            if(b.Doses(SpiritDraught)==0)return 1;
            if(b.Doses(CalmDraught)==0)return 4;
        }
        return -1;
    }
    bool NeedsDrug(Actor p,int item){
        if(item>=Spring){
            if(p.Bag.Doses(item)>0)return false;
            return item switch{
                GrowthPill=>CanBrewGrowth(p)&&p.Bag.Doses(SunFruit)==0&&p.Available>=I("stoneFloor")+Price[item],
                Restore=>NeedsRestoring(p),
                Evergreen=>!p.FaceKept&&p.LifeShare(Tick)>=.5,
                CalmDraught=>p.Stress>=20,
                SpiritDraught=>p.Rank>0&&p.Spirit<Stats(p).Spirit*.5,
                _=>p.Bag.Doses(Spring)+p.Bag.Doses(Marrow)==0
            };
        }
        // The desk already protects flight, repair, housing and cultivation
        // funds. Requiring a complete breakthrough budget again would bar
        // every early cultivator from buying even a single healing ingredient.
        if(Mountain(item)&&p.Bag.Doses(item)==0&&!IsGreatWild(Area[p.Site])&&
            p.Available>=I("stoneFloor")+Price[item]*5/4&&WantsMountainGood(p,item))return true;
        int plan=DesiredRecipe(p);
        return p.Bag.Doses(item)<Math.Max(plan>=0?Recipes[plan].Needs(item):0,ForgeNeed(p,item)+SavedForDose(p,item));
    }
    public Holding MedicineStock(Actor p,int item){
        int? recipe=null;
        return MedicineStock(p,item,p.Bag.Doses(item),ref recipe);
    }
    Holding MedicineStock(Actor p,int item,int count,ref int? recipe){
        if(count==0)return default;
        if(p.Child)return new(count,count,"留待成年");
        if(Mountain(item)&&IsGreatWild(Area[p.Site]))return new(count,count,"山中所获，待还界再售");
        // Posting changes the order book, never the owner's ingredients.
        // Only raw materials reserve stock for the selected recipe.
        int plan=item<Spring?(recipe??=DesiredRecipe(p)):-1;
        int keep=item<Spring?(plan>=0?Recipes[plan].Needs(item):0):item switch{
            GrowthPill=>CanGrow(p)?1:0,
            Restore=>NeedsRestoring(p)?1:0,
            Evergreen=>p.FaceKept?0:1,
            SpiritDraught=>p.Rank==0?0:1,
            CalmDraught=>p.Stress>=10?1:0,
            Marrow=>1,
            _=>p.Bag.Doses(Marrow)>0?0:BlendNature(50,p.Temper.Prudence)>=58?2:1
        };
        if(item<Spring&&ForgeNeed(p,item) is >0 and var need)
            return DivideSurplus(p,count,Math.Min(count,Math.Max(keep,need+SavedForDose(p,item))),"为锻造法预留",
                medicine:true,scarce:item>=Stone);
        if(Mountain(item)&&keep==0){
            if(p.Available<StoneTarget(p)&&!AcquiredFromOthers(p,item))
                return new(count,0,"带回山中珍材，筹措灵石");
            if(WantsMountainGood(p,item))return new(count,1,Notes[item]);
        }
        return DivideSurplus(p,count,Math.Min(keep,count),keep==0?"暂时用不上，愿意出让":
            item<Spring?"为"+Recipes[plan].Name+"留料":"留药自用",
            medicine:true,scarce:item is >=Stone and <Spring or Restore or Marrow);
    }
    bool TradeDrug(Actor seller,Actor buyer,Exchange quotes,int exact,int coins,bool manual){
        if(seller.Bag.Medicines is not {Count:>0} meds)return false;
        if(exact/32 is <Exchange.FirstMedicine or >=Exchange.FirstWeapon)return false;
        foreach(var u in meds){
            int code=Exchange.FirstMedicine+u.Kind;
            if(exact!=Product(code)||Locked(seller,code)||!manual&&!NeedsDrug(buyer,u.Kind)||
                !MedicineStock(seller,u.Kind).Selling)continue;
            int price=quotes.Quote(code,Price[u.Kind]);
            if(price>coins)continue;
            seller.Bag.MoveDose(buyer.Bag,u);AuditHerb(u.Kind,1,"交易");
            if(buyer.Shop.Project is {} d&&ForgeNeed(buyer,u.Kind)>0)TraceForge(buyer,d,"购入"+Medicine.Names[u.Kind]);
            SettleSale(seller,buyer,price,Medicine.Names[u.Kind]+" #"+u.Id,code);
            return true;
        }
        return false;
    }
    public bool MoveDrug(Sect s,Actor p,Medicinal item,bool deposit){
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        if(from.Medicines?.Contains(item)!=true||!HasKit(p)||MemberOf(p)!=s)return false;
        string name=Medicine.Names[item.Kind]+" #"+item.Id;
        if(deposit?StockBlock(s,p)!="":!Permission(s,p,"丹药",name))return false;
        from.MoveDose(to,item);RefreshOffers(p);
        if(deposit)LogCourt(s.Ledger,p.Name,"交存 · "+name);
        p.Shop.Note(Tick,(deposit?"存入":"领自")+s.Name+" · "+name);return true;
    }

    void TakeNeededDose(Actor p){
        if(p.Bag.Medicines is not {Count:>0}||p.Moving||p.Encounter!=null||IsPossessed(p))return;
        var b=p.Bag;
        int item=p.Act==Work.Heal&&!p.WoundDosed&&(b.Doses(Marrow)>0||b.Doses(Spring)>0)
            ?(b.Doses(Marrow)>0?Marrow:Spring):
            b.Doses(Restore)>0&&NeedsRestoring(p)?Restore:
            !p.FaceKept&&b.Doses(Evergreen)>0?Evergreen:
            p.Stress>=25&&b.Doses(CalmDraught)>0?CalmDraught:
            p.Rank>0&&b.Doses(SpiritDraught)>0&&p.Spirit<Stats(p).Spirit*.5?SpiritDraught:
            b.Doses(GrowthPill)>0&&Tick>=p.NextGrowthPill&&CanGrow(p)?GrowthPill:-1;
        if(item>=0)UseMedicine(p,item);
    }
    bool ConsiderHerbs(Actor p){
        if(Tick<p.NextHerbs||p.Cargo.Count>0||p.TaskMine>=0||p.TalkWith!=0||p.Party!=null||InCampaign(p)||
            p.Act is not (Work.Rest or Work.Meditate or Work.Calm))return false;
        p.NextHerbs=Tick+Month*3;
        if(p.Shop.Project!=null&&p.SavedRecipe==0&&!NeedsRestoring(p)&&C("medicineEffort")>0)return FindForgeHerbs(p);
        bool healer=Herbalist(p);
        int plan=DesiredRecipe(p);
        if(plan<0||C("medicineEffort")==0)return false;
        // No draw on the shared stream merely to inspect a patch.
        double priority=p.SavedRecipe>0||NeedsRestoring(p)||plan>=DewRecipe?100:healer?64:p.InjuryUntil>Tick||p.Stress>=30?48:13;
        if(IdentityRoll(Seed,p.Id,unchecked(76531+(int)(Tick/Month)))%100>=priority*C("medicineEffort")/100)return false;
        if(HasIngredients(p,plan))return BrewMedicine(p,plan)=="";
        if(p.Available>0)foreach(var k in Recipes[plan].Inputs)
            if(p.Bag.Doses(k.Kind)<k.Count&&SeekGoods(p,Exchange.FirstMedicine+k.Kind))return false;
        int map=Area[p.Site],cell=ActualCell(p);
        ReadHerbGround(p,map,cell,SearchRadius(p),herbChoices);
        HerbSpot? spare=null;
        foreach(var h in herbChoices){
            if(!h.Ready(Tick))continue;
            int held=p.Bag.Doses(h.Kind);
            if(Recipes[plan].Needs(h.Kind)>held){
                if(GatherMedicine(p,map,h.Cell)=="")return p.Moving;
            }else if((healer||h.Kind==WildLotus)&&held<2&&spare==null)spare=h;
        }
        foreach(var k in Recipes[plan].Inputs){
            if(k.Kind>=Bone||p.Bag.Doses(k.Kind)>=k.Count)continue;
            if(SeekHerb(p,k.Kind))return true;
            break;
        }
        return spare is {} extra&&GatherMedicine(p,map,extra.Cell)==""&&p.Moving;
    }
}
