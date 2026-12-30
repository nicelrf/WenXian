using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    void RestoreFamilies(){
        static void Require(bool ok){if(!ok)throw new InvalidDataException("家谱、婚约或监护记录异常");}
        if(Families==null)throw new InvalidDataException("缺失家谱");
        bool Exists(int id)=>id>0&&id<=Seq&&(Index.ContainsKey(id)||Past.ContainsKey(id));
        foreach(var a in People){
            a.Wards=null;a.Family=Families.GetValueOrDefault(a.Id);
            Require(a.MatureAt>=0&&a.Guardian>=0&&(a.Beloved==0||Exists(a.Beloved)&&a.Beloved!=a.Id&&a.Links.ContainsKey(a.Beloved)));
            Require(a.CallingOn==0?!a.MarketVisit:a.CallingOn!=a.Id&&Exists(a.CallingOn));
            if(a.Interests is {} list)Require(!a.Child&&a.Family?.Mate is not >0&&list.Count is >=1 and <=3&&
                list.Distinct().Count()==list.Count&&list.Contains(a.Beloved)&&list.All(id=>id!=a.Id&&Exists(id)&&a.Links.ContainsKey(id)));
            if(a.Appointment is {} d)Require(!a.Child&&a.Family?.Mate is not >0&&d.Peer!=a.Id&&a.Links.ContainsKey(d.Peer)&&
                Get(d.Peer)?.Appointment==d with{Peer=a.Id}&&ValidSite(d.Site)&&d.Due>0&&d.Until>d.Due&&d.Until-d.Due<=Year);
            foreach(var bond in a.Links.Values)Require(bond!=null&&bond.Meetings>=0&&bond.LastMet>=0&&bond.LastMet<=Tick);
        }
        foreach(var (id,k) in Families){
            if(k==null)throw new InvalidDataException("家谱缺页");
            k.Children.Clear();
            Require(Exists(id)&&k.Father>=0&&k.Mother>=0&&k.Father<id&&k.Mother<id&&(k.Father==0)==(k.Mother==0));
            if(k.Father!=0)Require(!Woman(k.Father)&&Woman(k.Mother)&&
                Families.GetValueOrDefault(k.Father)?.Mate==k.Mother&&Families.GetValueOrDefault(k.Mother)?.Mate==k.Father);
            Require(k.Mate>=0&&k.Married>=0&&k.Married<=Tick&&k.LastBirth>=0&&k.LastBirth<=Tick&&k.ExtraYears is >=0 and <=100);
            if(k.Mate==0)Require(k.Married==0&&k.LastBirth==0&&k.SharedSite==-1&&k.LastTogether==0&&k.ReturnBy==0&&k.StayUntil==0);
            else Require(Families.GetValueOrDefault(k.Mate) is {} other&&other.Mate==id&&other.Married==k.Married&&
                (k.SharedSite==-1||ValidSite(k.SharedSite))&&k.SharedSite==other.SharedSite&&k.LastTogether==other.LastTogether&&
                k.LastTogether>=0&&k.LastTogether<=Tick&&k.StayUntil==other.StayUntil&&k.ReturnBy==other.ReturnBy&&
                k.StayUntil>=0&&(k.ReturnBy==0||k.ReturnBy>k.StayUntil)&&
                k.LastBirth==other.LastBirth&&k.ExtraYears==other.ExtraYears&&Woman(id)!=Woman(k.Mate)&&
                (k.LastBirth==0||k.LastBirth>k.Married)&&Get(id)?.Child!=true&&
                (Get(id) is not {} p||p.Links.ContainsKey(k.Mate)));
        }
        foreach(var (id,k) in Families){
            if(k.Mate>id)Require(!Related(id,k.Mate));
            if(k.Father==0)continue;
            Families[k.Father].Children.Add(id);Families[k.Mother].Children.Add(id);
        }
        foreach(var k in Families.Values){
            k.Children.Sort();
            Require((k.Children.Count==0)==(k.LastBirth==0));
        }
        foreach(var p in People){
            if(!p.Child){
                Require(p.Pastime==Pastime.None&&p.Playmate==0&&(p.Family?.Father is not >0||p.History.Any(f=>f.Type==Deed.ComingOfAge)));
                if(!p.Passenger)continue;
                Require(p.Family?.Father>0&&p.Act==Rest&&p.Target==-1&&Get(p.Guardian) is {} leader&&
                    (leader.OwnJourney||leader.Pilot!=null)&&leader.Until==p.Until);
            }else{
                Require(p.Family?.Father>0&&p.History.Count!=0&&p.History[0].Type==Deed.Birth&&p.Act==Rest&&p.Plan==null&&p.Until==p.MatureAt&&p.Until>Tick&&p.Start==p.Born&&p.Born<=Tick&&
                    p.MatureAt-p.Born is >=16*Year and <=30*Year&&p.MatureAt<=p.End&&p.Teacher==0&&p.Pupils.Count==0&&p.Mind.Recent.Count==0);
                Require(ValidPastime(p));
            }
            if(p.Guardian==0)continue;
            var g=Get(p.Guardian);
            Require(g!=null&&!g.Child&&!g.Passenger&&g.Site==p.Site);
            (g!.Wards??=new()).Add(p);
        }
    }

    void Assign(Actor child,Actor guardian){
        child.Guardian=guardian.Id;
        (guardian.Wards??=new()).Add(child);
        guardian.Wards.Sort(static (x,y)=>x.Id.CompareTo(y.Id));
        child.Why="随"+guardian.Name+"生活，尚未成年";
        FactOf(child,Deed.Ward,"由"+guardian.Name+"照料",guardian.Id);
        if(guardian.Id!=child.Family!.Father&&guardian.Id!=child.Family.Mother){
            FactOf(guardian,Deed.Ward,"接养"+child.Name+"，照料其起居",child.Id);
            Link(guardian,child);Link(child,guardian);
            React(guardian,"往后这孩子就由我来照料。");
        }
    }
    void SeekGuardian(Actor child){
        bool Here(Actor? p)=>p!=null&&p.End>Tick&&!p.Child&&!p.Moving&&p.Site==child.Site&&!p.Devil&&p.Act is not (Heal or Retreat);
        var k=child.Family!;
        var parent=Get(k.Father);if(!Here(parent))parent=Get(k.Mother);
        if(Here(parent)){Assign(child,parent!);return;}
        // Rare orphan event. Filter by actual location, including arrivals since the
        // last social snapshot. Willingness is stable through retries and reloads.
        Actor? volunteer=null;
        foreach(var p in People){
            if(!Here(p))continue;
            if(Related(p.Id,child.Id)){Assign(child,p);return;}
            if(volunteer!=null||Shuns(p,child.Id))continue;
            var n=p.Temper;
            double want=PersonalChance(C("adopt"),50,(2*n.Giving+n.Mercy+n.Family)/4);
            if(IdentityRoll(Seed,p.Id,child.Id)%10000<want*100)volunteer=p;
        }
        if(volunteer!=null)Assign(child,volunteer);
        else if(child.Why!="留在当地，等待监护"){
            child.Why="留在当地，等待监护";
            FactOf(child,Deed.Ward,"暂居"+Place(child.Site)+"，尚无人接养");
        }
    }
    void Childhood(Actor p){
        if(p.Guardian==0){
            if(p.NextYear<=Tick){SeekGuardian(p);p.NextYear=Tick+Year;}
            return;
        }
        if(IsPossessed(p)&&p.Pastime!=Pastime.Breathe)return;
        if(Get(p.Guardian) is not {} g||!CanTutor(p,g))return;
        double lesson=Rate(p)*C("tutorRate")/1200;
        if(lesson<=0)return;
        if(p.Xp==0){
            FactOf(p,Deed.Tutor,"随"+g.Name+"初学吐纳",g.Id);
            Think(p,"闭上眼睛，慢慢吐气，原来山风也有声音。");
        }
        p.Why="随"+g.Name+"学习吐纳";
        p.Xp=Math.Min(Need(p),p.Xp+lesson);
        var affection=Link(p,g);var care=Link(g,p);
        if(Tick>=p.NextYear){
            p.NextYear=Tick+Year;
            affection.Like=Math.Min(100,affection.Like+1);care.Like=Math.Min(100,care.Like+1);
            affection.Trust=Math.Min(100,affection.Trust+1);care.Trust=Math.Min(100,care.Trust+1);
        }
    }
    // A combatant may settle at a different cell after fleeing even though
    // no journey ended. Keep wards at the same address and close any paired
    // game back at the old site before relocating their feet.
    void SetBattleSite(Actor p,int site){
        if(p.Site==site)return;
        p.Site=site;
        MoveBattleWards(p);
    }
    void MoveBattleWards(Actor p){
        if(p.Wards is not {Count:>0} wards)return;
        foreach(var child in wards)EndPastime(child);
        Accompany(p,false);
    }
    void Accompany(Actor guardian,bool crossed){
        if(guardian.Wards==null)return;
        foreach(var child in guardian.Wards){
            child.Site=guardian.Site;
            child.X=child.FromX=child.ToX=guardian.X;
            child.Y=child.FromY=child.ToY=guardian.Y;
            child.Facing=guardian.Facing;
            if(crossed)FactOf(child,Deed.Cross,"随"+guardian.Name+"跨界抵达"+Place(child.Site),guardian.Id,personal:true);
            if(child.Passenger)SettlePassenger(child,guardian);
        }
        guardian.Wards.RemoveAll(static p=>p.Guardian==0);
    }
    void SettleBy(Actor p,Actor guardian){
        double x=guardian.X,y=guardian.Y;
        p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Facing=guardian.Facing;
    }
    void SettlePassenger(Actor p,Actor guardian){
        SettleBy(p,guardian);
        p.Guardian=0;p.Home=p.Site;if(Wild)SyncHome(p);
        Set(p,Rest,Month,"已结束随行，准备独自修行");
        if(OverOpenWater(p))Fall(p);
    }
    void GrowUp(Actor p){
        var escort=Get(p.Guardian);
        EndPastime(p);
        if(escort is {Moving:false,Pilot:null}){SettleBy(p,escort);escort.Wards!.Remove(p);p.Guardian=0;}
        p.MatureAt=0;p.Stones=(int)Math.Min(int.MaxValue,(long)p.Stones+I("purse"));p.NextYear=Tick+Year;p.Mind.Prepare();BeginCraft(p);
        ChooseWearables(p);
        foreach(var g in p.Bag.Gear)FitBest(p,g);
        RememberPlaymates(p);
        p.Home=p.Site;if(Wild)SyncHome(p);
        if(!IsPossessed(p)){
            int draw=(int)(IdentityRoll(Seed,p.Id,90341)%1000000);
            p.Goal=FirstGoal(p,draw);p.GoalChangedAt=Tick;
            p.Intent=p.Xp>0?"成年自立，念及幼时所学":"成年自立，依本心择志";
        }
        string where=p.Passenger?"随"+escort!.Name+"出行途中":"在"+Place(p.Site);
        FactOf(p,Deed.ComingOfAge,"年"+CN(p.Age(Tick))+"，"+where+"自立，志在"+Goals[p.Goal]);
        Think(p,VoiceTopic.Grown);
        // The escort handles arrival (including a stroll's return leg) or death.
        if(p.Passenger)Set(p,Rest,escort!.Until-Tick,"已成年，随行至下一处落脚");
        else{
            Set(p,Rest,Month,"新近成年，准备独自修行");
            if(p.Water==null&&OverOpenWater(p))Fall(p);
        }
    }
    void FamilyLoss(Actor a){
        EndPastime(a);
        Get(a.Guardian)?.Wards?.Remove(a);
        if(a.Family is {} k){
            void Grieve(int id,string relation,string rule){
                if(Get(id) is not {} p)return;
                Haunt(p,2,"痛失至亲");
                FactOf(p,Deed.Bereaved,"痛失"+relation+a.Name,a.Id);
                int loss=I(rule);
                if(p.Teacher==a.Id)loss=Math.Min(loss,TeacherLoss(p,a));
                if(p.Friend==a.Id)loss=Math.Min(loss,-9);
                Change(p,loss);TurningPoint(p,VoiceTopic.KinLoss,relation);
                LostFamily(p,a,relation);
            }
            Grieve(k.Mate,"道侣","lossMate");
            string title=Woman(a.Id)?"女儿":"儿子";
            Grieve(k.Father,title,"lossChild");Grieve(k.Mother,title,"lossChild");
            foreach(int id in k.Children)Grieve(id,Woman(a.Id)?"母亲":"父亲","lossParent");
        }
        if(a.Wards==null)return;
        foreach(var p in a.Wards){
            if(p.Passenger){SettlePassenger(p,a);continue;}
            EndPastime(p);p.Guardian=0;p.NextYear=Tick+Year;
            if(OverOpenWater(p))Fall(p);else SeekGuardian(p);
        }
        a.Wards=null;
    }
    static bool ImmediateKin(Actor p,int id)=>p.Family is {} k&&(id==k.Mate||id==k.Father||id==k.Mother||k.Children.Contains(id));
}
