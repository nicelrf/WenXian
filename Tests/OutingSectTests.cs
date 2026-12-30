namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckOutingSect(Rules rules,Action<bool,string> check){
        const int width=96,mid=48*width+48;
        var map=Region.Generate(315,0,width,width,pixels:Enumerable.Repeat((byte)1,width*width).ToArray());
        var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["disciples"]=0},[map]);
        var chief=w.SpawnAt(0,mid);w.Promote(chief,true);chief.Stones=1000;
        if(!w.FoundSect(chief))throw new Exception("引荐测试未能开宗");
        var s=w.Leads(chief)!;
        Actor Visitor()=>w.SpawnAt(0,mid+7);
        var host=Visitor();var guest=Visitor();var remote=w.SpawnAt(0,mid+24);
        check(!w.CanOfferSect(host,remote),"陌生人不能直接相邀");host.PreviouslyMet(remote);host.PreviouslyMet(guest);
        check(w.Admit(s,host)&&w.CanOfferSect(host,remote)&&!w.FinishSectVisit(host,remote)&&
            w.MemberOf(remote)==null,"普通弟子能引荐远方散修，未会合不能先入宗");
        guest.Mind.Bias[(int)Work.Keep]=2;
        check(!w.WillVisitSect(host,guest),"禁用应约后不随人入宗");
        guest.Mind.Bias[(int)Work.Keep]=1;
        guest.LeftSectUntil=w.Tick+Year;
        check(!w.WillVisitSect(host,guest),"离宗冷却期间即使鼓励应约也不重新入宗");
        guest.LeftSectUntil=0;
        guest.Ties=new(){Cases=[new(){Cause=Offense.Assault,Target=chief.Id}]};
        check(!w.WillVisitSect(host,guest),"被邀人与宗主有未解深仇时不接受引荐");
        guest.Ties=null;
        guest.Mind.Bias[(int)Work.Keep]=0;
        int Answers(string nature){
            int n=0;
            guest.NatureIds=[Array.FindIndex(Natures,t=>t.Name==nature)];
            for(int i=0;i<128;i++){
                w.State=1UL+IdentityRoll(418,i,80557);
                if(w.WillVisitSect(host,guest))n++;
            }
            return n;
        }
        int close=Answers("依附"),alone=Answers("独立");
        check(close>alone,$"同一批邀约，依附应邀 {close} 次，独立应邀 {alone} 次");
        guest.Mind.Bias[(int)Work.Keep]=1;
        check(w.WillVisitSect(host,guest)&&w.MemberOf(guest)==null&&w.FinishSectVisit(host,guest)&&
            w.MemberOf(guest)==s&&w.Residence(guest)?.Kind==Hall.Dorm&&guest.Belonging==w.I("joinLoyalty")&&
            guest.Teacher==0&&host.History.Any(e=>e.Type==Deed.Membership&&e.Other==guest.Id)&&
            guest.History.Any(e=>e.Type==Deed.Membership&&e.Other==chief.Id)&&
            !w.FinishSectVisit(host,guest)&&s.Used(Hall.Dorm)==2,"引荐落籍占一床、双方记入生平，不重复入宗或自动拜师");
        var next=Visitor();next.PreviouslyMet(host);next.Mind.Bias[(int)Work.Keep]=1;
        w.Config["disciples"]=1;w.State=1;
        check(w.WillVisitSect(host,next)&&!w.FinishSectVisit(host,next)&&w.MemberOf(next)==null&&
            next.History.Any(e=>e.Type==Deed.Refusal&&e.Other==host.Id),"应邀后仍受宗门超员招募意愿限制");
        w.Config["disciples"]=0;
        bool agreed=w.WillVisitSect(host,next);
        while(s.Vacancy(Hall.Dorm)!=null)if(!w.Admit(s,Visitor()))throw new Exception("引荐测试未能填满弟子房");
        check(agreed&&!w.FinishSectVisit(host,next)&&w.MemberOf(next)==null&&s.Used(Hall.Dorm)==20,
            "同行途中弟子房住满，到场重新验床，不挤占他人住所");
        w.Promote(next,true);
        int address=w.Locate(0,mid-24);
        var cave=w.Caves[address]=new Cave{Site=address,Level=3};
        w.Maps[0].OccupiedPlots.Add(w.Cell(address));w.Own(next,cave,"承继旧府");
        w.ConstructionRevision++;w.RebuildPaths(0);
        check(w.WillVisitSect(host,next)&&w.FinishSectVisit(host,next)&&next.CaveHome&&next.Home==address&&
            w.Residence(next)==null&&s.Used(Hall.Dorm)==20,"保留个人洞府者可以应邀入满房宗门，不占床位");
        var saved=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(saved)==Storage.Hash(w)&&saved.MemberOf(saved.Get(guest.Id)!)?.Id==s.Id&&
            saved.Get(next.Id)!.Home==address,"读档复原引荐后的门籍与住处");
        w.Advance(3*Month);saved.Advance(3*Month);
        check(Storage.Hash(saved)==Storage.Hash(w),"引荐入宗后读档续推三个月一致");
    }
}
