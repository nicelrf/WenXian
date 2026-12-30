using WenXian.Sim;
using static WenXian.Sim.Skill;
using static WenXian.Sim.World;

internal static class RuleTests {
    static bool Close(double x,double y)=>Math.Abs(x-y)<1e-8*Math.Max(1,Math.Abs(y));
    // Seclusion and teaching need a legal place to stay for their entire duration.
    static int Clearing(World w){
        var map=w.Maps[0];
        return Enumerable.Range(0,map.Cells.Length).First(k=>{
            var pt=map.Point(k);
            return map.OpenGround(k)&&!w.InPassage(0,pt.X,pt.Y)&&w.GroundClear(0,pt.X,pt.Y,pt.X,pt.Y);
        });
    }
    static Actor Initiate(World w,Discipline path,int cell=-1){
        var p=cell<0?w.SpawnOnLand():w.SpawnAt(0,cell);
        w.PlanPath(p,path);w.Promote(p,true);return p;
    }
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World New()=>new(761,0,rules,new(rules.Default){["visitors"]=0,["shopChance"]=0,["insight"]=0,["sectChance"]=0,
            ["strikeSpread"]=0,["evadeWill"]=0,["duelForce"]=1,["risk"]=0});
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Reject(Action action,string note){
            try{action();throw new Exception("should have rejected "+note);}
            catch(InvalidDataException){check(true,note);}
        }
        var fire=SkillRules.For(Fireball);
        check(rules.Fields.Length==rules.ById.Count&&rules.Fields.All(r=>r.Allows(r.Value)&&r.Allows(r.Min)&&r.Allows(r.Max))&&
            SkillRules.Owners.Count==43,"all schema rows have reachable bounds and all 43 skill keys are bound");
        var source=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.json"));
        var first=System.Text.Json.JsonSerializer.Serialize(rules.Fields[0],Rules.Json);
        Reject(()=>_=new Rules(source.TrimEnd().TrimEnd(']')+","+first+"]"),"duplicate id refused");
        var zeroStep=System.Text.Json.JsonSerializer.Serialize(
            rules.Fields.Select(r=>r.Id==fire.Power?r with{Step=0}:r),Rules.Json);
        Reject(()=>_=new Rules(zeroStep),"zero step refused");
        Reject(()=>rules.Validate(new(rules.Default){[fire.Power]=double.NaN}),"nonfinite parameter refused");
        Reject(()=>rules.Validate(new(rules.Default){[fire.Range]=195.5}),"range overflow refused");
        Reject(()=>rules.Validate(new(rules.Default){[fire.Mana]=1.5}),"fractional mana refused");
        Reject(()=>rules.Validate(new(rules.Default){["third"]=80}),"related fields checked");
        foreach(string key in ArtStudyKeys){
            Reject(()=>rules.Validate(new(rules.Default){[key]=0}),key+" 年限不得为零");
            Reject(()=>rules.Validate(new(rules.Default){[key]=1.5}),key+" 年限须为整数");
        }
        Reject(()=>rules.Validate(new(rules.Default){["stagePressure"]=96,["rankPressure"]=95}),"小境界压制不能超过大境界");
        foreach(string key in FlightRecoveryKeys)
            Reject(()=>rules.Validate(new(rules.Default){[key]=0}),key+" 每年恢复量须为正数");
        CheckSettingsImpact(rules,check);
        var w=New();int clearing=Clearing(w);
        var p=Initiate(w,Discipline.Spell,clearing);var other=Initiate(w,Discipline.Spell,clearing);
        var a=w.Laws[0];var b=w.Laws[1];
        a.Name=b.Name="九霄赤焰诀";a.Skills=[Fireball];b.Skills=[Fireball];
        var untouched=Round(w);
        var before=w.PreviewSchool(p)!.Value;
        var second=w.PreviewSchool(other)!.Value;
        check(Close(before.Power,1.65*w.FightingStats(p).Damage)&&before.Mana==10&&before.Source==0,"original fireball scaling");
        string immutable=Storage.Hash(w);
        Reject(()=>w.ApplySkills(rules,new(){[0]=new(){[fire.Power]=300},[1]=new(){[fire.Mana]=-1}}),"refuse invalid second change");
        Reject(()=>w.ApplySkills(rules,new(){[0]=new(){[SkillRules.For(Charge).Power]=80}}),"reject foreign skill on live edit");
        Reject(()=>w.ApplySkills(rules,new(){[2]=new(){[fire.Power]=99}}),"reject invalid book");
        check(immutable==Storage.Hash(w),"rejection is atomic");
        var edit=new Dictionary<string,double>{[fire.Power]=263};
        w.ApplySkills(rules,new(){[0]=edit});edit[fire.Power]=2;
        var changed=w.PreviewSchool(p)!.Value;
        check(Close(changed.Power,2.63*w.FightingStats(p).Damage)&&changed.Mana==10&&w.PreviewSchool(other)==second&&
            w.SkillText(a,Fireball).Contains("2.63")&&w.SkillText(b,Fireball).Contains("1.65"),"one power changes only its source and preview, even under identical names");
        check(Storage.Hash(untouched)==immutable&&rules.Default[fire.Power]==165,"unmodified world and defaults unchanged");
        var oldLineage=a.Lineage.ToArray();
        w.Apply(rules,new(w.Config){[fire.Power]=183,[fire.Mana]=18,["strong"]=70,["weak"]=28});
        check(a.Power==a.InitialPower&&a.Lineage.SequenceEqual(oldLineage)&&Close(w.PreviewSchool(p)!.Value.Power,changed.Power)&&
            w.PreviewSchool(p)!.Value.Mana==18&&Close(w.PreviewSchool(other)!.Value.Power,1.83*w.FightingStats(other).Damage),
            "global and generation changes preserve independent fields, original effect and lineage");
        check(w.Apprentice(p,other,true)&&w.BeginLesson(p,other,a.Id),"begin real transmission");
        var mirror=Round(w);w.Advance(Month*w.I("lesson"));mirror.Advance(Month*mirror.I("lesson"));
        check(a.Holders==1&&other.Studying(a.Id)?.Spent==Month*w.I("lesson")&&Storage.Hash(w)==Storage.Hash(mirror),
            "edited technique remains unavailable until study is complete");
        foreach(var trial in new[]{w,mirror}){
            // Keep both participants at rest after tuition. An idle teacher can
            // otherwise invite the pupil on a trip, which suspends self-study.
            var teacher=trial.Get(p.Id)!;var student=trial.Get(other.Id)!;
            teacher.Until=teacher.Shop.Next=student.Until=student.Shop.Next=2*Year;
            trial.Advance(Year-1-trial.Tick);
        }
        check(Storage.Hash(w)==Storage.Hash(mirror)&&a.Holders==1&&!other.Arts.Contains(a.Id)&&
            other.Studying(a.Id) is {NeedsTeacher:false,Spent:Year-1,Required:Year},
            "one tick short of a full year, the edited technique remains in study after reload");
        w.Advance(1);mirror.Advance(1);
        check(Storage.Hash(w)==Storage.Hash(mirror)&&a.Holders==2&&other.Arts.Contains(a.Id)&&other.Studying(a.Id)==null&&
            a.Lineage[^1] is {Kind:Succession.Lesson,Generation:2,StudyTicks:Year,Tick:Year} entry&&entry.Person==other.Id&&entry.Source==p.Id,
            "passing the law survives reload and continuation");
        w.EquipArt(other,a.Id,0);
        check(w.PreviewSchool(other) is {Source:0,Mana:18}&&Close(w.PreviewSchool(other)!.Value.Power,2.63*w.FightingStats(other).Damage),
            "pupil uses exactly the master's edited technique");
        w.ApplySkills(rules,new(){[1]=new(){[fire.Power]=489,[fire.Mana]=6},[0]=new(){[fire.Power]=180,[fire.Mana]=45}});
        other.Spirit=60;immutable=Storage.Hash(w);
        var dominant=w.PreviewSchool(other)!.Value;
        check(dominant is {Source:1,Mana:6}&&Close(dominant.Power,4.89*.5*w.FightingStats(other).Damage)&&immutable==Storage.Hash(w),
            "same move uses the strongest effective affordable source, preview spends nothing");
        check(w.SchoolStrike(other,true)==dominant&&other.Spirit==54,"mana charged once for chosen copy");
        w.ApplySkills(rules,new(){[1]=new(){[fire.Power]=489,[fire.Mana]=80}});
        check(w.PreviewSchool(other) is {Source:0,Mana:45},"unaffordable copy cannot borrow cheaper cost");
        w.ApplySkills(rules,new(){[0]=null,[1]=null});
        check(w.PreviewSchool(other) is {Source:0,Mana:18}&&Close(w.PreviewSchool(other)!.Value.Power,1.83*w.FightingStats(other).Damage),
            "reset restores following the live global value");
        var scroll=New();var owner=Initiate(scroll,Discipline.Spell);
        scroll.Laws[0].Skills=[Fireball];
        scroll.Laws[0].PrivateTeaching=false; // Legacy scroll used to verify old adjustment records.
        scroll.ApplySkills(rules,new(){[0]=new(){[fire.Mana]=0,[fire.Power]=278}});
        scroll.Die(owner,"寿尽");
        scroll=Round(scroll);var buyer=Initiate(scroll,Discipline.Spell);buyer.Stones=100000;
        check(scroll.BuyTreasure(buyer,"scroll.0")&&scroll.EquipArt(buyer,0,0)&&scroll.PreviewSchool(buyer) is {Source:0,Mana:0}
            &&scroll.Laws[0].Lineage[^1].Kind==Succession.Treasury&&Storage.Hash(Round(scroll))==Storage.Hash(scroll),
            "lost law and treasury recovery preserve overrides without copying identity");
        b.SkillValues=new(){[fire.Power]=501};Reject(()=>Round(w),"corrupt override refused on load");
        b.SkillValues=new(){["adult"]=19};Reject(()=>Round(w),"ordinary rule rejected as a per-law edit");
        b.SkillValues=new(){[SkillRules.For(Ward).Mana]=7};Reject(()=>Round(w),"foreign move rejected on load");
        b.SkillValues=null;
        var preset=Path.Combine(output,"通用预设.json");Storage.WritePreset(preset,w.Config);
        var fromPreset=Storage.ReadPreset(preset,rules);
        check(fromPreset[fire.Power]==183&&fromPreset.Count==rules.Fields.Length&&fromPreset.Keys.All(k=>!k.StartsWith('@')),
            "named preset contains globals only");
        var bad=Path.Combine(output,"无效预设.json");
        File.WriteAllText(bad,File.ReadAllText(preset).TrimEnd().TrimEnd('}')+",\"adult\":17}");
        Reject(()=>Storage.ReadPreset(bad,rules),"duplicate preset key refused");
        Storage.WritePreset(bad,new(w.Config){[fire.Mana]=.5});Reject(()=>Storage.ReadPreset(bad,rules),"malformed preset step refused");
        Storage.WritePreset(bad,new(w.Config){["@0.rulesFireballPower"]=12});Reject(()=>Storage.ReadPreset(bad,rules),"local field cannot leak through preset");
        var missing=new Dictionary<string,double>(w.Config);missing.Remove("friendLike");
        Storage.WritePreset(bad,missing);Reject(()=>Storage.ReadPreset(bad,rules),"incomplete preset is not silently repaired");
        var flight=New();var traveler=Initiate(flight,Discipline.Body);
        flight.Promote(traveler,true);flight.Promote(traveler,true);
        flight.Apply(rules,new(flight.Config){["escape3"]=672});
        check(flight.Range(traveler)==672&&Round(flight).Range(traveler)==672,"flight search targets the real nascent soul travel budget");
        CheckEffects(rules,check);
        CheckCast(rules,check,output);
    }

    static void CheckSettingsImpact(Rules rules,Action<bool,string> check){
        // Legal settings can still prevent a world's usual progression. Vary
        // one field at a time and use the normal tick and save paths.
        var start=new World(761,1,rules);
        World With(string key,double x){
            var copy=Storage.Decode(Storage.Encode(start),rules);
            copy.Apply(rules,new(copy.Config){[key]=x});
            return copy;
        }
        var cap=With("population",1);
        var closed=With("visitors",0);
        var low=With("annual",5);
        var high=With("annual",500);
        double rate=high.Rate(high.Get(1)!)/low.Rate(low.Get(1)!);
        check(Close(rate,100),$"同一修士基础年吸收量 5 与 500 的修炼速率之比为 1 比 {rate:0}");
        var restored=Storage.Decode(Storage.Encode(cap),rules);
        foreach(var w in new[]{start,cap,closed,restored})w.Advance(Year+1);
        check(start.Visitors>0&&cap.Visitors==0&&closed.Visitors==0&&cap.People.Count==1,
            $"同种子首年迁入，默认 {start.Visitors} 人，人口上限改为 1 后 {cap.Visitors} 人，每年迁入上限改为 0 后 {closed.Visitors} 人");
        check(Storage.Hash(cap)==Storage.Hash(restored),"改动人口上限后存读续推一致");
        for(int rank=0;rank<4;rank++){
            var w=new World(761,0,rules);
            var p=w.SpawnAt(0,Clearing(w),new BirthPlan{Roots=1});
            for(int i=0;i<rank;i++)w.Promote(p,true);
            long remaining=p.End-w.Tick;
            w.Apply(rules,new(w.Config){["retreat"+rank]=1500});
            check(w.RetreatTicks(p)>remaining,$"境界 {rank} 单灵根闭关改为 1500 年，超过该修士余寿 {remaining/Year} 年");
            p.Xp=w.Need(p);p.Act=Work.Retreat;p.Until=w.Tick+1;
            foreach(int chance in new[]{0,100}){
                var trial=Storage.Decode(Storage.Encode(w),rules);
                trial.Apply(rules,new(rules.Default){["chance"+rank]=chance});
                trial.Advance(1);
                check(trial.Get(1)!.Rank==rank+chance/100,$"境界 {rank} 普通闭关按 {chance}% 判定，不含筑基丹");
            }
        }
    }

    static void CheckEffects(Rules rules,Action<bool,string> check){
        foreach(var skill in new[]{Fireball,IceNeedle,Lightning,Inferno,CallPack,Fist,Charge,Quake}){
            var w=new World(761,0,rules);
            var path=skill switch{Fist or Charge or Quake=>Discipline.Body,CallPack=>Discipline.Spirit,_=>Discipline.Spell};
            var p=Initiate(w,path);var f=w.Laws[0];f.Skills=[skill];
            if(skill is Inferno or Lightning){f.Skills=[skill,Conserve];f.Grade=Grade.Black;f.PrivateTeaching=false;}
            var keys=SkillRules.For(skill);
            double oldMana=w.PreviewSchool(p)!.Value.Mana,oldPower=w.PreviewSchool(p)!.Value.Power;
            w.ApplySkills(rules,new(){[f.Id]=new(){[keys.Power]=323,[keys.Mana]=23}});
            double spirit=p.Spirit;
            var expected=w.PreviewSchool(p)!.Value;
            var strike=w.SchoolStrike(p,true)!.Value;
            check(strike==expected&&Close(strike.Power,oldPower*323/w.C(keys.Power))&&Close(strike.Mana,oldMana*23/w.C(keys.Mana))&&
                Close(p.Spirit,spirit-strike.Mana)&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),rules)),
                $"{SkillName(skill)} preview, real power, single mana spend and roundtrip");
        }
        var magic=new World(761,0,rules);
        var mage=Initiate(magic,Discipline.Spell);var art=magic.Laws[0];
        art.Grade=Grade.Heaven;art.Skills=[Inferno,Conserve,Ward,Concentrate];
        magic.ApplySkills(rules,new(){[0]=new(){["rulesWardPower"]=150,["rulesWardMana"]=3,
            ["rulesConservePower"]=50,["rulesConcentratePower"]=40}});
        var preview=magic.PreviewSchool(mage)!.Value;
        check(Close(preview.Mana,24*.2)&&Close(preview.Power,magic.FightingStats(mage).Damage*2.5*1.6*1.64),
            "passive bonuses use the same active book and grade");
        double guard=magic.Stats(mage).Defense*3,before=mage.Spirit;
        check(magic.SchoolGuard(mage,ref guard)=="护体术"&&Close(guard,magic.Stats(mage).Defense*.6)&&mage.Spirit==before-3,
            "ward uses its own defense coefficient and mana");
        var body=new World(761,0,rules);var monk=Initiate(body,Discipline.Body);var law=body.Laws[0];
        law.Grade=Grade.Heaven;law.Skills=[Quake,Vitality,Iron,Strength];
        var stats=body.FightingStats(monk);
        body.ApplySkills(rules,new(){[0]=new(){["rulesVitalityPower"]=50,["rulesStrengthPower"]=40,["rulesIronPower"]=0}});
        var now=body.FightingStats(monk);
        check(now.Damage>stats.Damage&&now.Health>stats.Health&&now.Defense<stats.Defense&&now.Stamina>stats.Stamina,
            "body passives independently affect battle attributes");
        var pack=new World(761,0,rules);var keeper=Initiate(pack,Discipline.Spirit);var wolf=keeper.Wolves![0];
        law=pack.Laws[0];law.Grade=Grade.Heaven;law.Skills=[CallPack,PackBond,Fangs,King];
        double bite=pack.PreviewSchool(keeper)!.Value.Power;
        pack.ApplySkills(rules,new(){[0]=new(){["rulesPackBondPower"]=0,["rulesFangsPower"]=0,["rulesKingPower"]=0}});
        check(pack.PackLimit(keeper)==3&&Close(pack.PreviewSchool(keeper)!.Value.Power,bite*2/(3*1.4)),
            "pack size, fangs and leader bonus resolve separately");
        law.Skills=[CallPack,PackBond,Fangs,Hide];law.SkillValues=null;
        double health=pack.WolfHealth(keeper,wolf);
        pack.ApplySkills(rules,new(){[0]=new(){["rulesHidePower"]=60}});
        check(pack.WolfHealth(keeper,wolf)>health&&wolf.Health==1,"wolf guard cap changes without healing or damage");
    }

    static void CheckCast(Rules rules,Action<bool,string> check,string output){
        var w=new World(3871,0,rules,new(rules.Default){["evadeWill"]=0,["visitors"]=0,["duelForce"]=1,["raidKill"]=0,
            ["risk"]=0,["concede"]=0,["strikeSpread"]=0});
        var p=Initiate(w,Discipline.Spell);var foe=Initiate(w,Discipline.Spell);
        w.Laws[0].Skills=[Fireball];
        p.Until=foe.Until=Year;
        p.X=p.ToX=p.FromX=0;foe.X=foe.ToX=foe.FromX=114;
        p.Y=p.ToY=p.FromY=foe.Y=foe.ToY=foe.FromY=0;
        p.Bag.Papers.Clear();foe.Bag.Papers.Clear();foe.Stones=500;
        foreach(var gear in foe.Bag.Gear)gear.Equipped=false;
        w.RefreshOffers(p);w.RefreshOffers(foe);
        check(w.Possess(p)&&w.PlayerChallenge(p,foe,DuelMotive.Wealth)=="","possessed real duel starts");
        var saved=Storage.Encode(w);var keys=SkillRules.For(Fireball);
        (double Power,double Mana,long Cooldown,double Range,double Loss) Fire(bool edited){
            var f=Storage.Decode(saved,rules);var actor=f.Get(p.Id)!;
            if(edited)f.ApplySkills(rules,new(){[0]=new(){[keys.Power]=301,[keys.Mana]=19,[keys.Range]=195,[keys.Recovery]=26}});
            int slot=Array.IndexOf(f.PlayerAttacks(actor),"火球术");
            double initial=actor.Spirit;
            if(f.PlayerStrike(actor,114,0,slot)!="")throw new Exception("player fireball unavailable");
            var body=actor.Encounter!.Live!.A;
            for(int t=0;t<12&&body.Cast==null;t++)f.Advance(1);
            var cast=body.Cast!;long cooldown=body.Ready-cast.Release;
            check(cast is {Manual:true,SourceLaw:0}&&actor.Spirit==initial,"wind-up stores source and does not charge early");
            var other=Storage.Decode(Storage.Encode(f),rules);
            f.Advance(cast.Release-f.Tick);other.Advance(cast.Release-other.Tick);
            check(Close(cast.Power,f.PreviewSchool(actor)!.Value.Power)&&Storage.Hash(f)==Storage.Hash(other),"launched power equals preview through reload");
            var mid=Storage.Decode(Storage.Encode(f),rules);
            f.Advance(cast.End-f.Tick);mid.Advance(cast.End-mid.Tick);
            check(Storage.Hash(f)==Storage.Hash(mid),"in-flight continuation unchanged");
            Console.WriteLine($"manual impact miss={cast.Miss} result={cast.Blow}");
            return (cast.Power,initial-actor.Spirit,cooldown,cast.Reach,cast.Blow.Loss);
        }
        var original=Fire(false);var changed=Fire(true);
        Console.WriteLine($"player baseline {original} -> tuned {changed}");
        check(original.Loss>0&&changed.Loss>original.Loss&&Close(changed.Loss/original.Loss,301d/165),
            "measured target health loss scales with edited fireball");
        check(Close(changed.Power/original.Power,301d/165)&&original.Mana==10&&changed.Mana==19&&
            changed.Cooldown-original.Cooldown==25&&original.Range==154&&changed.Range==195,"real manual damage, range, cooldown and cost");
        var mountain=Storage.Decode(saved,rules);var visitor=mountain.Get(p.Id)!;
        int reach=6,delay=12;
        mountain.BeastMoveRules(visitor,ref reach,ref delay);
        check(reach==6&&delay==12,"beast defaults are preserved");
        mountain.ApplySkills(rules,new(){[0]=new(){[keys.Range]=195,[keys.Recovery]=26}});
        var hash=Storage.Hash(mountain);
        mountain.BeastMoveRules(visitor,ref reach,ref delay);
        check(reach==8&&delay==37&&Storage.Hash(mountain)==hash,"beast preview uses the chosen law without charging twice");
        var armed=new World(761,0,rules);var archer=Initiate(armed,Discipline.Body);
        armed.AcquireWear(archer,Armory.Weapon(1,Armory.Bow),true);
        armed.ApplySkills(rules,new(){[0]=new(){["rulesFistRange"]=100,["rulesFistRecovery"]=20}});
        reach=6;delay=12;armed.BeastMoveRules(archer,ref reach,ref delay);
        check(reach==6&&delay==12,"fist settings do not change an equipped bow against beasts");
        var war=FreeWarTests.Field(rules,6,6,rain:true);int id=war.Campaigns.Single().SideA[0];
        var leader=war.Get(id)!;var active=war.PreviewSchool(leader)!.Value;
        var inferno=SkillRules.For(Inferno);
        war.ApplySkills(rules,new(){[active.Source]=new(){[inferno.Power]=312,[inferno.Mana]=18,[inferno.Range]=193}});
        war.Apply(rules,new(war.Config){["strikeSpread"]=0});
        var predicted=war.PreviewSchool(leader)!.Value;double spirit=leader.Spirit;
        var combat=leader.Encounter!.Live!.A;
        for(int t=0;t<18&&combat.Cast==null;t++)war.Advance(1);
        var shot=combat.Cast!;
        check(shot.SourceLaw==active.Source&&shot.Reach==193&&shot.Blow.Move=="焚天火雨","AI uses law-specific range in an actual campaign");
        var resume=Storage.Decode(Storage.Encode(war),rules);resume.Advance(shot.Release-resume.Tick);war.Advance(shot.Release-war.Tick);
        check(Close(spirit-leader.Spirit,predicted.Mana)&&Close(shot.Power,predicted.Power)&&Storage.Hash(war)==Storage.Hash(resume),
            "campaign launch uses tuned power and mana after load");
        File.WriteAllText(Path.Combine(output,"施法对照.txt"),$"种子 3871，威力、耗灵、出招后冷却刻数、射程、目标损失\n原值 {original}\n调整 {changed}\n");
    }
}
