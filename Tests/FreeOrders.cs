using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckFreeOrders(Rules rules,Action<bool,string> check){
        const int n=64,mid=32*n+32;
        Region OpenField(int seed){
            var map=Region.Generate(seed,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
            foreach(var (lo,hi) in TerrainBrush.Rows(map,mid,20))
                for(int k=lo;k<=hi;k++)map.SuppressedTrees.Add(k);
            return map;
        }
        World New(int seed=418){
            return new(seed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["insight"]=0,["sectChance"]=0,
                ["shopChance"]=0,["artisanRate"]=0,["take"]=100,["rounds"]=8,["duelForce"]=1,["evadeWill"]=0},[OpenField(seed)]);
        }
        static Actor Add(World w,int offset=0){
            var a=w.SpawnAt(0,mid+offset,new BirthPlan{Roots=1});
            a.Until=a.Shop.Next=10*Year;a.Stones=100;return a;
        }
        void Ok(string error,string task)=>check(error=="",task+(error==""?"":" · "+error));
        World Copy(World w,string task){
            var c=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(w)==Storage.Hash(c),task+"读回一致");return c;
        }
        void Finish(World w,Func<bool> done,string task,int limit=3000){
            var copy=Copy(w,task);
            for(int i=0;i<limit&&!done();i++)w.Advance(1);
            check(done(),task+"结束 · "+w.ControlStatus());
            copy.Advance(w.Tick-copy.Tick);
            check(Storage.Hash(w)==Storage.Hash(copy),task+"续推一致");
        }
        static void Friends(World w,Actor a,Actor b){
            a.PreviouslyMet(b);w.Link(a,b).Like=w.Link(b,a).Like=95;w.Attune(b,Keep,1);
        }
        {
            var w=New();var a=Add(w);var b=Add(w,2);var c=Add(w,12);
            a.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="善良")];
            b.Stones=0;
            check(w.Challenge(a,b,DuelMotive.Attack)==null&&w.Possess(a),"自由攻击只由附身发起");
            check(w.PlayerChallenge(a,c,DuelMotive.Attack)!=""&&w.PlayerChallenge(a,a,DuelMotive.Attack)!="","不可远程开战或自击");
            check(w.PlayerChallenge(a,b,DuelMotive.Wealth)!=""&&w.PlayerChallenge(a,b,DuelMotive.Blood)!=""&&
                w.PlayerChallenge(a,b,DuelMotive.Assault)!="","不冒用劫财、血仇或心魔突袭");
            Ok(w.PlayerChallenge(a,b,DuelMotive.Attack),"善良修士可主动攻击身无分文的陌生人");
            check(a.Encounter is {Motive:DuelMotive.Attack,Relief:null,BloodVictim:0,Live:not null},"私斗无虚构证言及劫财分账");
            w.Advance(9);check(a.Encounter?.Live is {} live&&live.A.Casts==0&&(live.B.Cast!=null||live.B.Casts>0),"玩家待命，对方能还手");
            Ok(w.PlayerStrike(a,b.X,b.Y),"手动出招");
            var clone=Copy(w,"私斗备招");w.Advance(18);clone.Advance(18);
            check(Storage.Hash(w)==Storage.Hash(clone)&&a.Encounter?.Live?.A.Casts==1,"私斗实招消耗与读档一致");
            Ok(w.PlayerWithdraw(a),"私斗主动撤离");
            Finish(w,()=>a.Encounter==null,"撤离");
            check(w.PrivateDuels==1&&w.Assaults==0&&w.Raids==0&&w.Feuds==0&&w.Duels[^1].Chase==null&&b.Stones==0&&
                b.Ties?.Cases?.Any(d=>d.Cause==Offense.Assault&&d.Target==a.Id)==true,"私斗结怨，不扣财、不追杀撤离者");
            check(a.History.Any(h=>h.Text.Contains("主动攻击"))&&b.History.Any(h=>h.Text.Contains("遭"+a.Name+"攻击")),"双方生平记明攻守");
            Copy(w,"私斗结束");
        }
        foreach(bool pursue in new[]{false,true}){
            // Isolate the pursuit order from randomly blocked escape routes.
            // Give both actors a valid starting site for their actual foot.
            var field=OpenField(3871);
            var w=new World(3871,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["evadeWill"]=0,["duelForce"]=100,["fleePace"]=10
            },[field]);
            var a=w.SpawnAt(0,field.CellAt(0,0));var b=w.SpawnAt(0,field.CellAt(114,0));a.Until=b.Until=Year;
            a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=114;
            a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
            a.Bag.Papers.Clear();b.Bag.Papers.Clear();b.Bag.Gear[0].Ready=Month;b.Stones=500;
            a.Bag.AddPaper(Design.Thunder,0,0);w.RefreshOffers(a);w.RefreshOffers(b);w.Possess(a);
            Ok(w.PlayerChallenge(a,b,DuelMotive.Attack),"主动私斗");
            Ok(w.PlayerPursue(a,pursue),"选择是否追击");
            check(w.PlayerPursuing(a)==pursue,"追击意愿与指令一致");
            Ok(w.PlayerStrike(a,b.X,b.Y,Array.IndexOf(w.PlayerAttacks(a),"落雷符")),"以落雷符制胜");
            Finish(w,()=>a.Encounter?.Live==null,"私斗决胜");
            var verdict=a.Encounter??w.Duels[^1];
            check(verdict.Winner==a.Id&&a.Bag.Papers.Count==0,
                $"落雷符击败守方 · {verdict.Result} · 追击 {pursue}");
            if(pursue){
                check(a.Encounter?.Chase!=null,"战败后按令追击 · "+verdict.Result);
                Finish(w,()=>a.Encounter==null,"私斗追逃");
                check(w.Chases==1&&w.DuelDeaths==1&&w.Past[b.Id].Killer==a.Id,"追及对手，留下真实死因与凶手");
            }else check(b.Stones==500&&w.Chases==0&&w.Get(b.Id)==b,"放过败者，不强取财物");
            check(w.PrivateDuels==1&&w.Raids==0&&w.Duels[^1].Winner==a.Id,"私斗获胜单独计数");
            Copy(w,"私斗结算");
        }
        {
            var w=New();var a=Add(w);var b=Add(w,2);
            check(w.Send(b,w.Locate(0,mid+7),false)&&w.Possess(a),"行路拦截准备");
            w.Advance(3);var motion=w.MotionAt(b);
            a.DuelReady=w.Tick+1;
            check(w.PlayerChallenge(a,b,DuelMotive.Attack)!=""&&b.Moving,"发起者尚在休整，不中断对方行程");
            a.DuelReady=0;
            Ok(w.PlayerChallenge(a,b,DuelMotive.Attack),"拦截普通地面行者");
            check(!b.Moving&&b.X==motion.X&&b.Y==motion.Y,"原地接敌，不瞬移");
            Copy(w,"行路拦截");
        }
        {
            var w=New();var a=Add(w);w.Possess(a);
            Ok(w.ControlDaily("收敛气息"),"收敛气息");check(a.Hidden,"隐匿生效");
            Ok(w.ControlDaily("显露气息"),"显露气息");
            int at=a.Site;Ok(w.ControlDaily("近郊漫步"),"近郊漫步");
            Finish(w,()=>a.Act==Rejoin,"漫步折返");Finish(w,()=>!a.Moving,"返回原地");check(a.Site==at,"往返落脚正确");
            Ok(w.ControlDaily("四方云游"),"云游出发");Finish(w,()=>!a.Moving,"独自云游");
            check(w.ControlDaily("离宗")!=""&&w.ControlDaily("寻徒")!=""&&w.ControlDaily("照料灵狼")!="","散修无师业灵契不得虚构");
        }
        {
            var w=New();var a=Add(w);var dead=Add(w,3);w.Die(dead,"寿尽");w.Possess(a);
            Ok(w.ControlDaily("寻遗物"),"独自寻遗物");
            var cancel=Copy(w,"寻物途中");Ok(cancel.ControlStop(),"中止寻物");
            check(cancel.Control!.Trip==SoloTrip.Travel&&cancel.Estates.Count==1,"停步不取走遗物");
            Finish(w,()=>!a.Moving,"寻遗物");
            check(a.Stones==200&&w.Estates.Count==0,"实地取得一次遗物");
        }
        {
            var w=New();var a=Add(w);var dead=Add(w,3);w.SeedHistoricalArt(dead);w.Die(dead,"寿尽");w.Possess(a);
            Ok(w.ControlDaily("寻遗法"),"循迹访遗法");
            Finish(w,()=>!a.Moving,"探前人遗迹");
            check(a.Arts.Count==1&&w.Laws[^1].Holders==1,"抵达后承继遗法");
        }
        {
            var w=New();var a=Add(w);var map=w.Maps[0];map.Cells[mid+4]=3;map.ResetLand();
            var mine=w.AddOre(0,new Deposit(mid+4,mid+3,0,0));w.Possess(a);
            Ok(w.ControlDaily("寻找矿口"),"依见闻寻矿");Finish(w,()=>!a.Moving,"抵达矿口");
            check(a.Site==mine.Mouth&&w.ControlDaily("立旗共采")!="","抵达实地，散修不可替宗门立旗");
        }
        {
            var w=New();var a=Add(w);w.PlanPath(a,Discipline.Body);w.Promote(a,true);a.Stones=2000;
            check(w.FoundSect(a),"立宗");var sect=w.Leads(a)!;var b=Add(w,6);w.Register(sect,b,null);
            w.Possess(a);check(w.ControlDaily("离宗")!="","不得弃宗主之任");w.ReleasePossession();
            w.Possess(b);Ok(w.ControlDaily("离宗"),"弟子离宗");
            check(w.MemberOf(b)==null&&!sect.Roster.Contains(b.Id)&&b.LeftSectUntil>0,"门籍和自主求入期限同步");
            Copy(w,"离宗");
        }
        {
            var w=New();var a=Add(w);var b=Add(w,5);Friends(w,a,b);w.Possess(a);
            check(w.ControlTalk(b)!=""&&w.ControlContact(b,"当面赠礼","符")!="","相隔数里不能论道或当面赠礼");
            w.ObserveField(a,privateOnly:true);b.Sights.Clear();
            Ok(w.ControlContact(b,"告知见闻"),"向远方好友传讯");
            check(b.Sights.Count==0&&w.FieldMail.Count==1&&w.ControlContact(b,"告知见闻")!="","传讯有路程，不重复寄送");
            Ok(w.ControlContact(b,"传讯拜访"),"发出拜帖");
            var cancel=Copy(w,"拜帖");Ok(cancel.ControlStop(),"撤销拜帖");
            check(cancel.Get(a.Id)!.Plan==null&&cancel.Get(b.Id)!.Plan==null,"取消同时解除双方等待");
            Finish(w,()=>a.Moving||a.Plan==null,"收取回复");
            check(a.Moving&&a.Act==Keep,"获得同意后出发");
            Finish(w,()=>!a.Moving,"如约到访");
            check(a.Site==b.Site&&a.Plan==null&&b.Plan==null&&a.History.Any(h=>h.Tag==FactTag.Visit)&&a.Party==null,"实地叙旧一次，不擅自邀游");
            Copy(w,"完成叙旧");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);w.PlanPath(b,Discipline.Body);w.Promote(b,true);
            w.Resent(a,b,Offense.Assault,w.Tick,b.Site,-1);w.Possess(a);
            Ok(w.ControlContact(b,"追问旧怨"),"主动当面追问高境修士");
            check(b.History.Any(h=>h.Type==Deed.Redress&&h.Other==a.Id)&&w.ControlDispute(a,b)==null,"对方自行决定是否道歉，本人不会因畏惧拒绝追问");
            Copy(w,"追问旧怨");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);Friends(w,a,b);
            a.Bag.AddPaper(Design.Fire,0,2,20);b.Bag.Papers.Clear();w.RefreshOffers(a);w.RefreshOffers(b);w.Possess(a);
            var gift=w.ControlGiftOptions(b).FirstOrDefault();
            check(gift!=null,"识别可当面赠送的余物");
            w.Attune(b,Keep,2);
            check(w.ControlContact(b,"当面赠礼",gift)!=""&&b.Bag.Papers.Count==0,"受赠者拒绝不扣物品");
            w.Attune(b,Keep,1);
            Ok(w.ControlContact(b,"当面赠礼",gift),"当面交付");
            check(b.Bag.Papers.Count==1&&w.ControlContact(b,"当面赠礼",gift)!="","不重复赠送");
            w.ObserveField(a,privateOnly:true);b.Sights.Clear();
            Ok(w.ControlContact(b,"告知见闻"),"分享本人已知灵地");
            check(b.Sights.Count==1,"对方当面得知灵地");
            Copy(w,"当面赠礼");
        }
        {
            var w=New();var a=Add(w);w.PlanPath(a,Discipline.Spirit);w.Promote(a,true);
            w.Possess(a);var pet=a.Wolves![0];pet.Health=.5;
            Ok(w.ControlDaily("照料灵狼"),"开始照料");
            var before=pet.Training;var copy=Copy(w,"照料灵狼");w.Advance(Month);copy.Advance(Month);
            check(pet.Health>.5&&pet.Training==before+1&&Storage.Hash(w)==Storage.Hash(copy),"按月恢复和历练，不可连点加速");
            Ok(w.ControlStop(),"停止照料");w.Advance(Month);check(pet.Training==before+1,"停止后不擅自继续");
        }
    }
}
