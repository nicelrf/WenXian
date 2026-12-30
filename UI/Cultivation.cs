using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    static string Phase(Actor p)=>p.Devil?"入魔失控":p.DarkPath?"神志已清":p.Scar?"已脱魔道":p.Stress>70?"心绪不宁":"道心平稳";

    void CultivationPage(Actor p){
        Panel(116,50,1208,800);
        Fill(125,59,1190,103,paperInset);
        SealText(157,108,"兼修与心魔",38,jade);
        T(364,104,p.Name+"   /   "+world.RealmName(p),21,ink,416);
        T(159,139,"主修全效，两辅各取 "+world.C("sub")+"%。同类按贡献递减，人法冲突与法法冲突另算。",16,mute,806);
        Btn(1190,88,87,40,"返回",Back,4);

        for(int slot=0;slot<3;slot++)PracticeCard(p,slot,157+slot*380,187);
        Line(158,500,1126,line);
        T(161,546,"心魔压力",25,ink,-1,0,true);
        bool danger=p.DarkPath||p.Stress>70;
        T(319,546,Phase(p),19,danger?red:jade);
        T(674,546,$"{p.Stress:0.0} / 100",21,danger?red:jade,140,2);
        Bar(161,565,513,(float)p.Stress/100,danger?red:jade);
        for(int i=0;i<3;i++){
            int step=i==0?world.I("releaseStress"):i==1?world.I("lucidStress"):70;
            Fill(161+513*step/100,561,1,14,ink);
        }
        double annual=world.StressRate(p);
        var rate=p.Arts.Count==0||annual<0&&p.Stress==0?0:annual;
        T(161,610,$"按当前状态每年  {rate:+0.###;-0.###;0} 点",18,rate>0?red:jade);
        T(675,610,p.Act==Work.Calm?"静心中 · 冲突暂缓":p.Act==Work.Retreat?$"闭关压力 ×{world.C("retreatStrain")/100:0.##}":
            p.Scar?$"旧患压力 ×{world.C("scarRate")/100:0.##}":"逐月结算",16,mute,185,2);
        string detail=p.Devil?$"压力低于 {world.I("lucidStress")} 点恢复清醒。\n失控时优先自救，静心期间不积累冲突。":
            p.DarkPath?$"压力不高于 {world.I("releaseStress")} 点，连续 {world.I("releaseMonths")} 个月可脱离魔道。\n已稳定 {p.SteadyMonths} 个月。超过此线重新计时。":
            p.Scar?$"旧患仍在，冲突压力按 {world.I("scarRate")}% 计算。\n再次积满 100 点会复发。":
            "超过 70 点会拖慢修行，满 100 点入魔。\n静心或停运相冲的功法可减轻压力。";
        Paragraph(161,648,detail,16,31,2,mute);
        Fill(714,528,1,162,line);
        T(751,546,"诸法相冲",25,ink,-1,0,true);
        T(1279,546,"每对仅计一次  ·  点 / 年",16,mute,274,2);
        int n=0;
        for(int i=0;i<p.Slots;i++)for(int j=i+1;j<p.Slots;j++){
            var f=world.Laws[p.Arts[i]];var g=world.Laws[p.Arts[j]];
            double pair=world.PairStrain(p,f,g)*world.StrainScale(p);
            int y=588+n++*41;
            T(752,y,f.Name+"  ×  "+g.Name,17,ink,355);
            bool active=f.Active(p)&&g.Active(p);
            T(1279,y,!active?"未同运":!World.Opposed(f,g)?"相安":$"相冲   +{pair:0.###}",17,pair>0?red:mute,165,2);
        }
        if(n==0)T(752,595,"须同时运转两门功法，才可能彼此相冲。",17,mute);
        Line(158,707,1126,line);
        Span<int> axes=stackalloc int[8];world.DecisionAxes(p,axes);
        T(162,752,"人格八维",22,jade,-1,0,true);
        T(162,790,"原值 → 运功后",15,mute);
        for(int i=0;i<8;i++){
            int x=346+i*119;int basis=p.Values[i];
            T(x,751,qualities[i],18,ink);
            T(x+46,751,Dims[i],15,mute);
            T(x,787,$"{basis} → {axes[i]}",16,axes[i]>basis?jade:axes[i]<basis?red:mute);
            Bar(x,800,94,axes[i]/100f,axes[i]<basis?red:jade);
        }
    }
    void PracticeCard(Actor p,int slot,int x,int y){
        string title=slot==0?"主修":slot==1?"辅修一":"辅修二";
        const int width=366;
        Fill(x,y,width,290,paperInset);Border(x,y,width,290,line);
        if(slot>=p.Arts.Count){
            T(x+width/2,y+126,title+"待定",23,mute,260,1,true);
            T(x+width/2,y+168,(p.Studies!=null||p.Act==Work.Learn)&&slot==p.Arts.Count?"正在研习，学成后入谱":"可自悟、受业或寻访遗迹",16,mute,303,1);
            return;
        }
        var f=world.Laws[p.Arts[slot]];
        bool paused=p.Suspended?.Contains(f.Id)==true,active=f.Active(p);
        Span<Contribution> rows=stackalloc Contribution[3];
        double total=f.HasFixedGain?world.Contributions(p,f.Attribute,rows):world.Contributions(p,f.Kind,rows)*100;
        string Amount(double value)=>f.HasFixedGain?World.ArtAmount(value):$"{value:0.####}%";
        Contribution own=default;
        foreach(var r in rows)if(r.Order!=0&&r.Id==f.Id)own=r;
        Fill(x+1,y+1,width-2,55,active?(slot==0?paperInset:celadon):paperInset);
        Fill(x+14,y+12,65,32,slot==0?red:jade);
        T(x+46,y+34,title,16,white,64,1);
        T(x+94,y+36,f.Name,21,active?(slot==0?jade:ink):mute,200,0,true);
        Btn(x+294,y+12,58,32,"谱系",()=>SeeLaw(f,p.Id),0,15);
        T(x+17,y+92,f.BenefitText,18,ink,179);
        T(x+346,y+92,$"实得 +{Amount(own.Net)}",18,active?jade:mute,158,2);
        T(x+17,y+126,paused?"已停运，仍保留传法资格":!active?"未生效，需"+f.Requirement:own.Order==0?"辅修取效为零":
            $"取效 {Amount(own.Slotted)}   ×   同类第{CN(own.Order)}项保留 {own.Retained:0.##}%",16,mute,336);
        T(x+17,y+157,$"同类合计 +{Amount(total)}",16,jade,176);
        T(x+346,y+157,active?"条件 · "+f.Requirement:"",15,mute,158,2);
        Line(x+17,y+174,width-34,line);
        if(f.HasFixedGain)T(x+17,y+201,f.Category,16,ink,208);
        else{
            double stress=world.PersonalStrain(p,f)*world.StrainScale(p);
            T(x+17,y+201,$"抑制 {Dims[f.Down]} {p.Values[f.Down]}  ·  代价 {f.Cost}%",16,ink,208);
            T(x+346,y+201,$"+{stress:0.###} 点/年",16,stress>0?red:mute,124,2);
        }
        if(slot>0)Btn(x+17,y+232,153,38,"改为主修",()=>{
            world.EquipArt(p,f.Id,0);
        });
        else T(x+18,y+257,"主修取效 100%",16,mute);
        Btn(x+191,y+232,156,38,paused?"恢复运转":"停运此法",()=>world.SetActive(p,f.Id,paused),paused?1:0);
    }
}
