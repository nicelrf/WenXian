using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    const int FatePart=10;
    void OpenFate(){part=FatePart;index=0;}
    void FateDecision(Actor p,Dispute d,bool fight){
        string victim=d.Proof!.Relation+world.Who(d.Proof.Victim);
        string message=fight?"为"+victim+"向"+world.Who(d.Target)+"寻仇？双方可能重伤或身故。":
            "放下"+victim+"这桩仇怨？日后仍记得当年之事，不再为此寻仇。";
        Ask(message,()=>{
            string error=fight?world.ChallengeBlood(p,d):world.ForgiveBlood(p,d);
            if(error!=""){Notice(error);return;}
            if(fight){FocusControl(p);zoom=Math.Max(zoom,2.2f);Notice(ControlCombatHint);}
            else Notice("已放下此事");
        });
    }
    void ProfileFate(Actor p){
        const int x=DetailX,end=DetailEnd,w=DetailWidth,y=DetailY;
        T(x,y+35,"血仇与伤残",23,ink,w-127,0,true);
        Btn(end-104,y+10,104,34,"返回属性",()=>{part=7;index=0;},0,16);
        Fill(x-4,y+56,w+8,131,celadon);
        string acute=p.Act==Work.Heal?(p.SevereWound?"重伤":"养伤")+" · 尚余 "+World.MonthsLeft(p.Until,world.Tick):"无新伤";
        T(end-8,y+83,acute,15,p.Act==Work.Heal?red:mute,240,2);
        if(p.Disability is {} injury){
            T(x+9,y+84,"伤残 · "+injury.Title,18,red,178,0,true);
            T(x+9,y+111,Date(injury.Since)+"  "+injury.Cause,16,ink,w-18);
            T(x+9,y+140,$"基础伤害 −{world.I("disabilityLoss")}%    {injury.Penalty} −{world.InjuryLoss(injury):0.#}%",16,red,w-18);
            string care=injury.Adapted?"调养已满，部位影响减半":$"已静养 {injury.Months} / {injury.Therapy} 月";
            T(x+9,y+169,care+"  ·  复原丹可根治",16,jade,w-18);
            if(ProfileHover(x,y+56,w,131))
                ProfileNote(injury.Title,world.Place(injury.Site)+"，"+injury.Cause+"。养伤完毕后，小憩、打坐、静心可累计调养。基础伤害的减幅一直保留到根治。","复原丹只治旧患，普通伤势仍须调养。");
        }else{
            T(x+9,y+84,"未留伤残",18,jade,164,0,true);
            T(x+9,y+122,"重伤幸存，可能留下经脉、肺腑或腿筋旧患。",16,ink,w-18);
            T(x+9,y+157,"普通伤势随调养痊愈，伤残需复原丹根治。",16,mute,w-18);
        }
        // Death-only rows come from this person's own facts. They cannot expose a hidden killer or a remote witness.
        var cases=p.Ties?.Cases?.Where(d=>d.Proof!=null).OrderByDescending(d=>d.Active&&world.Get(d.Target)!=null).ToArray()??[];
        var seen=cases.Select(d=>d.Proof!.Victim).ToHashSet();
        var news=p.History.AsEnumerable().Reverse().Where(f=>f.Type is Deed.Grief or Deed.Bereaved&&seen.Add(f.Other)).ToArray();
        int n=cases.Length+news.Length;
        T(x,y+218,"故人与证言",19,ink,169,0,true);
        T(end,y+218,$"有据 {cases.Length} 桩   ·   仅闻死讯 {news.Length} 人",15,mute,w-155,2);
        Line(x,y+230,w,line);
        if(n==0){
            T(DetailCenter,y+314,"尚未听闻亲友离世。",18,ink,w,1);
            T(DetailCenter,y+352,"亲见或获可信目击者相告，才可认凶。",16,mute,w,1);return;
        }
        Pager(n,2,DetailCenter,826);
        for(int i=0;i<2&&index*2+i<n;i++){
            int row=index*2+i,top=y+240+i*105;
            if(row>=cases.Length){
                var fact=news[row-cases.Length];
                T(x,top+22,world.Who(fact.Other)+"  ·  仅闻死讯",18,ink,w,0,true);
                T(x,top+51,Date(fact.Tick)+"   "+fact.Text,15,mute,w);
                T(x,top+79,"没有亲见或可信的指认，不能据此寻仇。",16,mute,w);
            }else{
                var d=cases[row];var proof=d.Proof!;
                bool living=world.Get(d.Target)!=null,open=living&&d.Active;
                string status=d.Active&&!living?"仇家已故":d.Status;
                T(x,top+22,proof.Relation+" "+world.Who(proof.Victim)+"  ·  "+world.Place(d.Site),18,open?red:ink,w-94,0,true);
                T(end,top+22,status,16,open?red:jade,94,2);
                T(x,top+49,"指认 "+world.Who(d.Target)+"    "+world.EvidenceSource(proof),16,ink,w);
                T(x,top+78,Date(d.Known)+" 知情",15,mute,205);
                if(open&&world.IsPossessed(p)&&!p.Child){
                    Btn(end-195,top+55,92,34,"放下",()=>FateDecision(p,d,false),0,16);
                    Btn(end-93,top+55,93,34,"寻仇",()=>FateDecision(p,d,true),2,16);
                }else T(end,top+78,open?"附身后可放下或寻仇":d.Active?"无从追索":Date(d.Closed)+" 了结",15,mute,223,2);
                if(ProfileHover(x,top,w,51))
                    ProfileNote(d.Title,Date(d.Origin)+"，"+proof.Relation+world.Who(proof.Victim)+"在"+world.Place(d.Site)+"被"+world.Who(d.Target)+"击杀。",world.EvidenceSource(proof)+" · "+Date(d.Known)+"知情");
            }
            if(i==0&&row+1<n)Line(x,top+96,w,line);
        }
    }
    string BloodSummary(Actor p,int target){
        var matters=p.Ties!.Cases!.Where(d=>d.Proof!=null&&d.Active&&d.Target==target).ToArray();
        return world.FeudDetail(p,matters[0])+(matters.Length>1?" 等"+matters.Length+"桩":"");
    }
}
