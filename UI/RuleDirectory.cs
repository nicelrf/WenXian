using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    sealed record RuleSection(string Title,string Icon){
        public readonly List<RuleTopic> Topics=[];
    }
    sealed record RuleTopic(RuleSection Section,string Title,string Summary,List<Rule> Items);
    readonly List<RuleSection> ruleSections=[];
    readonly Dictionary<string,RuleTopic> ruleTopics=new(),topicByRule=new();
    readonly Dictionary<string,string> breakthroughLabels=new();
    RuleSection currentSection=null!;
    bool presetTools;
    int reviewOriginPage,searchOriginPage;
    bool SearchingRules=>filter.Trim().Length>0;
    void ClearDirectory(){
        ruleSections.Clear();ruleTopics.Clear();topicByRule.Clear();breakthroughLabels.Clear();
        currentSection=null!;presetTools=false;group="";
    }

    // Presentation only. Rule.Group and the IDs used by worlds and presets are unchanged.
    void BuildRuleDirectory(){
        ClearDirectory();
        RuleSection section=null!;
        void Section(string title,string icon){
            section=new(title,icon);ruleSections.Add(section);
        }
        void Add(string name,string summary,IEnumerable<Rule> entries){
            var items=entries.ToList();
            if(items.Count==0)return;
            var topic=new RuleTopic(section,name,summary,items);
            section.Topics.Add(topic);ruleTopics.Add(name,topic);
            foreach(var r in items)topicByRule.Add(r.Id,topic);
        }
        void Topic(string name,string summary,string keys)=>Add(name,summary,
            keys.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(ruleIndex.ContainsKey).Select(id=>ruleIndex[id]));
        void Whole(string name,string summary)=>Add(name,summary,rows.Where(r=>r.Group==name));
        void Thoughts(string name,string summary,string kinds)=>Add(name,summary,
            kinds.Split(' ').SelectMany(k=>new[]{"mindP"+k,"mindC"+k}).Where(ruleIndex.ContainsKey).Select(id=>ruleIndex[id]));

        Section("修炼与境界","灵根");
        Whole("修炼","灵气吸收、打坐、随身灵石目标与冲关失败");
        Topic("灵根与闭关","灵根分布、多灵根冲关耗时","root1 root2 root3 root4 root5 factor1 factor2");
        Topic("筑基丹与炼化","各灵根所需丹数、炼化时间","pills1 pills2 pills3 pills4 pills5 refineYears");
        Topic("基础属性","初始气血、攻防、体力与灵力","health0 damage0 defense0 stamina0 spirit1");
        Topic("境界成长","每层、每期的属性与灵力增长","step0 step1 stepMana1 step2 stepMana2 step3 stepMana3");
        Topic("突破增益","从筑基到化神的属性与灵力增幅","advance1 advance2 advanceMana2 advance3 advanceMana3 advance4");
        for(int i=0;i<5;i++){
            var name=Ranks[i];
            Topic(name,i==4?"寿限与行路速度":"冲击"+Ranks[i+1],
                i==4?"move4 life4":$"move{i} life{i} cost{i} chance{i} retreat{i} conversion{i}");
            if(i==4)continue;
            string route=name+" → "+Ranks[i+1]+" · ";
            breakthroughLabels["cost"+i]=route+"修为门槛";
            breakthroughLabels["chance"+i]=route+"突破成功率";
            breakthroughLabels["retreat"+i]=route+(i is 1 or 2?"基础闭关时长":"闭关时长");
            breakthroughLabels["advance"+(i+1)]=route+(i==3?"全属性增幅":"属性增幅");
            if(i is 1 or 2)breakthroughLabels["advanceMana"+(i+1)]=route+"灵力增幅";
        }

        Section("功法与招式","卷宗");
        Topic("传承","自悟机会、品阶、研习年限、初悟增益","insight blackArt earthArt studyYellow studyBlack studyEarth weak costMin");
        Topic("兼修与冲突","辅修取效、同类叠加、心魔压力","sub second third strain calm");
        Topic("师徒授业","传法、寻徒、拜师与遗迹参悟","lesson legacy accept take");
        Topic("灵狼与法杖","成长、召唤、增幅与治疗","wolfYears wolfMonths wolfCost staffBoost staffHeal staffCost");
        Whole(MoveGroup,"同名招式的威力、耗灵与冷却");
        Whole(LawGroup,"按卷调整增益、冲突和单招");

        Section("斗法与伤势","战争");
        Topic("交手与节奏","切磋、争财、休整与出招节奏","sparRate plunder raidRate duelWait rounds roundTicks");
        Topic("命中与伤害","闪身、境界压制、伤害倍率","evadeWill stagePressure rankPressure bodyBoost strikeSpread duelForce");
        Topic("追击与撤离","败退、空中追丢与战中起飞","fleePace chaseRange airChaseGap combatFlightGap");
        Topic("求饶与追杀","接受求饶、赎金与下杀手几率","concede ransom raidKill feudKill fateTrust");
        Topic("重伤与调养","伤残几率、部位影响与疗伤","severeAt disabilityRate disabilityLoss fateScarLoss fateTherapy heal");
        Topic("斗法大会","前三名个人和宗门奖励","meetGold meetSilver meetBronze meetCourtGold meetCourtSilver meetCourtBronze");

        Section("人格与识海","识海");
        Topic("人格与心性","心性占比与内外向","natureWeight out in visit");
        Topic("心性变迁","感受、稳固、经历与转变门槛","heartFeeling heartResolve heartThreshold heartYears heartMajorYears heartPoverty heartWindfall");
        Topic("情绪与记忆","丧师、突破、归乡与牵挂","sad happy travel home ease remember memory");
        Topic("识海","坚持原意、受阻重试与偏好","mindResolve mindDelay mindTrace mindRank mindHeart mindCare");
        Thoughts("修行心念","打坐、论道、闭关与师承","Meditate Talk Retreat Seek Teach Learn");
        Thoughts("出行心念","出游、云游、返乡与漫步","Away Wander Return Stroll Explore");
        Thoughts("交往心念","访友、邀伴、应约与救护","Visit Summon Plea Invite Keep Aid");
        Thoughts("情义心念","分享、独吞、报复、结缘与育子","Share Hoard Revenge Reconcile Court Raise");
        Topic("心魔","心魔冲突、滋长与静心消解","lawAxis strainFloor strainPair retreatStrain settleStress demonMonths purifyMonths mindPCalm mindCCalm");
        Topic("入魔与清醒","复发、脱离魔道与伤人几率","scarRate lucidStress releaseStress releaseMonths malicePower harmChance mindPMalice mindCMalice");

        Section("交往与家族","亲族");
        Topic("结交与相聚","挚友门槛、传讯与再会","friendLike socialWalk meetAgain dateGrace messageNear messageWait");
        Topic("结伴同行","人数上限、相约、参悟与感恩","outingSize messageGrace jointInsight gratitude");
        Topic("婚育与家族","结缘、好感、信任与归家","court fond trustPair consent familyReturn");
        Topic("子女降生","双方意愿、等待与育子间隔","raise consentChild firstChild birthGap");
        Topic("人口与生育","拥挤时延后、人口稀少时增幅","densityStep densityYears densityMax sparse sparseBoost crowded");
        Topic("幼年与监护","启蒙、玩伴与接养","tutorAge tutorRate playAge playChance adopt");
        Topic("亲情与悲欢","结缘、得子与丧亲心情","pairJoy birthJoy lossMate lossParent lossChild");

        Section("宗门与战争","宗门");
        Topic("入世与宗门","开宗、弟子、山门与拓土","disciples sectChance sectSupport sectSpacing sectReach sectStock");
        Topic("营建与洞府","建筑工期、材料费、工钱与重建","buildMonths caveBuildMonths hallCost expandCost buildWage declineYears");
        Topic("宗门财权","公库、俸禄、亲传与申请","courtFloor elderPay directPay courtWage courtShare courtAid directSize directMin directMax elderBoost requestWait");
        Add("理财性格","十六种人格的备货、准允与掠库",generalRows.Where(r=>r.Group=="宗门财权"&&!topicByRule.ContainsKey(r.Id)));
        Topic("议事与继任","威望、归属、议事与分宗","heirPrestige heirMight heirBacking joinLoyalty foundLoyalty dissentLoss schemeMonths restless splitYears");
        Topic("宗门与外交","送礼、旧怨、争端与开战","sectGiftChance sectGiftValue sectGiftTrust sectGiftYears grudgeWar grudgeYears warWill");
        Topic("联盟与附庸","援盟、求庇、岁贡与协攻","leagueCall courtsSeek courtsTribute courtsTerm courtsWings courtsColumn");
        Topic("宗门战争","出征、增援、撤退与休兵","warParty warRelief warRetreat warMuster warDuration warHold warContact warTruce warKill courtsDamage courtsRepair");
        Topic("宗门大阵","悟阵、布阵、护佑与破阵","arrayChance arrayCap arrayBuild arrayLife arrayGuard arraySiege");
        Topic("阵法品阶","一至十阶阵法书占比","arrayOdds1 arrayOdds2 arrayOdds3 arrayOdds4 arrayOdds5 arrayOdds6 arrayOdds7 arrayOdds8 arrayOdds9 arrayOdds10");

        Section("百工与交易","宝阁");
        Topic("穿戴装备","奇遇、强化、耐久与维修","findWear mythWear wearPrice wearUpgrade wearRisk wearLoss wearMend wearSalvage wearRepairAt wearTry wearRecycle");
        Topic("器符与百工","择业、锻造、抄录与物产采制","artisanRate learnTrade forgeInsightYears craftMonths craftTurns forgeWear studyTurns craftBase copyTurns imbue produceGrowth produceDuration produceEffort");
        Whole("灵植与炼丹","灵植再生、成丹率与回春丹");
        Topic("法器与回灵","法器耗灵、灵石补充与装备回灵","gearRegen gearCost stoneCharge wearRegen");
        Topic("材料与行情","材料单价、符箓与图谱溢价","orePrice hidePrice sheetsPrice inkPrice brushPrice staplePremium diagramPremium fairValue fairVisit");
        Topic("华服与偏好","宗门身份与境界偏好","robeShare robeChief robeElder robe2 robe3 robe4");
        Topic("采买与流通","逛店机会、炼丹成本与卷册基价","shopChance pillCost scrollPrice");

        Section("行路与飞行","飞行");
        Topic("行路与奔跑","行路、闲逛、奔跑速度、通路禁停与等待","pace strollSpeed runSpeed passageRadius idleYears");
        Topic("体力消耗","赶路、奔跑、落水与恢复","hikeCost sprintCost swimCost restStamina");
        Topic("出游与漫步","云游意愿、停留与遇险","short long settle risk stay stroll radius");
        Topic("山川与跨界","跨界意愿、界距与飞越速度","crossChance gap flightSpeed waterMana gateTime");
        Topic("御剑与遁术","飞行限速、法器航程与遁术距离","airPace swordRange boatRange escape2 escape3");
        Topic("飞行恢复","五大境界的飞行余程恢复","flightRecovery0 flightRecovery1 flightRecovery2 flightRecovery3 flightRecovery4");

        Section("天地与山野","山河");
        Topic("世间","成年年龄、人口上限与迁入","adult population visitorLine visitors heavenLife");
        Topic("入世灵石","投放、迁入或成年时的一次性盘缠","purse");
        Topic("山野与矿脉","矿脉密度、自主采矿意愿与收益","mineDensity mineWill yield0 yield1 yield2 yield3");
        Topic("山林与奇遇","资源增长、寻得飞剑与飞舟","growth findSword findBoat");
        Whole("山野妖兽","刷新、数量、掉落与百年首领");
        Whole("十万大山","兽巢繁育、入山意愿与伤害");

        // Keep newly introduced rules reachable until they get their own subject heading.
        foreach(var r in rows.Where(r=>!topicByRule.ContainsKey(r.Id))){
            if(!ruleTopics.TryGetValue(r.Group,out var topic))Add(r.Group,r.Hint,[r]);
            else{topic.Items.Add(r);topicByRule.Add(r.Id,topic);}
        }
        currentSection=ruleSections[0];
    }
    void BrowseSection(RuleSection section){
        currentSection=section;group="";index=0;filter="";
        pinnedLaw=null;pinnedSkill=null;review=presetTools=false;
        hits.Clear();ResetFields();
    }
    void SetGroup(string title){
        BrowseSection(ruleTopics[title].Section);group=title;
    }
    void OpenPresetTools(){
        BrowseSection(currentSection);presetTools=true;
    }
    void SearchRules(string value){
        bool before=SearchingRules;
        filter=value;
        if(!before&&SearchingRules)searchOriginPage=index;
        index=SearchingRules?0:searchOriginPage;
    }
    void ClearRuleSearch(){SearchRules("");ResetFields();}
    void ResumeRules(){review=false;index=reviewOriginPage;ResetFields();}
    bool BackInRules(){
        if(review)ResumeRules();
        else if(SearchingRules)ClearRuleSearch();
        else if(pinnedLaw!=null){
            int page=ruleBooks.IndexOf(pinnedLaw)/SettingsPerPage;
            SetGroup(LawGroup);index=page;
        }
        else if(group!=""||presetTools)BrowseSection(currentSection);
        else return false;
        hits.Clear();return true;
    }
}
