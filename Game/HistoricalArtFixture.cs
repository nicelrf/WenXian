using static WenXian.Sim.Lore;
using static WenXian.Sim.Skill;

namespace WenXian.Sim;

public sealed partial class World {
    // Scripted regression scenarios exercise legacy percentage effects and combat school scrolls.
    // Keep those fixtures independent of the live insight rules and their available realms.
    internal bool SeedHistoricalArt(Actor a,bool movement=false){
        if(a.Child||Get(a.Id)!=a||movement&&a.Trips==0)return false;
        var land=Sites[a.Site];
        int kind=movement?1:a.Trips>=3&&Chance(55)?1:a.Links.Count>=3&&a.History.Any(e=>e.Type==Deed.Meet)&&Chance(50)?3:a.History.Any(e=>e.Type==Deed.Injured)?2:0;
        string motive=kind switch{1=>"游历山河",2=>"历险养伤",3=>"与友论道",_=>"凝神体悟"};
        string[] roots=kind switch{
            1=>["凌波","御风","流云","逐影","蹑空","行远"],2=>["护脉","守元","避尘","照身","归心","回澜"],
            3=>["同心","和弦","问道","知音","闻笙","清言"],_=>["凝真","洗髓","澄明","归元","抱朴","观心"]
        };
        string[] endings=["篇","诀","法","经","录","真解"];
        int up=Stacks[a.Type][Pick(2)]-'0',down=Pick(8);
        if(up==down)down=(up+1)%8;
        int low=I("costMin"),high=Math.Max(low,I("costMax"));
        var law=new Law{Id=Laws.Count,Site=a.Site,Author=a.Id,Kind=kind,Born=Tick,Up=up,Down=down,Grade=Grade.Yellow,
            Power=I("weak")+Pick(Math.Max(0,I("strong")-I("weak"))+1),Cost=low+(int)Math.Round((2*Pick(high-low+1)+(high-low)*a.Values[down]/100d)/3),
            Need=Math.Min(a.Rank,Pick(3)),Origin=motive,
            Condition=kind switch{0 when a.Trips>0&&a.Site==a.Home=>LawCondition.Home,1=>LawCondition.Travel,
                2 when a.Trips>0=>LawCondition.Travel,3=>LawCondition.Contact,_=>LawCondition.Any}};
        law.Name=land.Name[..2]+roots[Pick(roots.Length)]+endings[(a.Type+law.Id)%endings.Length];
        if(movement||a.Path==Discipline.None)law.Skills=[(Skill)kind];
        else{
            int roll=Pick(100),heaven=I("heavenArt"),earth=I("earthArt"),black=I("blackArt");
            law.School=a.Path;
            law.Grade=roll<heaven?Grade.Heaven:roll<heaven+earth?Grade.Earth:roll<heaven+earth+black?Grade.Black:Grade.Yellow;
            law.Need=Math.Min(a.Rank,Math.Max(1,(int)law.Grade-1));
            law.Skills=new Skill[(int)law.Grade];
            var first=law.Skills[0]=a.Path switch{
                Discipline.Spirit=>CallPack,Discipline.Body=>law.Grade>=Grade.Earth?Quake:Pick(2)==0?Fist:Charge,
                _=>law.Basic?Pick(2)==0?Fireball:IceNeedle:law.Grade>=Grade.Earth?Inferno:Lightning
            };
            var pool=Extras(law.School).Where(skill=>skill!=King||law.Grade>=Grade.Earth).ToList();
            for(int i=1;i<law.Skills.Length;i++){
                int pick=Pick(pool.Count);law.Skills[i]=pool[pick];pool.RemoveAt(pick);
            }
            string theme=first switch{Fireball=>"赤焰",IceNeedle=>"凝冰",Lightning=>"引雷",Inferno=>"焚天",
                CallPack=>law.Skills.Contains(King)?"啸月":"御狼",Charge=>"破阵",Quake=>"撼岳",_=>"崩拳"};
            law.Name=law.Name[..4]+theme+law.Name[4..];
        }
        if(Laws.Any(other=>other.Name==law.Name))law.Name=a.Name+law.Name;
        law.InitialPower=law.Power;law.InitialCost=law.Cost;
        Laws.Add(law);Study(a,law,Succession.Founder);Change(a,14);
        FactOf(a,Deed.Create,"受天道启发，"+motive+"，于"+Place(a.Site)+"悟出《"+law.Name+"》",art:law.Id,major:true);
        TurningPoint(a,VoiceTopic.Created,law.Name);
        return true;
    }
}
