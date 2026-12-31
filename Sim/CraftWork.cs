using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum CraftEntry { None, Adult, Teacher, Meeting, Drawing, Guided }

// A shop has one bench for each trade. Only the active trade can spend a shift.
// Materials leave the bag once, on the first shift. An unfinished batch has no item ID.
public sealed class CraftBatch {
    public Design? Recipe;
    public int? WearKey;
    public int Done,Total,Chance,Roll,QualityRoll;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Alternative;
    public long Started,LastPublicShift;
    [JsonIgnore] public bool Succeeded=>Roll<Chance;
    [JsonIgnore] public string Name=>WearKey is int k?Armory.All[k].Name:Formula.All[(int)Recipe!.Value].Name;
    [JsonIgnore] public int Units=>WearKey is int k?World.ForgeCost(Armory.All[k]).Ore:World.BatchCost(Recipe!.Value);
    [JsonIgnore] public int Extra=>WearKey is int k?World.ForgeCost(Armory.All[k]).Hide:Formula.All[(int)Recipe!.Value].Law?.Hide??1;
    [JsonIgnore] public string Inputs=>Recipe is {} high&&Formula.All[(int)high].Law is {} law?law.Inputs(Alternative):Recipe is {} d&&Formula.All[(int)d].Job==Vocation.Scribe?
        $"符纸 {Units} · 灵墨 {Extra}":$"玄铁 {Units} · 兽皮 {Extra}";
}

public sealed partial class World {
    public string TradeOrigin(Actor p){
        var shop=p.Shop;
        string first=Formula.Jobs[(int)shop.FirstJob];
        return shop.Entry switch{
            CraftEntry.Adult=>"成年择业，成为"+first,
            CraftEntry.Teacher=>"拜"+Who(shop.Guide)+"为师，兼习"+first[..2],
            CraftEntry.Meeting=>"与"+Who(shop.Guide)+"交流，开始学"+first[..2],
            CraftEntry.Drawing=>"从所得图谱入门，开始学"+first[..2],
            CraftEntry.Guided=>"受天道指引，成为"+first,
            _=>shop.Paused?"已停工，可手动选择手艺":"可在拜师、与匠人交流或研读图谱时入行"
        };
    }
    void EnterTrade(Actor p,Vocation job,CraftEntry entry,int guide=0){
        var j=p.Shop;
        j.FirstJob=j.Job=job;j.Entry=entry;j.Guide=guide;j.Joined=Tick;
        string text=TradeOrigin(p);
        j.Note(Tick,text);FactOf(p,Deed.Craft,text,guide,personal:true);
    }
    void ChooseTrade(Actor p,Vocation job){
        var j=p.Shop;
        j.Project=null;j.Order=null;j.WearOrder=null;j.NeedMaterials=null;j.Paused=job==Vocation.None;
        if(!j.Paused&&j.Entry==CraftEntry.None)EnterTrade(p,job,CraftEntry.Guided);
        j.Job=job;
    }
    // Each actual kind of contact gives one draw per lifetime. The unsuccessful
    // attempts also survive saving, a change of rules, and a second meeting.
    void LearnTrade(Actor p,Actor? artisan,CraftEntry entry){
        var j=p.Shop;
        int bit=1<<(int)entry;
        if(j.Job!=Vocation.None||j.Paused||(j.Attempts&bit)!=0||p.Child||p.End<=Tick)return;
        Vocation job;Design? drawing=null;
        if(artisan!=null){
            job=artisan.Shop.Job;
            if(job==Vocation.None||artisan.Child||artisan.Site!=p.Site||artisan.Moving||
                entry==CraftEntry.Meeting&&artisan.Shop.SkillOf(job).Skill==0)return;
        }else{
            int index=p.Bag.Drawings.AsSpan().IndexOfAnyExcept(0L);
            if(index<0)return;
            drawing=(Design)index;job=Formula.All[index].Job;
        }
        j.Attempts|=bit;
        var n=p.Temper;
        double interest=PersonalChance(Math.Min(100,I("learnTrade")*(p.Aim==Aspiration.Craft?1.6:1)),50+.2*(p.Values[1]-50),.50*n.Curiosity+.30*n.Discipline+.20*n.Drive);
        if(IdentityRoll(Seed,p.Id,7300+(int)entry)%100>=interest)return;
        EnterTrade(p,job,entry,artisan?.Id??0);
        if(drawing!=null&&!ForgeLaw.Is(drawing.Value))j.SkillOf(job).Study=drawing;
        RefreshOffers(p);
    }
    void WorkAtBench(Actor p){
        var j=p.Shop;
        if(j.Job==Vocation.None)LearnTrade(p,null,CraftEntry.Drawing);
        // Keep a wearable commission on schedule. Study can still use a shift
        // when the smith cannot start the order, for example for lack of ore.
        bool working=j.WearOrder!=null
            ? PracticeCraft(p)||ForgeStudy(p)
            : ForgeStudy(p)||MemberOf(p) is {WildCourt:true} s&&PublicShift(s,p)||j.Job!=Vocation.None&&PracticeCraft(p);
        if(!working)return;
        j.LastWork=Tick;j.WorkTurns++;
        if(p.Act==Work.Meditate)j.MissedPractice++;
    }
    public static (int Ore,int Hide) ForgeCost(Pattern d){
        bool metal=d.Slot is BodySlot.Weapon or BodySlot.Crown or BodySlot.Bracers or BodySlot.Ring or BodySlot.Necklace;
        return metal?(2+2*d.Rank,1+d.Rank):(1+d.Rank,2+2*d.Rank);
    }
    public int ForgeChance(Actor p,Pattern d)=>Math.Clamp(I("craftBase")+p.Shop.Forge.Skill/2-7*d.Rank,5,100);
    public int ForgeTurns(Pattern d)=>I("craftTurns")+d.Rank;
    public int BatchTurns(Design d)=>I("craftTurns")+Formula.All[(int)d].Difficulty-1;
    static bool HasPiece(Actor p,int key){
        if(p.Bag.AttireItems!=null)foreach(var w in p.Bag.AttireItems)if(w.Key==key)return true;
        return false;
    }
    public string ForgeBlock(Actor p,Pattern d){
        if((uint)d.Key>=Armory.All.Count||!ReferenceEquals(d,Armory.All[d.Key])||d.Myth)return "只能打造常规装备";
        if(!HasKit(p))return "成年后方可打造";
        if(p.Encounter!=null)return "交手结束后再安排";
        if(d.Rank>p.Rank)return "境界不足";
        if(d.Rank>CraftTier(p,p.Shop.Forge))return $"需炼器熟练度 {20*d.Rank}，当前 {p.Shop.Forge.Skill}";
        if(HasPiece(p,d.Key))return "已持有此装备";
        if(p.Shop.Job==Vocation.Forge&&p.Shop.Forge.Batch?.WearKey==d.Key)return "此件已开工";
        if(p.Shop.WearOrder==d.Key)return "已安排打造";
        return "";
    }
    public bool CommissionWear(Actor p,Pattern d){
        if(ForgeBlock(p,d)!="")return false;
        ChooseTrade(p,Vocation.Forge);
        p.Shop.WearOrder=d.Key;RefreshOffers(p);return true;
    }
    public bool CancelCommission(Actor p){
        var j=p.Shop;
        if(!HasKit(p)||j.Order==null&&j.WearOrder==null)return false;
        j.Project=null;j.Order=null;j.WearOrder=null;j.NeedMaterials=null;RefreshOffers(p);return true;
    }
    Pattern? AutoPattern(Actor p){
        if(p.ManualWear||ShopRoll(p,80,100)>=I("forgeWear"))return null;
        int rank=CraftTier(p,p.Shop.Forge);
        int start=ShopRoll(p,81,10);
        for(int i=0;i<10;i++){
            var slot=(BodySlot)((i+start)%10);
            if(p.Wearing(slot) is {} old&&old.Info.Rank>=rank)continue;
            var focus=p.Left(Tick)<30?Affinity.Life:p.SevereWound?Affinity.Defense:
                p.Path is Discipline.Spell or Discipline.Spirit?Affinity.Mana:(Affinity)ShopRoll(p,82,4);
            if(slot==BodySlot.Weapon&&(rank==0||p.Path==Discipline.Spell))continue;
            var d=slot==BodySlot.Weapon?Armory.Weapon(rank,p.Path==Discipline.Spirit?Armory.Staff:
                (ShopRoll(p,83,8) switch{7=>Armory.Bow,var n=>n}),focus):
                Armory.Get(rank,slot,focus,ShopRoll(p,83,10));
            if(!HasPiece(p,d.Key))return d;
        }
        return null;
    }
    bool StartBatch(Actor p,CraftSkill skill,Design? recipe,Pattern? wear){
        var bag=p.Bag;var j=p.Shop;
        bool forge=j.Job==Vocation.Forge;
        var (units,extra)=wear!=null?ForgeCost(wear):(BatchCost(recipe!.Value),1);
        if(forge?bag.Ore<units||bag.Hide<extra:bag.Sheets<units||bag.Ink<extra||bag.Brushes==0){
            if(!Restock(p,forge,units,extra))return false;
            if(wear!=null)j.WearOrder=wear.Key;
            return true;
        }
        j.NeedMaterials=null;
        if(forge){bag.Ore-=units;bag.Hide-=extra;}
        else{bag.Sheets-=units;bag.Ink-=extra;}
        string use=wear!=null?"装备":forge?"炼器":"制符";
        AuditSupply(forge?0:2,-units,use);AuditSupply(forge?1:3,-extra,use);
        var batch=new CraftBatch{
            Recipe=recipe,WearKey=wear?.Key,Started=Tick,
            Total=wear!=null?ForgeTurns(wear):BatchTurns(recipe!.Value),
            Chance=wear!=null?ForgeChance(p,wear):MakeChance(p,recipe!.Value),
            Roll=ShopRoll(p,3,100),QualityRoll=ShopRoll(p,4,60)
        };
        if(recipe is {} design)EnrichBatch(p,batch,Math.Min(Formula.All[(int)design].Difficulty,CraftTier(p,skill)),!forge);
        skill.Batch=batch;
        j.Note(Tick,$"{batch.Name}开工，投入{batch.Inputs}，共 {batch.Total} 工时");
        return WorkBatch(p,skill,batch);
    }
    bool WorkBatch(Actor p,CraftSkill skill,CraftBatch batch){
        if(++batch.Done<batch.Total)return true;
        skill.Batch=null;
        if(batch.Recipe is {} recipe){FinishBatch(p,recipe,p.Bag,batch);return true;}
        var d=Armory.All[batch.WearKey!.Value];
        skill.Skill=Math.Min(100,skill.Skill+(batch.Succeeded?3:1));
        if(!batch.Succeeded){
            skill.Failed++;
            string setback="打造"+d.Name+"失败，已投入的材料损耗";
            p.Shop.Note(Tick,setback);
            if(d.Rank>=3)LifeEvent(p,Deed.Craft,setback,$"{d.Name}打坏了，这些料已经用掉，须仔细想想是哪一步出了差错。");
            return true;
        }
        skill.Made++;
        if(p.Shop.WearOrder==d.Key)p.Shop.WearOrder=null;
        var piece=CreateWear(p,d,WearSource.Crafted);
        if(!p.ManualWear)ConsiderPiece(p,piece);
        var note="亲手打造"+d.Name+(piece.Equipped?"，已穿戴":"，收入随身装备");
        p.Shop.Note(Tick,note);
        bool mastery=NewCraftMastery(p,CraftMastery.Forge,skill.Skill);
        if(skill.Made==1||d.Rank>=3||mastery)
            LifeEvent(p,Deed.Craft,note+(mastery?"，炼器手艺由此大成":""),$"{d.Name}亲手打成了，这回的手艺没有白费。");
        else FactOf(p,Deed.Craft,note,personal:true);
        RecognizeCraftMastery(p,CraftMastery.Forge,skill.Skill);
        return true;
    }
    bool ValidCraftWork(Actor p){
        var j=p.Shop;
        const int allowed=(1<<(int)CraftEntry.Drawing)|(1<<(int)CraftEntry.Meeting)|(1<<(int)CraftEntry.Teacher);
        if(!Enum.IsDefined(j.Entry)||!Enum.IsDefined(j.FirstJob)||(j.Attempts&~allowed)!=0||
            (j.Entry==CraftEntry.None)!=(j.FirstJob==Vocation.None)||j.Joined<0||j.Joined>Tick||
            j.Paused&&j.Job!=Vocation.None||j.LastWork<0||j.LastWork>Tick||j.LastWork%Month!=0||
            j.WorkTurns<0||j.WorkTurns>j.LastWork/Month||j.MissedPractice<0||j.MissedPractice>j.WorkTurns||
            (j.Entry is CraftEntry.Teacher or CraftEntry.Meeting?j.Guide<=0||j.Guide>Seq||j.Guide==p.Id:j.Guide!=0)||
            p.Child&&(j.Job!=Vocation.None||j.Entry!=CraftEntry.None||j.Attempts!=0||j.WorkTurns>0))return false;
        bool ValidPattern(int k)=>(uint)k<Armory.All.Count&&!Armory.All[k].Myth&&Armory.All[k].Rank<=CraftTier(p,j.Forge);
        if(j.WearOrder is int key&&(j.Job!=Vocation.Forge||j.Order!=null||!ValidPattern(key)))return false;
        bool ValidBatch(CraftBatch? b,Vocation job){
            if(b==null)return true;
            if(b.Alternative is not (0 or Medicine.Core or Medicine.WildLotus)||b.Started<=0||b.Started%Month!=0||b.Started>j.LastWork||b.Done<1||b.Done>b.Total-1||
                b.Done>j.WorkTurns||b.Done>1+(j.LastWork-b.Started)/Month||b.Chance is <5 or >100||
                b.Roll is <0 or >=100||b.QualityRoll is <0 or >=60)return false;
            int offset;
            if(b.WearKey is int k){
                if(job!=Vocation.Forge||b.Recipe!=null||!ValidPattern(k))return false;
                offset=Armory.All[k].Rank;
            }else{
                if(b.Recipe is not {} d||!Enum.IsDefined(d)||Formula.All[(int)d].Job!=job||!j.Knows(d))return false;
                offset=Formula.All[(int)d].Difficulty-1;
            }
            return b.Total-offset is >=1 and <=12;
        }
        return ValidBatch(j.Forge.Batch,Vocation.Forge)&&ValidBatch(j.Scribe.Batch,Vocation.Scribe);
    }
}
