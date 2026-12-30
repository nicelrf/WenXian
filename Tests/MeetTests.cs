using WenXian.Sim;
using static WenXian.Sim.World;
internal static class MeetTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Same(World w,World other,string name){
            other.Advance(w.Tick-other.Tick);
            check(Storage.Hash(w)==Storage.Hash(other),name+" · 续推到 "+w.Tick+" 刻一致");
        }
        foreach(int n in new[]{4,5,6,7,8,9,15,16,31,32}){
            var draw=new MeetGroup{Count=n};MakeMeetDraw(draw,Enumerable.Range(1,n).ToArray());
            var seen=new HashSet<int>();
            foreach(var b in draw.Bouts){
                int a=MeetDrawPerson(draw,b,b.Left),c=MeetDrawPerson(draw,b,b.Right);
                if(a==c||a<=0||c<=0)throw new Exception("签位重复或缺席");
                seen.Add(a);seen.Add(c);b.Winner=a;b.Loser=c;
            }
            check(draw.Bouts.Count==n&&seen.Count==n&&draw.Bouts[^2].Round==3&&draw.Bouts[^1].Round==2&&
                draw.Bouts[^2].Winner!=draw.Bouts[^1].Loser,"淘汰赛与独立季军赛 · "+n+"人");
        }
        var w=MeetFixture.Create(rules);
        var m=w.MeetAt(0)!;
        check(m is {Announced:true,Number:1,Site:>=0,OpenAt:MeetNotice},"第四宗成立即通知，十年后开赛");
        var initial=Round(w);
        w.Advance(2);
        check(w.MeetTrips.Values.Any(t=>t.Leg==MeetLeg.Outbound),"弟子从山门实际乘舟出发");
        var flight=Round(w);
        w.Advance(3*Year);
        Console.WriteLine(string.Join(" ",m.Entries.Select(e=>$"{e.Person}/{e.Rank} 起{e.Departed}到{e.Arrived} {w.Get(e.Person)?.Why}")));
        check(m.Entries.Count==9&&m.Entries.All(e=>e.Arrived>=0),"五宗九人到场并候赛");
        Same(w,flight,"赴会途中");Same(w,initial,"首届告示");
        var due=m.OpenAt;
        w.Advance(due-w.Tick-1);
        var before=Round(w);
        w.Advance(1);
        check(m.Rite is {Phase:"整衣",Leaving:false}&&m.Running==null&&m.Groups[0].Count==5&&m.Groups[1].Count==4,"准点点名，双方从原席起立");
        Same(w,before,"开赛前一刻");
        void CheckPhase(string phase,MeetPose pose){
            bool offstage=phase is "归席" or "转身" or "落座";
            var state=(offstage?m.Returning:m.Rite)??throw new Exception("缺失大会动作 "+phase);
            var a=w.Get(state.First)!;var b=w.Get(state.Second)!;
            check(state.Phase==phase&&(offstage||m.Running==null)&&w.MeetRiteFor(a)==state&&w.MeetRiteFor(b)==state&&
                a.MeetWaiting&&b.MeetWaiting&&!w.Possess(a)&&w.GiftLimit(a,BoatKey)==0&&
                a.Encounter==null&&b.Encounter==null,phase+" · 两名选手保留候场约束");
            if(phase is "整衣" or "落座")check(state.Until-state.Since==16,phase+" · 完整动作持续 16 刻");
            if(phase is "上阶" or "下阶")check(state.Until-state.Since==12,phase+" · 每级三刻共四级");
            if(phase=="就位")check(state.Until-state.Since==12,"两人从候场点同步移向梯脚，历时十二刻");
            if(phase=="还礼")check(state.Until-state.Since==13,"退开后各自完整还礼十三刻");
            w.Advance(Math.Min(4,state.Until-w.Tick-1));
            while(pose==MeetPose.Walk&&w.Tick+1<state.Until&&
                w.MeetProcession(a,.5,out var pa)&&pa.Pose!=pose&&w.MeetProcession(b,.5,out var pb)&&pb.Pose!=pose)
                w.Advance(1);
            var hash=Storage.Hash(w);
            if(!w.MeetProcession(a,0,out var standing)||!w.MeetProcession(a,.5,out var step)||
               !w.MeetProcession(b,.5,out var next))throw new Exception("无法观察大会动作");
            check(standing.X==a.X&&standing.Y==a.Y&&(step.Pose==pose||next.Pose==pose)&&
                step.Progress is >=0 and <=1&&Storage.Hash(w)==hash,phase+" · 真实站位与观战插帧分离");
            if(pose==MeetPose.Walk){
                var p=step.Pose==pose?a:b;
                w.MeetProcession(p,0,out var foot);w.MeetProcession(p,.5,out var half);
                check(half.Walked>foot.Walked&&(half.X!=p.X||half.Y!=p.Y),phase+" · 沿步行路径移动");
            }
            if(pose==MeetPose.Salute)check(w.OnMeetStage(m.Site,a.X,a.Y)&&w.OnMeetStage(m.Site,b.X,b.Y)&&
                Facing(step,next)&&Facing(next,step)&&new MeetFoot(a.X,a.Y).Gap(new(b.X,b.Y))>=52-1e-7,
                phase+" · 双方均在台内分开至少五十二单位，相向行礼");
            if(phase=="转身"){
                var center=w.Sites[m.Site];
                check(w.MeetProcession(a,1,out var end)&&end.FaceX*(center.X-a.X)+end.FaceY*(center.Y-a.Y)>0,
                    "回到原蒲团后先转身面向擂台");
            }
            var copy=Round(w);
            check(Storage.Hash(copy)==hash,phase+" · 动作中存读");
            w.Advance(state.Until-w.Tick);
            Same(w,copy,phase+"至下一阶段");
        }
        var lost=Round(w);var retired=lost.Meets[0].Rite!;
        lost.Die(lost.Get(retired.First)!,"意外身故");lost.Advance(2);
        check(lost.MeetRiteFor(lost.Get(retired.Second)!)==null&&lost.Meets[0].Groups[retired.Rank].Bouts[0].Winner==retired.Second&&
            lost.Get(retired.Second)!.MeetWaiting,"登台前失格不再开战，对手归席并按缺席处理");
        Round(lost);
        bool RejectRite(Action<MeetRite> change){
            var bad=Round(w);change(bad.Meets[0].Rite!);
            try{Round(bad);return false;}catch(InvalidDataException){return true;}
        }
        check(RejectRite(r=>r.Until++)&&RejectRite(r=>r.Second=r.First)&&RejectRite(r=>r.Phase="归席"),
            "拒绝时长、人物或方向错误的仪式存档");
        CheckPhase("整衣",MeetPose.Rise);
        CheckPhase("离席",MeetPose.Walk);
        CheckPhase("就位",MeetPose.Walk);
        CheckPhase("上阶",MeetPose.Walk);
        CheckPhase("登台",MeetPose.Walk);
        var left=w.Get(m.Rite!.First)!;var right=w.Get(m.Rite.Second)!;
        var feet=(left.X,left.Y,right.X,right.Y);
        CheckPhase("行礼",MeetPose.Salute);
        var first=m.Running;
        check(m.Rite==null&&first!=null&&first.Started==w.Tick&&left.Encounter?.Live is {} stage&&
            feet==(stage.A.X,stage.A.Y,stage.B.X,stage.B.Y),"拱手完毕原地开战，方向与先手抽签分离");
        var fighter=w.Get(first!.First)!;
        check(!w.Possess(fighter)&&w.DodgeBlock(fighter)!=""&&w.StayDuel(fighter.Encounter!)==null&&
            w.GiftLimit(fighter,BoatKey)==0,"台上不能接管、指挥、止戈或天赐物资");
        w.Advance(3);var live=Round(w);
        var old=m.Site;
        // The courts can expand during the ten years before the first bout.
        int proposed=Enumerable.Range(0,w.Maps[0].Cells.Length)
            .First(k=>k!=w.Cell(old)&&w.MeetSiteError(0,k)=="");
        var variant=Round(w);
        string problem=variant.PlaceMeetSite(0,proposed);
        check(problem==""&&variant.Meets[0].Site==old&&variant.Meets[0].ProposedCell==proposed,"本届公告后只预订新址 "+problem);
        var moved=Round(variant);
        var land=variant.Maps[0].Cells.ToArray();land[variant.Cell(old)]=0;
        variant.Reshape(0,land);
        check(!variant.Meets[0].Announced&&variant.Meets[0].History.Single().Medals.Count==0&&
            variant.ActiveDuels.All(x=>x.MeetPriority==0)&&variant.Meets[0].OpenAt==due+MeetPeriod,"画笔淹没会址即停赛且不延后会期");
        Round(variant);
        while(m.Running!=null&&w.Tick<due+Year*2)w.Advance(1);
        check(m.Rite is {Phase:"收势",Leaving:true,Winner:>0} exit&&exit.FromA==new MeetFoot(left.X,left.Y)&&
            exit.FromB==new MeetFoot(right.X,right.Y),"从交战最后战位收势，先记胜负再答礼");
        var interrupted=Round(w);var original=interrupted.Meets[0].Rite!;
        var previous=interrupted.Meets[0].Groups[original.Rank];
        var ended=previous.Bouts[previous.Next-1];
        interrupted.Die(interrupted.Get(ended.Loser)!,"意外身故");interrupted.Advance(1);
        check(interrupted.MeetRiteFor(interrupted.Get(original.Winner)!)==null&&ended.Winner==original.Winner&&
            interrupted.Get(original.Winner)!.MeetWaiting&&previous.Next==1,"退场时失格不重复结算已结束场次");
        Round(interrupted);
        check(RejectRite(r=>r.Winner=0)&&RejectRite(r=>r.FromA=new(1e9,1e9)),
            "拒绝退场结果或最后战位不符的存档");
        var retiring=m.Rite!;
        w.Advance((retiring.Until-w.Tick)/2);
        var salute=Round(w);
        w.Advance(retiring.Until-w.Tick);
        Same(w,salute,"收势到还礼");
        CheckPhase("还礼",MeetPose.Salute);
        CheckPhase("转向",MeetPose.Stand);
        CheckPhase("退台",MeetPose.Walk);
        CheckPhase("下阶",MeetPose.Walk);
        CheckPhase("归席",MeetPose.Walk);
        CheckPhase("转身",MeetPose.Stand);
        CheckPhase("落座",MeetPose.Sit);
        check(w.MeetRiteFor(left)==null&&w.MeetRiteFor(right)==null&&left.MeetWaiting&&right.MeetWaiting&&
            (left.X,left.Y)==w.MeetDock(m.Site,left.Id)&&(right.X,right.Y)==w.MeetDock(m.Site,right.Id),"不影响下一场，两人仍完整归位落座");
        while(m.Announced&&w.Tick<due+Year*30)w.Advance(1);
        Console.WriteLine($"闭幕检查 {w.Tick}, "+string.Join(" ",m.Groups.Select(g=>$"{g.Next}/{g.Count} {g.Cancelled}")));
        check(!m.Announced&&m.Rite==null&&m.Returning==null&&m.Preparing==null&&
            m.Groups.All(g=>g.Next==g.Count&&g.Bouts.All(x=>x.Winner>0&&x.Loser>0&&x.Priority!=0)),"两组九场均分胜负，末场双方落座后闭幕");
        var prizes=m.History.Single().Medals;
        check(prizes.Count==6&&prizes.Sum(x=>x.Vault+x.Purse)==22000&&
            w.Sects.Values.Sum(s=>s.Accounts.Where(v=>v.Reason.StartsWith("大会")).Sum(v=>v.Change))==15000,"两组颁奖 22000 枚，公库入账 15000 枚");
        Same(w,live,"擂台实战到发奖");
        moved.Advance(w.Tick-moved.Tick);
        check(moved.Cell(moved.Meets[0].Site)==proposed&&moved.Meets[0].ProposedCell<0&&
            moved.Meets[0].History[0].Medals.SequenceEqual(prizes),"预订新址读档后闭幕才迁建，名次与实发不变");
        var homebound=Round(moved);
        moved.Advance(3*Month);Same(moved,homebound,"迁建后在旧址起飞");
        var paid=Round(w);
        w.Advance(3*Month);
        check(w.MeetTrips.Count==0&&m.Entries.All(e=>w.AtSect(w.Get(e.Person)!,w.CourtById(e.Sect)!)),"九人实际回宗并收舟");
        Same(w,paid,"领奖后回宗");
        check(m.OpenAt==due+MeetPeriod&&m.History.Count==1,"下一届沿用原日期，未重发奖金");
        var dual=MeetFixture.Create(rules,3,0,2);
        check(dual.Meets.Count==0,"三宗不办会");
        MeetFixture.Found(dual,0,3,false);dual.Advance(137);
        for(int j=0;j<4;j++)MeetFixture.Found(dual,1,j,false);
        check(dual.MeetAt(1)?.OpenAt==MeetNotice+137&&dual.MeetAt(0)?.OpenAt==MeetNotice,"两界独立排期");
        var duelCopy=Round(dual);
        dual.Advance(MeetNotice+9*Year);
        check(dual.Meets.All(v=>v.History.Count==1&&v.History[0].Medals.Count==3&&v.History[0].Foundation!=""),"仅炼气组满足人数，另一组无奖");
        Same(dual,duelCopy,"两个小世界");
        var small=MeetFixture.Create(rules,4,0);
        small.Advance(3*Year);
        var cycle=small.MeetAt(0)!;
        var invalid=cycle.Entries.First();
        small.Die(small.Get(invalid.Person)!,"意外身故");
        small.Advance(MeetNotice-small.Tick);
        check(invalid.Out&&!cycle.Announced&&cycle.History.Single().Medals.Count==0&&cycle.Groups[0].Count==3&&
            cycle.OpenAt==MeetNotice+MeetPeriod,"一组仅三人、另一组无人时，整届取消且百年会期不变");
        small.Advance(MeetPeriod-small.Tick-1);
        check(!cycle.Announced&&cycle.Number==1,"第二届不提前发帖");
        small.Advance(1);
        check(cycle.Number==2&&cycle.Announced&&cycle.OpenAt-small.Tick==MeetNotice,"时隔一百年再发会帖");
        var again=Round(small);
        small.Advance(MeetNotice+9*Year);Same(small,again,"下一届跨百年读档");
        check(cycle.History.Count==2&&cycle.OpenAt==MeetNotice+2*MeetPeriod,"连续两届可查，按原日历续排");
        CheckStairs(rules,check);
    }
    static bool Facing(MeetMotion a,MeetMotion b){
        double dx=b.X-a.X,dy=2*(b.Y-a.Y);
        return a.FaceX*dx+2*a.FaceY*dy>=.9999*Math.Sqrt(dx*dx+dy*dy);
    }
    static void CheckStairs(Rules rules,Action<bool,string> check){
        var w=MeetFixture.Create(rules,8,8,seed:3179,liveDodge:true);
        w.Advance(MeetNotice);
        var m=w.Meets[0];var center=w.Sites[m.Site];
        var origin=new MeetFoot(center.X,center.Y);var stele=new MeetFoot(center.X,center.Y+MeetSteleOffset);
        var obstacles=new List<MeetFoot>();
        for(int pair=0;pair<m.SeatPairs;pair++){
            var left=MeetFoot.At(w.MeetCushion(m.Site,2*pair));var right=MeetFoot.At(w.MeetCushion(m.Site,2*pair+1));
            obstacles.Add(left);obstacles.Add(right);obstacles.Add(left.Blend(right,.5));
        }
        double nearest=double.PositiveInfinity,gap=double.PositiveInfinity,stone=double.PositiveInfinity;
        int up=0,down=0,shared=0,arcs=0,outer=0,close=0,bows=0,overlap=0;
        var active=new List<(MeetFoot point,int half)>();
        World? holding=null;
        bool handed=false;
        double prior=0;
        while(m.Announced&&w.Tick<MeetNotice+30*Year){
            if(holding==null&&!handed&&m.Preparing is {Phase:"候场"}){
                holding=Storage.Decode(Storage.Encode(w),rules);
                check(Storage.Hash(w)==Storage.Hash(holding),"提前到达梯旁候场，存读保持原站位");
            }
            if(m.Rite is {Phase:"就位"} next&&holding!=null){
                var ready=holding.Meets[0].Preparing!;
                bool InPlace(int id)=>w.Get(id) is {} p&&holding.Get(id) is {} before&&p.X==before.X&&p.Y==before.Y;
                check(ready.First==next.First&&ready.Second==next.Second&&InPlace(next.First)&&InPlace(next.Second)&&
                    next.Since==w.Tick&&next.Until-next.Since==12,"提前候场者直接原地交接，不重复起身或瞬移");
                holding.Advance(w.Tick-holding.Tick);
                check(Storage.Hash(holding)==Storage.Hash(w),"候场读档后交接续推一致");
                handed=true;holding=null;
            }
            if(m.Returning!=null&&m.Rite is {Leaving:false})overlap++;
            active.Clear();
            foreach(var r in new[]{m.Rite,m.Preparing,m.Returning}){
                if(r==null)continue;
                var a=w.Get(r.First)!;var b=w.Get(r.Second)!;
                if(w.MeetRiteFor(a)!=r||w.MeetRiteFor(b)!=r)throw new Exception("同一人同时进入不同场次");
                var seatA=MeetFoot.At(w.MeetDock(m.Site,a.Id));var seatB=MeetFoot.At(w.MeetDock(m.Site,b.Id));
                bool same=Math.Sign(seatA.X-center.X)==Math.Sign(seatB.X-center.X);
                if(r.Phase=="上阶")up++;
                if(r.Phase=="下阶")down++;
                if(same&&r.Phase=="上阶"&&w.Tick==r.Since)shared++;
                if(w.Tick==r.Since&&r.Phase=="收势"){
                    prior=r.FromA.Gap(r.FromB);
                    if(prior<52)close++;
                }
                if(w.Tick==r.Since&&r.Phase=="还礼")bows++;
                MeetMotion Inspect(Actor actor,MeetFoot seat,double time){
                    if(!w.MeetProcession(actor,time,out var step))throw new Exception("大会动作中断");
                    var p=new MeetFoot(step.X,step.Y);
                    double x=Math.Abs(p.X-center.X),y=p.Y-center.Y;
                    if(r.Phase is "上阶" or "下阶"){
                        int side=Math.Sign(seat.X-center.X);
                        double t=(w.Tick+time-r.Since)/12,stairs=r.Leaving?1-t:t;
                        if(step.Stair!=(r.Leaving?-1:1)||Math.Abs(step.StairProgress-t)>1e-8||
                            Math.Abs(Math.Abs(step.StairLineY-center.Y-9*(1-stairs))-(same?7.5:0))>1e-8||
                            Math.Abs(step.X-center.X-side*(165-22*stairs))>1e-8)
                            throw new Exception("未从原侧梯脚逐级通往梯顶");
                        if(time==0&&(w.Tick-r.Since)%3==0&&
                            Math.Abs(Math.Abs(y-9*(1-stairs))-(same?7.5:0))>1e-8)
                            throw new Exception("四级台阶落点错位");
                    }else if(step.Stair!=0)throw new Exception("平地误作台阶");
                    if(step.Boat||step.Lift!=0)throw new Exception("前两圈不应召舟");
                    if(r.Phase is "离席" or "归席" or "候场" or "就位"){
                        var row=MeetFoot.At(w.MeetRowExit(m.Site,actor.Id));var aisle=MeetFoot.At(w.MeetAisle(m.Site,actor.Id));
                        double radius=p.Gap(origin);
                        bool On(MeetFoot a,MeetFoot b)=>p.Gap(a)+p.Gap(b)-a.Gap(b)<1e-6;
                        bool approach=On(seat,row)||On(row,aisle),spoke=radius>=192-.001&&On(aisle,origin);
                        bool inner=Math.Abs(radius-192)<.3,foot=x>=150&&x<=206&&Math.Abs(y)<=37;
                        if(radius<150||Math.Sign(p.X-center.X)!=Math.Sign(seat.X-center.X)||!approach&&!spoke&&!inner&&!foot)
                            throw new Exception($"绕台时离开席间通道 {r.Phase} {actor.Id} {p}");
                        if(step.Pose==MeetPose.Walk&&!step.LightStep)throw new Exception("接梯或离席缺少轻身步");
                        if(inner&&y>25)arcs++;
                        if(spoke&&radius>260)outer++;
                        stone=Math.Min(stone,p.Gap(stele));
                        foreach(var obstacle in obstacles)if(obstacle!=seat)
                            nearest=Math.Min(nearest,obstacle.Gap(p));
                    }
                    if(r.Phase is "登台" or "退台"&&Math.Sqrt(x*x+4*y*y)>145)
                        throw new Exception("未从台阶顶进入石台");
                    if(r.Phase!="收势"&&step.Pose==MeetPose.Walk&&step.Stair==0&&time==0&&w.MeetProcession(actor,1,out var end)&&
                        p.Gap(new(end.X,end.Y))>(r.Phase=="就位"?10:step.LightStep?8.251:3.501))throw new Exception("平地步幅超限");
                    return step;
                }
                for(int j=0;j<2;j++){
                    var x=Inspect(a,seatA,j*.5);var y=Inspect(b,seatB,j*.5);
                    var p=new MeetFoot(x.X,x.Y);var q=new MeetFoot(y.X,y.Y);
                    if(r.Phase is "收势" or "还礼"){
                        if(!w.OnMeetStage(m.Site,p.X,p.Y)||!w.OnMeetStage(m.Site,q.X,q.Y)||
                            !Facing(x,y)||!Facing(y,x))throw new Exception($"收势或还礼时越界或背向对手 {w.Tick}");
                        if(r.Phase=="还礼"){
                            if(p.Gap(q)<52-1e-7||r.Until-r.Since!=13||x.Pose!=MeetPose.Salute||y.Pose!=MeetPose.Salute)
                                throw new Exception("尚未退开就还礼，或还礼时长错误");
                        }else{
                            if(p.Gap(q)+1e-7<prior)throw new Exception("收势时反向靠近对手");
                            if(j==1&&w.Tick==r.Since&&prior<52&&r.FromA.Gap(origin)<70&&r.FromB.Gap(origin)<70){
                                static bool Retreat(MeetMotion motion,MeetFoot from)=>motion.Pose==MeetPose.Walk&&
                                    motion.Walked>0&&(motion.X-from.X)*motion.FaceX+4*(motion.Y-from.Y)*motion.FaceY<0;
                                if(!Retreat(x,r.FromA)||!Retreat(y,r.FromB))
                                    throw new Exception("台心决胜后须面对对手退步，两人都要先退再礼");
                            }
                            prior=p.Gap(q);
                        }
                    }
                    foreach(var other in active)if(other.half==j)gap=Math.Min(gap,Math.Min(p.Gap(other.point),q.Gap(other.point)));
                    if(r.Phase!="收势")gap=Math.Min(gap,p.Gap(q));
                    active.Add((p,j));active.Add((q,j));
                }
            }
            w.Advance(1);
        }
        int matches=m.Groups.Sum(g=>g.Bouts.Count);
        check(!m.Announced&&matches==16&&up==12*matches&&down==up&&shared>0,
            $"八宗十六场全部走完四级东西梯，同侧分道 {shared} 场");
        check(handed&&overlap>0,"提前候场、下一场就位和上一场归席交接完成");
        check(bows==matches&&close>0,$"收势后相向还礼 {bows} 场，其中近身退开 {close} 场");
        check(arcs>0&&outer>0&&stone>50,$"前席绕弧、外圈沿放射通道穿过内圈，距碑心最近 {stone:F2}");
        check(nearest>=18&&gap>=18,$"逐半刻核对步行避让，距座席与茶几最近 {nearest:F2}，双人最近 {gap:F2}");
    }
    public static void Series(Rules rules,Action<bool,string> check,int runs){
        int fights=0,medals=0;
        for(int i=0;i<runs;i++){
            var w=MeetFixture.Create(rules,4+i%5,3+i%4,1,5421+i);
            w.Advance(MeetNotice+2);
            var copy=Storage.Decode(Storage.Encode(w),rules);
            var m=w.Meets.Single();
            while(m.Announced&&w.Tick<MeetNotice+30*Year)w.Advance(Month);
            w.Advance(3*Month);copy.Advance(w.Tick-copy.Tick);
            check(m.History.Count==1&&m.Groups.All(g=>g.Next==g.Bouts.Count)&&
                m.Groups.All(g=>g.Count<4?g.Cancelled!="":g.Count==g.Bouts.Count)&&w.MeetTrips.Count==0&&
                Storage.Hash(copy)==Storage.Hash(w),$"大会种子 {w.Seed} · {m.Groups[0].Count}+{m.Groups[1].Count} 人，签表、闭幕、归还与读档");
            fights+=m.Groups.Sum(g=>g.Bouts.Count);medals+=m.History[0].Medals.Count;
        }
        Console.WriteLine($"固定宗门布局 {runs} 个种子，共 {fights} 场签位，{medals} 次授奖");
    }
}
