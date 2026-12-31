using static WenXian.Sim.Lore;

namespace WenXian.Sim;

// Pure inventory appraisal. The UI, price book and actual seller use the same decision.
// No new rolls, saved quotas or mutable flags on items when they change hands.
public readonly record struct Holding(long Count,long Kept,string Reason,long ForGift=0){
    public long Offered=>Count-Kept-ForGift;
    public bool Selling=>Offered>0;
}

public sealed partial class World {
    public readonly struct Appraisal {
        readonly World w;
        readonly Actor p;
        readonly int pressure;
        readonly bool away,injured,shortOfCash;
        readonly string motive;
        internal Appraisal(World world,Actor owner){
            w=world;p=owner;
            string type=Types[p.Type];
            int[] v=p.Values;
            // Initiative, planning and personal risk preferences. Even the same type can
            // reach a different decision after a trip, an injury or a change of career.
            int mbti=(type[0]=='E'?5:-5)+(type[1]=='N'?3:-3)+(type[2]=='T'?3:-3)+(type[3]=='P'?11:-11)
                +(v[3]+v[5]-v[2]-v[4])/8;
            var nature=p.Temper;
            double release=.28*(nature.Courage-nature.Prudence)+.12*(nature.Social-50)+.12*(nature.Giving-50);
            int tendency=(int)Math.Round(w.BlendNature(mbti,release));
            away=p.Site!=p.Home||p.Journey!=0||p.Plan!=null;
            injured=p.InjuryUntil>w.Tick||p.Act==Work.Heal;
            int costs=p.Shop.Order!=null||p.Shop.WearOrder!=null?10:4;
            int need=p.Available>=costs?0:22*(costs-p.Available)/costs;
            shortOfCash=need>0;
            pressure=tendency+need-(p.Available>=w.I("pillCost")?6:0);
            motive=shortOfCash?"手头缺灵石":tendency>0?"想轻装出行":"暂时用不上";
        }
        // Score of the most useful unit, then diminishing utility for further units.
        // Solve directly for the positive part even for a very large stack.
        Holding Decide(long count,int need,int decline,string why,string surplus){
            if(count<=0)return default;
            if(p.Child)return new(count,count,"尚未成年");
            int value=need-pressure;
            long kept=Math.Clamp((long)(value+decline-1)/decline,0,count);
            return new(count,kept,kept==0?(shortOfCash?motive:need<0?surplus:motive):
                kept<count?"自用有余，余下换灵石":need<0?"想留作日后备用":why);
        }
        public Holding Pills(){
            int count=p.Bag.Pills;
            if(count==0)return default;
            if(p.Rank>0||p.Refining){
                bool mentor=p.Goal==3||p.Pupils.Count>0;
                return Decide(count,mentor?-7:-39,17,"想留给门人",p.Refining?"已服足一份":"已经筑基");
            }
            int dose=w.PillCount(p);
            if(count<dose)return new(count,count,w.CanPassPills(p)?"余寿已不足炼化，盼能留给亲近之人":"留作筑基，尚缺"+(dose-count)+"颗");
            string why=p.Child?"留待成年筑基":p.End<=w.Tick+w.RefiningTicks?"余寿不足以炼化":"已凑齐一份，留待炼化";
            if(count==dose)return new(count,count,why);
            // Personal preference applies only above the protected dose, regardless of origin.
            bool urgent=p.Retry>w.Tick||p.Left(w.Tick)<20;
            int need=35+(p.Goal==0?12:0)+(urgent?22:0)+(w.PillOffer.Available(1)?0:9);
            long kept=Math.Max(dose,Decide(count,need,Math.Max(1,36/dose),why,"").Kept);
            return new(count,kept,kept<count?"留足筑基所需，只卖余丹":why);
        }
        public Holding Paper(Design kind,int tier,int quality,long count){
            bool defense=kind is Design.Ward or Design.Iron or Design.Escape or Design.Spring;
            bool healing=kind==Design.Spring&&injured;
            int need=9+quality*4+Math.Clamp(tier-p.Rank,-3,3)*4+(away?16:0)
                +(defense&&injured?16:0)
                +(healing?30:0)+(p.Rank==0&&p.Bag.Worn(GearSlot.Attack)==null?13:0)
                +(int)Math.Round(4*w.DesignPreference(p,kind))
                -(p.Shop.Job==Vocation.Scribe&&p.Shop.Knows(kind)?9:0);
            return Decide(count,need,10,healing?"伤后调养":away?"留作旅途应急":defense?"防身备用":"留作斗法备用","已有更好的手段");
        }
        public Holding Paper(PaperStack stack)=>Paper(stack.Kind,stack.Tier,stack.Quality,stack.Count);
        public bool WantsPaper(Design kind,int tier,int quality){
            long n=0;
            foreach(var s in p.Bag.Papers)
                if(s.Kind==kind&&s.Tier>=tier&&s.Quality>=quality)n+=s.Count;
            return Paper(kind,tier,quality,n+1).Kept>n;
        }
        public Holding Drawing(Design kind,long count){
            var job=Formula.All[(int)kind].Job;
            bool studying=p.Shop.Order==kind||p.Shop.SkillOf(job).Study==kind;
            bool learned=p.Shop.Knows(kind);
            if(ForgeLaw.Is(kind)&&!learned&&p.Shop.Job==Vocation.Forge)return new(count,Math.Min(1,count),"留作研读锻造法");
            int use=learned?(p.Goal==3?-9:-31):studying?51:p.Shop.Job==job?18:-10;
            return Decide(count,use,24,learned?"留作传授":studying?"正在研制":"准备研习",learned?"已掌握图谱":"暂未从事此业");
        }
        public Holding Equipment(Gear g){
            if(g.Equipped)return new(1,1,"正在佩戴");
            var old=p.Bag.Worn(g.Info.Slot);
            bool fits=Fits(p,g.Info);
            if(g.Info.Law!=null&&old!=null&&old.Kind==g.Kind)return new(1,0,"同式已有佩戴，余器可售");
            int use=!fits?-38:old==null?33:Math.Clamp((Worth(g)-Worth(old))*2,-25,20)
                +(old.Charge<g.Charge?9:0)+(away?11:0)-(old.Kind==g.Kind?19:0);
            return Decide(1,use,1,away?"出行备用":"留作替换",fits?"已有趁手法器":"与流派不合");
        }
        public bool WantsFlight(bool boat)=>Flight(boat,1).Kept>0;
        public Holding Flight(bool boat,int incoming=0){
            long count=boat?p.Bag.Boats.Count:p.Bag.Swords.Count;
            if((boat?p.Boat:p.Sword)>0)count++;
            bool other=(boat?p.Sword:p.Boat)>0;
            bool prefer=p.PreferBoat==boat;
            int use=(p.Rank>=2?-28:26)+(p.Goal==1?15:0)+(away?20:0)+(prefer?6:-6)-(other&&!prefer?24:0);
            var result=Decide(count+incoming,use,40,away?"还要赶路":"留作代步",p.Rank>=2?"已能自行遁空":"另有代步法器");
            if(result.Kept==0&&result.Count>0){
                if((p.Moving||p.Pilot!=null)&&p.Mode==(boat?Way.Boat:Way.Sword))
                    return new(result.Count,1,"行程中正在使用");
                if(p.CrossingGoal!=null)return new(result.Count,1,"留作渡海");
            }
            return result;
        }
        public Holding Copies(int id,int count){
            var f=w.Laws[id];
            if(p.Studying(id) is {NeedsTeacher:false})return new(count,0,"已经在研习，余卷可转让");
            bool known=p.Arts.Contains(id);
            bool canStudy=!known&&w.Qualified(p,f);
            bool later=!known&&!canStudy&&(f.School==Discipline.None||p.Rank==0||w.CanLearn(p,f.School,f.Basic));
            int use=known?(p.Goal==3?-18:-40):canStudy?44+(int)f.Grade*3+(p.Aim==Aspiration.Study?14:0):later?7:-32;
            return Decide(count,use,59,known?"有意传授":canStudy?"准备研读":"留待破境后研读",
                known?"已经习得":"流派不合");
        }
        public bool OffersCopy(Manuscript copy){
            int n=0,index=-1;
            foreach(var c in p.Bag.Copies)if(c.Law==copy.Law){
                if(c==copy)index=n;
                n++;
            }
            return index>=0&&index>=Copies(copy.Law,n).Kept;
        }
        public bool WantsDose=>p.Rank==0&&!p.Refining&&p.End>w.Tick+w.RefiningTicks;
        public int FundsForGoods(){
            int budget=FundsForCare();
            if(TravelReserve(p)>0)budget=Math.Min(budget,p.Available-TravelReserve(p));
            int housing=w.HousingBill(p);
            // Save the first home payment before optional purchases. A small
            // working allowance remains until the full price is in hand.
            if(housing>0){
                bool first=p.Cave<0&&w.FoundingProject(p)==null;
                int spending=first?(budget>=housing?0:budget/10):budget/4;
                budget-=Math.Min(housing,budget-spending);
            }
            if(p.Aim==Aspiration.Trade)budget-=Math.Min(300,budget/5);
            return budget>0?w.AfterRepairReserve(p,budget):0;
        }
        internal int FundsForCare(){
            if(p.Rank>0||!WantsDose||!w.PillOffer.Available(w.MissingPills(p)))return p.Available;
            int bill=w.PillBill(p);
            if(p.Available>=bill)return p.Available-bill;
            int spending=Math.Clamp(34+pressure-(p.Goal==0?10:0),5,95);
            return (int)((long)p.Available*spending/100);
        }
    }
    public Appraisal Appraise(Actor p)=>new(this,p);
    public int SalePills(Actor p)=>(int)Appraise(p).Pills().Offered;
}
