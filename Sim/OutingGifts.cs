namespace WenXian.Sim;

public sealed partial class World {
    // Selection is read-only. Nothing leaves a bag or disappears from sale in
    // response to a letter. Re-evaluate both inventories at the meeting.
    readonly record struct VisitGift(Gear? Gear=null,Manuscript? Copy=null,Design? Plan=null,PaperStack? Paper=null,SecretArt Manual=SecretArt.None,ArrayBook? ArrayVolume=null){
        public bool StudyGift=>ArrayVolume!=null||Copy!=null||Plan!=null||Manual!=SecretArt.None;
        public string Name(World world)=>ArrayVolume is {} v?v.Label:Gear is {} g?$"{g.Title}（编号 {g.Id}）":
            Copy is {} c?"《"+world.Laws[c.Law].Name+"》抄本":
            Manual!=SecretArt.None?"《"+BookOf(Manual).Name+"》卷册":
            Plan is {} d?Formula.PlanNames[(int)d]:Paper!.Title;
    }
    VisitGift? GiftFor(Actor from,Actor to,string? chosen=null,List<string>? choices=null,bool receiving=false){
        if(!KnownGuest(from,to)||from==to||from.Withhold&&chosen==null&&choices==null||Solitary(from)||!HasKit(from)||Shuns(from,to.Id)||
            !Friendly(from,to)&&Owed(from,to.Id)==null)return null;
        VisitGift? Consider(VisitGift gift){
            if(choices==null)return chosen==null||gift.Name(this)==chosen?gift:null;
            choices.Add(gift.Name(this));
            return null;
        }
        var bag=from.Bag;
        // A remote proposal names surplus from the sender's own bag. The recipient
        // checks their needs only when the offer arrives.
        if(!receiving&&!InConversation(from,to)){
            var surplus=Appraise(from);
            foreach(var g in bag.Gear){
                if(g.Equipped||g.Ready>Tick||g.Charge<GearCost(g)||Locked(from,(int)g.Kind))continue;
                if(bag.Worn(g.Info.Slot) is {} worn&&Worth(worn)>=Worth(g)&&surplus.Equipment(g).Selling&&
                    Consider(new(Gear:g)) is {} gear)return gear;
            }
            if(!Locked(from,FirstCopy)){
                foreach(var c in bag.Copies)
                    if(from.Arts.Contains(c.Law)&&surplus.Copies(c.Law,1).Selling&&Consider(new(Copy:c)) is {} copy)return copy;
                if(bag.SecretCopies!=null)foreach(var book in Manuscripts)
                    if(OfferedManuals(from,book.Art)>0&&Consider(new(Manual:book.Art)) is {} manual)return manual;
                if(bag.Arrays!=null)foreach(var v in bag.Arrays)
                    if((!v.Copied||v.Copy)&&Consider(new(ArrayVolume:v)) is {} volume)return volume;
            }
            for(int i=0;i<bag.Drawings.Length;i++){
                var d=(Design)i;
                if(bag.Drawings[i]>0&&from.Shop.Knows(d)&&!Locked(from,Exchange.Plan(d))&&
                    surplus.Drawing(d,bag.Drawings[i]).Selling&&Consider(new(Plan:d)) is {} plan)return plan;
            }
            foreach(var s in bag.Papers)
                if(s.Count>=2&&!Locked(from,(int)s.Kind)&&surplus.Paper(s).Selling&&Consider(new(Paper:s)) is {} paper)return paper;
            return null;
        }
        if(Solitary(to)||!HasKit(to)||Shuns(to,from.Id))return null;
        var dest=to.Bag;
        if(bag.Arrays!=null&&!Locked(from,FirstCopy))foreach(var v in bag.Arrays)
            if((!v.Copied||v.Copy)&&MemberOf(to) is {} sect&&!sect.ArrayLibrary.ContainsKey(v.Grade)&&
                dest.Arrays?.Any(b=>b.Grade==v.Grade)!=true&&MemberOf(from)!=sect&&
                Consider(new(ArrayVolume:v)) is {} volume)return volume;
        if(bag.Copies.Count==0&&bag.SecretCopies==null&&bag.Gear.Count<=1&&
           (bag.Papers.Count==0||bag.Papers.Count==1&&bag.Papers[0].Count==1)&&
           (to.Shop.Job==Vocation.None||!bag.Drawings.AsSpan().ContainsAnyExcept(0L)))return null;
        var spare=Appraise(from);var need=Appraise(to);
        // A usable improvement, never someone's worn piece, last defense or
        // manually pinned choice. A newly equipped piece cannot be passed back.
        if(bag.Gear.Count>1){
            var attack=bag.Worn(GearSlot.Attack);var defense=bag.Worn(GearSlot.Defense);
            var theirAttack=dest.Worn(GearSlot.Attack);var theirDefense=dest.Worn(GearSlot.Defense);
            foreach(var g in bag.Gear){
                var slot=g.Info.Slot;
                if(g.Equipped||g.Ready>Tick||g.Charge<GearCost(g)||Locked(from,(int)g.Kind)||
                    (to.Shop.Pinned&(1<<(int)slot))!=0||!Fits(to,g.Info))continue;
                var worn=slot==GearSlot.Attack?attack:defense;
                var old=slot==GearSlot.Attack?theirAttack:theirDefense;
                if(worn!=null&&Worth(worn)>=Worth(g)&&(old==null||Worth(old)<Worth(g))&&
                    spare.Equipment(g).Selling&&Consider(new(Gear:g)) is {} gear)return gear;
            }
        }
        if(!Locked(from,FirstCopy))foreach(var c in bag.Copies){
            if(!from.Arts.Contains(c.Law)||!CanStudy(to,Laws[c.Law])||!spare.Copies(c.Law,1).Selling||
                need.Copies(c.Law,1).Kept==0)continue;
            bool duplicate=false;
            foreach(var owned in dest.Copies)if(owned.Law==c.Law){duplicate=true;break;}
            if(!duplicate&&Consider(new(Copy:c)) is {} copy)return copy;
        }
        if(bag.SecretCopies!=null&&!Locked(from,FirstCopy))foreach(var book in Manuscripts)
            if(OfferedManuals(from,book.Art)>0&&WantsManual(to,book.Art)&&
                Consider(new(Manual:book.Art)) is {} manual)return manual;
        if(to.Shop.Job!=Vocation.None&&bag.Drawings.AsSpan().ContainsAnyExcept(0L)){
            for(int i=0;i<bag.Drawings.Length;i++){
                var d=(Design)i;
                if(bag.Drawings[i]>0&&dest.Drawings[i]==0&&Formula.All[i].Job==to.Shop.Job&&
                    from.Shop.Knows(d)&&!to.Shop.Knows(d)&&!Locked(from,Exchange.Plan(d))&&
                    spare.Drawing(d,bag.Drawings[i]).Selling&&need.Drawing(d,1).Kept>0&&
                    Consider(new(Plan:d)) is {} plan)return plan;
            }
        }
        foreach(var s in bag.Papers){
            if(s.Count<2||Locked(from,(int)s.Kind)||!spare.Paper(s).Selling)continue;
            bool has=false;
            foreach(var held in dest.Papers)if(held.Kind==s.Kind){has=true;break;}
            if(!has&&need.WantsPaper(s.Kind,s.Tier,s.Quality)&&Consider(new(Paper:s)) is {} paper)return paper;
        }
        return null;
    }

    bool CanOfferGift(Actor from,Actor to)=>GiftFor(from,to)!=null;
    string OfferedGiftName(Actor from,Actor to)=>GiftFor(from,to)?.Name(this)??"";
    public string[] ControlGiftOptions(Actor to){
        if(Get(PossessedId) is not {} from||Get(to.Id)!=to)return [];
        var options=new List<string>();
        GiftFor(from,to,choices:options);
        return options.Distinct().ToArray();
    }
    bool MatchesOutingGift(Actor from,Actor to,Outing o)=>o.SelectedGift?
        GiftFor(from,to,o.Gift)!=null:o.Gift==OfferedGiftName(from,to);
    bool WillTakeGift(Actor from,Actor to,Outing? o=null,string? direct=null){
        if(to.Mind.Bias[(int)Work.Keep]==2||direct==null&&from.Mind.Bias[(int)Work.Keep]==2||
            GiftFor(from,to,direct??o?.Gift,receiving:true) is not {} gift)return false;
        if(to.Mind.Bias[(int)Work.Keep]==1)return true;
        return Chance(GiftAcceptanceRate(from,to,gift.Paper==null));
    }
    double GiftAcceptanceRate(Actor from,Actor to,bool substantial){
        int trust=to.Links.GetValueOrDefault(from.Id)?.Trust??0;
        double basis=55+to.Affinity(from.Id)*.2+trust*.15-Doubt(to,from.Id)+(substantial?10:0);
        var n=to.Temper;
        return PersonalChance(Math.Clamp(basis,5,97),50+.15*(to.Values[7]-50),
            (2*n.Trust+n.Loyalty+100-n.Independence)/4);
    }
    bool FinishGiftVisit(Actor from,Actor to,string? chosen=null,bool direct=false,bool gathered=false){
        if(!Together(from,to)||!gathered&&!InConversation(from,to)||from.BusyField||to.BusyField||
            from.Encounter!=null||to.Encounter!=null||GiftFor(from,to,chosen,receiving:true) is not {} gift)return false;
        var bag=from.Bag;var dest=to.Bag;
        if(gift.ArrayVolume is {} v){
            if(!bag.Arrays!.Remove(v))return false;
            (dest.Arrays??=[]).Add(v);
        }else if(gift.Gear is {} g){
            bag.Gear.Remove(g);dest.Gear.Add(g);FitBest(to,g);
        }else if(gift.Copy is {} c){
            bag.Copies.Remove(c);dest.Copies.Add(c);
        }else if(gift.Manual!=SecretArt.None){
            if(!TransferManual(from,to,gift.Manual))return false;
        }else if(gift.Plan is {} d){
            bag.Drawings[(int)d]--;dest.Drawings[(int)d]++;
        }else if(gift.Paper is {} s){
            bag.UsePaper(s);dest.AddPaper(s.Kind,s.Tier,s.Quality);
        }else return false;
        RefreshOffers(from);RefreshOffers(to);
        string name=gift.Name(this);
        string sent=(direct?"当面将":"应约相见，将")+name+"赠予"+to.Name;
        string got=(direct?"当面收下":"赴约收下")+from.Name+"所赠的"+name+(gift.Gear!=null?"，当场佩戴":"");
        from.Shop.Note(Tick,sent);to.Shop.Note(Tick,got);
        int art=gift.Copy?.Law??-1;
        FactOf(from,Deed.Treasure,sent,to.Id,art,personal:true);
        FactOf(to,Deed.Treasure,got,from.Id,art,personal:true);
        ShowMoment(gift.StudyGift?Gesture.Scroll:Gesture.Gift,from,to);
        var bond=Link(to,from);
        bond.Like=Math.Min(100,bond.Like+5);bond.Trust=Math.Min(100,bond.Trust+4);
        React(from,gift.StudyGift?"交给"+to.Name+"研习，才不枉这番心血。":
            "有了这件东西，"+to.Name+"出门也多一分保障。");
        React(to,from.Name+"竟还记得我缺什么，这份心意我收下了。");
        MarkFriendship(from,to);
        return true;
    }
}
