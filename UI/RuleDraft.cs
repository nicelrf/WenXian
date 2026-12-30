using WenXian.Sim;
using static WenXian.Sim.Lore;
using System.Globalization;

namespace WenXian.Game;
public partial class Main {
    const int SettingsPerPage=6;
    const string LawGroup="已有功法",MoveGroup="通用招式";
    readonly record struct LawField(Law Book,string Key){
        public bool IsSkill=>Key!="power"&&Key!="cost";
        public bool Inherits=>IsSkill&&Book.SkillValues?.ContainsKey(Key)!=true;
    }
    readonly Dictionary<string,LawField> lawFields=new();
    readonly List<Law> ruleBooks=[];
    readonly HashSet<string> editedLawFields=new();
    Dictionary<string,Rule> ruleIndex=new();
    List<Rule> rows=new(),generalRows=new();
    int originIndex,originSub;
    string group="",originFilter="",presetName="自定一";
    Law? pinnedLaw;
    Skill? pinnedSkill;
    bool review,setup;
    Page settingsOrigin;
    Dictionary<string,double> setupConfig=new();
    Dictionary<string,double?>? previousSetup,previousConfig;
    // An absent local value follows the draft for its global key. Explicitly
    // pinning the same number still counts as an edit of the inheritance mode.
    Dictionary<string,string> draft=new();
    static string NumberText(double x)=>x.ToString("0.##########",CultureInfo.InvariantCulture);
    double Current(Rule r){
        if(!lawFields.TryGetValue(r.Id,out var f))return setup?setupConfig[r.Id]:world.C(r.Id);
        return f.Key switch{"power"=>f.Book.Power,"cost"=>f.Book.Cost,_=>world.SkillValue(f.Book,f.Key)};
    }
    string DraftOf(Rule r)=>draft.TryGetValue(r.Id,out var raw)?raw:draft[lawFields[r.Id].Key];
    static bool Valid(Rule r,string raw,out double x)=>
        double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&r.Allows(x);
    bool Changed(Rule r){
        bool present=draft.TryGetValue(r.Id,out var raw);
        if(lawFields.TryGetValue(r.Id,out var f)&&f.Inherits)return present;
        return !present||!Valid(r,raw!,out var x)||Math.Abs(Current(r)-x)>1e-9;
    }
    bool HasChanges()=>editedLawFields.Count>0||generalRows.Any(Changed);
    void ClearRuleEditor(){
        // Do not keep a previous world's law lineages alive after leaving the editor.
        pinnedLaw=null;pinnedSkill=null;ruleResults=null;lawFields.Clear();ruleBooks.Clear();editedLawFields.Clear();
        rows=[];generalRows=[];ClearDirectory();ruleIndex=new();draft=new();review=false;
    }
    List<Rule> Changes()=>generalRows.Where(Changed).Concat(editedLawFields.Order().Select(id=>ruleIndex[id])).ToList();
    void StartRuleEditor(){
        generalRows=rules.Fields.Where(r=>(World.SecretRealmsEnabled||r.Group!="秘境与机缘")&&
            (World.GatesEnabled||r.Id!="gateTime")&&(World.FairsEnabled||r.Id is not ("fairVisit" or "fairValue"))&&
            r.Id is not ("heavenArt" or "strong" or "costMax" or "pillPrice" or "swordPrice" or "boatPrice" or "robePrice")).ToList();
        rows=new(generalRows);lawFields.Clear();ruleBooks.Clear();
        if(!setup)foreach(var law in world.Laws){
            if(law.HasFixedGain)continue;
            ruleBooks.Add(law);
            void AddLocal(string key,Rule r){
                lawFields.Add(r.Id,new(law,key));rows.Add(r);
            }
            AddLocal("power",new(LawGroup,"@p"+law.Id,law.Effect+"增益","%",law.InitialPower,1,100,1,"下次运转取效，保留历史与谱系"));
            AddLocal("cost",new(LawGroup,"@c"+law.Id,"八维冲突","%",law.InitialCost,0,100,1,"与"+Dims[law.Down]+"相冲，影响此后心魔压力"));
            foreach(var skill in law.Skills)foreach(string key in SkillRules.For(skill).All)
                AddLocal(key,rules.ById[key] with{Group=LawGroup,Id="@"+law.Id+"."+key});
        }
        ruleIndex=rows.ToDictionary(r=>r.Id);
        BuildRuleDirectory();ruleResults=null;
        BrowseSection(currentSection);DiscardRuleChanges();
    }
    void DiscardRuleChanges(){
        draft=new();editedLawFields.Clear();
        foreach(var r in rows)if(!lawFields.TryGetValue(r.Id,out var f)||!f.Inherits)draft[r.Id]=NumberText(Current(r));
        if(review)ResumeRules();else ResetFields();
    }
    IEnumerable<string> SettingsGroups()=>ruleTopics.Keys;
    void FocusLawRules(Law book,Skill? skill){
        SetGroup(LawGroup);
        pinnedLaw=book;pinnedSkill=skill;
    }
    void JumpTo(Rule r){
        SetGroup(topicByRule[r.Id].Title);
        if(lawFields.TryGetValue(r.Id,out var f))pinnedLaw=f.Book;
        index=VisibleRules().FindIndex(item=>item.Id==r.Id)/RulePageSize;
    }
    void SetRaw(Rule r,string? raw){
        if(raw==null)draft.Remove(r.Id);else draft[r.Id]=raw;
        if(!lawFields.ContainsKey(r.Id))return;
        if(Changed(r))editedLawFields.Add(r.Id);else editedLawFields.Remove(r.Id);
    }
    void SetValue(Rule r,double x)=>SetRaw(r,NumberText(Math.Clamp(x,r.Min,r.Max)));
    void ResetValue(Rule r){
        if(lawFields.TryGetValue(r.Id,out var f)&&f.IsSkill)SetRaw(r,null);
        else SetValue(r,r.Value);
    }
    void DropChange(Rule r){
        if(lawFields.TryGetValue(r.Id,out var f)&&f.Inherits)SetRaw(r,null);
        else SetValue(r,Current(r));
    }
    Dictionary<string,double> CheckDraft(){
        var cfg=new Dictionary<string,double>(setup?setupConfig:world.Config);
        foreach(var r in generalRows.Concat(editedLawFields.Select(id=>ruleIndex[id]))){
            if(!Valid(r,DraftOf(r),out var n))throw Rules.Conflict(
                $"{topicByRule[r.Id].Title} · {RuleLabel(r)}  请输入 {r.Min}–{r.Max}，步长 {r.Step}",r.Id);
            if(!lawFields.ContainsKey(r.Id))cfg[r.Id]=n;
        }
        rules.Validate(cfg);
        return cfg;
    }
    void Commit(){
        try{
            var cfg=CheckDraft();
            var changes=Changes();
            var prior=changes.ToDictionary(r=>r.Id,r=>lawFields.TryGetValue(r.Id,out var f)&&f.Inherits?(double?)null:Current(r));
            if(setup){
                previousSetup=prior;setupConfig=cfg;
                DiscardRuleChanges();Notice("仅用于本次启动后新建的世界，导出预设可长期保留");return;
            }
            var skills=new Dictionary<int,Dictionary<string,double>?>();
            var amounts=new List<(LawField Field,int Amount)>();
            foreach(string id in editedLawFields){
                var field=lawFields[id];var book=field.Book;
                if(world.Laws[book.Id]!=book)throw new InvalidDataException("功法已变动，请重新打开");
                Valid(ruleIndex[id],DraftOf(ruleIndex[id]),out var x);
                if(!field.IsSkill){amounts.Add((field,(int)x));continue;}
                if(!skills.TryGetValue(book.Id,out var edits))skills.Add(book.Id,edits=book.SkillValues==null?new():new(book.SkillValues));
                if(draft.ContainsKey(id))edits![field.Key]=x;else edits!.Remove(field.Key);
            }
            // Check the complete batch before changing even the first value.
            foreach(var (id,values) in skills)SkillRules.Validate(world.Laws[id],values,rules);
            if(changes.Any(r=>!lawFields.ContainsKey(r.Id)))world.Apply(rules,cfg);
            world.ApplySkills(rules,skills);
            foreach(var (f,x) in amounts){
                if(f.Key=="power")f.Book.Power=x;else f.Book.Cost=x;
            }
            previousConfig=prior;
            DiscardRuleChanges();Notice("已应用至当前世界，记得保存进度");
        }catch(Exception e){Notice("未应用 · "+e.Message);}
    }
    void ReviewRules(){if(!review)reviewOriginPage=index;review=true;index=0;ResetFields();}
    void UndoLast(Dictionary<string,double?> prior){
        foreach(var (id,x) in prior)if(ruleIndex.TryGetValue(id,out var r))SetRaw(r,x is double value?NumberText(value):null);
        ReviewRules();
    }
    string PresetFile(){
        string name=presetName.Trim();
        if(name.Length==0||name.Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_')))throw new InvalidDataException("预设名称请使用汉字、字母、数字或短横线");
        return Path.Combine(saveRoot,"presets","配置_"+name+".json");
    }
    void Export(){
        try{
            if(HasChanges()){Notice("请先应用或放弃草稿，再导出当前参数");return;}
            string path=PresetFile();Storage.WritePreset(path,setup?setupConfig:world.Config);
            Notice("已导出通用预设  ·  "+Path.GetFileName(path));
        }catch(Exception e){Notice(e.Message);}
    }
    void Import(){
        try{
            string path=PresetFile();if(!File.Exists(path)){Notice("未找到同名预设，请核对预设名");return;}
            var cfg=Storage.ReadPreset(path,rules);
            void FillPreset(){
                foreach(var r in generalRows)SetValue(r,cfg[r.Id]);
                ReviewRules();Notice("通用预设已载入草稿，本门独立值保留");
            }
            if(generalRows.Any(Changed))Ask("导入会替换通用参数草稿，保留本门调整。继续导入？",FillPreset);
            else FillPreset();
        }catch(Exception e){Notice("未导入 · "+e.Message);}
    }
}
