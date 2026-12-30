using V=WenXian.Sim.VoiceTopic;

namespace WenXian.Sim;

public sealed partial class World {
    // Only quiet reflections compete here. Urgent concerns are resolved
    // before this point. Keep the original four equal intervals at zero.
    int FirstReflection(Actor p,uint variation){
        if(NatureWeight==0)return (int)(variation%4);
        var n=p.Temper;
        double people=BlendNature(50,(n.Score(Work.Visit)+n.Score(Work.Aid))/2);
        double practice=BlendNature(50,(n.Score(Work.Meditate)+n.Score(Work.Retreat))/2);
        double home=BlendNature(50,n.Score(Work.Return));
        double wish=BlendNature(50,n.Score(p.Goal switch{
            0=>Work.Retreat,1=>Work.Wander,2=>Work.Visit,3=>Work.Teach,
            (int)Aspiration.FoundCourt=>Work.Summon,(int)Aspiration.GuardCourt=>Work.Keep,
            (int)Aspiration.Study=>Work.Learn,(int)Aspiration.Craft=>Work.Explore,
            (int)Aspiration.Trade=>Work.Talk,(int)Aspiration.Duel=>Work.Revenge,_=>Work.Return
        }));
        double position=(variation%4+((variation>>2)&65535)/65536d)/4;
        double value=position*(people+practice+home+wish);
        if(value<people)return 0;
        if(value<people+practice)return 1;
        return value<people+practice+home?2:3;
    }

    // Strength affects how often a motive comes to mind, never the underlying
    // outcome. An unrelated second or third nature cannot dilute it. Use only
    // the actual agreement attached to this division, never an older promise.
    string? NaturalEnding(Actor p,V topic){
        if(NatureWeight==0||p.Child)return null;
        Work k=topic switch{
            V.ToAid or V.Helping=>Work.Aid,
            V.Share=>Work.Share,V.Hoard=>Work.Hoard,
            V.Grudge or V.Resent=>Work.Revenge,
            V.Friend or V.Ally or V.Visit=>Work.Visit,
            V.Asked=>Work.Plea,V.Taught or V.TeachWish=>Work.Teach,
            V.Retreat or V.RankWish=>Work.Retreat,V.Marriage or V.Companion=>Work.Court,
            V.WanderWish or V.Cross=>Work.Wander,V.Method or V.Lesson=>Work.Learn,
            _=>Work.Rest
        };
        var f=k is Work.Share or Work.Hoard&&p.Mind.Recent.Count>0?p.Mind.Recent[0]:null;
        if(f!=null&&(!f.Contextual||f.Tick!=Tick||f.Choice!=k))f=null;
        double Points(NatureProfile profile)=>f?.NaturePoints(k,profile)??profile.Score(k);
        var n=p.Temper;
        double lean=BlendNature(50,Points(n))-50;
        uint draw=IdentityRoll(Seed,p.Id,unchecked((int)Tick*397+16384+(int)topic));
        // At the default split, a neutral topic leaves room for other
        // concerns. A near-unanimous conviction can always find expression.
        if(draw%100>=NatureWeight+3.5*Math.Abs(lean))return null;
        if(f?.DivisionTerms==Terms.Together){
            if(n.Honesty>=80)return topic==V.Share?"既然应过同享，我便得守这句话。":"说过要同享，今日我却食言了。";
            if(n.Honesty<=20)return topic==V.Share?"这回照约分了，下次还得看值不值。":"当日应下一句话，就得舍出古法么？";
        }
        var ids=p.NatureKeys;
        if(ids.Length>1&&MixedWish(n.Name,topic) is {} mixed)return mixed;
        // Rotate ties only. For example a private healer with a kind heart
        // speaks about suffering before discretion, but may be guarded socially.
        int start=(int)(draw/100%(uint)ids.Length),aligned=0;
        string? best=null;
        double relevance=-1;
        for(int i=0;i<ids.Length;i++){
            var item=Natures[ids[(start+i)%ids.Length]];
            double support=(Points(item)-50)*Math.Sign(lean);
            if(support>=5)aligned++;
            if(support>=0&&support>relevance&&PersonalEnding(item.Name,topic) is {} line){
                best=line;relevance=support;
            }
        }
        if(aligned>=2&&Math.Abs(lean)>=12&&FirmWish(topic,lean>0) is {} firm)return firm;
        if(best!=null)return best;
        return topic switch{
            V.Saved or V.Owe when n.Loyalty>=80=>"日后纵隔千山，有事唤我便是。",
            V.Saved or V.Owe when n.Giving<=20=>"还这份情，总得挑个不吃亏的法子。",
            V.Asked when n.Independence>=80=>"若能自己撑过去，我何苦开这个口。",
            V.Asked when n.Independence<=20=>"光是想到有人能来，心就安定了些。",
            V.Marriage or V.Companion when n.Family>=80=>"往后每次出门，都得说好哪天回来。",
            V.Retreat or V.RankWish when n.Drive>=80=>"我可不甘心一直仰头看人。",
            V.Method or V.Lesson when n.Curiosity>=80=>"若从末一句往回推，会看见什么？",
            V.NeedPill or V.PillReady when n.Prudence>=80=>"丹钱之外，还得留几枚灵石防身。",
            V.Taught or V.TeachWish when n.Giving>=80=>"我多讲一句，后人兴许就少走些弯路。",
            V.WanderWish or V.Cross when n.Courage>=80=>"越是少有人去的地方，我越想走一遭。",
            V.Member or V.Leader when n.Giving>=80=>"门里若有短缺，先省下我这一份。",
            V.Leader or V.Found when n.Authority>=80=>"旁人尽管提，拿主意的得是我。",
            V.Member when n.Authority<=20=>"若能安心学些本事，位子就让别人坐吧。",
            V.Home or V.Cave when n.Social>=80=>"门前得多放两张凳子，好坐下叙话。",
            _=>null
        };
    }

    // These lines express a motive, including reservations about the action
    // actually taken. They do not claim a fee, a further deed or a promise.
    static string? FirmWish(V topic,bool willing)=>topic switch{
        V.ToAid or V.Helping=>willing?"只要能少受些苦，耽搁多久我都愿意。":"这份人情，日后我总要讨回来。",
        V.Share=>willing?"既然一同来的，便该一同得法。":"分出去了，总得想法子挣回些好处。",
        V.Hoard=>willing?"好不容易落到我手里，岂肯分人！":"独自得了法，往后我怎好面对同行人？",
        V.Grudge or V.Resent=>willing?"这口气咽不下，我定要讨个说法。":"旧怨到我这里便好，别再伤人了。",
        V.Friend or V.Ally or V.Visit=>willing?"纵隔几重山，我也要常来走动。":"聚散随缘，何必把心思全放在这里。",
        _=>null
    };

    // The profile stores names in catalogue order, independent of click order.
    static string? MixedWish(string names,V topic)=>topic switch{
        V.Entry or V.Grown=>names switch{
            "邪恶、重情"=>"旁人吃亏我管不着，自己人可不能吃亏。",
            "深沉、忠义"=>"场面话就省了，有事我自会到。",
            "自私、善良"=>"我得先站稳脚，才有余力拉别人一把。",
            "公正、霸道"=>"规矩由我来定，谁犯了都一样罚。",
            "善良、深沉、好胜"=>"我要走在前头，暗里也好替人探探路。",
            "虚伪、势利"=>"逢人先道声久仰，再看值不值得深交。",
            "贪婪、邪恶、霸道"=>"好东西我都要，谁拦路就让谁吃苦头。",
            _=>null
        },
        V.ToAid or V.Helping=>names switch{
            "邪恶、重情"=>"我这点心软，只留给放不下的人。",
            "深沉、忠义"=>"嘴上不说，也不能眼看着人受苦。",
            "自私、善良"=>"我见不得人疼，也得给自己留几分力。",
            "公正、霸道"=>"伤重的人先救，这条规矩谁也别改。",
            "善良、深沉、好胜"=>"我想把伤治得比谁都好，悄悄走便是。",
            "虚伪、势利"=>"好话多说几句，日后兴许用得上这层交情。",
            "贪婪、邪恶、霸道"=>"这份人情值多少，得由我说了算。",
            _=>null
        },
        V.Share when names=="自私、善良"=>"两个人都不白走这一趟，我也不吃亏。",
        V.Grudge or V.Resent when names=="深沉、忠义"=>"我先按下这口气，别再牵连无辜。",
        V.Friend or V.Visit when names=="邪恶、重情"=>"旁人我能算计，唯独这段情我舍不得。",
        V.Member or V.Leader when names=="公正、霸道"=>"门规面前，便是我身边的人也不许通融。",
        _=>null
    };

    static string? PersonalEnding(string name,V topic)=>topic switch{
            V.Entry or V.Grown=>FirstWish(name),
            V.ToAid or V.Helping=>HelpingWish(name),
            V.Share=>name switch{
                "自私"=>"往后若有所得，我也好问上一问。",
                "无私"=>"要是还有哪里不懂，我再讲一遍。",
                "贪婪"=>"若能换回两卷新法，这一趟才值。",
                "知足"=>"我自己也学会了，足矣。",
                "吝啬"=>"今后总不至于连心得也得分吧。",
                "善良"=>"总算没让人空手回去。",
                "邪恶"=>"让人欠下情分，往后才好开口。",
                "真诚"=>"我悟到哪一步，便说到哪一步。",
                "深沉"=>"至于我打算怎么用，先不提。",
                "虚伪"=>"好名声传出去，往后谁还防着我？",
                "慷慨"=>"多教会一个人，这卷法也少不了一个字。",
                "守信"=>"往后要是再约同行，得把话说清楚。",
                "好胜"=>"同练一卷，才好分个高下。",
                "公正"=>"既然一起出的力，谁也不该少得。",
                _=>null
            },
            V.Hoard=>name switch{
                "自私"=>"旁人学了，我还占什么先机？",
                "无私"=>"回头得想法子补偿同行的人。",
                "善良"=>"想起同行的人，心里总有些过意不去。",
                "邪恶"=>"若是眼红，就让人眼红去吧。",
                "慷慨"=>"若还能一同参悟，该多好。",
                "公正"=>"独留给我，果真公平么？",
                "真诚"=>"我敢不敢当面说出这点私心？",
                "深沉"=>"先想想旁人若问，该怎么答。",
                "虚伪"=>"该摆出一副怎样的神情，才显得无辜？",
                "坦荡"=>"旁人若问，我敢认这点私心。",
                "贪婪"=>"若再有一卷，能一并收下就好了。",
                "守信"=>"换作是我，能接受这样的分法么？",
                "吝啬"=>"多教一句，我都觉得亏。",
                _=>null
            },
            V.Grudge or V.Resent=>name switch{
                "自私"=>"讨得回多少，值得我费这番心思么？",
                "无私"=>"我受些委屈倒好，别再牵连旁人。",
                "善良"=>"若能把话说开，何必再添新伤。",
                "邪恶"=>"只赔个罪，哪能叫我痛快。",
                "真诚"=>"我想当面把这口气说出来。",
                "深沉"=>"脸上且别露出来，等看清了再说。",
                "公正"=>"若我也有错，那一份我认。",
                "仁慈"=>"讨个明白就好，犯不着伤人。",
                "残暴"=>"不让人尝尽苦头，怎解我心中恨。",
                "刚烈"=>"我受不得这口气，宁可当面说清。",
                "忍让"=>"先忍一忍，免得越闹越大。",
                "好斗"=>"有胆就来打一场，谁怕谁！",
                "平和"=>"能好好谈谈就好了。",
                "狭隘"=>"只要我还记得，这事就没完。",
                "宽厚"=>"那时若有难处，我愿听一听。",
                _=>null
            },
            V.Friend or V.Visit or V.Ally=>name switch{
                "真诚"=>"再难开口的话，也愿照实说。",
                "深沉"=>"相知一场，也有些话该留在心里。",
                "守信"=>"应下的事，哪怕再小也得记住。",
                "重情"=>"真想摆一桌好菜，聊到天亮。",
                "势利"=>"这份交情往后能帮到我多少？",
                "谦和"=>"我也该多听听人家的见解。",
                "好斗"=>"光说有什么意思，过两招才痛快。",
                _=>null
            },
            _=>null
        };

    static string? FirstWish(string name)=>name switch{
        "自私"=>"真有机缘，先紧着自己。",
        "无私"=>"若能拉旁人一把，晚走几步也值。",
        "贪婪"=>"眼前若有两桩机缘，我都舍不得放。",
        "知足"=>"有块安身修行的地方，就很好了。",
        "慷慨"=>"若遇着缺盘缠的，分几枚灵石也好。",
        "吝啬"=>"每花一枚灵石，都得想想值不值。",
        "善良"=>"谁要是落了难，愿我能帮得上忙。",
        "邪恶"=>"旁人的难处，说不定正是我的机会。",
        "仁慈"=>"日后若与人交手，我愿留人一条生路。",
        "残暴"=>"谁若挡我的路，我得让人记住疼。",
        "公正"=>"若有是非，总得把两边的话听全。",
        "偏私"=>"总要先顾着自己人。",
        "真诚"=>"往后见人，说心里话就好。",
        "深沉"=>"心里的打算，先不说给人听。",
        "虚伪"=>"先让人当我是个好人，往后就方便了。",
        "坦荡"=>"我想做的事，不怕让人知道。",
        "圆滑"=>"见了人，先想想人家爱听什么。",
        "质朴"=>"吃饱穿暖，踏实练功就是了。",
        "重情"=>"走得再远，也不能忘了惦记我的人。",
        "薄情"=>"不欠人情，走时才干脆。",
        "忠义"=>"遇上能交心的人，我愿两肋插刀。",
        "势利"=>"若能结识几位前辈，路就好走多了。",
        "守信"=>"开口许下的事，往后可得办到。",
        "寡信"=>"今日说定的事，过几日再看吧。",
        "宽厚"=>"往后与人相处，总给人留点余地。",
        "狭隘"=>"谁敢轻看我一眼，我可忘不了。",
        "刚烈"=>"受了窝囊气，我可不会低头。",
        "忍让"=>"让人半步，兴许就能少些纷争。",
        "好斗"=>"不知谁肯同我切磋几招？",
        "平和"=>"得失都不急，先静一静心。",
        "霸道"=>"往后进退，得由我说了算。",
        "谦和"=>"往后见了高人，得虚心求教。",
        "桀骜"=>"寻常的规矩，休想拴住我。",
        "顺从"=>"先听听前辈怎么安排吧。",
        "独立"=>"路要自己选，苦头我自己吃。",
        "依附"=>"若有个能依靠的人就好了。",
        "进取"=>"今天学会一招，明天得再进一层。",
        "安逸"=>"有衣有食，睡个好觉，便是好日子。",
        "好胜"=>"不知多久能赶上走在前面的人。",
        "淡泊"=>"修成什么样，都不必让天下人知道。",
        "执着"=>"认准的路，谁劝我也不改。",
        "洒脱"=>"走到哪里，便赏哪里的月亮。",
        _=>null
    };
    static string? HelpingWish(string name)=>name switch{
        "自私"=>"盼着这份人情，日后用得上。",
        "无私"=>"耽搁我几日功课又何妨。",
        "贪婪"=>"救命的情分，可比灵石值钱。",
        "知足"=>"能让人少受一点苦，便够了。",
        "慷慨"=>"真要用药，我舍得。",
        "吝啬"=>"要是不用耗费灵药就好了。",
        "善良"=>"伤口疼的时候，最怕身边没人。",
        "邪恶"=>"人在这时候，才肯乖乖听话。",
        "仁慈"=>"便是仇家伤成这样，我也不忍心。",
        "残暴"=>"要我下手轻些，倒得费点心。",
        "公正"=>"伤得一样重，换了谁我也会救。",
        "偏私"=>"若是个不相干的人，我会这么急么？",
        "真诚"=>"能帮到哪一步，我得照实说。",
        "深沉"=>"救人的缘故，留在心里便好。",
        "虚伪"=>"脸上得再急些，才显得我上心。",
        "坦荡"=>"我愿意救，旁人爱怎么猜就怎么猜。",
        "圆滑"=>"话说轻些，别叫人觉得欠了情。",
        "质朴"=>"人能好起来，比什么都强。",
        "重情"=>"一想到那伤，我心里也跟着疼。",
        "薄情"=>"伤势稳住，我就走。",
        "忠义"=>"危难当头，哪能掉头就走。",
        "势利"=>"这人将来若有出息，可得记住今天。",
        "守信"=>"没把握的事，再急也不能应下。",
        "寡信"=>"这一回搭把手，下回可说不定。",
        "宽厚"=>"往日有过什么不快，眼下都放一放。",
        "狭隘"=>"我这番辛苦，别被当成理所应当。",
        "刚烈"=>"救便救到底，谁拦也没用。",
        "忍让"=>"伤重的人若有几句气话，我听着便是。",
        "好斗"=>"若伤是被人打的，我倒想会会那人。",
        "平和"=>"先把呼吸放缓，手才稳得住。",
        "霸道"=>"这时候只管听我的，不许逞强。",
        "谦和"=>"我手艺浅，得格外留神。",
        "桀骜"=>"我肯出手，谁的脸色都不用看。",
        "顺从"=>"伤在哪里，听人说完再动手。",
        "独立"=>"我一个人能办到的，便不劳旁人。",
        "依附"=>"若是我也受了伤，谁能照应我呢？",
        "进取"=>"救人的本事，往后还得多学些。",
        "安逸"=>"伤好后，得劝人多歇几日。",
        "好胜"=>"这点伤若治不好，往后怎么见人？",
        "淡泊"=>"谢不谢我，都无妨。",
        "执着"=>"一遍不成，就试第二遍。",
        "洒脱"=>"今日有缘搭把手，日后不必挂怀。",
        _=>null
    };
}
