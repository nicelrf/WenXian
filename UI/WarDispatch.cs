using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    bool showWarAid;
    int otherWarPage;
    void SwitchWarRoll(bool aid){
        if(aid==showWarAid)return;
        (index,otherWarPage)=(otherWarPage,index);
        showWarAid=aid;
    }

    // An active pursuit is one shared record, usually owned by the runner.
    Duel? InThisWar(Campaign c,int id)=>world.Get(id)?.Encounter is {} d&&d.CampaignId==c.Id?d:null;
    string PursuitRole(Duel d,int id){
        int peer=d.First==id?d.Second:d.First;
        return (d.Chase?.Airborne==true?d.Stage(id)+" ":d.Winner==id?"追击 ":"奔逃，避开 ")+Short(world.Who(peer),6);
    }
    string CurrentDuty(Actor p){
        if(p.RestAfterEscape>0)return "撤离";
        if(p.Encounter is {Unit:{} unit} d){
            if(d.Chase!=null)return d.Stage(p.Id);
            return unit.Fleeing?"撤离":unit.Escaped?"脱身":unit.Support!=0?"支援":"交锋";
        }
        if(p.Encounter is {} duel)return duel.Chase!=null?duel.Stage(p.Id):"交锋";
        if(world.Campaigns.Find(c=>c.Marching(p.Id)) is {} war)return MarchState(war,p.Id);
        return p.Action();
    }
    void WarAidRoll(Campaign c,Sect a,Sect b){
        Pager(Math.Max(c.SideA.Count,c.SideB.Count),6,868,710);
        void Roll(int x,Sect sect,List<int> ids){
            int y=384;
            foreach(int id in ids.Skip(index*6).Take(6)){
                var p=world.Get(id);
                string role=c.HomeCourt(id)!=sect.Id?c.Attacks(c.HomeCourt(id))?"协攻":c.Aid[c.HomeCourt(id)].Protection?"护山":"盟援":p==null?"":sect.Leader==id?"掌门":sect.Elders.Contains(id)?"长老":"弟子";
                if((p!=null||world.Traceable(id))&&Hit(x,y,322,48,()=>Select(id))){
                    Fill(x,y,322,48,celadon);ArchivePersonHint(id);
                }
                T(x+13,y+31,Short(world.Who(id),6),19,p==null?mute:ink,126,0,true);
                T(x+148,y+30,role,16,mute,66);
                T(x+218,y+30,p==null?"已故":Short(CurrentDuty(p),6),16,p==null||p.Encounter?.Unit?.Fleeing==true?red:jade,114);
                if(InThisWar(c,id) is {} fight)Btn(x+335,y+6,85,35,"观战",()=>ReadFight(fight));
                Line(x,y+49,425,line);y+=50;
            }
        }
        Roll(431,a,c.SideA);Roll(885,b,c.SideB);
    }
}
