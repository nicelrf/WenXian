using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    // A rough judgement, not a forecast of who wins the live fight.
    double RaidStrength(Actor p){
        var s=FightingStats(p);
        double force=ArmedStrike(p,false,false).Power;
        return Math.Sqrt((s.Health+s.Defense)*(s.Damage+force))*(1+.1*(p.Wolves?.Count??0));
    }
    bool ProtectedFrom(Actor p,Actor mark)=>p==mark||!ForsakesBonds(p)&&
        (Friendly(p,mark)||Friendly(mark,p)||Related(p.Id,mark.Id)||MemberOf(p) is {} home&&MemberOf(mark)==home);
    bool RaidMark(Actor mark)=>HasKit(mark)&&mark.Act is Rest or Meditate&&ReadyForOuting(mark)&&
        mark.DuelReady<=Tick&&!InCampaign(mark)&&IndoorAt(mark)==null;
    bool RaidSight(Actor p,Actor mark)=>Within(p,mark,Math.Min(Sense(p),6))&&
        (!mark.Hidden||p.Pierced.GetValueOrDefault(mark.Id)||Within(p,mark,1))&&
        Sight(Area[p.Site],p.X,p.Y,mark.X,mark.Y);
    bool RaidAlly(Actor leader,Actor helper,Actor target,RaidPrize prize)=>
        helper!=leader&&!Solitary(leader)&&!Solitary(helper)&&!ProtectedFrom(helper,target)&&!HasBehaviorNature(helper,"善良")&&!HasBehaviorNature(helper,"仁慈")&&
        helper.DuelReady<=Tick&&!InCampaign(helper)&&Armed(helper)&&WorthJoiningRaid(leader,helper,target,prize);
    bool WillJoinRaid(Actor leader,Actor helper,Actor target,RaidPrize prize){
        if(IsPossessed(helper)||C("plunder")<=0||!RaidAlly(leader,helper,target,prize))return false;
        if(helper.Mind.Bias[(int)Keep]==1)return true;
        var t=helper.Temper;
        double baseRate=24+.23*helper.Affinity(leader.Id)+.2*(helper.Links.GetValueOrDefault(leader.Id)?.Trust??0)
            +(HasBehaviorNature(helper,"贪婪")||HasBehaviorNature(helper,"邪恶")||HasBehaviorNature(helper,"残暴")?30:0)
            +(Shuns(helper,target.Id)?20:0)-.25*RobberyAffinity(helper,target.Id);
        return Chance(PersonalChance(Math.Clamp(baseRate,3,95),50,(t.Courage+200-t.Mercy-t.Fairness)/3));
    }

    // Use the local lists built for this decision. No scan over the world's
    // population, no knowledge of inventories on the other side of the map.
    IEnumerable<Actor> NearRaid(Actor a){
        foreach(var p in Local[a.Site])if(p!=a&&p.Site==a.Site)yield return p;
        int map=Area[a.Site],cell=ActualCell(a);
        if(cell<0)yield break;
        var m=Maps[map];
        for(int y=Math.Max(0,cell/m.Width-6);y<=Math.Min(m.Height-1,cell/m.Width+6);y++)
        for(int x=Math.Max(0,cell%m.Width-6);x<=Math.Min(m.Width-1,cell%m.Width+6);x++){
            if(!m.Addresses.TryGetValue(y*m.Width+x,out int site)||site==a.Site||site>=Local.Count)continue;
            foreach(var p in Local[site])if(p.Site==site)yield return p;
        }
    }

    bool TryPlanRaid(Actor a){
        if(!Receptive(a,Invite)||!OutingFree(a)||IndoorAt(a)!=null||a.Mind.Bias[(int)Keep]==2||
            IdentityRoll(Seed,a.Id,unchecked((int)Tick+38917))%10000>=C("plunder")*100)return false;
        double alone=RaidStrength(a);
        foreach(var mark in NearRaid(a).Take(48)){
            if(!RaidMark(mark)||ProtectedFrom(a,mark)||!RaidSight(a,mark)||
               mark.Site!=a.Site&&!SameLand(a.Site,mark.Site)||!Armed(mark))continue;
            double opponent=RaidStrength(mark);
            if(alone>=opponent||CovetedPrize(a,mark) is not {} item)continue;
            var o=new Outing{Kind=OutingKind.Raid,Origin=a.Site,Destination=mark.Site,
                Leader=a.Id,Subject=mark.Id,Prize=item};
            int limit=(int)Math.Min(I("outingSize")-1,(long)Math.Min(I("ransom"),mark.Available)+a.Available);
            if(limit<1)continue;
            double assembled=alone;
            // Invite dependable contacts first. A nearby accomplice may also
            // join in if already inclined to rob others.
            foreach(var q in RaidContacts(a)){
                if(IsPossessed(q)||!CanAsk(a,q)||!RaidAlly(a,q,mark,item)||o.Asked.Any(id=>Shuns(q,id)||Shuns(Get(id)!,q.Id)))continue;
                o.Asked.Add(q.Id);assembled+=RaidStrength(q);
                if(o.Asked.Count>=limit)break;
            }
            if(assembled<opponent||o.Asked.Count==0)continue;
            var f=a.Mind.Begin();Observe(a,f);f.Choice=Invite;
            f.Guided=a.Mind.Guided=false;
            SendOuting(a,o,f);
            return true;
        }
        return false;
    }
    IEnumerable<Actor> RaidContacts(Actor a){
        int[] ids=new int[16];int count=OutingContacts(a,ids);
        var choices=new List<Actor>();
        for(int i=0;i<count;i++)choices.Add(Get(ids[i])!);
        foreach(var q in NearRaid(a).Take(36)){
            if(!choices.Contains(q)&&RaidSight(a,q)&&(HasBehaviorNature(q,"贪婪")||HasBehaviorNature(q,"残暴")||HasBehaviorNature(q,"邪恶")))
                choices.Add(q);
        }
        return choices.OrderByDescending(q=>q.Affinity(a.Id)+a.Affinity(q.Id)+(q.Site==a.Site?90:0));
    }
    void MeetRaidTarget(Outing o){
        var a=Get(o.Leader)!;
        var mark=Get(o.Subject);
        void Fail(string why){
            foreach(int id in o.Members)FactOf(Get(id)!,Deed.Meet,why,o.Subject,personal:true,companions:o.Members);
            Disband(o,why);
        }
        if(C("plunder")<=0||mark==null||mark.End<=Tick){
            Fail("合谋夺宝作罢，未有所得");return;
        }
        var people=o.Members.Select(id=>Get(id)!).ToList();
        if(people.Any(q=>Solitary(q)||q.DuelReady>Tick||!Armed(q)||ProtectedFrom(q,mark))){
            Fail("有人不愿再出手，夺宝作罢");return;
        }
        // An absent quarry never leaves a tracking beacon. If the original
        // site is now empty, allow one more leg only on a new sighting.
        bool seen=RaidSight(a,mark)&&IndoorAt(mark)==null;
        if(seen&&mark.Site!=a.Site&&!mark.Moving&&o.Route.Count<2&&SameLand(a.Site,mark.Site))
            o.Destination=mark.Site;
        if(o.Stage==OutingStage.Gather&&o.Destination!=a.Site||
           o.Stage==OutingStage.Walk&&o.Destination!=a.Site&&o.Route.Count<2){
            o.Route.Add(o.Destination);o.Stop=o.Route.Count;o.Stage=OutingStage.Walk;TravelTogether(o);return;
        }
        if(!seen||!RaidMark(mark)||mark.Site!=a.Site||people.Any(p=>
            CellsApart(p.X-mark.X,p.Y-mark.Y)>5||!Sight(Area[p.Site],p.X,p.Y,mark.X,mark.Y))){
            Fail("未能截住"+mark.Name+"，夺宝作罢");return;
        }
        if(!StillHasPrize(mark,o.Prize!)){Fail(mark.Name+"已无"+o.Prize!.Title+"，未能夺宝");return;}
        if(people.Sum(RaidStrength)<RaidStrength(mark)||
           (long)Math.Min(I("ransom"),mark.Available)+a.Available<people.Count-1){
            Fail("人手或酬劳不足，放弃围攻"+mark.Name);return;
        }
        Outings.Remove(o);
        foreach(var p in people){
            p.Party=null;
            Reward(p,OutingRole(o,p));
        }
        BeginRaid(people,mark,o.Prize!);
    }
}
