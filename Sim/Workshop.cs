namespace WenXian.Sim;

public sealed partial class World {
    public bool SetVocation(Actor p,Vocation job){
        if(!HasKit(p)||!Enum.IsDefined(job))return false;
        ChooseTrade(p,job);RefreshOffers(p);
        return true;
    }
    public bool Commission(Actor p,Design d){
        if(!HasKit(p)||!Enum.IsDefined(d))return false;
        if(ForgeLaw.Is(d)&&!p.Shop.Knows(d)&&p.Bag.Drawings[(int)d]==0)return false;
        if(ForgeLaw.Is(d)&&p.Shop.Knows(d)&&ForgeBlock(p,d)!="")return false;
        var job=Formula.All[(int)d].Job;
        ChooseTrade(p,job);p.Shop.Order=d;if(ForgeLaw.Is(d)&&p.Shop.Knows(d))p.Shop.Project=d;RefreshOffers(p);
        if(!p.Shop.Knows(d)&&!ForgeLaw.Is(d))SeekGoods(p,Exchange.Plan(d));
        return true;
    }
    public int StudyCost(Design d)=>I("studyTurns")+Formula.All[(int)d].Difficulty-1;
    public string InstantDesignBlock(Actor p,Design d){
        if(!HasKit(p))return "须由在世的成年修士研习";
        if(!Enum.IsDefined(d)||p.Bag.Drawings[(int)d]<=0)return "尚未得卷";
        if(p.Shop.Knows(d))return "已习得";
        var job=Formula.All[(int)d].Job;
        if(p.Shop.Job!=job)return "须从事"+Formula.Jobs[(int)job][..2];
        if(ForgeLaw.Is(d)&&(!ForgeBooks.TryGetValue(d,out var book)||book.Written==0))return "锻造法尚未成书";
        return "";
    }
    public string InstantDesign(Actor p,Design d){
        string block=InstantDesignBlock(p,d);
        if(block!="")return block;
        MasterDesign(p,d,true);
        RefreshOffers(p);
        return "";
    }
    void MasterDesign(Actor p,Design d,bool instant=false){
        var shop=p.Shop;
        int i=(int)d;
        var skill=shop.SkillOf(Formula.All[i].Job);
        shop.Known|=1UL<<i;
        if(skill.Study==d){skill.Progress=0;skill.Study=null;}
        skill.Skill=Math.Min(100,skill.Skill+2);
        if(ForgeLaw.Is(d)){
            if(shop.Order==d)shop.Order=null;
            string origin=instant?"受天道点拨，读懂":"研读";
            FactOf(p,Deed.Craft,origin+Who(ForgeBooks[d].Author)+"所著《"+Formula.PlanNames[i]+"》，知晓用料和炉费",personal:true);
            TraceForge(p,d,"读书");
        }else{
            bool copy=p.Bag.Drawings[i]>0;
            if(!copy)p.Bag.Drawings[i]++;
            var learned=CraftNote(EntryKind.Learned,d,special:copy);
            shop.Note(learned);
            FactOf(p,Deed.Craft,(instant?"受天道点拨，":"")+learned.Text,personal:true);
        }
    }
    public static int BatchCost(Design d)=>Formula.All[(int)d].Law?.Ore??1+Formula.All[(int)d].Difficulty;
    public static int CraftTier(Actor p,CraftSkill skill)=>Math.Min(p.Rank,skill.Skill/20);
    public int MakeChance(Actor p,Design d){
        var f=Formula.All[(int)d];
        return Math.Clamp(I("craftBase")+p.Shop.SkillOf(f.Job).Skill/2-7*(f.Difficulty-1),5,100);
    }
    static int Quality(int skill,int roll)=>Math.Clamp((skill+roll)/40,0,3);
    // Work is scheduled by the owner's permanent identity and shifts; inspecting a page
    // or changing the number of nearby artisans never advances the world RNG.
    int ShopRoll(Actor p,int salt,int n)=>(int)(IdentityRoll(Seed,p.Id,unchecked(90+p.Shop.Shifts*17+salt))%(uint)n);
    public static bool OpenShop(Actor p)=>Free(p)&&p.Plan==null&&p.Act is Work.Rest or Work.Meditate or Work.Talk;
    readonly List<int> tradeSites=[];
    // Each block reads the month's initial inventory and writes only its
    // own slots. Actual charges and all market decisions stay ordered.
    (int Site,bool Recharge,CraftOffers Quotes)[] tradeChecks=[];
    readonly List<List<(int Product,long Units)>> craftBlocks=[];
    void CheckShops(int block){
        var offers=craftBlocks[block];offers.Clear();
        int end=Math.Min(People.Count,(block+1)*256);
        for(int i=block*256;i<end;i++){
            var p=People[i];
            if(p.Child){tradeChecks[i]=(-1,false,default);continue;}
            bool recharge=false;
            foreach(var item in p.Bag.Gear)
                if(item.Charge<item.Capacity){recharge=true;break;}
            int site=p.Shop.Next<=Tick?p.Site:-1;
            CraftOffers quotes=default;
            // Reading a book or recharging a worn item can change what
            // the owner wants to keep. A new copy is checked at posting.
            if(site>=0&&!recharge&&(p.Shop.LastWork==Tick||p.Bag.Copies.Count==0)&&
               OpenShop(p)&&CanList(p)&&!IsPossessed(p)&&NeedsOffers(p)){
                int first=offers.Count;
                QuoteCraft(p,Appraise(p),null,offers);
                quotes=new(offers,first,offers.Count);
            }
            tradeChecks[i]=(site,recharge,quotes);
        }
    }
    static bool NeedsOffers(Actor p)=>p.Shop.Job!=Vocation.None||p.Bag.Copies.Count!=0||
        p.Bag.SecretCopies!=null||p.Asks!=null;
    void TradeMonth(){
        if(People.Count==0)return;
        // Refresh the same ordered local roster used by decisions. A load,
        // birth or death forces a full rebuild instead of applying edits.
        if(Wild&&People.Count>=2048){SyncActivity();Groups(true);}
        else Groups();
        int interval=I("craftMonths")*Month;
        tradeSites.Clear();
        bool split=Wild&&People.Count>=2048&&Environment.ProcessorCount>=4;
        if(split){
            int blocks=(People.Count+255)/256;
            if(tradeChecks.Length<People.Count)tradeChecks=new (int,bool,CraftOffers)[rows.Length];
            while(craftBlocks.Count<blocks)craftBlocks.Add(new());
            SimulationBlocks(blocks,CheckShops);
            for(int i=0;i<People.Count;i++){
                var check=tradeChecks[i];
                if(check.Recharge)RestoreCharge(People[i]);
                if(check.Site>=0)tradeSites.Add(check.Site);
            }
        }else foreach(var p in People)if(!p.Child){
            RestoreCharge(p);
            if(Wild&&p.Shop.Next<=Tick)tradeSites.Add(p.Site);
        }
        foreach(var drops in Estates.Values)foreach(var drop in drops)
            foreach(var item in drop.Bag.Gear)if(item.Charge<item.Capacity)item.Charge=Math.Min(item.Capacity,item.Charge+I("gearRegen"));
        // A shift only moves its own deadline forward. Retain site order
        // and the live eligibility check for each resident at a due site.
        if(Wild)tradeSites.Sort();
        int count=Wild?tradeSites.Count:Local.Count;
        for(int i=0;i<count;i++){
            if(Wild&&i>0&&tradeSites[i]==tradeSites[i-1])continue;
            var here=Local[Wild?tradeSites[i]:i];
            foreach(var p in here){
                if(p.Shop.Next>Tick||!OpenShop(p))continue;
                p.Shop.Next=Tick+interval;p.Shop.Shifts++;
                if(IsPossessed(p))continue;
                var quotes=split?tradeChecks[p.ActivitySlot].Quotes:default;
                if(FindEstate(p) is {} drop){TakeEstate(p,drop);quotes=default;}
                if(Wild&&LostBooks.Remove(p.Site,out var books))(p.Biographies??=[]).AddRange(books);
                if(p.Shop.LastWork!=Tick){
                    ManageCopies(p);
                    if(p.Bag.Copies.Count!=0)quotes=default;
                }
                if(NeedsOffers(p))RefreshOffers(p,quotes);
            }
        }
    }
    // Only immutable messages with identical inputs and timestamp may be shared.
    // Keep at most one tick, including the sect workshops before the local market.
    enum EntryKind { Research, Learned, Failure, Success, Short }
    readonly Dictionary<(EntryKind,Design,int,int,bool),ShopEntry> notes=new();
    long notesAt=-1;
    ShopEntry CraftNote(EntryKind kind,Design design,int a=0,int b=0,bool special=false){
        if(notesAt!=Tick){notes.Clear();notesAt=Tick;}
        var key=(kind,design,a,b,special);
        if(notes.TryGetValue(key,out var entry))return entry;
        var f=Formula.All[(int)design];bool forge=f.Job==Vocation.Forge;
        string text=kind switch{
            EntryKind.Research=>$"推演{f.Name}，进度 {a}/{b}",
            EntryKind.Learned=>(special?"参照图谱习得":"自行研成")+f.Name+(forge?"图纸":"符谱"),
            EntryKind.Failure=>(special?"宗门":"")+"试制"+f.Name+"失败，材料已耗",
            EntryKind.Success=>(forge?"炼成":"绘成")+Formula.Title(design,a,b)+(forge?"":"两张")+(special?"，存入宗门库房":""),
            EntryKind.Short=>$"备料需{a}灵石，可用灵石不足",
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var value=new ShopEntry(Tick,text);
        if(notes.Count<512)notes.Add(key,value);
        return value;
    }
    // Compare the purpose of comparable designs, never their chances of success.
    // Missing equipment, drawings in hand and inventory still take precedence.
    double DesignPreference(Actor p,Design d){
        var n=p.Temper;
        (int axis,double inclination)=d switch{
            Design.Spring=>(7,.60*n.Mercy+.40*n.Giving),
            Design.Escape or Design.Ward or Design.Iron=>(2,.70*n.Prudence+.30*n.Discipline),
            Design.Haste or Design.Bind=>(1,.50*n.Curiosity+.50*n.Discipline),
            _ when Formula.All[(int)d].Slot==GearSlot.Defense=>(2,.70*n.Prudence+.30*n.Discipline),
            _=>(3,.40*n.Drive+.30*n.Courage+.30*(100-n.Mercy))
        };
        return BlendNature(.20*(p.Values[axis]-50),inclination-50)/20;
    }
    // Finish a planned design, use inherited drawings, or research in stages.
    bool PracticeCraft(Actor p){
        var shop=p.Shop;var bag=p.Bag;var job=shop.Job;
        var skill=shop.SkillOf(job);
        if(skill.Batch is {} batch)return WorkBatch(p,skill,batch);
        if(job==Vocation.Forge){
            if(shop.Order==null&&shop.WearOrder==null&&shop.Project==null&&ForgeFlight(p))return true;
            var goal=ChooseForge(p);
            if(shop.Project!=goal){
                shop.Project=goal;shop.NeedMaterials=null;
                if(goal is {} targetDesign)TraceForge(p,targetDesign,"备料");
            }
            if(goal is {} high)return TryHighBatch(p,high);
            if(shop.Order is {} fixedOrder&&ForgeLaw.Is(fixedOrder))return false;
            if(shop.WearOrder==null&&shop.Shifts%6==0)
                foreach(var (kind,book) in ForgeBooks)
                    if(book.Copies<5&&shop.Knows(kind)&&bag.Drawings[(int)kind]==0&&bag.Sheets>0&&bag.Ink>0)
                        return PenBook(p,kind,book,false);
        }
        if(shop.WearOrder is int key){
            if(!HasPiece(p,key))return StartBatch(p,skill,null,Armory.All[key]);
            shop.WearOrder=null;shop.NeedMaterials=null;
            shop.Note(Tick,"已有"+Armory.All[key].Name+"，撤去待办的打造安排");
        }
        if(job==Vocation.Forge&&shop.Order==null&&skill.Study==null&&AutoPattern(p) is {} pattern)
            return StartBatch(p,skill,null,pattern);
        if(job==Vocation.Forge&&bag.Gear.Count>=8){
            // Reclaim only surplus, never the last copy of a pattern or worn equipment.
            Gear? spare=null;
            foreach(var g in bag.Gear){
                if(g.Equipped||spare!=null&&Worth(g)>=Worth(spare)||!Appraise(p).Equipment(g).Selling)continue;
                foreach(var h in bag.Gear)if(h!=g&&h.Kind==g.Kind&&Worth(h)>=Worth(g)){spare=g;break;}
            }
            if(spare!=null){
                bag.Gear.Remove(spare);bag.Ore++;bag.Hide++;AuditSupply(0,1,"回炉");AuditSupply(1,1,"回炉");
                shop.Note(Tick,"回炉多余的"+spare.Title+"，收回玄铁与兽皮");return true;
            }
        }
        var target=shop.Order??skill.Study;
        int first=job==Vocation.Forge?0:(int)Design.Fire;
        int end=job==Vocation.Forge?(int)Design.Fire:(int)Design.WindNail;
        if(target==null){
            Design? study=null,produce=null;
            int start=ShopRoll(p,1,end-first);
            double interest=double.NegativeInfinity,need=double.NegativeInfinity;
            for(int i=0;i<end-first;i++){
                int k=first+(start+i)%(end-first);
                var d=(Design)k;var f=Formula.All[k];
                bool usable=Fits(p,f);
                double priority=(usable?2:0)+DesignPreference(p,d);
                if(job==Vocation.Forge){
                    var old=bag.Worn(f.Slot);
                    if(usable&&old==null)priority+=8;
                    if(old?.Kind==d)priority-=4;
                }
                if(!shop.Knows(d)){
                    double desire=priority-2*f.Difficulty+(bag.Drawings[k]>0?20:0);
                    if(desire>interest){study=d;interest=desire;}
                }else{
                    // The shuffled start above only breaks exact ties.
                    double score=priority;
                    if(job==Vocation.Forge){
                        foreach(var g in bag.Gear)if(g.Kind==d)score-=5;
                    }else foreach(var s in bag.Papers)if(s.Kind==d)score-=(int)Math.Min(20,s.Count*2);
                    if(score>need){produce=d;need=score;}
                }
            }
            long sheets=0;
            if(job!=Vocation.Forge)foreach(var paper in bag.Papers)sheets=checked(sheets+paper.Count);
            bool full=job==Vocation.Forge?bag.Gear.Count>=7:sheets>=16;
            target=study!=null&&(produce==null||full||interest>=12||shop.Shifts%4==0)?study:full?null:produce;
            // Once an artisan reaches a higher tier, replace outdated stock even in a quiet town.
            if(target==null&&full&&CraftTier(p,skill)>0){
                for(int i=first;i<end;i++){
                    var d=(Design)i;var f=Formula.All[i];
                    if(!shop.Knows(d)||!Fits(p,f))continue;
                    if(job==Vocation.Forge){
                        if(bag.Worn(f.Slot) is {} old&&old.Tier>=Math.Min(f.MaxTier,CraftTier(p,skill)))continue;
                        if((shop.Pinned&(1<<(int)f.Slot))!=0)continue;
                    }else{
                        bool ready=false;
                        foreach(var paper in bag.Papers)
                            if(paper.Kind==d&&paper.Tier>=CraftTier(p,skill)){ready=true;break;}
                        if(ready)continue;
                    }
                    target=d;break;
                }
            }
        }
        if(target is not {} design)return false;
        if(!shop.Knows(design)){
            if(skill.Study!=design){skill.Study=design;skill.Progress=0;}
            bool copy=bag.Drawings[(int)design]>0;
            if(!copy&&++skill.Progress<StudyCost(design)){
                shop.Note(CraftNote(EntryKind.Research,design,skill.Progress,StudyCost(design)));return true;
            }
            MasterDesign(p,design);
            return true;
        }
        return StartBatch(p,skill,design,null);
    }
    partial void AuditWardMade(Actor p,Gear gear,bool personal);
    bool FinishBatch(Actor p,Design design,Satchel bag,CraftBatch? batch=null){
        var shop=p.Shop;var info=Formula.All[(int)design];var job=info.Job;
        var skill=shop.SkillOf(job);
        bool personal=bag==p.Bag;
        bool success=batch?.Succeeded??ShopRoll(p,3,100)<MakeChance(p,design);
        skill.Skill=Math.Min(100,skill.Skill+(success?3:1));
        if(ForgeLaw.Is(design))TraceForge(p,design,success?"炼成":"失败");
        if(!success){
            skill.Failed++;
            var failure=CraftNote(EntryKind.Failure,design,special:!personal);
            shop.Note(failure);
            if(info.Law!=null)
                LifeEvent(p,Deed.Craft,failure.Text+"，已用的稀有材料未能收回",
                    $"炼制{info.Name}没能成形。备下的材料已经用掉，重新开炉前得弄清失手之处。");
            return false;
        }
        skill.Made++;if(personal&&shop.Order==design)shop.Order=null;
        int tier=info.Law?.Rank??Math.Min(info.MaxTier,CraftTier(p,skill)),quality=Quality(skill.Skill,batch?.QualityRoll??ShopRoll(p,4,60));
        if(job==Vocation.Forge){
            var g=new Gear{Kind=design,Id=++GearSeq,Maker=p.Id,Tier=tier,Quality=quality,Charge=info.Capacity(quality)};
            bag.Gear.Add(g);if(personal)FitBest(p,g);
            AuditWardMade(p,g,personal);
        }else bag.AddPaper(design,tier,quality,2);
        var result=CraftNote(EntryKind.Success,design,tier,quality,!personal);
        shop.Note(result);
        var craft=job==Vocation.Forge?CraftMastery.Forge:CraftMastery.Scribe;
        bool mastery=NewCraftMastery(p,craft,skill.Skill);
        if(skill.Made==1||info.Law!=null||mastery)
            LifeEvent(p,Deed.Craft,result.Text+(mastery?"，此门手艺由此大成":""),job==Vocation.Forge?$"{info.Name}终于炼成，这次的火候值得细记。":
                $"{info.Name}终于画成，落笔时的灵力走向得好好记下。");
        else if(!personal)FactOf(p,Deed.Craft,result.Text);
        RecognizeCraftMastery(p,craft,skill.Skill);
        return true;
    }
}
