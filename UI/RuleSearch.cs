using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    List<Rule>? ruleResults;
    (string Group,string Query,int Book,Skill? Skill) ruleQuery;
    // Search the object and the property independently, so “元婴飞多远” and
    // “飞多远 元婴” lead to the same key rather than copies of the setting.
    static string[] SearchTerms(string raw){
        string query=raw.Trim().Replace("能飞多远","飞多远").Replace("可以飞多远","飞多远")
            .Replace("飞行距离","飞多远").Replace("遁术距离","遁术 飞多远")
            .Replace("耗蓝","耗灵").Replace("蓝耗","耗灵").Replace("消耗灵力","耗灵").Replace("灵力消耗","耗灵")
            .Replace("法力消耗","耗灵").Replace("耗魔","耗灵").Replace("伤害系数","威力").Replace("攻击距离","射程")
            .Replace("冷却时间","冷却").Replace("打多远","射程").Replace("寿命","寿限")
            .Replace("回血","治疗").Replace("血量","气血").Replace("移动速度","行路速度")
            .Replace("走多快","行路速度").Replace("跑多快","奔跑速度").Replace("飞多快","飞行限速")
            .Replace("CD","冷却",StringComparison.OrdinalIgnoreCase);
        foreach(var token in new[]{"飞多远","耗灵","威力","伤害","射程","冷却","寿限","几率","概率","上限","速度","遁术","突破","元婴","筑基","结丹","炼气","化神"})
            query=query.Replace(token," "+token+" ");
        return query.Split([' ', '　','·','，',',','《','》','/'],StringSplitOptions.RemoveEmptyEntries);
    }
    string RuleAlias(Rule r){
        string key=lawFields.TryGetValue(r.Id,out var link)?link.Key:r.Id;
        return key switch{
            "escape2" or "escape3"=>"飞多远 飞行距离 遁空 飞遁 跨界 航程",
            "swordRange" or "boatRange"=>"飞多远 飞行距离 航程",
            "combatFlightGap"=>"战斗飞行 脱战飞行 战斗起飞 撤离 退战 逃跑 飞走 御剑 遁空",
            "airChaseGap"=>"空中追杀 追击 飞行 逃跑 跟丢 脱身",
            _ when World.FlightRecoveryKeys.Contains(key)=>"飞行余额 飞行余程 航程恢复 飞行恢复 回满 御剑 遁空 遁术",
            "stagePressure"=>"小境界 境界压制 命中率 打空 落空 闪避 概率",
            "rankPressure"=>"大境界 境界压制 命中率 打空 落空 闪避 概率",
            "evadeWill"=>"闪避 躲闪",
            "pace"=>"走路 行走 赶路 移速",
            "airPace" or "flightSpeed"=>"飞行限速 飞速",
            "wolfCost" or "staffCost" or "gearCost"=>"耗灵",
            "medicineGrowth"=>"草药多久长出 药草刷新 灵植成熟 生长速度",
            "produceGrowth"=>"山野物产 产地再生 物产刷新 材料再生 玄铁 兽皮 符纸 灵墨 芦苇 兽径",
            "produceDuration"=>"山野物产 采集时间 采制时间 取材用时 制笔 抄纸 采铁 狩猎 烧墨",
            "produceEffort"=>"山野物产 自主取材 自主采集 采集意愿 制笔 材料 玄铁 兽皮 符纸 灵墨 符笔",
            "medicineChance"=>"炼丹成功率 成丹概率 丹药成功几率",
            "medicineDuration"=>"炼丹多久 制丹时间",
            "medicineHeal"=>"丹药治疗 回血 疗伤",
            "courtsTribute"=>"附属 进贡 上贡 纳贡 朝贡",
            "sectGiftChance" or "sectGiftValue" or "sectGiftTrust" or "sectGiftYears"=>"宗门送礼 赠礼 收礼 礼金",
            "courtsSeek"=>"附属 求保护 依附",
            "courtsWings" or "courtsColumn"=>"宗战 增援 援军 征战",
            "wildsLimit"=>"妖怪 妖兽数量 怪物上限",
            "wildsRenew"=>"妖兽刷新 怪物重生",
            "mountainBroodMonths" or "mountainBroodSize"=>"小怪 刷怪 怪物重生",
            "mountainChiefChance"=>"boss 首领 百年 讨伐",
            "fateTrust"=>"认凶 血仇 报仇 证人 证言 信任 凶手",
            "fateScarLoss"=>"伤残 残疾 断肢 永久伤势 肺腑 腿筋 经脉",
            "fateTherapy"=>"伤残 康复 复原丹 残疾 调养",
            _ when SkillRules.Owners.TryGetValue(key,out var skill)&&SkillRules.For(skill).Power==key&&
                SkillRules.For(skill).All.Length==4=>"伤害 攻击力 伤害倍率",
            _=>""
        };
    }
    string RuleLabel(Rule r)=>breakthroughLabels.GetValueOrDefault(r.Id,r.Label);
    bool Matches(Rule r,string[] terms){
        string text=r.Group+" "+topicByRule[r.Id].Title+" "+r.Label+" "+r.Hint+" "+r.Id+" "+RuleAlias(r);
        if(breakthroughLabels.TryGetValue(r.Id,out var route))text+=" 冲击 "+route;
        if(lawFields.TryGetValue(r.Id,out var field))
            text+=" "+field.Book.Name+" "+field.Book.Lineage[0].Name+" "+field.Book.Category+" 第"+(field.Book.Id+1)+"卷";
        if(text.Contains("几率")||text.Contains("概率"))text+=" 几率 概率";
        return terms.All(term=>text.Contains(term,StringComparison.OrdinalIgnoreCase));
    }
    List<Rule> VisibleRules(){
        if(review)return Changes();
        var key=(group,filter.Trim(),pinnedLaw?.Id??-1,pinnedSkill);
        if(ruleResults!=null&&ruleQuery==key)return ruleResults;
        ruleQuery=key;
        if(key.Item2.Length>0){
            var terms=SearchTerms(key.Item2);
            return ruleResults=rows.Where(r=>Matches(r,terms))
                .OrderBy(r=>r.Id is "escape3" or "escape2"?0:1).ToList();
        }
        if(pinnedLaw==null)return ruleResults=ruleTopics.TryGetValue(group,out var topic)?topic.Items:[];
        return ruleResults=rows.Where(r=>lawFields.TryGetValue(r.Id,out var f)&&f.Book==pinnedLaw&&
            (pinnedSkill==null||SkillRules.Owners.TryGetValue(f.Key,out var s)&&s==pinnedSkill)).ToList();
    }
    string SearchUsage(IEnumerable<Rule> page){
        if(setup)return "本次修改只影响之后新建的世界。";
        if(page.Any(r=>r.Group is MoveGroup or LawGroup))
            return "通用招式会影响本世同招，带卷号的行只改这一门。重名时请核对创始人和卷号。";
        if(page.Any(r=>r.Id is "escape2" or "escape3" or "boatRange" or "swordRange"))
            return "下一段行程生效。结丹、元婴按各自遁术距离飞越，化神不限距离。飞剑、飞舟仅限本界。";
        return "按分类和对象核对，跨分类的改动会一起保留。本次修改只影响当前世界。";
    }
    string RuleContext(Rule r){
        if(lawFields.TryGetValue(r.Id,out var f)){
            string scope=!f.IsSkill?"本门":draft.ContainsKey(r.Id)?"独立":"随通用";
            return $"{scope} · 第{f.Book.Id+1}卷 · {f.Book.Lineage[0].Name}所创 · {f.Book.Holders}人习得";
        }
        if(r.Id is "escape2" or "escape3" or "boatRange" or "swordRange")return "下段行程 · "+r.Hint;
        return r.Hint;
    }
    string RuleHelp(Rule r){
        string scope=setup?"新建世界":r.Group==MoveGroup?"本世同招，独立项除外":"当前世界";
        if(lawFields.TryGetValue(r.Id,out var f))
            scope=$"《{f.Book.Name}》第{f.Book.Id+1}卷 · {f.Book.Lineage[0].Name}所创 · {f.Book.Holders}人及后传";
        if(r.Id is "sub" or "second" or "third"&&Valid(ruleIndex["sub"],draft["sub"],out var subRate)&&
           Valid(ruleIndex["second"],draft["second"],out var second)&&Valid(ruleIndex["third"],draft["third"],out var third))
            return $"同类增益各 20% 时，按贡献排序后取 20% + {subRate*second/500:0.###}% + {subRate*third/500:0.###}%  ·  {r.Hint}  ·  步长 {r.Step}";
        return $"{scope}  ·  {r.Min}–{r.Max}{r.Unit}，步长 {r.Step}  ·  {r.Hint}";
    }
}
