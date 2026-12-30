using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    readonly List<Actor> companions=[];
    int choosingTerms,giftRecipient,giftPage;

    bool DirectKeys=>view==Page.Game&&!placing&&!compassOpen&&!EditingStones&&!Arena&&world.PossessedId!=0&&
        GetViewport().GuiGetFocusOwner() is not LineEdit&&world.Get(world.PossessedId) is {Child:false} p&&
        world.OnMap(p)==current&&!Input.IsKeyPressed(Key.Alt)&&!Input.IsKeyPressed(Key.Ctrl)&&!Input.IsKeyPressed(Key.Meta);
    void OpenCompany(Actor p,Actor? contact=null){
        int keep=view==Page.Possession&&sub!=0?visitId:0;
        ChooseControl(p);
        sub=2;
        visitId=contact?.Id??(keep!=0?keep:world.ControlRequest(p)?.Id??p.Plan?.Host??visitId);
        if(visitId==p.Id&&p.Plan is {} note)visitId=note.Guest;
        FindControlPeople(p,"");
    }
    void CompanyActions(Actor p,Actor? q){
        void Row(int y,params (string title,Action action,int look)[] options){
            int span=648/options.Length;
            for(int i=0;i<options.Length;i++)
                Btn(637+i*span,y,span-9,43,options[i].title,options[i].action,options[i].look,17);
        }
        void Result(string reason,string success){
            if(reason=="")FocusControl(p);
            OrderResult(reason,success);
        }
        if(q!=null){
            if(giftRecipient==q.Id){
                var options=world.ControlGiftOptions(q);
                T(643,391,"赠礼给"+q.Name,23,jade,438,0,true);
                Btn(1148,365,126,43,"返回同行",()=>giftRecipient=0);
                if(options.Length==0)T(960,536,"当前没有对方用得上的余物。",18,mute,615,1);
                const int pageSize=5;
                giftPage=Math.Min(giftPage,Math.Max(0,(options.Length-1)/pageSize));
                for(int i=0;i<pageSize&&giftPage*pageSize+i<options.Length;i++){
                    string gift=options[giftPage*pageSize+i];
                    int y=425+i*53;
                    T(654,y+29,gift,17,ink,349);
                    Btn(1012,y,117,39,"直接赠送",()=>Result(world.ControlContact(q,"当面赠礼",gift),"已赠予"+q.Name+" · "+gift),1,16);
                    Btn(1140,y,122,39,"邀约赠礼",()=>Result(world.ControlOuting(OutingKind.Gift,[q],gift:gift),"已相邀当面赠礼"),0,16);
                    Line(648,y+47,620,line);
                }
                T(650,708,"直接赠送须当面。大限将至且来不及炼化时，可将未凑齐的筑基丹转赠亲友。",15,mute,616);
                Btn(649,730,149,40,"赠筑基丹",()=>Ask("将未凑齐的筑基丹转赠"+q.Name+"？",()=>Result(world.ControlContact(q,"赠筑基丹"),"已赠筑基丹")),0,17);
                if(giftPage>0)Btn(811,730,105,37,"上一页",()=>giftPage--);
                if((giftPage+1)*pageSize<options.Length)Btn(1007,730,105,37,"下一页",()=>giftPage++);
                return;
            }
            void Invite(OutingKind kind){
                Actor[] group=companions.Count>0?[..companions]:kind==OutingKind.Raid?[]:[q];
                if(kind==OutingKind.Mountain){OpenMountainGateList(invitees:group);return;}
                Result(world.ControlOuting(kind,group,kind==OutingKind.Raid?q:null),"邀约已发，等候回音");
            }
            void PickCompanion(){
                if(companions.Remove(q))return;
                if(companions.Count+1>=world.I("outingSize")){Notice("已达同行人数上限");return;}
                companions.Add(q);
            }
            T(643,372,companions.Count==0?"同行 · 默认只邀此人，也可先逐一选入同伴":"拟邀 · "+string.Join("、",companions.Select(t=>t.Name)),17,jade,625,0,true);
            (string title,Action action,int look) pick=(companions.Contains(q)?"移出同伴":"选入同伴",PickCompanion,companions.Contains(q)?1:0);
            (string title,Action action,int look) ramble=("邀游山",()=>Invite(OutingKind.Ramble),0),treasure=("取遗物",()=>Invite(OutingKind.Treasure),0);
            if(World.FairsEnabled)Row(386,pick,ramble,("同赶集",()=>Invite(OutingKind.Market),0),treasure);
            else if(world.MountainGates.Count>0)Row(386,pick,ramble,treasure,("结伴入山",()=>Invite(OutingKind.Mountain),1));
            else Row(386,pick,ramble,treasure);
            if(choosingTerms==q.Id){
                Row(438,("约好共享",()=>Result(world.ControlJoint(q,true),"已邀共探 · 约好共享"),1),
                    ("各凭本事",()=>Result(world.ControlJoint(q,true,false),"已邀共探 · 各凭本事"),0),
                    ("取消",()=>choosingTerms=0,0));
            }else Row(438,("召徒归门",()=>Result(world.ControlJoint(q),"已发出召令"),0),
                ("共探遗法",()=>choosingTerms=q.Id,0),
                ("合抢此人",()=>{
                    if(companions.Count==0||companions.Contains(q)){Notice("先选入帮手，再从左侧另选宝主");return;}
                    Ask("邀"+string.Join("、",companions.Select(t=>t.Name))+"合力夺取"+q.Name+"的宝物？有伤亡风险，得手须付帮手酬劳。",()=>Invite(OutingKind.Raid));
                },2));
            Btn(637,484,147,27,"当面赠礼",()=>{giftRecipient=q.Id;giftPage=0;},0,15);
            Btn(793,484,147,27,"引荐入宗",()=>Result(world.ControlOuting(OutingKind.Sect,[q]),"已发出引荐邀约"),0,15);
            var group=q.Party?.PendingGuest==p.Id?q.Party:null;
            bool agree=group!=null||p.Incoming is {Depart:0} letter&&letter.Guest==q.Id&&world.Control!.AwaitReply>world.Tick;
            bool relic=p.Plan is {Purpose:Work.Invite} plan&&q.Plan==plan&&!agree;
            bool help=world.ControlRequest(p)==q&&!agree;
            string message=choosingTerms==q.Id?"选择与"+q.Name+"的约定。途中仍能决定本人先悟后是否分享。":
                agree?q.Name+"相邀 · "+(group?.Title??(p.Incoming!.Purpose==Work.Summon?"师门相召":"共探遗法"))+
                " · 余"+World.MonthsLeft(group?.Deadline??world.Control!.AwaitReply,world.Tick):
                relic?World.Agreement(p.Plan!.Terms)+" · 若本人先悟，"+(world.Control!.KeepRelic?"独留":"分给同伴"):
                help?q.Name+(q.Act==Work.Heal?"负伤求救":"遭劫，是否赶去相助"):
                companions.Count>0?"合抢时，先选入帮手，再从左侧另选一名宝主。":"召徒、共探、化解和求援只对左侧当前选中者生效";
            T(643,526,message,15,mute,630);
            if(agree)Row(532,("应约",()=>Result(world.ControlAnswer(q),"已应约"),1),("婉拒",()=>Result(world.ControlAnswer(q,false),"已婉拒"),0));
            else if(relic)Row(532,("若先悟 · 分享",()=>Result(world.ControlSocial(q,Work.Share),"先悟则分享"),1),
                ("若先悟 · 独留",()=>Ask("若先参悟，决定独留？违约可能结怨。",()=>Result(world.ControlSocial(q,Work.Hoard),"先悟则独留")),2));
            else if(help)Row(532,("立即驰援",()=>Result(world.ControlRespond(q),"已应援"),1),("婉拒",()=>Result(world.ControlRespond(q,false),"未应此援"),0));
            else Row(532,("向此人求助",()=>Result(world.ControlPlea(q),"已传讯求救"),0),("赶去救援",()=>Result(world.ControlRespond(q),"已应援"),0),
                ("化解旧怨",()=>{
                    if(world.ControlDispute(p,q) is not {} d){Notice("没有可化解的旧怨，血仇另议");return;}
                    Ask("不再追究"+q.Name+"当年「"+d.Title+"」一事？",()=>Result(world.ControlSocial(q,Work.Reconcile),"已放下旧怨"));
                },0));
        }
        var war=world.MemberOf(p) is {} s?world.WarOf(s):null;
        T(643,611,war==null?"本宗暂无战事":world.WarPhase(war)+" · "+world.Place(war.Site)+(war.Contains(p.Id)?" · 已在名册":""),17,jade,628,0,true);
        Row(628,("传讯求援",()=>Result(world.ControlPlea(),"已传讯求援"),0),
            (war?.Contains(p.Id)==true?"查看战事":"本宗参战",()=>{
                if(war==null){Notice("本宗当前没有参战");return;}
                if(war.Contains(p.Id)){OpenWars();return;}
                Ask("报名参加本宗战事，亲赴"+world.Place(war.Site)+"？战败可能受伤或身故。",()=>Result(world.ControlEnlist(),"已入出征名册"));
            },war!=null?1:0),
            ("停步辞别",()=>Result(world.ControlStop(),"已停下"),0));
        T(643,705,"同行须等回音。援手亲赴现场，战斗结束后不再入阵。",15,mute,628);
        Btn(637,737,207,46,"药庐",()=>{FocusControl(p);OpenMedicine(p);});
        Btn(853,737,207,46,"血仇与伤残",()=>{FocusControl(p);OpenFate();});
        if(world.GreatWildMap>=0)Btn(1069,737,207,46,"十万大山   Y",OpenGreatWild);
    }
}
