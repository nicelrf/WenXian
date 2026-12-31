namespace WenXian.Sim;

public sealed partial class Sect {
    public SortedDictionary<int,Dictionary<string,long>> Refusals=[];
}
public sealed partial class World {
    int StockPolicy(Actor p,string field,double disposition){
        int setting=I(field+Lore.Types[p.Type]);
        // Explicit never/always settings remain binding. The separate elder
        // bonus is applied to the blended base only after this decision.
        return setting is 0 or 100?setting:(int)Math.Round(BlendNature(setting,disposition));
    }
    public int Approval(Actor leader){
        var n=leader.Temper;
        int agree=StockPolicy(leader,"agree",50+.30*(n.Giving-50)+.16*(n.Trust-50)+.10*(50-n.Authority));
        return Math.Min(100,agree+I("elderBoost"));
    }
    public int PlunderRate(Actor leader){
        var n=leader.Temper;
        return StockPolicy(leader,"plunder",50+.38*(50-n.Mercy)+.36*(50-n.Giving)+.16*(n.Drive-50));
    }
    public int ExtraStock(Actor p){
        var n=p.Temper;
        return StockPolicy(p,"keep",42+.34*(n.Prudence-n.Giving));
    }
    public string WithdrawalBlock(Sect s,Actor? p,bool cash=false){
        if(!s.WildCourt)return StockBlock(s,p);
        if(!Exists(s)||!s.Has(Hall.Store))return "库房已毁，待重建";
        if(p==null||!HasKit(p)||MemberOf(p)!=s)return "请选本宗在世门人";
        if(p.Id==s.Leader)return "";
        if(s.Direct.ContainsKey(p.Id))return cash?"亲传只可领用实物":"";
        if(!s.Elders.Contains(p.Id))return "普通弟子无权领用公产";
        return Get(s.Leader)==null?"宗主空缺，暂缓审批":"";
    }
    public long RefusedUntil(Sect s,Actor p,string category)=>s.Refusals.GetValueOrDefault(p.Id)?.GetValueOrDefault(category)??0;
    // Check ownership, quantities and capacity first. Never roll while drawing a page.
    bool Permission(Sect s,Actor p,string category,string detail,bool cash=false){
        if(WithdrawalBlock(s,p,cash)!="")return false;
        if(!s.WildCourt)return true;
        if(s.Elders.Contains(p.Id)){
            if(RefusedUntil(s,p,category)>Tick)return false;
            var leader=Get(s.Leader)!;int rate=Approval(leader);
            if(!Chance(rate)){
                if(!s.Refusals.TryGetValue(p.Id,out var denied))s.Refusals[p.Id]=denied=[];
                denied[category]=Tick+Month*I("requestWait");
                string reply=leader.Name+"驳回申请 · "+detail;
                LogCourt(s.Ledger,p.Name,reply);
                Attach(p,-2);FactOf(p,Deed.Membership,reply,leader.Id,personal:true);
                Think(p,"宗主驳回了我的请领，这几个月得另想办法。");
                return false;
            }
            LogCourt(s.Ledger,p.Name,leader.Name+"准领 · "+detail);
            Attach(p,2);FactOf(p,Deed.Membership,"宗主准领"+detail,leader.Id,personal:true);
        }else{
            LogCourt(s.Ledger,p.Name,(p.Id==s.Leader?"宗主支取 · ":"亲传领用 · ")+detail);
            p.Shop.Note(Tick,"从"+s.Name+"领用"+detail);
        }
        return true;
    }
    public bool MoveWear(Sect s,Actor p,Wearable piece,bool deposit){
        if(!s.WildCourt||piece.Equipped)return false;
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        if(from.AttireItems?.Contains(piece)!=true)return false;
        string title=piece.Info.Name+" #"+piece.Id;
        if(deposit?StockBlock(s,p)!="":!Permission(s,p,"装备",title))return false;
        from.AttireItems.Remove(piece);piece.ClearListing();(to.AttireItems??=[]).Add(piece);
        if(!deposit&&!p.ManualWear)ConsiderPiece(p,piece);
        if(deposit)LogCourt(s.Ledger,p.Name,"交存 · "+title);
        RefreshOffers(p);return true;
    }
    public bool MoveSkyStone(Sect s,Actor p,long id,bool deposit){
        if(!s.WildCourt)return false;
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        if(from.SkyStones?.Contains(id)!=true)return false;
        if(deposit?StockBlock(s,p)!="":!Permission(s,p,"补天石","补天石 #"+id))return false;
        from.SkyStones.Remove(id);(to.SkyStones??=[]).Add(id);
        if(deposit)LogCourt(s.Ledger,p.Name,"交存 · 补天石 #"+id);
        return true;
    }
    bool AskCash(Sect s,Actor p,int need,string purpose,bool full){
        if(need<=0||WithdrawalBlock(s,p,true)!="")return false;
        long target=need+(p.Id==s.Leader?(long)need*ExtraStock(p)/100:0);
        int take=(int)Math.Min(Math.Min(target,Spendable(s)),int.MaxValue-p.Stones);
        if(take==0||full&&take<need)return false;
        return MoveMaterial(s,p,5,false,take,purpose);
    }
    // Only the small set of office holders searches the stock. Each may request one
    // real item per inspection. Requests never interrupt meditation, journeys or duels.
    void ManageRequisitions(Sect s){
        if(!s.Has(Hall.Store))return;
        void Visit(int id){
            if(Get(id) is not {} p||IsPossessed(p)||!Free(p)||p.Plan!=null||InCampaign(p)||p.End<=Tick)return;
            var b=s.Stock;bool direct=s.Direct.ContainsKey(p.Id);
            int excess=ExtraStock(p);
            bool hoard=direct&&IdentityRoll(Seed,id,unchecked(73901+(int)(Tick/Month)))%100<Math.Clamp(excess-40,0,95);
            if(p.Rank==0&&MissingPills(p)>0&&s.Pills>0){MovePill(s,p,false);return;}
            if(AtSect(p,s)&&b.Medicines is {Count:>0} medicine&&RefusedUntil(s,p,"丹药")<=Tick){
                var dose=medicine.Find(item=>item.Kind>=Medicine.Spring&&NeedsDrug(p,item.Kind));
                if(dose!=null&&MoveDrug(s,p,dose,false))return;
            }
            if(p.Rank==3&&p.RootCount+(p.Bag.SkyStones?.Count??0)<5&&b.SkyStones is {Count:>0} gems){
                MoveSkyStone(s,p,gems[0],false);return;
            }
            if(!p.ManualWear&&b.AttireItems is {Count:>0} items&&RefusedUntil(s,p,"装备")<=Tick){
                Wearable? upgrade=null;int best=0;
                foreach(var w in items){
                    if(w.Info.Rank>p.Rank)continue;
                    int gain=Preference(p,w)-(p.Wearing(w.Info.Slot) is {} old?Preference(p,old):0);
                    if(gain<=best||ChangeBlock(p,w.Info.Slot,w.Info,w)!="")continue;
                    best=gain;upgrade=w;
                }
                if(upgrade!=null){MoveWear(s,p,upgrade,false);return;}
            }
            if(RefusedUntil(s,p,"法器")<=Tick)foreach(var g in b.Gear){
                if(!Fits(p,g.Info)||(p.Shop.Pinned&(1<<(int)g.Info.Slot))!=0)continue;
                if(!hoard&&p.Bag.Worn(g.Info.Slot) is {} old&&Worth(old)>=Worth(g))continue;
                MoveGear(s,p,g,false);return;
            }
            if(p.Rank<2&&p.Sword==0&&p.Boat==0&&(b.Boats.Count+b.Swords.Count)>0){
                bool boat=b.Swords.Count==0||p.PreferBoat&&b.Boats.Count!=0;
                MoveFlight(s,p,(boat?b.Boats:b.Swords)[0],boat,false);return;
            }
            if(RefusedUntil(s,p,"符箓")<=Tick)foreach(var stack in b.Papers){
                if(!hoard&&!Appraise(p).WantsPaper(stack.Kind,stack.Tier,stack.Quality))continue;
                long amount=Math.Min(stack.Count,1+Math.Max(0,excess)/40+(hoard?3:0));
                MovePaper(s,p,stack,false,amount);return;
            }
            if(hoard&&s.Pills>0){MovePill(s,p,false);return;}
            if(p.Shop.Job!=Vocation.None){
                int lo=p.Shop.Job==Vocation.Forge?0:2,hi=lo==0?2:5;
                for(int i=lo;i<hi;i++){
                    long n=Math.Min(Supply(b,i),(i==4?1:3+Math.Max(0,excess)/25)-Supply(p.Bag,i));
                    if(n>0){MoveMaterial(s,p,i,false,n);return;}
                }
            }
            if(!direct&&p.Available<I("courtAid"))AskCash(s,p,I("courtAid")-p.Available,"日用",false);
        }
        Visit(s.Leader);
        foreach(int id in s.Elders)Visit(id);
        foreach(int id in s.Direct.Keys)Visit(id);
    }
}
