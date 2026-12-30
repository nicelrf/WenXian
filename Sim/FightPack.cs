using static WenXian.Sim.Skill;

namespace WenXian.Sim;

public sealed class FightWolf:WolfFoot {
    public int Slot;
    public double ContactX,ContactY;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double SparHealth;
    public long Ready,Contact=-1,Hurt=-1,Blessed;
}

public sealed class FightPack {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Untargeted;
    public long Called;
    public int Target,Interval;
    public double Strength,Reach;
    public List<FightWolf> Wolves=[];
    [System.Text.Json.Serialization.JsonIgnore] public bool Deployed=>Strength>0;
}

public sealed partial class World {
    public const string SummonWolves="唤狼",BoostWolves="法杖增伤",WolfBite="灵狼扑咬";
    const int WolfWindup=4;
    const double WolfStrideLength=12;
    bool Keeper(Actor p)=>p.Path==Discipline.Spirit&&GiantTime(p)==0;
    bool MayCall(Actor p)=>CanAttackWith(p,AttackKind.Wolves)&&PackLimit(p)>0&&
        CombatPack(p) is {Count:>0}&&SelectSkill(p,CallPack).Scale>0;
    bool ActivePack(Actor p,CombatBody b)=>!WolfPresent(p)&&b.Pack is {Deployed:true,Wolves.Count:>0}&&
        CanAttackWith(p,AttackKind.Wolves)&&PackLimit(p)>0;
    bool MeetPalm(Actor p,CombatBody b)=>Keeper(p)&&b.Meet!=null&&!ActivePack(p,b)&&(b.Pack!=null||!MayCall(p));
    bool FightArmed(Actor p,CombatBody b)=>Keeper(p)?WolfPresent(p)||ActivePack(p,b)||
        b.Pack is {Deployed:false}||b.Pack==null&&MayCall(p):Armed(p);
    MoveSpec FightFooting(Actor p,CombatBody body){
        if(Keeper(p)&&!MeetPalm(p,body)){
            double reach=body.Pack?.Reach??0;
            if(reach==0&&SelectSkill(p,CallPack) is {Source:>=0} call)reach=SchoolSpec(Laws[call.Source]).Range;
            return new(CastKind.Bolt,reach,0,0,0,0);
        }
        var (name,power,source)=FightStrike(p,body,false,body.Casts);
        return power>0?DescribeBlow(p,name,source):default;
    }

    FightWolf? IncomingWolf(Duel d,Actor foe,CombatBody body,CombatBody defender,List<FieldRow>? field,double reach){
        FightWolf? nearest=null;
        void Check(Actor owner,CombatBody keeper){
            if(!ActivePack(owner,keeper))return;
            foreach(var pet in keeper.Pack!.Wolves){
                double gap=LengthOf(pet.X-defender.X,pet.Y-defender.Y);
                if(!pet.Placed||gap>=reach||Tick<keeper.Pack.Called+WolfWindup+pet.Slot||
                   !Sight(Area[d.Site],defender.X,defender.Y,pet.X,pet.Y))continue;
                nearest=pet;reach=gap;
            }
        }
        if(field==null)Check(foe,body);
        else foreach(var row in field)if(row.Up&&row.State.Red!=d.Unit!.Red)Check(row.Person,row.Body);
        return nearest;
    }
    static void StopWolfOrder(CombatBody b){
        if(b.Pack is {Deployed:false})b.Pack=null;
        if(b.HealRelease!=0){b.HealRelease=0;b.HealWolf=0;b.LastHeal=0;b.PracticeCare=false;}
    }

    bool StartPack(Duel d,Actor p,CombatBody me,CombatBody foe,Actor opponent,string? choice){
        if(me.Pack is {Untargeted:false}||!MayCall(p)||choice!=null&&choice!=SummonWolves)return false;
        var call=SelectSkill(p,CallPack);
        double reach=SchoolSpec(Laws[call.Source]).Range;
        if(choice==null&&(FightGap(me,foe)>reach||ArrayWall(Area[d.Site],me.X,me.Y,foe.X,foe.Y)))return false;
        bool empty=choice!=null&&me.Orders?.Untargeted==true;
        me.Pack=new(){Called=Tick,Target=empty?0:opponent.Id,Untargeted=empty};
        me.East=(empty?me.Orders!.X:foe.X)>=me.X;
        p.Why="正在唤狼";
        return true;
    }

    void ReleasePack(Duel d,Actor p,CombatBody me,CombatBody? foe,Actor? opponent){
        if(me.Pack is not {Deployed:false} pack||Tick<pack.Called+WolfWindup)return;
        var call=SelectSkill(p,CallPack);
        if(me.Withdrawing||!MayCall(p)||!pack.Untargeted&&(foe==null||opponent==null||d.BreakOnRetreat&&foe.Withdrawing)){
            me.Pack=null;return;
        }
        var spec=SchoolSpec(Laws[call.Source]);
        if(!pack.Untargeted&&IsPossessed(p)&&(FightGap(me,foe!)>spec.Range||ArrayWall(Area[d.Site],me.X,me.Y,foe!.X,foe.Y)||
            !Sight(Area[d.Site],me.X,me.Y,foe.X,foe.Y))){
            if(d.Motive!=DuelMotive.Spar)p.Spirit-=call.Cost;
            me.Pack=null;me.Ready=Tick+2;p.Why="唤狼落空";return;
        }
        pack.Strength=call.Scale;pack.Reach=spec.Range;pack.Interval=Math.Max(8,I("roundTicks")+spec.Recovery);
        pack.Target=pack.Untargeted?0:opponent!.Id;
        var wolves=CombatPack(p)!;
        int count=Math.Min(wolves.Count,PackLimit(p));
        bool spar=d.Motive==DuelMotive.Spar&&d.MeetPriority==0;
        for(int i=0;i<count;i++)pack.Wolves.Add(new(){Number=wolves[i].Number,Slot=i,
            Ready=Tick+i,SparHealth=spar?wolves[i].Health:0});
        if(d.Motive!=DuelMotive.Spar||d.MeetPriority!=0)p.Spirit-=call.Cost;
        me.Ready=Tick+2;
        p.Why=$"已召出 {count} 只灵狼";
    }

    bool InStaffReach(int map,CombatBody me,FightPack pack,FightWolf pet)=>
        pet.Placed&&LengthOf(pet.X-me.X,pet.Y-me.Y)<=pack.Reach&&Sight(map,me.X,me.Y,pet.X,pet.Y);

    bool HealPack(Duel d,Actor p,CombatBody me)=>StartWolfSupport(d,p,me,WolfCare);
    bool StartWolfSupport(Duel d,Actor p,CombatBody me,string? choice,bool untargeted=false){
        if(!HasStaff(p)||d.Motive==DuelMotive.Assault||!ActivePack(p,me)||p.Spirit<I("staffCost"))return false;
        var pack=me.Pack!;
        var wolves=CombatPack(p)!;
        int map=Area[d.Site];
        bool practice=untargeted&&choice==WolfCare;
        SpiritWolf? weak=null;
        foreach(var pet in pack.Wolves){
            if(!InStaffReach(map,me,pack,pet))continue;
            var wolf=wolves.Find(w=>w.Number==pet.Number);
            if(wolf!=null&&(practice||wolf.Health<=.7)&&(weak==null||wolf.Health<weak.Health))weak=wolf;
        }
        if(choice==BoostWolves||d.Motive==DuelMotive.Spar&&d.MeetPriority==0)weak=null;
        if(weak==null&&(choice==WolfCare||C("staffBoost")==0||
            !pack.Wolves.Exists(w=>w.Blessed<=Tick+WolfWindup&&InStaffReach(map,me,pack,w))))return false;
        me.PracticeCare=practice;
        me.HealWolf=weak?.Number??0;me.HealRelease=Tick+WolfWindup;me.LastHeal=0;
        me.Ready=me.HealRelease+Math.Max(4,I("roundTicks"));
        p.Why=weak==null?"举杖为灵狼增伤":"举杖为灵狼"+weak.Name(p.Id)+"疗伤";
        return true;
    }

    void CompleteHealing(Duel d,Actor p,CombatBody me){
        if(me.HealRelease!=Tick)return;
        bool practice=me.PracticeCare;
        me.HealRelease=0;me.PracticeCare=false;
        if(!HasStaff(p)||!ActivePack(p,me)||me.Withdrawing||p.Spirit<I("staffCost")){me.HealWolf=0;return;}
        var pack=me.Pack!;int map=Area[d.Site];
        if(me.HealWolf==0){
            bool applied=false;
            foreach(var pet in pack.Wolves){
                if(!InStaffReach(map,me,pack,pet))continue;
                pet.Blessed=Tick+pack.Interval;applied=true;
            }
            if(!applied)return;
            p.Why="法杖增伤已生效";
        }else{
            var wolf=CombatPack(p)?.Find(w=>w.Number==me.HealWolf);
            if(wolf==null||!practice&&wolf.Health>=1||!pack.Wolves.Exists(w=>w.Number==wolf.Number&&InStaffReach(map,me,pack,w))){
                me.HealWolf=0;p.Why="灵狼疗伤中止";return;
            }
            bool healthy=wolf.Health>=1;
            wolf.Health=Math.Min(1,wolf.Health+C("staffHeal")/100);
            p.Why=healthy?"已施治疗术，灵狼无伤":"已为灵狼"+wolf.Name(p.Id)+"疗伤";
        }
        if(d.Motive!=DuelMotive.Spar||d.MeetPriority!=0)p.Spirit-=I("staffCost");
        me.LastHeal=Tick;
    }

    // Shared with hunting. The first deployed wolf retains the leader bonus
    // for this engagement, so a casualty never moves the bonus onto a second bite.
    double WolfBitePower(Actor p,SpiritWolf wolf,int slot,double strength,bool blessed)=>
        FightingStats(p).Damage*strength*(1+.1*(wolf.Level-1))*(slot==0?1+Best(p,King):1)*
        (1+Best(p,Fangs))*(blessed?StaffFactor(p):1);

    void StepPack(Duel d,Actor p,CombatBody body,Actor? enemy,CombatBody? foe,List<SkillCast>? bites){
        if(body.Pack is not {Deployed:true} pack)return;
        var wolves=CombatPack(p);
        if(WolfPresent(p)){
            pack.Target=0;
            foreach(var pet in pack.Wolves)pet.Placed=false;
            return;
        }
        int limit=PackLimit(p),map=Area[d.Site],stage=d.MeetPriority!=0?d.Site:-1;
        pack.Wolves.RemoveAll(w=>{
            if(w.Slot<limit&&wolves?.Exists(live=>live.Number==w.Number)==true)return false;
            w.Placed=false;return true;
        });
        bool attack=!pack.Untargeted&&Tick<d.Live!.Deadline&&foe!=null&&enemy!=null&&!body.Withdrawing&&ActivePack(p,body)&&
            (!d.BreakOnRetreat||!foe.Withdrawing)&&FightGap(body,foe)<=pack.Reach+45;
        pack.Target=attack?enemy!.Id:0;
        double axis=attack?Math.Atan2((body.Y-foe!.Y)/Aspect,body.X-foe.X):body.East?Math.PI:0;
        foreach(var pet in pack.Wolves){
            if(Tick<pack.Called+WolfWindup+pet.Slot)continue;
            bool ready=Tick>=pet.Ready&&(d.Motive!=DuelMotive.Assault||pet.Contact<0);
            int side=pet.Slot%2==1?-1:1;
            double angle=axis+side*((pet.Slot+1)/2)*1.1;
            double summonBearing=attack?axis+Math.PI-side*Math.Min(1.5,((pet.Slot+1)/2)*.88):angle;
            if(!pet.Placed&&!PlaceWolf(map,p,pet,body.X,body.Y,summonBearing,stage))continue;
            double skin=pet.Radius+PersonRadius(attack?enemy!:p);
            double radius=skin+(attack&&ready?2:13);
            double x=(attack?foe!.X:body.X)+Math.Cos(angle)*radius;
            double y=(attack?foe!.Y:body.Y)+Math.Sin(angle)*radius*Aspect;
            WalkWolf(map,p,pet,x,y,WolfStrideLength,side,stage);
            if(!pet.Placed||!attack||!ready||LengthOf(foe!.X-pet.X,foe.Y-pet.Y)>skin+6||
               !Sight(Area[d.Site],pet.X,pet.Y,foe.X,foe.Y))continue;
            var wolf=wolves!.Find(w=>w.Number==pet.Number)!;
            pet.Contact=Tick;pet.ContactX=foe.X;pet.ContactY=foe.Y;pet.Ready=Tick+pack.Interval;
            bites!.Add(new(){Kind=CastKind.Melee,Power=WolfBitePower(p,wolf,pet.Slot,pack.Strength,pet.Blessed>Tick),
                FromX=pet.X,FromY=pet.Y,X=foe.X,Y=foe.Y,AimX=foe.X,AimY=foe.Y,
                Start=Tick-1,Release=Tick,Resolved=Tick,AimedAt=enemy!.Id,Victims=[enemy.Id],
                Blow=new(WolfBite,"",0,false)});
        }
    }

    readonly record struct WolfTarget(FightWolf Foot,SpiritWolf Wolf,Actor Owner,CombatBody Body,double Entry);
    WolfTarget? FindWolfTarget(Duel d,Actor owner,CombatBody body,SkillCast shot,double before){
        if(!ActivePack(owner,body))return null;
        var pack=body.Pack!;var packmates=CombatPack(owner)!;
        int map=Area[d.Site];WolfTarget? first=null;
        foreach(var pet in pack.Wolves){
            if(!pet.Placed||Tick<pack.Called+WolfWindup+pet.Slot||packmates.Find(w=>w.Number==pet.Number) is not {} wolf)continue;
            double entry=0;
            var (prevX,prevY)=pet.At(Tick,0);
            bool hit=shot.Kind==CastKind.Ground?LengthOf(pet.X-shot.AimX,pet.Y-shot.AimY)<=shot.Radius+pet.Radius:
                FirstTouch(shot,prevX,prevY,pet.X,pet.Y,shot.Radius+pet.Radius,out entry);
            double x=shot.Kind==CastKind.Ground?shot.AimX:shot.PrevX,y=shot.Kind==CastKind.Ground?shot.AimY:shot.PrevY;
            if(!hit||entry>=before||!Sight(map,x,y,pet.X,pet.Y)||ArrayWall(map,shot.FromX,shot.FromY,pet.X,pet.Y))continue;
            before=entry;first=new(pet,wolf,owner,body,entry);
        }
        return first;
    }

    void HitFightWolf(Duel d,SkillCast shot,WolfTarget victim){
        var (pet,wolf,owner,body,_)=victim;
        shot.HitWolf=true;pet.Hurt=Tick;
        string name="灵狼"+wolf.Name(owner.Id);
        string note=name+"受击";
        double loss=shot.Power/Math.Max(.01,WolfHealth(owner,wolf));
        if(d.Motive==DuelMotive.Spar&&d.MeetPriority==0){
            pet.SparHealth-=loss;
            if(pet.SparHealth<=0){pet.Placed=false;body.Pack!.Wolves.Remove(pet);note=name+"退场";}
        }else{
            var wolves=CombatPack(owner)!;
            wolf.Health-=loss;
            if(wolf.Health<=0){
                wolves.Remove(wolf);pet.Placed=false;body.Pack!.Wolves.Remove(pet);
                note=name+(d.MeetPriority!=0?"负伤退场":"战死");
                if(d.MeetPriority==0){
                    owner.NextWolf=Tick+I("wolfMonths")*Month;
                    FactOf(owner,Deed.Wolf,note+$"，时为{wolf.Level}级，同行{(Tick-wolf.Born)/Month}个月");
                }
            }
        }
        shot.Blow=shot.Blow with{Guard=note};
    }

    bool ValidFightPack(Duel d,Actor? p,CombatBody body){
        if(body.PracticeCare&&(body.HealWolf==0||body.HealRelease<=Tick))return false;
        if(body.Pack is not {} pack)return body.HealRelease==0&&body.LastHeal==0&&body.HealWolf==0;
        if(p?.Path!=Discipline.Spirit||pack.Called<0||!pack.Untargeted&&pack.Called<d.Started||
           pack.Untargeted&&pack.Target!=0||pack.Called>Tick||pack.Target<0||
           pack.Target!=0&&!KnownId(pack.Target)||!double.IsFinite(pack.Strength+pack.Reach)||pack.Wolves==null||
           pack.Target==p.Id||pack.Strength<0)return false;
        if(!pack.Deployed)return pack.Called+WolfWindup>Tick&&pack.Wolves.Count==0&&pack.Interval==0&&pack.Reach==0&&
            body.Cast==null&&body.HealRelease==0&&body.LastHeal==0&&body.HealWolf==0&&!body.Withdrawing;
        var roster=body.Meet!=null?body.Meet.Pack:p.Wolves;
        return pack.Called+WolfWindup<=Tick&&pack.Reach>0&&pack.Interval>=8&&roster!=null&&
            pack.Wolves.Count<=roster.Count&&pack.Wolves.Select(w=>w?.Number).Distinct().Count()==pack.Wolves.Count&&
            pack.Wolves.Select(w=>w?.Slot).Distinct().Count()==pack.Wolves.Count&&pack.Wolves.All(w=>w!=null&&
                w.Slot>=0&&w.Slot<p.WolfSerial&&roster.Exists(a=>a?.Number==w.Number)&&
                w.Valid(Tick,WolfStrideLength)&&double.IsFinite(w.ContactX+w.ContactY)&&
                (d.Motive==DuelMotive.Spar&&d.MeetPriority==0?w.SparHealth is >0 and <=1:w.SparHealth==0)&&
                w.Contact>=-1&&w.Contact<=Tick&&w.Hurt>=-1&&w.Hurt<=Tick&&
                w.Ready>=pack.Called&&w.Ready<=Tick+pack.Interval+p.WolfSerial&&w.Blessed>=0&&w.Blessed<=Tick+pack.Interval);
    }
}
