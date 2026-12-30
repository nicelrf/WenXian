namespace WenXian.Sim;

public sealed partial class World {
    static bool HasFighter(MeetRite? r,int id)=>r!=null&&(r.First==id||r.Second==id);
    public MeetRite? MeetRiteFor(Actor a){
        if(!a.MeetWaiting||MeetAt(Area[a.Site]) is not {} m||a.Site!=m.Site)return null;
        return HasFighter(m.Rite,a.Id)?m.Rite:HasFighter(m.Preparing,a.Id)?m.Preparing:
            HasFighter(m.Returning,a.Id)?m.Returning:null;
    }
    // Look ahead without committing a new draw or changing priority.
    static (int Rank,MeetBout? Match) UpcomingMeet(MeetWorld m){
        MeetBout? Next(int rank){
            var g=m.Groups[rank];int index=g.Next+(g.Current?.Started>=0?1:0);
            return index<g.Bouts.Count?g.Bouts[index]:null;
        }
        int rank=1-m.LastRank;
        var a=Next(rank);var b=Next(1-rank);
        return (b?.Round??0)>(a?.Round??0)?(1-rank,b):(rank,a);
    }
    void PrepareRelay(MeetWorld m){
        if(m.Preparing!=null)return;
        var (rank,match)=UpcomingMeet(m);
        if(match==null)return;
        var group=m.Groups[rank];
        int first=MeetDrawPerson(group,match,match.Left),second=MeetDrawPerson(group,match,match.Right);
        bool CanGo(int id)=>id>0&&!HasFighter(m.Returning,id)&&!HasFighter(m.Rite,id)&&
            m.Entries.Find(e=>e.Person==id&&!e.Out&&e.Rank==rank) is {} e&&ReadyAtMeet(m,e);
        if(first==second||!CanGo(first)||!CanGo(second))return;
        var a=Get(first)!;var b=Get(second)!;
        if(IsPossessed(a)||IsPossessed(b)){ReleasePossession();PossessionNote="大会选手候场，附身结束，仅可观战";}
        var r=m.Preparing=new MeetRite{First=first,Second=second,Rank=rank,FromA=new(a.X,a.Y),FromB=new(b.X,b.Y)};
        PlanMeetRite(m,r);SetRitePhase(m,r,"整衣");
    }

    static bool ClearPass(MeetMotion a,MeetMotion b,double min=21){
        double dx=a.X-b.X,dy=2*(a.Y-b.Y);
        if((a.Lift>.5)!=(b.Lift>.5)&&Math.Abs(a.Lift-b.Lift)>.48)return true;
        return dx*dx+dy*dy>=min*min;
    }
    // Try whole-tick offsets, keeping both paths spatially continuous,
    // also when the other pair is on its way to or from the same staircase.
    void SeparateApproach(MeetWorld m,MeetRite r){
        var x=r.LaneA;var y=r.LaneB;
        var other=r.Leaving?m.Preparing:m.Returning;
        // Resolve each route against the other pair once for each delay.
        // Leave while the other pair is getting up, not through their path.
        bool ClearLane(MeetApproach lane){
            if(other==null||other.Phase is not ("离席" or "归席" or "候场"))return true;
            for(double t=0;t<=lane.End;t+=.25){
                double age=other.Phase=="候场"?double.MaxValue:Tick-other.Since+t;
                var point=lane.At(t);
                if(!ClearPass(point,other.LaneA.At(age))||!ClearPass(point,other.LaneB.At(age)))return false;
            }
            return true;
        }
        // A shared wait cannot change the clearance between the two walkers.
        // Cache that test by relative start time, including any waiting at the foot.
        const int limit=100;
        Span<bool> left=stackalloc bool[limit+1],right=stackalloc bool[limit+1];
        Span<sbyte> checkedGap=stackalloc sbyte[2*limit+1];
        checkedGap.Clear();
        for(int wait=0;wait<=limit;wait++){
            x.Delay=y.Delay=wait;
            left[wait]=ClearLane(x);right[wait]=ClearLane(y);
            for(int lead=0;lead<=wait;lead++)for(int side=0;side<(lead==wait?1:2);side++){
                int da=side==0?wait:lead,db=side==0?lead:wait;
                if(!left[da]||!right[db])continue;
                x.Delay=da;y.Delay=db;
                ref var safe=ref checkedGap[limit+da-db];
                if(safe==0){
                    safe=1;
                    for(double t=lead;t<=Math.Max(x.End,y.End);t+=.25){
                        if(ClearPass(x.At(t),y.At(t)))continue;
                        safe=-1;break;
                    }
                }
                if(safe>0){r.DelayA=da;r.DelayB=db;return;}
            }
        }
        // A congested landing must never terminate an edition. Keep the
        // pair in order and let the shorter route clear before the other.
        x.Delay=y.Delay=0;
        if(x.End<=y.End)r.DelayB=y.Delay=Math.Min(limit,x.End+1);
        else r.DelayA=x.Delay=Math.Min(limit,y.End+1);
    }
    bool RelayReady(MeetWorld m,int rank,MeetBout next){
        var g=m.Groups[rank];
        int a=MeetDrawPerson(g,next,next.Left),b=MeetDrawPerson(g,next,next.Right);
        if(HasFighter(m.Returning,a)||HasFighter(m.Returning,b))return false;
        // Even the shortest bout needs entry, bows and two traversals
        // before its descent. Reserve a return slot in very large galleries.
        if(m.Returning is {Phase:"归席"} tail&&tail.Until-Tick+5+16>90)return false;
        if(m.Preparing is not {} r)return true;
        if(r.Rank!=rank||r.First!=a||r.Second!=b){
            CancelSideRite(m,r,-1);return false;
        }
        if(r.Phase!="候场")return false;
        if(m.Returning is not {Phase:"归席"} back)return true;
        for(double t=0;t<=Math.Max(r.LaneA.StepTicks,r.LaneB.StepTicks);t+=.25){
            var x=r.LaneA.ToStair(t);var y=r.LaneB.ToStair(t);
            double age=Tick-back.Since+t;
            var p=back.LaneA.At(age);var q=back.LaneB.At(age);
            if(!ClearPass(x,p)||!ClearPass(y,p)||!ClearPass(x,q)||!ClearPass(y,q))return false;
        }
        return true;
    }
    void AdvanceRelay(MeetWorld m){
        if(m.Returning is {} back){
            if(Tick<back.Until)CommitRiteFeet(m,back);
            else switch(back.Phase){
                case "归席":SetRitePhase(m,back,"转身");break;
                case "转身":SetRitePhase(m,back,"落座");break;
                case "落座":
                    m.Returning=null;
                    SeatAfterRite(Get(back.First)!);SeatAfterRite(Get(back.Second)!);
                    m.NextBout=Math.Max(m.NextBout,Tick+1);break;
            }
        }
        if(m.Preparing is {} ready){
            if(Tick<ready.Until){if(ready.Phase!="候场")CommitRiteFeet(m,ready);}
            else SetRitePhase(m,ready,ready.Phase=="整衣"?"离席":"候场");
        }
    }
    void CancelSideRite(MeetWorld m,MeetRite r,int invalid){
        if(m.Returning==r)m.Returning=null;else m.Preparing=null;
        if(r.First!=invalid&&Get(r.First) is {} a)SeatAfterRite(a);
        if(r.Second!=invalid&&Get(r.Second) is {} b)SeatAfterRite(b);
    }
    void WithdrawRelay(MeetWorld m,int invalid){
        if(HasFighter(m.Returning,invalid))CancelSideRite(m,m.Returning!,invalid);
        if(HasFighter(m.Preparing,invalid))CancelSideRite(m,m.Preparing!,invalid);
    }
    void ValidateRelay(MeetWorld m){
        void Check(MeetRite r,bool leaving){
            if(!m.Drawn||!m.Announced||r.First==r.Second||r.Rank is <0 or >1||r.Leaving!=leaving||
                r.Since>Tick||r.Until<=Tick||r.DelayA is <0 or >100||r.DelayB is <0 or >100||
                (leaving?r.Phase is not ("归席" or "转身" or "落座"):r.Phase is not ("整衣" or "离席" or "候场")))
                throw new InvalidDataException("大会候场顺序错误");
            var group=m.Groups[r.Rank];
            if(leaving){
                if(!group.Bouts.Any(x=>x.Winner==r.Winner&&x.First==r.First&&x.Second==r.Second&&x.Ended>=0))
                    throw new InvalidDataException("未结算的选手在归席");
            }else{
                var (rank,next)=UpcomingMeet(m);
                if(next==null||rank!=r.Rank||MeetDrawPerson(group,next,next.Left)!=r.First||MeetDrawPerson(group,next,next.Right)!=r.Second)
                    throw new InvalidDataException("预备场签位错误");
            }
            bool Valid(int id)=>Get(id) is {} p&&MeetRiteFor(p)==r&&!IsPossessed(p)&&
                m.Entries.Find(e=>e.Person==id&&e.Rank==r.Rank&&!e.Out) is {} seat&&ReadyAtMeet(m,seat);
            if(!Valid(r.First)||!Valid(r.Second))throw new InvalidDataException("候场人员错误");
            PlanMeetRite(m,r);
            bool Fits(int id){
                var a=Get(id)!;var p=RiteMotion(m,r,id==r.First,Tick-r.Since);
                return a.X==p.X&&a.Y==p.Y&&a.Since==r.Since&&a.Until==r.Until;
            }
            if(r.Duration!=r.Until-r.Since||!Fits(r.First)||!Fits(r.Second))
                throw new InvalidDataException("候场站位错误");
        }
        if(m.Preparing!=null)Check(m.Preparing,false);
        if(m.Returning!=null)Check(m.Returning,true);
    }
}
