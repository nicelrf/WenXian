using static WenXian.Sim.Skill;
namespace WenXian.Sim;

// Persist feet and clocks, not copies of the wolves. Death, level and wounds
// always come from the same companions that appear in the owner's record.
public sealed class HuntWolf:WolfFoot {
    public double Loss;
    public long Ready,Contact=-100;
}
public sealed class HuntPack {
    public List<HuntWolf> Wolves=[];
    public long Called,Release,Blessed,Until;
    public int Map,Delay,Heal;
    public double Strength,Restored;
}

public sealed partial class World {
    string CommandHuntPack(Actor p,WildBeast b,WildFighter f,int delay){
        var pack=f.Pack;
        if(pack==null||pack.Map!=b.Map){
            var call=SelectSkill(p,CallPack);
            if(call.Scale<=0)return "灵力不足，无法御狼";
            pack=new(){Map=b.Map,Called=Tick,Strength=call.Scale,Delay=delay};
            int count=Math.Min(p.Wolves!.Count,PackLimit(p));
            for(int i=0;i<count;i++)pack.Wolves.Add(new(){
                Number=p.Wolves[i].Number,Ready=Tick+4+i});
            p.Spirit-=call.Cost;f.Pack=pack;
            f.Move="唤狼";f.NextAttack=Tick+5;
        }else{
            var weak=p.Wolves!.Where(w=>pack.Wolves.Exists(x=>x.Placed&&x.Number==w.Number)).MinBy(w=>w.Health);
            f.LastTarget=b.Id;pack.Until=Tick+2*delay;
            if(!HasStaff(p)||weak==null){f.NextAttack=Tick+delay;return "";}
            bool heal=weak.Health<=.7;
            if(!heal&&C("staffBoost")==0||p.Spirit<I("staffCost")){f.NextAttack=Tick+delay;return "";}
            pack.Heal=heal?weak.Number:0;pack.Release=Tick+4;pack.Restored=0;
            f.Move=heal?"法杖疗伤":"法杖增伤";f.NextAttack=Tick+Math.Max(5,delay);
        }
        f.AttackAt=Tick;f.LastTarget=b.Id;
        pack.Until=f.NextAttack+delay;
        return "";
    }

    void AdvanceHuntPack(Actor p,WildFighter f,HuntPack pack){
        var b=BeastById(f.LastTarget);
        if(b==null||b.Dead>=0&&Tick>=b.Dead+4||b.Map!=pack.Map||!WildExposed(p,b.Map)||
           p.Wolves is not {Count:>0} wolves||PackLimit(p)==0||!CanAttackWith(p,AttackKind.Wolves)||
           Tick>pack.Until||Mountains?.Visits.GetValueOrDefault(p.Id)?.Withdrawing==true){
            foreach(var pet in pack.Wolves)pet.Placed=false;
            f.Pack=null;return;
        }
        if(b.Dead>=0)return;
        pack.Wolves.RemoveAll(pet=>{
            if(wolves.Exists(w=>w.Number==pet.Number))return false;
            pet.Placed=false;return true;
        });
        int limit=PackLimit(p);
        if(pack.Wolves.Count>limit){
            for(int i=limit;i<pack.Wolves.Count;i++)pack.Wolves[i].Placed=false;
            pack.Wolves.RemoveRange(limit,pack.Wolves.Count-limit);
        }
        if(pack.Wolves.Count==0){f.Pack=null;return;}
        if(pack.Release==Tick){
            var patient=wolves.Find(w=>w.Number==pack.Heal);
            if(!HasStaff(p)||p.Spirit<I("staffCost")||pack.Heal>0&&
               (patient==null||patient.Health>=1||!pack.Wolves.Exists(x=>x.Number==pack.Heal))){
                pack.Release=0;
            }else{
                p.Spirit-=I("staffCost");
                if(patient==null)pack.Blessed=Tick+pack.Delay;
                else{
                    pack.Restored=Math.Min(1-patient.Health,C("staffHeal")/100);
                    patient.Health+=pack.Restored;
                }
            }
        }
        if(Tick<pack.Called+4)return;
        var m=Maps[b.Map];var foe=BeastPosition(m,b,Tick);
        var keeper=MotionAt(p);
        double dx=keeper.X-foe.X,dy=(keeper.Y-foe.Y)/Aspect;
        double span=Math.Sqrt(dx*dx+dy*dy);
        if(span>WildTileSpan*10+BossCore(b)){
            foreach(var pet in pack.Wolves)pet.Placed=false;
            f.Pack=null;return;
        }
        double axis=Math.Atan2(dy,dx);
        double rim=BeastRadius(b);
        for(int i=0;i<pack.Wolves.Count&&b.Dead<0;i++){
            var pet=pack.Wolves[i];
            var wolf=wolves.Find(w=>w.Number==pet.Number)!;
            if(Tick<pack.Called+4+i)continue;
            int side=i%2==1?-1:1;
            double angle=axis+side*((i+1)/2)*1.1;
            double summonBearing=axis+Math.PI-side*Math.Min(1.5,((i+1)/2)*.88);
            if(!pet.Placed&&!PlaceWolf(b.Map,p,pet,keeper.X,keeper.Y,summonBearing))continue;
            double range=rim+pet.Radius;
            double stance=range+(pet.Ready<=Tick?3:15);
            WalkWolf(b.Map,p,pet,foe.X+Math.Cos(angle)*stance,foe.Y+Math.Sin(angle)*stance*Aspect,28,side);
            if(!pet.Placed||pet.Ready>Tick||LengthOf(pet.X-foe.X,pet.Y-foe.Y)>range+8||
               !Sight(b.Map,pet.X,pet.Y,foe.X,foe.Y))continue;
            double power=WolfBitePower(p,wolf,i,pack.Strength,pack.Blessed>Tick);
            double before=b.Hp;
            HurtBeast(p,b,power,false);
            pet.Loss=before-b.Hp;pet.Contact=Tick;pet.Ready=Tick+pack.Delay;
        }
    }

}
