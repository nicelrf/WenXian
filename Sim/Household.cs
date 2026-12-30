using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    bool CanLodge(int site,Actor a,Actor b){
        if(!ValidSite(site)||IsGreatWild(Area[site]))return false;
        if(Caves.TryGetValue(site,out var cave))
            return (cave.Owner==a.Id||cave.Owner==b.Id)&&CaveAccess(a,cave)&&CaveAccess(b,cave);
        if(Sects.TryGetValue(site,out var court))return MemberOf(a)==court&&MemberOf(b)==court;
        if(!Wild)return true;
        var map=Maps[Area[site]];int c=Cell(site);
        if(!map.OpenGround(c)||map.Steps.Contains(c)||map.OccupiedPlots.Contains(c))return false;
        foreach(var s in Sects.Values)if(Area[s.Site]==Area[site]&&s.Land.Contains(c)&&
            (MemberOf(a)!=s&&!s.Permits.Contains(a.Id)||MemberOf(b)!=s&&!s.Permits.Contains(b.Id)))return false;
        return true;
    }
    int ChooseHome(Actor a,Actor b){
        int best=-1;
        bool Reach(Actor p,int site)=>p.Site==site||Next(p,site)>=0;
        bool Suitable(int site)=>CanLodge(site,a,b)&&Reach(a,site)&&Reach(b,site);
        void Compare(int site){
            if(site<0||!Caves.TryGetValue(site,out var c)||!Suitable(site))return;
            if(best>=0){
                int order=c.Level.CompareTo(Caves[best].Level);
                if(order==0)order=Aura(site).CompareTo(Aura(best));
                if(order==0)order=(Distance(a.Site,best)+Distance(b.Site,best)).CompareTo(Distance(a.Site,site)+Distance(b.Site,site));
                if(order<0||order==0&&site>=best)return;
            }
            best=site;
        }
        Compare(a.Cave);Compare(b.Cave);
        if(best>=0)return best;
        if(MemberOf(a) is {} s&&s==MemberOf(b)&&Suitable(s.Site))return s.Site;
        int old=a.Family!.SharedSite;
        if(Suitable(old))return old;
        // A household may share a clearing without owning a building or joining a sect.
        Span<int> places=[WildHome(a),WildHome(b),a.Home,b.Home,a.Birthplace,b.Birthplace];
        foreach(int site in places)if(Suitable(site))return site;
        if(Wild)foreach(int site in places){
            if(!ValidSite(site)||IsGreatWild(Area[site]))continue;
            int map=Area[site];var m=Maps[map];
            for(int i=0;i<8;i++){
                int cell=m.Adjacent(Cell(site),i);
                if(cell<0||!m.OpenGround(cell))continue;
                int near=Locate(map,cell);if(Suitable(near))return near;
            }
        }
        return -1;
    }
    void MakeHome(Actor a,Actor b){
        EndCourtships(a);EndCourtships(b);
        var k=a.Family!;var l=b.Family!;
        k.SharedSite=l.SharedSite=ChooseHome(a,b);
        k.LastTogether=l.LastTogether=Tick;
        if(Together(a,b))PlanStay(a,b);
    }
    static bool Together(Actor a,Actor b)=>a.Site==b.Site&&!a.Moving&&!b.Moving;
    void PlanStay(Actor a,Actor b){
        var k=a.Family!;var l=b.Family!;
        double inclination=(BehaviorNature(a).Family+BehaviorNature(b).Family+200-BehaviorNature(a).Independence-BehaviorNature(b).Independence)/4;
        int months=Math.Clamp((int)Math.Round(inclination/12)+Pick(7),3,12);
        k.StayUntil=l.StayUntil=Tick+months*Month;
        k.ReturnBy=l.ReturnBy=C("familyReturn")>0&&Chance(PersonalChance(70,50,inclination))?
            k.StayUntil+(12+Pick(13))*Month:0;
    }
    void HouseholdMonth(Actor a,Kin k){
        if(a.Id>k.Mate||Get(k.Mate) is not {} b)return;
        var l=b.Family!;
        bool together=Together(a,b);
        bool alone=Solitary(a)||Solitary(b)||Shuns(a,b.Id)||Shuns(b,a.Id);
        long apart=Tick-k.LastTogether;
        bool review=Tick/Month%12==a.Id%12;
        if(!alone&&(review&&(together||k.SharedSite<0)||together&&apart>=6*Month||
            k.SharedSite>=0&&!CanLodge(k.SharedSite,a,b))){
            int site=ChooseHome(a,b);
            if(site!=k.SharedSite){
                k.SharedSite=l.SharedSite=site;
                if(site>=0){
                    FactOf(a,Deed.Move,"与"+b.Name+"另择"+Place(site)+"为共同住处",b.Id);
                    FactOf(b,Deed.Move,"与"+a.Name+"另择"+Place(site)+"为共同住处",a.Id);
                }
            }
        }
        if(!together)return;
        if(DualPartner(a)==b){RecordDualStudy(a,b,"");RecordDualStudy(b,a,"");}
        k.LastTogether=l.LastTogether=Tick;
        if(alone||apart<6*Month||IsGreatWild(Area[a.Site]))return;
        PlanStay(a,b);
        void Reunion(Actor p,Actor q){
            string when=k.ReturnBy>0?"，约好下次在"+Date(k.ReturnBy)+"前归家":"";
            LifeEvent(p,Deed.Meet,"分别"+apart/Month+"月，在"+Place(p.Site)+"与道侣"+q.Name+"重逢"+when,
                $"与{q.Name}分别这些日子，今日终于又能坐在一处说话。",q.Id);
        }
        Reunion(a,b);Reunion(b,a);
    }
    bool AccompanyFamily(Actor a)=>a.Family is {Mate:>0} k&&k.StayUntil>Tick&&
        Get(k.Mate) is {} b&&Together(a,b)&&!Solitary(a)&&!Solitary(b)&&!Shuns(a,b.Id)&&!Shuns(b,a.Id);
    bool FamilyJourney(Actor a){
        if(a.Family is not {Mate:>0,SharedSite:>=0} k||C("familyReturn")==0||
            Tick-k.LastTogether<6*Month||a.Mind.Bias[(int)Work.Return]==2||Get(k.Mate) is not {} b||
            Together(a,b)||Solitary(b)||Shuns(a,b.Id)||Shuns(b,a.Id)||!CanLodge(k.SharedSite,a,b))return false;
        double years=(Tick-k.LastTogether)/(double)Year;
        bool expected=k.ReturnBy>0&&Tick+Month>=k.ReturnBy;
        double desire=C("familyReturn")*(expected?1.45:years<1?.4:1+Math.Min(2,years-1)*.22);
        desire*=Math.Clamp(1
            +BlendNature(0,(50-BehaviorNature(a).Independence)/160),.5,1.6);
        if(a.Site==k.SharedSite){
            // Leave room for ordinary life even if a partner is marooned indefinitely.
            if(!CanMeditateHere(a)||!Chance(PersonalChance(Math.Min(65,desire),a,expected?Keep:Work.Return)))return false;
            Set(a,Meditate,3*Month,"在共同住处修炼，等候道侣"+b.Name+"归来");
            return true;
        }
        if(!Chance(PersonalChance(Math.Min(98,desire),a,expected?Keep:Work.Return)))return false;
        return Go(a,k.SharedSite,(expected?"依约归家":"久别思念"+b.Name)+"，返回"+Place(k.SharedSite));
    }
    bool TimeForCompany(Actor a)=>!Solitary(a)&&a.BuildingUntil<=Tick&&a.WarReturn==0&&
        a.MountainQuarry==0&&ReadyForOuting(a)&&!IsPossessed(a)&&!IsGreatWild(Area[a.Site]);
    void RelationsMonth(Actor p){
        if(p.Appointment is {} d)CheckDate(p,d);
        if(p.Family is {Mate:>0} k)HouseholdMonth(p,k);
        else if((p.Beloved!=0||p.Interests!=null)&&Tick/Month%12==p.Id%12)ReconsiderInterest(p);
        // End only an ordinary rest or meditation early. Never cancel an order or an urgent action.
        if(p.Appointment is {} meeting&&p.Until>Tick+1&&p.Act is Rest or Meditate&&p.Mind.Bias[(int)Keep]!=2&&
            TimeForCompany(p)&&p.Site!=meeting.Site&&TimeToLeave(p,meeting))p.Until=Tick+1;
    }
    Actor? PersonalVisit(Actor a){
        int id=a.Family is {Mate:>0} f?Tick-f.LastTogether>=6*Month?f.Mate:0:a.Beloved;
        if(id==0||a.Appointment!=null||Get(id) is not {} b||b.Site==a.Site||b.Moving||
            b.Plan!=null||!Free(b)||!CanMessage(a,b.Site)||Solitary(b)||Shuns(a,id)||Shuns(b,a.Id))return null;
        return a.Family?.Mate==id||EligiblePair(a,b)?b:null;
    }
}
