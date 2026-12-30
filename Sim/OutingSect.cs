namespace WenXian.Sim;

public sealed partial class World {
    // An introduction reserves neither a bed nor an admission. Even an ordinary
    // disciple can bring a friend home, but the sect still decides on arrival.
    bool CanOfferSect(Actor host,Actor guest){
        if(Solitary(host)||Solitary(guest)||MemberOf(host) is not {} s||MemberOf(guest)!=null||guest.LeftSectUntil>Tick||
            !HasKit(host)||!HasKit(guest)||!s.Has(Hall.Main)||Get(s.Leader) is not {} leader||leader.End<=Tick||
            Shuns(host,guest.Id)||Shuns(guest,host.Id)||Shuns(leader,guest.Id)||Shuns(guest,leader.Id))return false;
        return Wild&&AcceptsCave(guest)||s.Vacancy(Hall.Dorm)!=null;
    }

    bool WillVisitSect(Actor host,Actor guest){
        if(!CanOfferSect(host,guest)||guest.Mind.Bias[(int)Work.Keep]==2||host.Mind.Bias[(int)Work.Keep]==2)return false;
        if(guest.Mind.Bias[(int)Work.Keep]==1)return true;
        int trust=guest.Links.GetValueOrDefault(host.Id)?.Trust??0;
        double welcome=40+guest.Affinity(host.Id)*.3+trust*.2+Gratitude(guest,host.Id)*.5-Doubt(guest,host.Id);
        return Chance(JoinWill(guest,Math.Clamp(welcome,5,97)));
    }

    bool FinishSectVisit(Actor host,Actor guest){
        if(host.Site!=guest.Site||!Free(host)||host.Plan!=null||!CanOfferSect(host,guest))return false;
        var s=MemberOf(host)!;
        if(AdmissionBlock(s,guest)!="")return false;
        if(!Recruit(s,guest)){
            FactOf(guest,Deed.Refusal,"随"+host.Name+"来到"+s.Name+"，门人众多，暂未获准入宗",host.Id,personal:true);
            React(host,"门中人手已足，这次未能替"+guest.Name+"求到名额。");
            return false;
        }
        if(!Admit(s,guest))return false;
        FactOf(host,Deed.Membership,"引荐"+guest.Name+"拜入"+s.Name+"门下",guest.Id,personal:true);
        ShowMoment(Gesture.Introduce,host,guest);
        Think(host,"往后与"+guest.Name+"便是同门了。");
        return true;
    }
}
