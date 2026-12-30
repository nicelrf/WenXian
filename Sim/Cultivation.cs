using static WenXian.Sim.Work;

namespace WenXian.Sim;

public readonly record struct Contribution(int Id,double Slotted,int Order,double Retained,double Net);

public sealed partial class World
{
    public bool SetActive(Actor a,int id,bool enable){
        if(Get(a.Id)!=a||!a.Slotted(id)||enable!=(a.Suspended?.Contains(id)==true))return false;
        a.ManualArts=true;
        if(enable){
            a.Suspended!.Remove(id);
            if(a.Suspended.Count==0)a.Suspended=null;
        }else (a.Suspended??=new(3)).Add(id);
        ClampArtSpirit(a);
        return true;
    }
    public void DecisionAxes(Actor a,Span<int> result){
        a.Values.CopyTo(result);
        if(a.Arts.Count==0)return;
        int amount=I("lawAxis");
        for(int i=0;i<a.Slots;i++){
            var f=Laws[a.Arts[i]];if(f.HasFixedGain||!f.Active(a))continue;
            result[f.Up]+=amount;result[f.Down]-=amount;
        }
        for(int i=0;i<8;i++)result[i]=Math.Clamp(result[i],0,100);
    }

    // Only three slots. Insertion sort by effective benefit, then permanent id.
    // The inspector can request exactly the same contributions as the simulation.
    public double Bonus(Actor a,int kind){
        if(a.Arts.Count==0)return 0;
        Span<Contribution> buffer=stackalloc Contribution[3];
        return Contributions(a,kind,buffer);
    }
    public double Contributions(Actor a,int kind,Span<Contribution> buffer)=>CollectContributions(a,kind,ArtAttribute.None,buffer)/100;
    public double Contributions(Actor a,ArtAttribute attribute,Span<Contribution> buffer)=>CollectContributions(a,0,attribute,buffer);
    double CollectContributions(Actor a,int kind,ArtAttribute attribute,Span<Contribution> buffer){
        int n=0;
        for(int i=0;i<a.Slots;i++){
            var f=Laws[a.Arts[i]];
            if(f.Attribute!=attribute||attribute==ArtAttribute.None&&f.Kind!=kind||!f.Active(a))continue;
            double value=f.HasFixedGain?f.FixedGain:f.Power;
            if(i+a.LawOffset!=0)value*=C("sub")/100;
            if(value<=0)continue;
            int pos=n++;
            while(pos>0){
                var other=buffer[pos-1];
                if(other.Slotted>value||other.Slotted==value&&other.Id<f.Id)break;
                buffer[pos--]=other;
            }
            buffer[pos]=new(f.Id,value,0,0,0);
        }
        double sum=0;
        for(int j=0;j<n;j++){
            double retained=j==0?100:C(j==1?"second":"third");
            var row=buffer[j];double net=row.Slotted*retained/100;
            buffer[j]=row with{Order=j+1,Retained=retained,Net=net};
            sum+=net;
        }
        buffer[n..].Clear();
        return sum;
    }

    public static bool Opposed(Law f,Law g)=>!f.HasFixedGain&&!g.HasFixedGain&&(f.Up==g.Down||g.Up==f.Down);
    public double PersonalStrain(Actor a,Law f)=>f.Active(a)?Math.Max(0,a.Values[f.Down]-C("strainFloor"))*f.Cost/5000:0;
    public double PairStrain(Actor a,Law f,Law g)=>f!=g&&Opposed(f,g)&&f.Active(a)&&g.Active(a)?C("strainPair")/100:0;
    public double StrainScale(Actor a)=>C("strain")*(a.Scar?C("scarRate")/100:1)*(a.Act==Retreat?C("retreatStrain")/100:1);
    public double Pressure(Actor a){
        // Sum integer units so swapping auxiliaries cannot move a threshold by a rounding error.
        int units=0;
        for(int i=0;i<a.Slots;i++){
            var f=Laws[a.Arts[i]];
            units+=(int)Math.Round(PersonalStrain(a,f)*5000);
            for(int j=0;j<i;j++)units+=(int)Math.Round(PairStrain(a,f,Laws[a.Arts[j]])*5000);
        }
        return units/5000d*StrainScale(a);
    }
    public double StressRate(Actor a){
        if(a.Act==Calm)return -C("calm");
        double pressure=Pressure(a);
        return pressure>0?pressure:-C("settleStress");
    }
    void ResolveStress(Actor a){
        double before=a.Stress;
        a.Stress=Math.Clamp(before+StressRate(a)/12,0,100);
        if(a.Stress>70&&before<=70){
            Haunt(a,2,"运功时心神不宁");
            Think(a,VoiceTopic.Strain);
        }
        if(a.Devil&&a.Stress<=70&&before>70)
            FactOf(a,Deed.Ease,"心魔渐退，运功不再滞涩",personal:true);
        if(a.Stress>=100&&!a.Devil){
            Haunt(a,3,"走火入魔");
            bool again=a.Scar;
            a.Scar=a.DarkPath=a.Devil=true;a.SteadyMonths=0;Change(a,-20);
            LeaveCompany(a);
            FactOf(a,again?Deed.Relapse:Deed.Devil,again?"旧患复发，再度入魔":"心魔失制，走火入魔",major:true);
            TurningPoint(a,VoiceTopic.Devil);
            if(a.Refining)return;
            if(a.Act==Retreat)FactOf(a,Deed.Fail,"心魔作祟，闭关中止，修为尚在",tag:FactTag.Interrupted);
            if(a.Act is Rest or Meditate or Talk or Retreat||a.Corresponding||a.OnDuty){LeaveTalk(a);a.Mind.Interrupted=true;a.Until=Tick;}
            return;
        }
        if(!a.DarkPath)return;
        if(a.Devil){
            if(a.Stress<C("lucidStress")){
                a.Devil=false;
                if(a.Act==Calm&&a.Until>Tick){a.Mind.Interrupted=true;a.Until=Tick;}
                FactOf(a,Deed.Lucid,"神志复明，尚未脱离魔道",major:true);
                React(a,VoiceTopic.Lucid);
            }
            return; // Count complete months of stability only after lucidity.
        }
        if(a.Stress>C("releaseStress")){a.SteadyMonths=0;return;}
        if(++a.SteadyMonths<I("releaseMonths"))return;
        a.DarkPath=false;a.SteadyMonths=0;
        FactOf(a,Deed.Clean,"道心重定，脱离魔道",major:true);
        TurningPoint(a,VoiceTopic.Clean);
    }
}
