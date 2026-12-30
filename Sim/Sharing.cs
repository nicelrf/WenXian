namespace WenXian.Sim;

public sealed partial class World {
    // Work and medical bills are the floor. Temperament only divides the
    // remainder. A gift is a preference, not a second stack or a promise.
    Holding DivideSurplus(Actor p,long count,long keep,string reason,bool medicine=false,bool scarce=false,bool tool=false){
        if(keep>=count||NatureWeight==0)return new(count,keep,reason);
        var n=p.Temper;
        bool shortOfCash=p.Available<4;
        double caution=BlendNature(0,.48*(n.Prudence-50)+.38*(50-n.Giving)+.14*(n.Drive-50));
        double kindness=BlendNature(0,.65*(n.Giving-50)+.18*(n.Loyalty-50)+.17*(n.Family-50)+
            (medicine ? .22*(n.Mercy-50) : 0));
        // Hold a small reserve, never a percentage of an arbitrarily large
        // inventory. A repeatable tool seldom needs a second copy.
        if(shortOfCash)caution-=6;
        int reserve=tool?0:caution>=16?2:caution>=(scarce?6:8)?1:0;
        long extra=Math.Min(count-keep,reserve);
        long available=count-keep-extra;
        long gift=0;
        if(available>0&&kindness>=9&&(!shortOfCash||available>=3||kindness>=17))
            gift=kindness>=18&&available>=4?2:1;
        // Keep the name of the pending recipe or order visible alongside
        // the discretionary portion. A reserve need not be the whole stack.
        if(extra>0)reason=keep>0?reason+"，另存些备用":scarce?"得来不易，暂留备用":"多备些，免得临时短缺";
        else if(gift>0){
            string wish=medicine&&n.Mercy>=75?"愿留些救急":n.Family>=80||n.Loyalty>=80?
                "愿分些给亲友":"愿分些给有需要的人";
            reason=keep>0?reason+"，"+wish:wish;
        }else if(shortOfCash&&keep==0)reason="手头缺灵石，愿意出让";
        return new(count,keep+extra,reason,gift);
    }

    // Only called on an existing meeting. Ties are directional. Do not
    // inspect distant inventories or change where or when people meet.
    bool WillShareItem(Actor from,Actor to,Holding h,bool urgent=false){
        if(from==to||from.Withhold||h.ForGift+h.Offered<=0||Shuns(from,to.Id)||Shuns(to,from.Id))return false;
        var n=BehaviorNature(from);
        bool family=ImmediateKin(from,to.Id);
        bool teacher=from.Teacher==to.Id||to.Teacher==from.Id;
        bool gratitude=Owed(from,to.Id)!=null;
        bool close=family||teacher||from.Friend==to.Id;
        int like=from.Affinity(to.Id);
        int trust=from.Links.GetValueOrDefault(to.Id)?.Trust??0;
        if(!close&&!gratitude&&like<=55&&!(urgent&&n.Mercy>=75&&like>=0))return false;
        double goodwill=BlendNature(0,.70*(n.Giving-50)+.20*(n.Loyalty-50)+
            (family ? .40*(n.Family-50) : 0)+(urgent ? .55*(n.Mercy-50) : 0)+
            (close||gratitude ? .25*(n.Loyalty-50) : 0));
        double desire=goodwill+Math.Clamp(like,-100,100)*.08+Math.Clamp(trust,-100,100)*.04+
            (h.ForGift>0?8:0)+(close?5:0)+(gratitude?8:0)+(urgent?6:0);
        // A trusted friend or a medical emergency may matter more than a
        // sale. Never surrender a unit protected for personal use.
        return desire>=(from.Available<4&&h.ForGift==0?18:12);
    }
}
