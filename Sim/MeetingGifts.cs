using static WenXian.Sim.Medicine;

namespace WenXian.Sim;

public sealed partial class World {
    // Called by Social only after an actual conversation. This never supplies
    // a candidate for an invitation, a journey, or a search for a partner.
    readonly record struct MeetingOffer(Actor From,Actor To,int Kind,Medicinal? Unit,int Priority,bool Earmarked,string Use);

    bool FreeToExchangeGift(Actor p){
        if(!HasKit(p)||IsPossessed(p)||Solitary(p)||p.Moving||p.BusyField||p.Encounter!=null||
            p.Mind.Interrupted||p.Mind.Bias[(int)Work.Keep]==2||p.Plan!=null||p.Party!=null||
            p.Cargo.Count!=0||p.TaskMine>=0||p.Refining||InCampaign(p))return false;
        // Count a full month from the last gift, including across a month
        // boundary. Both sides record the transfer, even after a save/load.
        for(int i=p.History.Count-1;i>=0&&Tick-p.History[i].Tick<Month;i--)
            if(p.History[i].Tag is FactTag.MeetingGift or FactTag.UrgentGift)return false;
        return true;
    }
    void ConsiderMeetingGift(Actor from,Actor to,ref MeetingOffer? best){
        if(from.Withhold)return;
        bool hurt=to.InjuryUntil>Tick&&!to.WoundDosed&&to.Bag.Doses(Spring)+to.Bag.Doses(Marrow)==0;
        bool impaired=NeedsRestoring(to)&&to.Bag.Doses(Restore)==0;
        bool close=Friendly(from,to)||Owed(from,to.Id)!=null;
        if(!close&&!hurt&&!impaired)return;
        if(from.Bag.Medicines is {Count:>0} items){
            int seen=0,plan=DesiredRecipe(to);
            foreach(var unit in items){
                int k=unit.Kind;
                if((seen&(1<<k))!=0)continue;
                seen|=1<<k;
                if(Locked(from,Exchange.FirstMedicine+k)||!NeedsDrug(to,k))continue;
                bool treatment=plan>=0&&Recipes[plan].Needs(k)>to.Bag.Doses(k)&&
                    (Recipes[plan].Product==Restore&&impaired||Recipes[plan].Product is Spring or Marrow&&hurt);
                bool urgent=k==Restore&&impaired||k is Spring or Marrow&&hurt||treatment;
                if(!close&&!urgent)continue;
                (int rank,string use)=k switch{
                    Restore=>(100,"疗治旧伤"),
                    Marrow or Spring when hurt=>(98,"调养伤势"),
                    _ when treatment=>(90,"凑齐疗伤药材"),
                    <Spring when SavedForDose(to,k)>to.Bag.Doses(k)=>(80,"备齐丹方"),
                    <Spring when ForgeNeed(to,k)>0=>(70,"备料炼器"),
                    CalmDraught=>(60,"调和功法"),
                    SpiritDraught=>(60,"补充灵力"),
                    Evergreen=>(40,"驻颜"),
                    <Spring=>(30,"备料炼丹"),
                    _=>(20,"随身备药")
                };
                if(best is {} old&&(rank<old.Priority||rank==old.Priority&&old.Earmarked))continue;
                var holding=MedicineStock(from,k);
                // Among equally useful items, give a reserved gift first.
                if(best?.Priority==rank&&holding.ForGift==0)continue;
                if(WillShareItem(from,to,holding,urgent))
                    best=new(from,to,k,unit,rank,holding.ForGift>0,use);
            }
        }
        if(!close||best is {Priority:>=80})return;
        for(int k=0;k<Exchange.SupplyCount;k++){
            if(Supply(from.Bag,k)==0||Locked(from,Exchange.FirstSupply+k))continue;
            long have=Supply(to.Bag,k);
            int required=WorkNeed(to,k);
            // A pending bill or a missing basic ingredient for the recipient's
            // current trade. An enlarged speculative reserve isn't a shortfall.
            bool active=required>have;
            if(!active&&(have>=(k is 0 or 2?2:1)||!NeedsSupply(to,k)))continue;
            int rank=active?(k==4?75:70):35;
            if(best is {} old&&(rank<old.Priority||rank==old.Priority&&old.Earmarked))continue;
            var holding=SupplyStock(from,k);
            if(best?.Priority==rank&&holding.ForGift==0||!WillShareItem(from,to,holding))continue;
            best=new(from,to,k,null,rank,holding.ForGift>0,k<2?"备料炼器":k==4?"执笔画符":"备齐纸墨");
        }
    }
    bool TryMeetingGift(Actor a,Actor b){
        if(a==b||a.Site!=b.Site||!FreeToExchangeGift(a)||!FreeToExchangeGift(b)||
           Shuns(a,b.Id)||Shuns(b,a.Id))return false;
        MeetingOffer? best=null;
        ConsiderMeetingGift(a,b,ref best);
        ConsiderMeetingGift(b,a,ref best);
        if(best is not {} gift)return false;
        var from=gift.From;var to=gift.To;
        // Use the same trust and independence as an invited gift but keep the
        // decision stable for this pair. Do not change any social random draws.
        if(to.Mind.Bias[(int)Work.Keep]!=1&&
           IdentityRoll(Seed^from.Id,to.Id,unchecked((int)(Tick/Month)+182513))%10000>=
           GiftAcceptanceRate(from,to,true)*100)return false;
        string name;
        if(gift.Unit is {} unit){
            from.Bag.MoveDose(to.Bag,unit);
            name=Medicine.Names[gift.Kind]+" #"+unit.Id;
        }else{
            Supply(from.Bag,gift.Kind)--;
            Supply(to.Bag,gift.Kind)++;
            name=SupplyNames[gift.Kind]+(gift.Kind==4?"一支":gift.Kind==2?"一张":"一份");
        }
        RefreshOffers(from);RefreshOffers(to);
        string sent="相谈时将"+name+"赠予"+to.Name+"，助其"+gift.Use;
        string got="相谈时收下"+from.Name+"所赠的"+name+"，用以"+gift.Use;
        from.Shop.Note(Tick,sent);to.Shop.Note(Tick,got);
        var tag=gift.Priority>=90?FactTag.UrgentGift:FactTag.MeetingGift;
        FactOf(from,Deed.Treasure,sent,to.Id,tag:tag,personal:true);
        FactOf(to,Deed.Treasure,got,from.Id,tag:tag,personal:true);
        if(tag==FactTag.UrgentGift){
            React(from,$"{to.Name}正需{gift.Use}，这份药物送在眼下才派得上用场。",ThoughtKind.TurningPoint);
            React(to,$"正为{gift.Use}发愁，{from.Name}送来的药物来得及时。",ThoughtKind.TurningPoint);
        }
        ShowMoment(Gesture.Gift,from,to);
        return true;
    }
}
