using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    Page seaOrigin;
    int seaIndex,seaPast=-1;
    bool seaRunning;
    Work seaPick=Rest,seaHover=Rest;
    readonly MindWeave weave=new();
    readonly MindFrame seaPreview=new();
    static readonly V seaCorner=new(48,140);
    void SeeMind(){
        seaOrigin=view;seaIndex=index;seaPast=-1;seaPick=Rest;seaRunning=false;
        Open(Page.Sea);
    }
    void RunSea(){
        seaPast=-1;seaRunning=!seaRunning;
    }
    void Sea(){
        var a=world.Get(selected)!;
        var history=a.Mind.Recent;
        if(seaPast>=history.Count)seaPast=-1;
        bool now=seaPast<0;
        static bool SameChoice(Work a,Work b)=>a==b||a is Share or Hoard&&b is Share or Hoard||
            a is Revenge or Reconcile&&b is Revenge or Reconcile;
        if(now){
            world.Observe(a,seaPreview);
            // Resolved events no longer have live candidates. Keep the actual decision's
            // incoming signals visible until this action ends, without touching history.
            if(seaPreview.Choice>=Share&&history.Count>0&&history[0].Choice==seaPreview.Choice)
                for(int n=Mind.CommonLinks;n<Mind.Links.Length;n++)
                    if(SameChoice(Mind.Links[n].To,seaPreview.Choice))seaPreview.Flow[n]=history[0].Flow[n];
        }
        var f=now?seaPreview:history[seaPast];
        decade?.CheckDisplay(a,f);
        if(seaPick==Malice&&f.Demon==0)seaPick=Rest;
        Work focus=seaPick!=Rest?seaPick:f.Choice;
        weave.Update(a,f,world.Seed);
        SeaHeader(a,f,now);
        DrawTexture(weave.Texture!,seaCorner,new Color(1,1,1,.085f));
        SeaInput(f);
        // Once a book has been divided there is no longer a live prize.
        // Both alternatives must refer to the same decision and agreement.
        MindFrame ForNode(Work k)=>now&&k is >=Share and <=Reconcile&&SameChoice(k,f.Choice)&&
            history.Count>0&&history[0].Choice==f.Choice?history[0]:f;
        var detail=ForNode(focus);
        int rowHover=MindDetail(a,detail,focus,now,out var heartTip);
        DrawNerves(f,focus,rowHover);
        SeaLegend();
        Fill(48,756,896,98,seaInk);
        Fill(48,756,3,98,seaHover==Rest?seaBrass:seaJade);
        if(seaHover!=Rest){MindTip(a,ForNode(seaHover),seaHover,now);return;}
        if(heartTip!=null){MindHeartTip(a,heartTip,focus,now&&heartTip==f);return;}
        T(75,790,now?"近况":"当时",17,seaMuted);
        T(143,790,Short((f.Guided?"天道指引  ·  ":"")+(now?a.Action():Actions[(int)f.Choice])+"   /   "+f.Reason,41),18,seaLight,780);
        T(75,830,now?"心声":"权衡",17,seaGold);
        string line2=now?(a.Voice is {} v?"「"+v.Text+"」":"此刻无言。"):Short(Contest(f),35);
        if(line2.Length>48)Paragraph(143,818,line2,15,50,2,seaGold,5);
        else T(143,831,line2,Math.Clamp(770/Math.Max(1,line2.Length),15,22),seaGold,780,0,true);
        if(line2.Length>98&&new Rect2(138,797,782,52).HasPoint(pointer))Hint(now?"心声":"权衡",line2);
    }
    static string Contest(MindFrame f){
        if(f.Guided)return "受天道指引，此次不计作自主选择。";
        if(f.Choice==Rest)return "眼下无合宜之事，暂歇一月。";
        if(f.Priority[(int)f.Choice]==5)return "情势危急，先保全自身。";
        Work rival=Rest;
        foreach(var k in Mind.Nodes){
            if(k==f.Choice||!f.Available(k))continue;
            if(rival==Rest||f.Priority[(int)k]>f.Priority[(int)rival]||
                f.Priority[(int)k]==f.Priority[(int)rival]&&f.Weight[(int)k]>f.Weight[(int)rival])rival=k;
        }
        if(rival==Rest)return "一念已定。";
        if(f.Choice is Teach or Learn)return "师徒相授，先完成这一场课业。";
        return f.Priority[(int)rival]<f.Priority[(int)f.Choice]?$"此事更要紧，暂且搁下{Actions[(int)rival]}。":
            $"同样想{Actions[(int)rival]}，权衡之后，还是选了{Actions[(int)f.Choice]}。";
    }
    static string MindStatus(Actor a,MindFrame f,Work k,bool now){
        bool chosen=f.Choice==k;var block=f.Block(k);
        var mail=f.Plan is {} order&&(k==Keep||k==order.Purpose)?order:null;
        var help=f.Request is {} call&&k==(a.Id==call.Patient?Plea:Aid)?call:null;
        string status=chosen?(f.Guided?"天道指引":now?"正在进行":"当时决意"):
            f.Available(k)&&k is Share or Hoard&&f.Choice is Share or Hoard?"当时可选":
            block==Inhibit.NoMaster?"师父不在或无功可学":block==Inhibit.Gone?"已离开或无需相助":World.Obstacle(block);
        if(now&&chosen&&a.Party is {} outing)return outing.ActivityText;
        if(help!=null)status=f.Tick<help.Delivered?"传讯途中":a.Id==help.Patient?"对方已接讯":"闻讯救援";
        if(mail!=null)status=mail.Purpose!=Visit?
            mail.Depart==0?(a.Id==mail.Host?"收到邀约":"等待回音"):
            mail.Purpose==Summon&&a.Id==mail.Guest&&!mail.Extra?"静候弟子":now&&!a.Moving?"等候同伴":"赴约途中":
            mail.Depart==0?(a.Id==mail.Host?"收到拜帖":"等待回音"):
            a.Id==mail.Host?"静候故友":mail.Depart>f.Tick?"另约时日":"赴约途中";
        return status;
    }
    // Hover reuses the strip below the network, so no part of a path is hidden by the tip.
    void MindTip(Actor a,MindFrame f,Work k,bool now){
        int i=(int)k;
        var block=f.Block(k);
        var mail=f.Plan is {} order&&(k==Keep||k==order.Purpose)?order:null;
        var help=f.Request is {} call&&k==(a.Id==call.Patient?Plea:Aid)?call:null;
        bool active=f.Choice==k||k==Plea&&help!=null;
        var origin=now&&active&&a.Mind.Recent.Count>0&&
            (a.Mind.Recent[0].Choice==k||k==Plea&&a.Mind.Recent[0].Request==help)?a.Mind.Recent[0]:f;
        bool showWeight=active?!origin.Guided&&origin.Weight[i]>0&&(!now||origin!=seaPreview):f.Available(k);
        string wait=f.Wait[i]>0?(block==Inhibit.Delayed?"重试":"剩余")+" "+f.Wait[i]+" 月":f.Cooldown[i]==0?"无需冷却":active?"完成后起算":f.Available(k)?"已就绪":"未计时";
        if(k==Heal)wait="负伤即触发";
        if(k>=Share&&active&&f.Wait[i]==0&&f.Cooldown[i]!=0)wait=!now?"当时可选":a.Moving?"到达后结算":"已就绪";
        bool extra=help!=null||mail!=null;
        int y=extra?790:812;
        T(72,y+2,Actions[i],25,seaGold,64,0,true);
        T(137,y,MindStatus(a,f,k,now),17,active||f.Available(k)||extra?seaJade:seaLight,197);
        Fill(336,y-19,1,24,seaEdge);
        T(357,y,"优先级",16,seaMuted);
        T(419,y,origin.Priority[i]==5?"应急":origin.Priority[i]+" 级",18,seaLight);
        T(496,y,active?"决断权重":"意愿权重",16,seaMuted);
        T(576,y,showWeight?$"{origin.Weight[i]:0.#}":"—",18,seaLight,96);
        T(688,y,"冷却",16,seaMuted);
        T(733,y,(k==Malice&&active?origin:f).Cooldown[i]+" 月",18,seaLight);
        T(921,y,wait,16,f.Wait[i]>0?seaBlue:seaMuted,117,2);
        if(!extra)return;
        Line(72,804,849,seaEdge);
        string who,place,when,person,location,time;
        if(help!=null){
            bool injured=a.Id==help.Patient;
            who=injured?"求助于":"伤者";person=world.Who(injured?help.Helper:help.Patient);
            place="救护地";location=world.Place(help.Site);
            when="送达";time=f.Tick>=help.Delivered?"已送达":World.MonthsLeft(help.Delivered,f.Tick)+"后";
        }else{
            var plan=mail!;
            who=plan.Purpose==Invite?"同伴":plan.Purpose==Visit?"故友":a.Id==plan.Host||plan.Extra?"师父":"弟子";
            person=world.Who(a.Id==plan.Host?plan.Guest:plan.Host);
            place="相见地";location=world.Place(plan.Site);
            long due=plan.Depart==0?plan.Reply:plan.Meet;
            when=plan.Depart==0?"回音":"约期";time=due<=f.Tick?"已到约期":World.MonthsLeft(due,f.Tick)+"后";
        }
        T(72,836,who,16,seaMuted);T(137,836,person,18,seaLight,192);
        T(357,836,place,16,seaMuted);T(419,836,location,18,seaLight,256);
        T(688,836,when,16,seaMuted);T(733,836,time,18,seaGold,187);
    }
    void MindHeartTip(Actor a,MindFrame frame,Work k,bool preview){
        int i=(int)k;
        int forCount=0,against=0;
        T(75,782,preview?"心性":"当时心性",preview?17:15,seaJade);
        int x=143;
        ReadOnlySpan<int> keys=frame.SavedNatures is {} saved?saved:a.NatureKeys;
        foreach(int id in keys){
            var nature=World.Natures[id];
            double part=frame.NaturePoints(k,nature);
            if(part>50.005)forCount++;
            else if(part<49.995)against++;
            T(x,782,$"{nature.Name} {part:0.##}",17,part>50.005?seaJade:part<49.995?seaGold:seaMuted,127);
            x+=134;
        }
        string note=frame.NatureWeight==0?"本次不计心性":forCount>0&&against>0?"分歧抵消":forCount+against>1?"同向加强":
            forCount+against==0?"心性中立":forCount>0?"倾向此事":"不愿如此";
        T(x,782,$"{note}   ·   合计 {frame.NaturePoints(k,frame.Profile(a)):0.##} 分   ·   占 {frame.NatureWeight}%",17,seaLight,922-x);
        T(75,811,"偏好",17,seaMuted);
        string context=k is Share or Hoard&&frame.Stakes!=null?
            frame.DivisionTerms==Terms.Together?"约好共享，守约倾向也计入心性。":World.Agreement(frame.DivisionTerms)+"，没有共享之约。":
            "人格分取自八维处事方式，受功法影响。";
        T(143,811,context+(frame.Heart==0?"本次偏好修正已关闭。":"越偏离 50 分，偏好对权重的影响越大。"),17,seaLight,780);
        string share;
        if(!preview&&!frame.Rolled)share="此次未按权重抽取";
        else if(!frame.Available(k))share=preview?"此刻不可选":"当时不可选";
        else if(frame.Probability(k) is >0 and var chance)
            share=(preview?"预估":"当时")+"同级入选概率 "+(chance<.0001?"不足 0.01":chance>.9999&&chance<1?"超过 99.99":(chance*100).ToString("0.##"))+"%";
        else share="有优先级更高的心念，本念不参与权衡";
        T(75,840,"权衡",17,seaGold);
        T(143,840,$"{Actions[i]}偏好 {frame.Preference(k,a):0.##} 分    ·    偏好倍率 × {frame.HeartFactor(k,a):0.####}    ·    {share}",17,seaGold,780);
    }
    int MindDetail(Actor a,MindFrame f,Work k,bool now,out MindFrame? heartTip){
        heartTip=null;
        const int x=994,end=1364,w=end-x;
        int i=(int)k;var block=f.Block(k);
        bool chosen=f.Choice==k;
        Fill(966,140,426,714,seaInk);
        Border(966,140,426,714,seaEdge);
        if(k==Rest){
            RestingMind(a,f,now);
            return -1;
        }
        T(x,195,Actions[i],32,chosen?seaGold:seaJade,-1,0,true);
        T(x+82,192,MindStatus(a,f,k,now),16,chosen?seaGold:f.Available(k)?seaJade:seaMuted,173);
        T(end,192,"积累 "+(f.Practice[i]==255?"255+":f.Practice[i])+" 次",16,seaMuted,111,2);
        Line(x,214,w,seaEdge);
        string explanation=MindPurpose(k);
        if(f.Reluctance[i]>0&&(chosen||f.Available(k)))explanation=k==Meditate?
            $"连续静修{(f.Sitting==5?"至少":"")}{f.Sitting}轮，想换个心境。打坐意愿降低 {f.Reluctance[i]}%。":
            $"上次未能如愿，仍有些犹豫。意愿降低 {f.Reluctance[i]}%，随时间恢复。";
        if(!chosen&&block is Inhibit.NoPartner or Inhibit.Claimed or Inhibit.Busy or Inhibit.TooFar or Inhibit.Road)
            explanation=block switch{
                Inhibit.NoPartner=>"周围没有得闲的同道，等相遇后再论道。",
                Inhibit.Claimed=>"已有同道照料伤者或正在赶去，暂不打断眼前的事。",
                Inhibit.TooFar=>"照此脚程，赶到时伤势已愈。",
                Inhibit.Busy=>"故友正在忙，等对方有空再动身。",
                _=>k==Stroll?"附近没有可步行往返的落脚点。":"眼下没有可行的路。道路、位置或飞行能力改变后再看。"
            };
        if(!chosen&&f.Available(k)&&k==Aid&&f.Patient>0)
            explanation=world.Who(f.Patient)+"负伤，眼下可以赶去救护。";
        if(!chosen&&block==Inhibit.Delayed&&now){
            var why=(Inhibit)a.Mind.Failure[i];
            explanation=why==Inhibit.Gone&&k==Visit?"上回未能见到故友，等过些时日再拜访。":
                why==Inhibit.Gone&&k==Aid?"伤者已不需要照料，暂且歇息。":World.Obstacle(why)+"，暂缓再试。";
        }
        if(!chosen&&block==Inhibit.Muted)explanation="天道压制此念。解除后，待条件满足方可再选。";
        if(chosen&&now&&a.Party is {} party)
            explanation=world.OutingInfo(party)+"。"+a.Why+"。";
        else if(chosen&&now&&k is Aid or Keep&&a.Mind.Recent.FirstOrDefault() is {Motive:{} motive} origin&&origin.Choice==k)
            explanation=motive;
        else if(f.Request is {} q&&a.Id==q.Patient&&k==Plea)
            explanation="向"+world.Who(q.Helper)+"传讯求援，等待时自行调息。援手赶到并施救后才记下恩情。";
        else if(f.Motive!=null&&(k==Aid&&f.Patient>0||k==Keep&&chosen||k==Plea&&f.Choice==Heal))explanation=f.Motive;
        else if(f.Plan is {Purpose:Summon or Invite} order&&(k==order.Purpose||k==Keep)){
            explanation=order.Purpose==Summon?
                order.Last?"师父余寿无多，召门下弟子回来相见。":"师徒各有牵挂。待归门相见，若有可学之法，便可当面传授。":
                "相约前往"+world.Place(order.Site)+"，"+World.Agreement(order.Terms)+"。先到者吐纳，待同伴到齐再共参遗法。";
        }else if(f.Plan is {} plan&&k is Keep or Visit){
            explanation=plan.Depart==0?(a.Id==plan.Guest?
                $"先递拜帖，免得远行扑空。等信时{plan.Study}，照常积累修为。":
                "故友想来叙旧。若正要闭关，可以婉拒。手头还有功课，也可另定时日。"):
                a.Id==plan.Host?"已有约在身，通常留在当地。若舍约远游，故友得信后可能心生芥蒂。":
                plan.Depart>f.Tick?$"故友还有功课，彼此另约时日。动身前继续{plan.Study}。":
                "故友已答应相见，守约比寻常出游更要紧。见面后双方才计入经历。";
        }else if(block==Inhibit.Promised)explanation="已有约在身，先留在当地。遇紧急事情可另作安排。";
        else if(now&&k is Keep or Visit&&a.Appointment is {} appointment)
            explanation=AppointmentLine(appointment)+"。约在"+world.Place(appointment.Site)+"，动身前仍可修行。";
        else if(k==Visit&&now&&block==Inhibit.Unreachable)explanation="超出传讯范围，无法约见。"+world.ReachText(f.Rank)+"可传讯。";
        else if(k==Visit&&now&&block is Inhibit.Open or Inhibit.NoFriend or Inhibit.Nearby)
            explanation=Ranks[f.Rank]+"传讯 · "+(world.ReachText(f.Rank))+"。传讯可先约见，超出范围仍可亲访。";
        if(k is >=Share and <=Reconcile){
            if((k is Share or Hoard)==(f.Choice is Share or Hoard)&&f.Stakes!=null&&
                (chosen||block!=Inhibit.Muted))explanation=f.Stakes;
            else if(k is Revenge or Reconcile&&f.Case!=null&&block!=Inhibit.Muted)explanation=f.Stakes??explanation;
        }
        var decision=now&&a.Mind.Recent.FirstOrDefault() is {} active&&active.Choice==k?active:f;
        if(chosen&&decision.Motive!=null&&k is Meditate or Teach or Learn or Wander or Away or Explore)
            explanation=decision.Motive;
        if(k is Court or Raise){
            if(chosen)explanation=f.Reason;
            else if(f.Available(k))explanation=k==Court?"想与"+world.Who(f.CompanionId)+"相伴一生。还须当面询问对方的心意。":
                "与道侣"+world.Who(f.CompanionId)+"在同一地，想商量要个孩子。须两人都愿意。";
            else if(now&&k==Court&&block is Inhibit.Appointed or Inhibit.NoPair&&a.Appointment is {} d)
                explanation=AppointmentLine(d)+"。"+(block==Inhibit.NoPair?"彼此尚在了解之中。":"到"+world.Place(d.Site)+"相聚后，才好当面表明心意。");
            else if(block is Inhibit.Apart or Inhibit.Unreachable or Inhibit.Appointed or Inhibit.Bereaved)
                explanation=World.Obstacle(block)+(block==Inhibit.Bereaved?"，此生不再结缘。":"。须当面相见才能表明心意。");
            else if(now&&block==Inhibit.NotTogether&&a.Family is {} family&&world.Get(family.Mate) is {} spouse)
                explanation=Separation(a,spouse)+"。"+(family.SharedSite>=0?"共同住处在"+world.Place(family.SharedSite)+"。":"尚未择定共同住处。");
            else if(now&&k==Court&&block==Inhibit.NoPair&&a.Beloved==0)
                explanation="尚未遇到合意的人。游山、赶集、同门往来或就近论道都可能结识新友。";
            else if(block is Inhibit.NoPair or Inhibit.NotTogether or Inhibit.AlreadyPaired or Inhibit.Full or Inhibit.FamilyWait or Inhibit.Kinship or Inhibit.Busy)
                explanation=block==Inhibit.NoPair&&k==Raise?"尚未结为道侣。":World.Obstacle(block)+"。"+MindPurpose(k);
        }
        if(k==Malice){
            explanation=chosen?$"决断权重 {decision.Weight[i]:0.#} · 冷却 {decision.Cooldown[i]} 月。"+decision.Reason:
                $"心魔 {f.Demon} 层 · 权重 {f.Weight[i]:0.#} · 冷却 {f.Cooldown[i]} 月。作祟时有 {f.Harm}% 可能伤害同地闲暇的成人，否则只生邪念。";
        }
        if(k==Retreat&&f.Seclusion>0&&block!=Inhibit.ShortLife)
            explanation=f.Pill?$"服用筑基丹，炼化 {f.Seclusion/(double)World.Year:0.###} 年后必定筑基。无需修为圆满。":
                $"修为圆满，冲击{Ranks[Math.Min(4,f.Rank+1)]}需要闭关 {f.Seclusion/(double)World.Year:0.###} 年。";
        if(a.Child)explanation=MindPurpose(k);
        if(block==Inhibit.Distrust)explanation="与此人旧怨未消，暂不愿相助或来往。";
        int split=explanation.Length switch{>20 and <=24=>15,>40 and <=45=>17,_=>20};
        Paragraph(x,250,explanation,18,split,3,seaLight,10);
        // A live choice can predate a rules change. Match its weight display to
        // the decision snapshot, keeping other nodes on the current preview.
        var start=chosen?decision:f;
        if(a.Child)T(x,351,"成年后开始独立决断",16,seaMuted,w);
        else if(!start.Contextual)T(x,351,"这次决断未记录当时的偏好分项",16,seaMuted,w);
        else if(chosen&&start.Guided)T(x,351,"天道指引，本次未自主权衡",16,seaMuted,w);
        else if(start.Priority[i]==5)T(x,351,"应急时先保全自身，不与其他心念争先",16,seaMuted,w);
        else{
            int learned=Math.Min((int)start.Practice[i],5)*start.Trace/5;
            string extra=start.Prior==k&&start.Resolve>0?"坚持 +"+start.Resolve+"%":k is Wander or Seek or Teach or Explore&&start.Rank>0?"境界 +"+start.RankEffect*start.Rank+"%":"";
            bool hot=new Rect2(x,316,w,57).HasPoint(pointer);
            if(hot){heartTip=start;Fill(x-5,316,w+10,57,celadon);}
            T(x,337,$"人格 {start.Personality[i]} × {100-start.NatureWeight}%",16,seaLight,132);
            T(x+136,337,$"+ 心性 {start.NaturePoints(k,start.Profile(a)):0.##} × {start.NatureWeight}%",16,seaJade,155);
            T(end,337,$"= {start.Preference(k,a):0.##}",16,seaGold,76,2);
            DrawDashedLine(new(x+152,342),new(x+281,342),hot?seaGold:seaBrass,1,3);
            T(x,364,$"偏好 {start.HeartPercent(k,a):+0.##;-0.##;0}%   经历 +{learned}%   {extra}",16,seaMuted,w);
        }
        int hover=MindSources(start,k,chosen);
        Line(x,631,w,seaEdge);
        if(now){
            T(x,672,"天道干预",23,seaGold,-1,0,true);
            T(end,671,"仅此人  ·  下次决断生效",16,seaMuted,223,2);
            if(a.Child)Paragraph(x,720,"当前只可查看行动条件。点图中空白处，回到成长进度。",17,21,2,seaLight);
            else if(k!=Heal){
                string[] buttons=["顺其自然",f.Priority[i]>=4&&f.Bias[i]!=1?"增强权重":"增强一阶","压制此念"];
                for(int j=0;j<3;j++){
                    int bias=j;
                    SeaButton(x+j*127,692,116,42,buttons[j],()=>world.Attune(a,k,bias),a.Mind.Bias[i]==j,17,j==2);
                }
                T(x,764,k==Calm?"心魔失控时仍会先自救。":"选「顺其自然」可解除对本念的干预。",16,seaMuted,w);
            }else Paragraph(x,719,"养伤是自救本能，始终优先。故友、师徒来救可缩短养伤时间。",17,21,3,seaLight);
        }else{
            T(x,675,"旧念留痕",23,seaGold,-1,0,true);
            var prior=f.Profile(a);
            string recall=prior.Name!=a.Temper.Name?
                $"当时心性为{prior.Name}。如今已是{a.Temper.Name}，这次决断仍保留当时的分数与权重。":
                "这里保留当时的心念和权重。后来的经历和天道干预不会改写这次决断。";
            Paragraph(x,716,recall,17,21,3,seaLight);
            SeaButton(x,785,w,44,"回到此刻",()=>{seaPast=-1;seaPick=Rest;},true);
        }
        return hover;
    }
    void RestingMind(Actor a,MindFrame f,bool now){
        // No action has been decided. Never present a default meditation as this person's choice.
        const int x=994,end=1364,w=end-x;
        T(x,195,now?a.Action():"小憩",31,seaGold,-1,0,true);
        T(end,192,a.Child?$"{a.Age(f.Tick)} 岁":"暂无决意",17,seaMuted,144,2);
        Line(x,214,w,seaEdge);
        if(a.Child){
            string info=world.Get(a.Guardian) is {Moving:true}?"正随"+world.Who(a.Guardian)+"赶路，抵达后再学习、玩耍。":
                world.ChildhoodDetail(a)+"。"+(a.Playmate>0?"相聚数次，就能成为儿时好友。":"");
            Paragraph(x,250,info,18,20,3,seaLight,10);
            T(x,357,"自立",21,seaGold,-1,0,true);
            T(end,357,$"{(a.MatureAt-a.Born)/World.Year} 岁成年",17,seaLight,193,2);
            Fill(x,377,w,5,seaEdge);
            Fill(x,377,w*(float)Math.Clamp((f.Tick-a.Born)/(double)(a.MatureAt-a.Born),0,1),5,seaJade);
            T(x,435,"修为",18,seaLight);
            T(end,435,$"{a.Xp:0.##} / {world.Need(a):0.##}",18,seaJade,216,2);
        }else{
            Paragraph(x,250,f.Reason,18,20,3,seaLight,10);
            T(x,365,"心念未定",22,seaGold,-1,0,true);
            Paragraph(x,407,"悬停查看哪一念已经就绪，点选后可细看它受哪些心念影响。",18,20,3,seaMuted,10);
        }
        Line(x,631,w,seaEdge);
        T(x,675,now?"天道干预":"旧念留痕",23,seaGold,-1,0,true);
        Paragraph(x,718,!now?"回看时不能更改过去的决断。":a.Child?"成年自立后，才可干预个人决断。点选左图心念可先查看行动条件。":
            "点选左图中的心念，可调整此人下一次决断的倾向。",17,21,3,seaLight);
        if(!now)SeaButton(x,785,w,44,"回到此刻",()=>{seaPast=-1;seaPick=Rest;},true);
    }
    int MindSources(MindFrame f,Work k,bool chosen){
        const int x=994,end=1364,w=end-x;
        ReadOnlySpan<int> links=MindInputs[(int)k];
        Span<int> ranked=stackalloc int[links.Length];
        int sum=0,count=0;
        foreach(int n in links){
            sum+=f.Signal(n);
            int j=count++;
            while(j>0&&f.Flow[ranked[j-1]]<f.Flow[n]){ranked[j]=ranked[j-1];j--;}
            ranked[j]=n;
        }
        T(x,403,"心念牵连",23,seaGold,-1,0,true);
        T(end,401,$"合计  {sum:+0;-0;0}%",17,sum>0?seaJade:sum<0?seaRed:seaMuted,181,2);
        Line(x,419,w,seaEdge);
        int row=0,hover=-1;
        foreach(int n in ranked){
            var e=Mind.Links[n];int effect=f.Signal(n);
            int y=451+46*row++;
            bool over=Hit(x-7,y-21,w+14,42,()=>seaPick=e.From);
            if(over){hover=n;Fill(x-7,y-21,w+14,42,celadon);}
            string cause=e.From==Heal&&k==Aid&&(f.Patient>0||chosen)?"亲友负伤":Actions[(int)e.From];
            Color c=effect==0?seaMuted:effect>0?seaJade:seaRed;
            T(x,y+6,cause,17,over?seaGold:seaLight);
            T(x+79,y+6,"›",18,over?seaGold:seaMuted);
            T(x+113,y+6,effect==0?"尚未形成":effect>0?"促成":"牵制",16,c);
            Fill(x+196,y-2,100,4,seaEdge);
            if(effect!=0)Fill(x+196,y-2,100*Math.Min(1f,Math.Abs(effect)/(float)Math.Max(1,f.Trace)),4,c);
            T(end,y+6,effect==0?"—":$"{effect:+0;-0}%",17,c,70,2);
        }
        if(row==0)T(x,460,"由处境直接触发",17,seaMuted);
        return hover;
    }
    static readonly int[][] MindInputs=Enumerable.Range(0,Mind.Size)
        .Select(i=>Enumerable.Range(0,Mind.Links.Length).Where(n=>(int)Mind.Links[n].To==i).ToArray()).ToArray();
    static string MindPurpose(Work k)=>k switch{
        Meditate=>"求道者更愿凝神吐纳，丧师之痛也会使人暂避喧嚣。",Talk=>"心向交游、健谈或有结交之法，更愿与人论道。",
        Stroll=>"素喜山野或心绪低落时，想在草木间走走。",Away=>"果敢之人或心有郁结时，更愿离家短游。",
        Wander=>"好奇与阅历催人远行，旧伤未忘时会更谨慎。",Work.Return=>"思乡、挂念师父或余寿不多，都会催人归去。",
        Malice=>"心魔越深，邪念越强，越易伤人。静心可以消解。",
        Calm=>"静心消解心魔与压力。",Retreat=>"修为圆满可闭关冲境。炼气也可买丹筑基。",
        Seek=>"尚有功法未传。到达后在当地择徒，收徒才计入经历。",Teach=>"弟子在身边且有可授之法，便能传下所学。",
        Learn=>"师徒相聚，境界足够且尚有空位，可随师学法。",Visit=>"故友在异地，重情之人更愿登门。相见叙旧能增进交情。",
        Keep=>"接下约定便依约前往。应约期间仍可修行，遇到急事可先救人。",
        Summon=>"传讯召远方弟子归来受业或叙旧。余寿将尽时，更盼门人能赶回来。",
        Plea=>"带伤时可传讯请亲友救护。境界影响传讯范围，须算上送信和赶路的时间。",
        Share=>"同参遗法后才可分享。约定、同伴出力、信任与旧恩都会影响决心。",
        Hoard=>"仅在双方都能习得时权衡。稀有且合用的功法、同境竞争与余寿会催人藏私。",
        Revenge=>"亲历失信，或愿替先师讨说法。势弱可暂忍修行，见面才可索回旧法。",
        Court=>"同地相识、互有好感，且不属直系或四代内近亲，双方同意才结缘。",
        Raise=>"按世界人口、家庭情况与双方意愿决定。孩子降生后，随监护人生活。",
        Reconcile=>"宽恕旧怨或调解师门遗愿。曾受对方相救，追究旧事时更易动摇。",
        Invite=>"邀人游山、寻遗物、合力夺宝，也能引荐入宗、当面赠礼。发现遗法时可另约一人共参。",
        Explore=>"寻访前人留下的功法，抵达后才有机会习得。",Aid=>"师父、弟子或故友负伤，便想前去相助。",
        _=>"行路负伤后暂停行程，养好伤再动身。"
    };
}
