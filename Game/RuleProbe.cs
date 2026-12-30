using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void RuleProbe(){
        if(++captureFrame%5!=0)return;
        try{
            void Type(string key,string value){
                int n=fieldKeys.IndexOf(key);
                if(n<0||!fields[n].Visible)throw new Exception("missing field "+key);
                fields[n].Text=value;fields[n].EmitSignal(LineEdit.SignalName.TextChanged,value);
            }
            var keys=SkillRules.For(Skill.Fireball);
            string force="@0."+keys.Power;
            switch(++probeStep){
                case 1:
                    // Optional integration fixture, confined to this capture.
                    string joint=Path.Combine(capture,"combined.json");
                    if(File.Exists(joint)){
                        rules=new Rules(File.ReadAllText(joint));setupConfig=new(rules.Default);
                        GD.Print("INTEGRATION ",rules.Fields.Length," rules");
                    }
                    world=new World(761,0,rules);
                    foreach(string name in new[]{"许知远","沈听澜"}){
                        var a=world.SpawnOnLand(0,new BirthPlan{Name=name,Roots=1});
                        world.PlanPath(a,Discipline.Spell);world.Promote(a,true);
                        var law=world.Laws[^1];law.Name="九霄赤焰诀";law.Skills=[Skill.Fireball];
                    }
                    EnterWorld();Speed(0);Select(1);toastLife=0;
                    savedState=Storage.Hash(world);Press(Key.F3);break;
                case 2:
                    if(settingsTab==SettingsTab.General){
                        Expect(rows.Count==0&&ruleIndex.Count==0&&draft.Count==0&&Storage.Hash(world)==savedState,"F3 skips developer data");
                        Snapshot("ordinary");
                    }
                    if(!AtRuleEditor())break;
                    Expect(view==Page.Settings&&!setup&&rows.Count==generalRows.Count+12,"developer settings index each law by identity");
                    Expect(BrowsingTopics&&ruleSections.Count==9&&fieldKeys.SequenceEqual(new[]{"query"}),"nine sections and no numeric fields on entry");
                    Expect(ruleTopics.Values.SelectMany(t=>t.Items).Select(r=>r.Id).Order().SequenceEqual(rows.Select(r=>r.Id).Order()),"each available setting indexed exactly once");
                    Expect(!ruleTopics.ContainsKey("宝阁供应")&&!ruleIndex.ContainsKey("pillPrice")&&!ruleIndex.ContainsKey("swordPrice")
                        &&!ruleIndex.ContainsKey("boatPrice")&&!ruleIndex.ContainsKey("robePrice"),"货架和专属价格只在宝阁调整");
                    Snapshot("developer");
                    AuditRuleRanges();
                    ClickGroup("元婴");probeStep=200;break;
                case 201:
                    Expect(VisibleRules().Any(r=>r.Id=="chance3")&&fieldKeys.Contains("vchance3"),"realm page through the directory");
                    Snapshot("realm");Press(Key.Escape);break;
                case 202:
                    Expect(BrowsingTopics&&fieldKeys.Count==1,"back to topics without leaving settings");
                    ClickGroup("修炼");break;
                case 203:
                    Expect(fieldKeys.Contains("vannual")&&used==8&&RulePageSize==7,"all seven cultivation entries fit one page");
                    Snapshot("cultivation");Press(Key.Escape);break;
                case 204:
                    Type("query","飞多远");probeStep=2;break;
                case 3:
                    Expect(VisibleRules().Select(r=>r.Id).ToHashSet().SetEquals(new[]{"escape2","escape3","boatRange","swordRange"}),"flight aliases");
                    Snapshot("flight");Type("query","元婴飞多远");break;
                case 4:
                    Expect(VisibleRules().Single().Id=="escape3","rank + colloquial search");
                    Click(1186,241);break;
                case 5:
                    ClickGroup(MoveGroup);break;
                case 6:
                    Expect(Changed(ruleIndex["escape3"])&&group==MoveGroup,"cross-category draft");
                    Type("v"+keys.Mana,"1.2");break;
                case 7:
                    Snapshot("reject");Click(1220,772);break;
                case 8:
                    Expect(!review&&HasChanges()&&Storage.Hash(world)==savedState,"step error prevents entire batch");
                    toastLife=0;Type("v"+keys.Mana,"15");Type("query","火球术伤害");break;
                case 9:
                    Expect(VisibleRules().Count==3&&VisibleRules()[0].Id==keys.Power,"global and both same-name laws");
                    Snapshot("twins");Click(1219,772);break;
                case 10:
                    Expect(review&&Changes().Count==2,"batch review");
                    Snapshot("review");Click(1297,240);break;
                case 11:
                    Expect(Changes().Single().Id==keys.Mana,"undo one row");Click(1222,772);break;
                case 12:
                    Expect(world.I(keys.Mana)==15&&world.I("escape3")==900&&!HasChanges(),"commit remaining entry only");
                    toastLife=0;Click(197,644);probeStep=210;break;
                case 211:
                    Expect(presetTools&&fieldKeys.Contains("preset"),"preset tools on a separate page");
                    Snapshot("tools");Click(1002,318);probeStep=12;break;
                case 13:
                    Expect(File.Exists(PresetFile()),"export current universal preset");
                    Click(1180,475);break;
                case 14:
                    Expect(review&&Changes().Single().Id==keys.Mana,"undo last application is a reviewable draft");
                    Click(1222,772);break;
                case 15:
                    Expect(world.I(keys.Mana)==10,"universal cost restored");Click(855,318);break;
                case 16:
                    Expect(review&&draft[keys.Mana]=="15"&&world.I(keys.Mana)==10,"import waits for confirmation");
                    Click(1219,772);break;
                case 17:
                    Press(Key.Escape);Press(Key.Escape);Press(Key.Escape);SeeLaw(world.Laws[0]);LawMode(4);toastLife=0;break;
                case 18:
                    Snapshot("before");Click(1155,441);probeStep=100;break;
                case 101:
                    Expect(view==Page.Law&&lawMode==4&&lawId==0,"skill details have no tuning shortcut");
                    Click(1135,218);break;
                case 102:
                    Expect(view==Page.Law&&lawMode==4&&lawId==0&&selected==1,"law details have no tuning shortcut");
                    Press(Key.Escape);Press(Key.F3);break;
                case 103:ClickGroup(LawGroup);break;
                case 104:
                    Expect(group==LawGroup&&pinnedLaw==null&&ruleBooks.Count==2&&fieldKeys.SequenceEqual(new[]{"query"}),"choose between both books before editing");
                    Snapshot("local-list");Click(814,237);probeStep=18;break;
                case 19:
                    Expect(pinnedLaw==world.Laws[0]&&pinnedSkill==Skill.Fireball&&VisibleRules().Count==4,"developer skill button scopes to one copy");
                    Type("v"+force,"261");break;
                case 20:
                    Expect(Changes().Single().Id==force&&world.Laws[0].SkillValues==null,"local edit isolated before application");
                    Snapshot("local");Click(1219,772);break;
                case 21:Click(1219,772);break;
                case 22:
                    var first=world.PreviewSchool(world.Get(1)!)!.Value;
                    var second=world.PreviewSchool(world.Get(2)!)!.Value;
                    Expect(first.Mana==15&&second.Mana==15&&world.Laws[1].SkillValues==null&&
                        Math.Abs(first.Power/world.FightingStats(world.Get(1)!).Damage-2.61)<1e-8&&
                        Math.Abs(second.Power/world.FightingStats(world.Get(2)!).Damage-1.65)<1e-8,"one modified power, both inherit cost");
                    Click(410,99);toastLife=0;break;
                case 23:
                    Expect(view==Page.Settings&&settingsTab==SettingsTab.Developer&&group==LawGroup&&pinnedLaw==null,"back to all books");
                    Snapshot("after");Click(1251,237);break;
                case 24:
                    Expect(pinnedLaw==world.Laws[0]&&pinnedSkill==null&&VisibleRules().Count==6,"law button scopes to one book");
                    Click(197,644);probeStep=220;break;
                case 221:Click(1180,475);probeStep=24;break;
                case 25:
                    Expect(review&&Changes().Single().Id==force&&!draft.ContainsKey(force),"undo independent entry restores inheritance");
                    Click(1219,772);break;
                case 26:
                    Expect(world.Laws[0].SkillValues==null,"independent value removed");Click(1180,475);break;
                case 27:Click(1219,772);break;
                case 28:
                    Expect(world.Laws[0].SkillValues?[keys.Power]==261,"undo restores exact override");
                    toastLife=0;Click(204,SectionY+SectionHeight*8+18);break;
                case 29:
                    Expect(BrowsingTopics&&currentSection==ruleSections[^1],"last section reachable without paging");
                    Snapshot("groups");probeStep=260;break;
                case 261:
                    if(!AtRuleTopic("理财性格"))break;
                    Click(1268,202);break;
                case 262:
                    Expect(index==7&&fieldKeys.Contains("v"+VisibleRules()[^1].Id),"last pair of personality types reachable by label");
                    Snapshot("finance");Type("query","元婴突破");break;
                case 263:
                    Expect(VisibleRules().Any(r=>r.Id=="chance3"&&RuleLabel(r).Contains("元婴 → 化神"))&&
                        VisibleRules().Any(r=>r.Id=="chance2"&&RuleLabel(r).Contains("结丹 → 元婴")),"search shows both breakthrough directions");
                    Snapshot("breakthrough");
                    Click(1285,100);break;
                case 264:
                    Expect(!SearchingRules&&group=="理财性格"&&index==7,"clearing search restores the exact page");
                    probeStep=265;break;
                case 266:
                    if(!AtRuleTopic("山野妖兽"))break;
                    probeStep=29;break;
                case 30:
                    Expect(group=="山野妖兽"&&index==0,"last section topic reachable by mouse");
                    Click(188,794);Press(Key.F5);savedState=Storage.Hash(world);break;
                case 31:
                    Load("quick");break;
                case 32:
                    Expect(previousConfig==null&&Storage.Hash(world)==savedState&&world.Laws[0].SkillValues?[keys.Power]==261,
                        "save preserves skill values and clears stale undo");
                    Press(Key.F3);toastLife=0;break;
                case 33:
                    if(!AtRuleEditor())break;
                    if(filter!="飞行余额"){Type("query","飞行余额");probeStep--;break;}
                    Expect(VisibleRules().Select(r=>r.Id).ToHashSet().SetEquals(World.FlightRecoveryKeys),"飞行余额可查五境恢复速度");
                    Snapshot("flight-recovery");
                    foreach(var (term,id) in new[]{("元婴遁术距离","escape3"),("飞多远 元婴","escape3"),("火球术耗蓝",keys.Mana),
                        ("命中","stagePressure"),("打空","rankPressure"),("闪避","evadeWill"),
                        ("火球术CD",keys.Recovery),("灵植成熟","medicineGrowth"),("认凶","fateTrust"),("腿筋","fateScarLoss"),
                        ("复原丹","fateTherapy"),("妖兽刷新","wildsRenew"),("进贡","courtsTribute")}){
                        if(!ruleIndex.ContainsKey(id))continue;
                        filter=term;
                        Expect(VisibleRules().Any(r=>r.Id==id),"synonym "+term);
                    }
                    foreach(var section in ruleSections){
                        Expect(section.Topics.Count>0&&section.Topics.Count<=TopicsPerPage(section),"no category paging "+section.Title);
                        foreach(var topic in section.Topics){
                            SetGroup(topic.Title);var list=VisibleRules();
                            Expect(list.Count>0&&list.All(r=>topicByRule[r.Id]==topic),"reachable "+topic.Title);
                        }
                    }
                    SetGroup(MoveGroup);
                    SetRaw(ruleIndex["third"],"80");SetRaw(ruleIndex[keys.Power],"177");
                    break;
                case 34:
                    Click(1230,775);break;
                case 35:
                    Expect(group=="兼修与冲突"&&VisibleRules().Skip(index*6).Take(6).Any(r=>r.Id=="third")&&
                        Storage.Hash(world)==savedState,"jump to cross-field conflict without applying");
                    Snapshot("conflict");DiscardRuleChanges();
                    SetGroup(LawGroup);SetRaw(ruleIndex[keys.Mana],"23");SetRaw(ruleIndex[force],"280");break;
                case 36:
                    Expect(DraftOf(ruleIndex["@0."+keys.Mana])=="23"&&Changes().Count==2,"inherited draft follows pending global change");
                    Click(197,644);probeStep=230;break;
                case 231:Click(1160,614);probeStep=36;break;
                case 37:
                    Expect(view==Page.Confirm&&Storage.Hash(world)==savedState,"bulk reset requires confirmation");
                    Press(Key.Escape);break;
                case 38:
                    Expect(Changes().Count==2&&!review,"cancel preserves local and global drafts");
                    DiscardRuleChanges();Click(1160,614);break;
                case 39:
                    Click(924,538);break;
                case 40:
                    Expect(review&&Changes().Any(r=>r.Id==force)&&Storage.Hash(world)==savedState,"reset stages independent fields");
                    DiscardRuleChanges();Press(Key.Escape);Press(Key.Escape);Press(Key.Escape);Open(Page.Home);Open(Page.Settings);break;
                case 41:
                    if(!AtRuleTopic(MoveGroup))break;
                    Snapshot("new-world");
                    Expect(setup&&!ruleTopics.ContainsKey(LawGroup)&&!ruleTopics.ContainsKey("宝阁供应")&&!lawFields.Any(),"setup cannot address current-world books and stock");
                    Click(484,203);probeStep=270;break;
                case 271:
                    Expect(index==1&&fieldKeys.Contains("v"+SkillRules.For(Skill.IceNeedle).Power),"ice spell by name");
                    Click(396,203);break;
                case 272:
                    Expect(index==0&&fieldKeys.Contains("v"+keys.Power),"fire spell by name");
                    Click(1190,265);probeStep=41;break;
                case 42:Click(1219,772);break;
                case 43:Click(1219,772);break;
                case 44:
                    Expect(setupConfig[keys.Power]==166&&Storage.Hash(world)==savedState,$"setup commit cannot affect running world ({setupConfig[keys.Power]})");
                    var fresh=new World(761,0,rules,setupConfig);
                    Expect(fresh.I(keys.Power)==166&&fresh.Laws.Count==0,"future world receives setup choices only");
                    Click(184,742);break;
                case 45:
                    Expect(settingsTab==SettingsTab.General&&fieldKeys.Count==0,"no editor controls left on ordinary page");
                    Press(Key.Escape);break;
                case 46:
                    Expect(view==Page.Home&&!HasChanges()&&rows.Count==0,"editor data released on close");
                    toastLife=0;Select(1);break;
                case 47:
                    Expect(Inspecting,"inspector open");Click(1015,128);break;
                case 48:
                    Expect(Inspecting&&Storage.Hash(world)==savedState&&rows.Count==0,"rank has no shortcut or side effects");
                    Snapshot("rank");SeeMind();break;
                case 49:Press(Key.F3);break;
                case 50:
                    Expect(view==Page.Settings&&settingsTab==SettingsTab.General&&rows.Count==0,"F3 from mind opens ordinary settings");
                    Press(Key.Escape);break;
                case 51:
                    Expect(view==Page.Sea,"return to mind from ordinary settings");
                    Open(Page.Cultivation);break;
                case 52:Press(Key.F3);break;
                case 53:
                    Expect(view==Page.Settings&&settingsTab==SettingsTab.General&&rows.Count==0,"F3 from cultivation opens ordinary settings");
                    Press(Key.Escape);break;
                case 54:
                    Expect(view==Page.Cultivation&&Storage.Hash(world)==savedState,"return to cultivation, simulation unchanged");
                    GD.Print("RULES COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("RULES FAILED ",e);running=false;GetTree().Quit(2);}
    }
    // Audit exactly the rules offered by this build. Test each change alone,
    // as a player moving one slider in an otherwise default world would do.
    void AuditRuleRanges(){
        bool Allowed(Rule r,double x){
            try{rules.Validate(new(rules.Default){[r.Id]=x});return true;}
            catch(InvalidDataException){return false;}
        }
        bool Tenfold(Rule r){
            if(r.Value<=0||r.Value*10>r.Max)return false;
            double steps=Math.Ceiling((10*r.Value-r.Value)/r.Step-1e-9);
            return Allowed(r,r.Value+steps*r.Step);
        }
        var data=generalRows.Select(r=>new{
            r.Group,r.Id,r.Label,r.Unit,r.Value,r.Min,r.Max,r.Step,r.Hint,
            MinAllowed=Allowed(r,r.Min),MaxAllowed=Allowed(r,r.Max),
            CanZero=r.Value>0&&r.Allows(0)&&Allowed(r,0),CanTenfold=Tenfold(r)
        }).ToArray();
        File.WriteAllText(Path.Combine(capture,"settings-audit.json"),System.Text.Json.JsonSerializer.Serialize(data,Rules.Json));
        var directory=ruleSections.Select(s=>new{s.Title,Topics=s.Topics.Select(t=>new{
            t.Title,t.Summary,Rules=t.Items.Select(r=>new{r.Id,Label=RuleLabel(r)})
        })});
        File.WriteAllText(Path.Combine(capture,"directory.json"),System.Text.Json.JsonSerializer.Serialize(directory,Rules.Json));
        GD.Print($"SETTINGS schema={rules.Fields.Length} visible={data.Length} groups={data.Select(r=>r.Group).Distinct().Count()} zero={data.Count(r=>r.CanZero)} constrained={data.Count(r=>!r.MinAllowed||!r.MaxAllowed)}");
        GD.Print($"SETTINGS tenfold={data.Count(r=>r.CanTenfold)} either={data.Count(r=>r.CanZero||r.CanTenfold)}");
    }
}
