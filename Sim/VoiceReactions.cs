using static WenXian.Sim.Lore;
using V=WenXian.Sim.VoiceTopic;

namespace WenXian.Sim;

public sealed partial class World {
    // Each row has eight possible responses: planning, curiosity, courage,
    // attachment, caution, endurance, acceptance, distrust. Only a matching
    // prior fact unlocks a row. Ordinary first encounters use the base book.
    static readonly string[] Again="得把上次的漏处补上。 这回换个法子试试。 我可没打算认输。 愿这回能叫人放心。 没十足把握就先等等。 慢慢磨，我耗得起。 得失先放在一边吧。 这一次只信自己试过的路。".Split();
    static readonly string[] Closer="这份交情得往长远处想。 还有多少事是我不知道的？ 终于有些话敢当面说了。 有些人，见一次便舍不得走。 再熟也得顾着分寸。 等了这么久，又何必急在一时。 有缘再聚就很好。 但愿这回没看错人。".Split();
    static readonly string[] Loss="往后得学会一个人打算。 念想能随人一道走么？ 至少活着的人不能倒下。 总觉得一回头，人还在。 我有点怕再与人亲近了。 这份苦，先搁在心底。 相识一场，我不后悔。 别再叫我听那些空话了。".Split();
    static readonly string[] TeachOn="后面的路，得留给徒儿自己走。 不知会悟出什么新意。 我得让这门本事传远些。 师徒一场，最盼的就是这一刻。 越是要紧的关节，越得多问一句。 一遍不会，就再教一遍。 走出自己的路也好。 往后得看人品，不能只看悟性。".Split();
    static readonly string[] Learned="先把前后几处串起来。 还有一处，想换个法子印证。 我也能另辟一条路。 真想和懂我的人谈一晚。 可别把两股气练岔了。 一寸寸往深处磨吧。 所学不同，各有各的妙处。 只凭名头，终究信不得。".Split();
    static readonly string[] GratefulResponse="总得想个周全的报答法子。 怎样还这份情才算合适？ 有用得着我的时候，我一定到。 这份情，我哪能忘呢。 往后不能总叫人替我担险。 一时还不了，就慢慢还。 真心待人，倒不必算得太清。 唯有这份人情，我心里有数。".Split();
    static readonly string[] Help="该备的东西得先备好。 有没有更稳当的救法？ 这时候我得顶上。 再耽搁一刻都叫人揪心。 得先辨清伤势轻重。 慢一点，气息不能乱。 谁欠谁的，先放一边。 救人归救人，别的另算。".Split();
    static readonly string[] SettledDebt="往后可以重新打算了。 若不论恩情，我们会是朋友么？ 这回总算轮到我出力了。 恩能还，人却放不下。 下回可别拖到太迟。 压在心里的石头轻了些。 这一来一往，倒也痛快。 还了恩，旧账仍是旧账。".Split();
    static readonly string[] Resentment="先算清代价，再作打算。 这背后还有什么缘由？ 真想当面讨个说法！ 偏是这个人，才叫我心寒。 得防着还有下回。 再咽一口气，等时机到了再说。 不愿拿余生陪这桩事耗。 这一笔，一分一毫我都记得。".Split();
    static readonly string[] WoundResponse="再走这条路，得先想好退处。 有什么法子能避开这一劫？ 养好伤我还敢再去。 最怕叫在意的人看见。 我不能再拿这条命去赌。 慢慢养，总能熬过去。 能活着回来已经很好。 谁再劝我冒险，我先问问用意。".Split();
    static readonly string[] Trouble="得想清它从何处钻进来。 若能看清这念头的来处呢？ 我偏要夺回这颗心。 最怕一念伤了亲近的人。 哪怕停下行功也不能再陷进去。 再熬一息，先熬这一息。 或许不去争，才能松手。 连自己的念头都得防着。".Split();
    static readonly string[] Recovery="下回得在苗头初现时就收功。 若能参透心魔的来处呢？ 这颗心终归还由我做主。 最想告诉牵挂我的人。 还得防它去而复返。 能有片刻清明也值得。 念头来了，就让它过去。 哪些是本心，还得仔细辨。".Split();
    static readonly string[] FamilyCare="得给一家人留条安稳的退路。 往后会长成什么模样呢？ 再难我也能撑起这个家。 真盼这样的日子过得慢些。 从今往后，动身前多想一想。 再苦也不愿家里人跟着受。 能相伴一日就珍惜一日。 家事还是别让旁人插手。".Split();
    static readonly string[] Journey="先把归路记牢。 路那头还能见到什么？ 趁还走得动，我想再远些。 真想带个惦念的人同行。 最怕把熟路当成了坦途。 一步一步，总能走到。 走到哪儿便看到哪儿。 道听途说的路，我不敢信。".Split();
    static readonly string[] Shelter="安身的事要往百年后想。 换个地方修行会不同么？ 这一次得凭自己站稳。 门前要留一条迎人的路。 退路总得多备一条。 慢慢收拾，总能有个家的样子。 容得下一席就好。 有些事，总得防着外人。".Split();
    static readonly string[] EndFight="往后的因果得想清楚。 到头来，我究竟得了什么？ 我做的事，我自己担。 谁也不能死而复生。 得防着下一场血债。 这一幕，只能慢慢咽下去。 但愿到此为止。 还有谁在暗处等我？".Split();
    static readonly string[] TrialWon="能带出来的，先好好收着。 最后一关还有别的解法么？ 还有更难的关，我也想闯！ 这番见闻真想说给人听。 越是顺利，越不能大意。 总算熬到这一刻。 平安出来就值了。 里面的事不必全告诉旁人。".Split();

    string? RememberedLine(Actor p,V topic,string d,int other,string? ending=null){
        if(topic==V.Entry||p.Child)return null;
        var m=PastOf(p);
        int lens=Lens(p);
        var b=m.With(other);
        bool feeling=Types[p.Type][2]=='F';
        switch(topic){
            case V.Failed:case V.Victory:
                if(GateThought(p,m,topic,d) is {} gate)return gate;
                if(topic==V.Victory&&m.MasterLost)return $"师父，徒儿入了{d}，您却看不到了。"+Loss[lens];
                break;
            case V.Retreat:case V.Near:case V.RankWish:
                if(m.Failures>0)return $"在{d}门前跌了{CN(m.Failures)}回，这次呢？"+Again[lens];
                if(m.Setbacks>0)return $"以前冲关吃过苦头，如今轮到{d}了。"+Again[lens];
                break;
            case V.Retry when m.Failures>1:
                return $"冲关失手{CN(m.Failures)}回，闭上眼还记得最后那一息。"+Again[lens];
            case V.Refine:case V.NeedPill:case V.PillReady:
                if(m.Failures>0)return (topic==V.Refine?$"靠自己没成{CN(m.Failures)}回，如今且看这丹力。":
                    topic==V.NeedPill?$"试了{CN(m.Failures)}回仍没筑基，丹还缺{d}颗。":$"败过{CN(m.Failures)}回，如今丹也备齐了。")+Again[lens];
                break;
            case V.Alone when m.Failures>0:
                return $"独自冲关败过{CN(m.Failures)}回，若有师父指点呢？"+Again[lens];
            case V.Apprentice when b.SavedBy>0:
                return $"当初救我的是{d}，今日我拜了恩人为师。"+GratefulResponse[lens];
            case V.Apprentice when m.Failures>0:
                return $"冲关败过{CN(m.Failures)}回，如今终于能请教{d}师父。"+Learned[lens];
            case V.Lesson when m.Lessons>1:
                return $"师父教我的第{CN(m.Lessons)}门功夫，《{d}》。"+Learned[lens];
            case V.Pupil when m.LostPupils>0:
                return $"收下{d}时，竟想起了早逝的{Who(m.LastLostPupil)}。"+TeachOn[lens];
            case V.Pupil when m.MasterLost:
                return (feeling?$"听{d}唤我师父，忽然很想念先师。":$"若先师还在，会怎么教{d}呢？")+TeachOn[lens];
            case V.Pupil when p.Pupils.Count>1:
                return $"{d}是我收的第{CN(p.Pupils.Count)}个徒弟了。"+TeachOn[lens];
            case V.Taught:
                if(m.LastTaught>=0&&m.LastTaught<Laws.Count&&m.FromMaster?.Contains(m.LastTaught)==true)
                    return $"师父传我的《{Laws[m.LastTaught].Name}》，如今{d}也会了。"+TeachOn[lens];
                if(b.Lessons>1)return $"教会{d}第{CN(b.Lessons)}门功夫了。"+TeachOn[lens];
                if(m.Passed>1)return $"教过旁人，再教{d}，才知不能照搬。"+TeachOn[lens];
                break;
            case V.Loss:case V.Grief:
                if(m.Lessons>0&&m.FirstLesson>=0&&m.FirstLesson<Laws.Count)
                    return (feeling?$"师父不在了，还记得初学《{Laws[m.FirstLesson].Name}》那日。":
                        $"师父教我的《{Laws[m.FirstLesson].Name}》，再有疑处问谁？")+Loss[lens];
                if(m.Grief+m.LostKin>1)return "送别过亲近的人，如今又送走师父。"+Loss[lens];
                break;
            case V.Teacher when m.Lessons>0&&m.LastLesson>=0&&m.LastLesson<Laws.Count:
                return $"再练《{Laws[m.LastLesson].Name}》，才懂师父当时的用心。"+Learned[lens];
            case V.LostPupil when m.LostPupils>1:
                return $"{d}也走了，我已送别{CN(m.LostPupils)}个徒弟。"+Loss[lens];
            case V.LostFriend:case V.LostPupil:case V.KinLoss:
                if(m.Grief+m.LostKin>1)return $"经历过生离死别，偏又轮到{d}。"+Loss[lens];
                break;
            case V.Remember when b.SavedBy>0:
                return $"当初{d}救过我，如今再也见不到了。"+Loss[lens];
            case V.Created when m.Created>1:
                return $"《{d}》是我自创的第{CN(m.Created)}门功法了。"+Learned[lens];
            case V.Created when m.MasterLost&&m.Lessons>0:
                return $"《{d}》是我悟的，真想让先师指点一二。"+Learned[lens];
            case V.Relic when m.Relics>1:
                return $"得过前人的遗法，再读《{d}》又是另一番滋味。"+Learned[lens];
            case V.Legacy:case V.Method:case V.TeachWish:
                if(p.Arts.Count>0&&m.FromMaster?.Contains(p.Arts[0])==true&&Laws[p.Arts[0]].Name==d)
                    return (topic==V.Legacy?$"师父教我的《{d}》，如今只剩我会了。":$"《{d}》当年是师父教我的。")+Learned[lens];
                break;
            case V.Friend:case V.Ally:case V.Visit:case V.Marriage:case V.Companion:
                if(b.SavedBy>0)return (topic==V.Marriage?$"当日蒙{d}相救，今日竟结成道侣。":$"想起{d}救我的那一日，仍觉暖和。")+Closer[lens];
                if(topic==V.Visit&&b.Visits>1){
                    long years=(Tick-b.PreviousVisit)/Year;
                    return (years>=3?$"距上回相访已过{CN((int)years)}年，又见{d}了。":
                        $"算来和{d}已相访{CN(b.Visits)}回了。")+Closer[lens];
                }
                if(topic==V.Marriage&&m.LostMate>0)return $"送别过道侣，如今愿与{d}再结一段缘。"+Closer[lens];
                if(topic==V.Companion&&m.Children>0)return $"有了孩子，才更懂{d}的辛苦。"+FamilyCare[lens];
                if(b.LetDown)return $"还记得{d}失约那回。"+Closer[lens];
                if(b.Forgiven)return $"与{d}有过嫌隙，我也曾决定不再追究。"+Closer[lens];
                break;
            case V.ChildBorn:
                if(m.LostChildren>0)return $"抱着{d}，又想起那个没能留住的孩子。"+FamilyCare[lens];
                if(m.Children>1)return $"{d}，你是我第{CN(m.Children)}个孩子了。"+FamilyCare[lens];
                if(m.LostKin>0)return $"看着{d}，想起已不在的家人。"+FamilyCare[lens];
                break;
            case V.ToAid:case V.Helping:
                if(ending==null&&Owed(p,other)?.Kind==Grace.Rescue&&b.SavedBy>0)
                    return $"当日{d}救我一命，这回我怎能袖手旁观。";
                if(b.SavedBy>0)return $"{d}救过我，如今轮到我救人。"+(ending??Help[lens]);
                if(b.Helped>(topic==V.Helping?1:0))return $"上回救过{d}，这次又遇险了。"+(ending??Help[lens]);
                if(b.Grudges>0)return $"与{d}有过节，眼下却得救人。"+(ending??Help[lens]);
                break;
            case V.Saved:
                if(b.Helped>0)return $"从前我救过{d}，如今竟反了过来。"+GratefulResponse[lens];
                if(b.SavedBy>1)return $"这是{d}第{CN(b.SavedBy)}回救我了。"+GratefulResponse[lens];
                if(b.Grudges>0)return $"结过怨的{d}，竟肯出手救我。"+GratefulResponse[lens];
                break;
            case V.Owe when b.SavedBy>0:
                return $"{d}救过我{CN(b.SavedBy)}回，还有恩情未报。"+GratefulResponse[lens];
            case V.Repay:
                if(b.SavedBy>0&&b.Helped>0)return $"我和{d}都救过对方的命。"+SettledDebt[lens];
                if(b.Repaid>1)return $"和{d}这笔人情账，已还过{CN(b.Repaid)}回了。"+SettledDebt[lens];
                break;
            case V.Grudge:case V.Resent:case V.Sever:
                if(b.SavedBy>0)return $"{d}于我有救命之恩，也与我结了怨。"+(ending??Resentment[lens]);
                if(b.Helped>0)return $"我曾救过{d}，怎会走到这一步？"+(ending??Resentment[lens]);
                if(b.Forgiven&&b.Grudges>1)return $"我曾放过一回，如今又和{d}结怨。"+(ending??Resentment[lens]);
                if(b.Grudges>1)return $"{d}，这是第{CN(b.Grudges)}笔旧账了。"+(ending??Resentment[lens]);
                if(b.Ally)return $"当年与{d}结为挚友，竟也有今天。"+(ending??Resentment[lens]);
                break;
            case V.Share:case V.Hoard:
                if(b.Grudges>0||b.LetDown)return (topic==V.Share?"有过芥蒂，今日还是分了这卷法。":"有过芥蒂，这回我把古法留给了自己。")+(ending??Resentment[lens]);
                break;
            case V.Wound:
                if(b.Wounds>1)return $"又伤在{d}手里，已是第{CN(b.Wounds)}次了。"+WoundResponse[lens];
                if(b.SavedBy>0)return $"当年{d}救我，如今却伤了我。"+WoundResponse[lens];
                if(m.Injuries>1)return $"添了新伤，这回是与{d}交手。"+WoundResponse[lens];
                break;
            case V.Scar when m.Injuries>1:
                return "以前伤过，这次却连经脉也坏了。"+WoundResponse[lens];
            case V.OldWound when m.Injuries>1:
                return $"这辈子已经伤过{CN(m.Injuries)}回了。"+WoundResponse[lens];
            case V.Asked when m.Rescued>0:
                return $"以前负伤有人相救，今日不知{d}会不会来。"+WoundResponse[lens];
            case V.Strain when m.Clean>0:
                return "脱过一回魔道，这两股念头我认得。"+Trouble[lens];
            case V.Devil:case V.Haunted:
                if(m.Demons>1)return $"第{CN(m.Demons)}回陷进魔念，竟又是这滋味。"+Trouble[lens];
                if(m.Failures>0)return $"冲关败了{(m.Failures==2?"两":CN(m.Failures))}回，连打坐都压不住杂念。"+Trouble[lens];
                break;
            case V.Clean:case V.Lucid:
                if(m.Demons>1)return (topic==V.Clean?$"入魔{CN(m.Demons)}回，今日又走出来了。":"我又醒了，这一回还得守住。")+Recovery[lens];
                break;
            case V.Killed:
                if(m.LastKill==FactTag.Avenged)return $"师父，{d}死在我手里了。"+EndFight[lens];
                if(b.SavedBy>0)return $"救过我的{d}，竟死在我手里。"+EndFight[lens];
                if(m.Kills>1)return $"{d}是第{CN(m.Kills)}个死在我手里的人。"+EndFight[lens];
                break;
            case V.Sword:case V.Boat:
                if(m.RoadInjuries>0)return (topic==V.Sword?"行路吃过苦头，好在如今能御剑了。":"行路受过伤，如今总算有舟可乘。")+Journey[lens];
                break;
            case V.Cross when m.Crossings>0:
                return $"已经跨过{CN(m.Crossings)}回界了，这一趟又会遇上谁？"+Journey[lens];
            case V.WanderWish:case V.Homeland:
                if(m.Crossings>0)return $"走过{CN(m.Crossings)}回界路，还是会想起故乡。"+Journey[lens];
                if(m.RoadInjuries>0)return "行路受过伤，有些山水还是想去看。"+Journey[lens];
                break;
            case V.Unsettled when m.Flooded:return "自从洞府遭了水患，如今又得找地方落脚。"+Shelter[lens];
            case V.Cave:case V.Home:
                if(m.Flooded)return "从前洞府遭过水患，这一处得多费点心。"+Shelter[lens];
                if(m.Caves>1)return "换过洞府，才知什么地方住着安心。"+Shelter[lens];
                if(m.Crossings>0)return "跨过界，走过远路，如今也有了自己的洞府。"+Shelter[lens];
                break;
            case V.Found:case V.Leader:
                if(m.LostPupils>0)return $"想起没能留住的徒儿，{d}的后辈得好生照看。"+TeachOn[lens];
                if(m.Passed>0)return $"从前只想把功夫教好，如今要顾着整个{d}。"+TeachOn[lens];
                break;
        }
        return null;
    }
    string? TrialThought(Actor p,string name,TrialResult result){
        var m=PastOf(p);
        int lens=Lens(p);
        return result switch{
            TrialResult.Inside when m.TrialMisses>0=>$"前面{CN(m.TrialMisses)}次没闯到底，如今又到秘境门前。"+Again[lens],
            TrialResult.Inside when m.TrialWins>0=>"以前闯过三关，这一次却未必一样。"+Again[lens],
            TrialResult.Hurt when m.TrialMisses>1=>$"又在秘境折了脚步，这回还带了伤。"+WoundResponse[lens],
            TrialResult.Hurt=>$"没能闯过{name}，还添了一身伤。"+WoundResponse[lens],
            TrialResult.Withdrew when m.TrialMisses>1=>$"秘境已是第{CN(m.TrialMisses)}回没闯到底了。"+Again[lens],
            TrialResult.Finished when m.TrialRecovered>0=>$"前面{(m.TrialRecovered==2?"两":CN(m.TrialRecovered))}次没能走完，今日三关尽过！"+TrialWon[lens],
            TrialResult.Finished when m.TrialWins>1=>$"第{CN(m.TrialWins)}次闯过三关了。"+TrialWon[lens],
            _=>null
        };
    }
}
