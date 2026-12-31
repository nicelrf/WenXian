namespace WenXian.Sim;

public sealed record Estate(int Owner,int Site,int Stones,Satchel Bag);
public sealed partial class World {
    // Keyed by global site id. A death between two settlements uses the last departure,
    // the same location convention as the technique ruins.
    // Keep map order stable when a pickup frees a dictionary slot. After a save
    // the same newly dropped estate must occupy the same position in the stream.
    public SortedDictionary<int,List<Estate>> Estates=new();
    void LeaveEstate(Actor p,Actor? killer,Sect? priorCourt,Campaign? war){
        if(p.OreCredit>0){CreditOre(p,0);if(p.OreCredit>0){LeaveOre(p.Site,p.OreCredit);p.OreCredit=0;}}
        var b=p.Bag;
        if(p.Sword>0)b.Swords.Add(p.Sword);
        if(p.Boat>0)b.Boats.Add(p.Boat);
        if(b.Arrays is not {Count:>0}&&b.SecretCopies==null&&b.Medicines is not {Count:>0}&&b.SkyStones is not {Count:>0}&&b.AttireItems is not {Count:>0}&&b.Pills==0&&b.Copies.Count==0&&b.Gear.Count==0&&b.Papers.Count==0&&b.Swords.Count==0&&b.Boats.Count==0&&
            p.Stones==0&&b.Ore==0&&b.Hide==0&&b.Sheets==0&&b.Ink==0&&b.Brushes==0&&b.Timber==0&&b.Drawings.All(c=>c==0))return;
        foreach(var item in b.Gear)item.Equipped=false;
        if(b.AttireItems!=null)foreach(var item in b.AttireItems){
            item.Equipped=false;item.ClearListing();
        }
        p.EquippedSlots=null;p.BrokenSlots=0;
        var drop=new Estate(p.Id,p.Site,p.Stones,b);
        if(!Estates.TryGetValue(p.Site,out var here))Estates[p.Site]=here=new();
        here.Add(drop);
        p.Bag=new();p.Stones=p.Sword=p.Boat=0;
        if(rebirthClaims?.Contains(p.Id)==true)return;
        void Receive(Sect court){
            here.Remove(drop);if(here.Count==0)Estates.Remove(p.Site);
            PublicEstate(court,drop,killer,war);
        }
        if(killer!=null){
            if(war!=null&&MemberOf(killer) is {WildCourt:true} victor&&
                war.Participates(victor.Id))Receive(victor);
            else Collect(killer,drop,true);
            return;
        }
        if(p.Family is {} family){
            // No remote pickup. In each generation the smallest permanent ID is first.
            bool Inherit(int id)=>id!=p.Id&&Get(id) is {} heir&&heir.End>Tick&&heir.Site==p.Site&&
                !heir.Moving&&!(heir.Child&&Get(heir.Guardian)?.Moving==true)&&Collect(heir,drop,false,true);
            if(Inherit(family.Mate))return;
            foreach(int id in family.Children)if(Inherit(id))return;
            if(Inherit(Math.Min(family.Father,family.Mother))||Inherit(Math.Max(family.Father,family.Mother)))return;
            if(Families.TryGetValue(family.Father,out var parent))
                foreach(int id in parent.Children)if(Inherit(id))return;
        }
        if(priorCourt is {WildCourt:true} origin&&Exists(origin))Receive(origin);
    }
    public Estate? FindEstate(Actor p)=>!p.Moving&&Estates.TryGetValue(p.Site,out var drops)&&drops.Count>0?drops[^1]:null;
    public bool TakeEstate(Actor p,Estate drop)=>HasKit(p)&&OpenShop(p)&&Collect(p,drop,false);
    bool Collect(Actor p,Estate drop,bool kill,bool inherited=false,int? stoneShare=null,bool soul=false){
        // A hunting party credits the other shares separately, only after this claim succeeds.
        int stones=stoneShare??drop.Stones;
        if(!soul&&drop.Site!=p.Site||!Estates.TryGetValue(drop.Site,out var here)||drop.Owner==p.Id||
            stones<0||stones>drop.Stones||int.MaxValue-p.Stones<stones||int.MaxValue-p.Bag.Pills<drop.Bag.Pills)return false;
        // Do not consume a claim if any merged stack would exceed the save format's range.
        const long cap=1L<<50;
        var b=drop.Bag;var bag=p.Bag;
        if(bag.Ore+b.Ore>cap||bag.Hide+b.Hide>cap||bag.Ink+b.Ink>cap||bag.Sheets+b.Sheets>cap||
            bag.Brushes+b.Brushes>cap||bag.Timber+b.Timber>cap)return false;
        if(b.SecretCopies!=null)foreach(var f in Manuscripts)if(bag.CopiesOf(f.Art)+b.CopiesOf(f.Art)>cap)return false;
        for(int i=0;i<b.Drawings.Length;i++)if(bag.Drawings[i]+b.Drawings[i]>cap)return false;
        foreach(var item in b.Papers)foreach(var held in bag.Papers)
            if(held.Kind==item.Kind&&held.Tier==item.Tier&&held.Quality==item.Quality&&held.Count+item.Count>cap)return false;
        // Ownership is checked by reference, so a copied, stale or forged claim cannot transfer.
        int at=here.FindLastIndex(x=>ReferenceEquals(x,drop));
        if(at<0)return false;
        here.RemoveAt(at);if(here.Count==0)Estates.Remove(drop.Site);
        ReceivePills(p,b.Pills);bag.Copies.AddRange(b.Copies);
        if(b.Arrays is {Count:>0})(bag.Arrays??=[]).AddRange(b.Arrays);
        if(b.SecretCopies!=null)foreach(var f in Manuscripts)bag.AddSecret(f.Art,b.CopiesOf(f.Art));
        if(b.Medicines is {Count:>0} remedies)(bag.Medicines??=[]).AddRange(remedies);
        if(b.SkyStones is {Count:>0} gems)(bag.SkyStones??=[]).AddRange(gems);
        if(b.AttireItems is {Count:>0} items){
            (bag.AttireItems??=[]).AddRange(items);
            ChooseWearables(p);
        }
        foreach(var g in b.Gear){bag.Gear.Add(g);FitBest(p,g);}
        foreach(var s in b.Papers)bag.AddPaper(s.Kind,s.Tier,s.Quality,s.Count);
        bag.Ore+=b.Ore;bag.Hide+=b.Hide;bag.Sheets+=b.Sheets;bag.Ink+=b.Ink;bag.Brushes+=b.Brushes;
        bag.Timber+=b.Timber;
        for(int i=0;i<b.Drawings.Length;i++)bag.Drawings[i]+=b.Drawings[i];
        foreach(int id in b.Swords)if(p.Sword==0)p.Sword=id;else bag.Swords.Add(id);
        foreach(int id in b.Boats)if(p.Boat==0)p.Boat=id;else bag.Boats.Add(id);
        p.Stones+=stones;
        if(soul)return true;
        string source=drop.Owner==0?"无主遗物":Who(drop.Owner)+(kill?"，夺得其遗物":"的遗物");
        string msg=(kill?"击败":inherited?"继承":"拾取")+source+
            $"，法器{b.Gear.Count+b.Swords.Count+b.Boats.Count}件、符箓{b.Papers.Sum(s=>s.Count)}张、丹{b.Pills}颗、抄本{b.Copies.Count}卷、灵石{stones}枚";
        if(b.Medicines is {Count:>0})msg+=$"、药材与丹品{b.Medicines.Count}份";
        if(b.AttireItems is {Count:>0})msg+=$"、穿戴装备{b.AttireItems.Count}件";
        if(b.SkyStones is {Count:>0})msg+=$"、补天石{b.SkyStones.Count}枚";
        p.Shop.Note(Tick,msg);FactOf(p,inherited?Deed.Inherit:Deed.Loot,msg,drop.Owner);RefreshOffers(p);
        if(!kill&&!inherited)Windfall(p,stones,"拾得"+source,drop.Owner);
        return true;
    }

    internal void ValidateBags(HashSet<int> swords,HashSet<int> boats){
        var drugIds=new HashSet<long>();var ids=new HashSet<long>();var dead=new HashSet<int>();
        static void Require(bool ok){
            if(!ok)throw new InvalidDataException("器符、职业或遗物归属异常");
        }
        static bool GoodCount(long count)=>count>=0&&count<=1L<<50;
        static bool Grade(int tier,int quality)=>tier is >=0 and <=4&&quality is >=0 and <=3;
        void CheckBag(Satchel b,Actor? owner){
            if(b==null||b.Swords==null||b.Boats==null||b.Gear==null||b.Papers==null||b.Drawings==null)
                throw new InvalidDataException("行囊损坏");
            if(b.Copies==null||b.Pills<0)throw new InvalidDataException("丹药或抄本缺失");
            if(b.SecretCopies is {} books)Require(books.Length==7&&books.All(GoodCount));
            if(b.Medicines!=null)foreach(var u in b.Medicines)
                if(!ValidDrug(u)||!drugIds.Add(u.Id))throw new InvalidDataException("药材丹品编号重复或来源异常");
            foreach(var copy in b.Copies)
                Require(copy!=null&&(uint)copy.Law<Laws.Count&&copy.Source>0&&Laws[copy.Law] is {PrivateTeaching:false}&&
                    Laws[copy.Law]?.Lineage?.Any(t=>t!=null&&t.Person==copy.Source&&t.Kind!=Succession.Lost)==true);
            Require(b.Drawings.Length==Formula.All.Length&&b.Drawings.All(GoodCount)&&GoodCount(b.Ore)&&GoodCount(b.Hide)&&
                GoodCount(b.Sheets)&&GoodCount(b.Ink)&&GoodCount(b.Brushes)&&GoodCount(b.Timber));
            foreach(int n in b.Swords)Require(n>0&&n<=SwordSeq&&swords.Add(n));
            foreach(int n in b.Boats)Require(n>0&&n<=BoatSeq&&boats.Add(n));
            int worn=0;
            foreach(var g in b.Gear){
                if(g==null)throw new InvalidDataException("法器缺失");
                Require(g.Id>0&&g.Id<=GearSeq&&ids.Add(g.Id)&&g.Maker>=0&&g.Maker<=Seq&&
                    g.Ready>=0&&g.Ready<=Tick+Month&&g.Charge>=0&&Grade(g.Tier,g.Quality)&&
                    Enum.IsDefined(g.Kind)&&g.Info.Slot!=GearSlot.Paper&&g.Tier==(g.Info.Law?.Rank??0)&&g.Charge<=g.Capacity);
                if(!g.Equipped)continue;
                int slot=1<<(int)g.Info.Slot;
                Require(owner!=null&&Fits(owner,g.Info)&&(worn&slot)==0);worn|=slot;
            }
            if(owner!=null)Require((owner.Shop.Pinned&~worn)==0);
            var stacks=new HashSet<(Design,int,int)>();
            foreach(var s in b.Papers)Require(s!=null&&s.Count>0&&GoodCount(s.Count)&&Grade(s.Tier,s.Quality)&&
                Enum.IsDefined(s.Kind)&&Formula.All[(int)s.Kind].Slot==GearSlot.Paper&&stacks.Add((s.Kind,s.Tier,s.Quality)));
        }
        if(!ValidPlots())throw new InvalidDataException("灵植再生记录异常");
        ValidateProduction();
        Require(GearSeq>=0);
        foreach(var p in People){
            var j=p.Shop;
            if(j==null||j.Journal==null)throw new InvalidDataException("职业记录缺失");
            Require(Enum.IsDefined(j.Job)&&j.Known>>Formula.All.Length==0&&j.Next>=0&&j.Shifts>=0&&j.Sales>=0&&
                j.Bought>=0&&j.Revenue>=0&&j.Spent>=0&&j.LastPurchase>=-1&&j.LastPurchase<=Tick&&
                j.Journal.Count<=8&&j.Journal.All(e=>e.Tick>=0&&e.Tick<=Tick&&e.Text!=null)&&
                (j.Order==null||Enum.IsDefined(j.Order.Value)&&Formula.All[(int)j.Order.Value].Job==j.Job));
            void ValidateSkill(CraftSkill s,Vocation job){
                Require(s!=null&&s.Skill is >=0 and <=100&&s.Made>=0&&s.Failed>=0&&s.Progress>=0&&s.Progress<=16&&
                    (s.Study is {} d?Enum.IsDefined(d)&&Formula.All[(int)d].Job==job&&!j.Knows(d):s.Progress==0));
            }
            ValidateSkill(j.Forge,Vocation.Forge);ValidateSkill(j.Scribe,Vocation.Scribe);
            if(!ValidMedicineWork(p))throw new InvalidDataException("修士采药、炼丹记录异常");
            if(p.GatherLoad is {} load){
                Require(!p.Child&&load.Court>0&&load.Court<NextSectId&&load.Retry>=0&&load.Retry<=Tick+Month);
                if(load.Herbs is {} herbs){
                    Require(load.Supply==-1&&load.Count==0&&herbs.Length is >=1 and <=3);
                    foreach(var herb in herbs)Require(ValidDrug(herb)&&herb.Kind<Medicine.Spring&&
                        herb.Formula==-1&&herb.Maker==p.Id&&drugIds.Add(herb.Id));
                }else Require(load.Supply==-1?load.Count==TimberPerTree:load.Supply is >=0 and <4&&load.Count is >=1 and <=6);
            }
            if(!ValidCraftWork(p))throw new InvalidDataException("百工入行记录或在制品异常");
            CheckBag(p.Bag,p);
        }
        if(Sects==null)throw new InvalidDataException("宗门记录缺失");
        foreach(var s in Sects.Values){
            if(s==null)throw new InvalidDataException("宗门记录缺失");
            CheckBag(s.Stock,null);
            Require(s.InTransit!=null);
            foreach(var e in s.InTransit!){
                Require(e!=null&&e.Stones>=0&&e.Owner>0&&Past.ContainsKey(e.Owner));
                CheckBag(e!.Bag,null);
            }
        }
        if(Estates==null)throw new InvalidDataException("遗物记录缺失");
        foreach(var (site,row) in Estates){
            if(row==null||row.Count==0||!ValidSite(site))throw new InvalidDataException("遗物地点异常");
            foreach(var e in row){
                if(e==null)throw new InvalidDataException("遗失行囊");
                Require(e.Site==site&&(e.Owner==0&&Wild||Past.TryGetValue(e.Owner,out var owner)&&owner.Site==site&&dead.Add(e.Owner))&&e.Stones>=0);
                CheckBag(e.Bag,null);
            }
        }
    }
}
