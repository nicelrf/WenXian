using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckGreeting(Rules rules,Action<bool,string> check){
        const int n=64,mid=32*n+32;
        (World w,Actor p,Actor q,int dest) Scene(bool reverse=false,bool river=false,bool stroll=false){
            var land=Enumerable.Repeat((byte)1,n*n).ToArray();
            if(river)for(int i=0;i<n;i++)land[i*n+35]=0;
            var m=Region.Generate(418,0,n,n,pixels:land);
            foreach(var (first,last) in TerrainBrush.Rows(m,mid,22))
                for(int k=first;k<=last;k++)m.SuppressedTrees.Add(k);
            World w=new(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["insight"]=0,
                ["shopChance"]=0,["risk"]=0,["artisanRate"]=0,["pace"]=3},[m]);
            Actor Add(int offset)=>w.SpawnAt(0,mid+offset,new BirthPlan{Roots=1});
            var firstActor=Add(reverse?6:0);var secondActor=Add(reverse?0:6);
            var (p,q)=reverse?(secondActor,firstActor):(firstActor,secondActor);
            int dest=w.Locate(0,mid+19);
            if(!w.Possess(p)||(stroll?w.GuideWalk(q,0,mid+19)!="":!w.Send(q,dest,true)))
                throw new Exception("招呼行人准备失败");
            w.Control!.TargetId=q.Id;
            w.Advance(3);
            return(w,p,q,dest);
        }
        World Read(World w,string step){
            var copy=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(copy)==Storage.Hash(w),"招呼存读 · "+step);
            return copy;
        }
        void Arrive(World w){
            for(int i=0;i<Year&&w.GreetingActive&&!w.GreetingReady;i++)w.Advance(1);
        }
        {
            var (w,p,q,dest)=Scene();
            var foot=w.MotionAt(q);
            var error=w.Greet(q,false);
            check(error==null&&!q.Moving&&p.Moving&&q.X==foot.X&&q.Y==foot.Y&&w.GreetingActive&&!w.GreetingReady,
                "J 先应声停在行人当前脚下，再自动走近"+(error==null?"":" · "+error));
            var copy=Read(w,"回应后走近中");
            Arrive(w);copy.Advance(w.Tick-copy.Tick);
            check(Storage.Hash(copy)==Storage.Hash(w)&&w.GreetingReady&&p.Site==q.Site&&!p.Moving&&
                CellsApart(p.X-q.X,p.Y-q.Y)<=2,"走近同一地点再开社交，逐刻与读档续推一致");
            w.TakeGreeting();check(!w.GreetingReady&&w.GreetingActive,"仅打开一次交往面板");
            check(Read(w,"交往面板中").GreetingReady,"读回后交往面板可重开");
            w.CancelGreeting();
            check(!w.GreetingActive&&q.Moving&&q.Target==dest&&q.X==foot.X&&q.Y==foot.Y,"关闭面板后行人继续原目的地");
            Read(w,"辞别复行");
        }
        foreach(bool reverse in new[]{false,true}){
            var (w,p,q,dest)=Scene(reverse);
            check(w.Greet(q,true)==null&&p.Moving&&!q.Moving,"O 走近赶路修士");
            Arrive(w);
            check(!w.GreetingActive&&w.PairedTalk(p,q),"O 抵达时双方开始论道");
            if(reverse)w.ReleasePossession();
            var copy=Read(w,"论道途中");
            w.Advance(3*Month);copy.Advance(3*Month);
            check(q.TalkWith==0&&q.Moving&&q.Target==dest&&p.Affinity(q.Id)>0&&Storage.Hash(copy)==Storage.Hash(w),
                "论道只结算一次，行人复行 · "+(reverse?"先生成行人且中途离身":"先生成附身者"));
            Read(w,"论道复行");
        }
        {
            var (w,p,q,dest)=Scene();
            w.Greet(q,false);Arrive(w);w.TakeGreeting();
            check(w.ControlTalk(q)==""&&w.PairedTalk(p,q)&&!w.GreetingActive,"J 面板选择论道时交给同一套双方行动");
            w.Advance(1);w.ControlStop();
            check(q.TalkWith==0&&q.Moving&&q.Target==dest,"玩家中断论道后行人恢复原程");
            Read(w,"中断论道复行");
        }
        {
            var (w,_,q,_)=Scene(stroll:true);
            double x=q.FromX,y=q.FromY;
            w.Advance(15);
            check(w.Greet(q,false)==null&&q.Act==Rest,"出门散步的行人也能应声驻足");
            w.CancelGreeting();
            check(q.Act==Stroll&&q.StrollOrigin!=null&&q.FromX!=x,"辞别后从脚下继续原定散步");
            var copy=Read(w,"散步中途复行");
            while(q.Act==Stroll&&w.Tick<Year)w.Advance(1);
            copy.Advance(w.Tick-copy.Tick);
            check(q.Act==Rejoin&&q.ToX==x&&q.ToY==y&&Storage.Hash(copy)==Storage.Hash(w),
                "散步折返仍认最初出发点");
            Read(w,"散步折返");
        }
        {
            var (w,p,q,dest)=Scene();
            w.Greet(q,false);w.Advance(2);
            var foot=w.MotionAt(p);
            w.CancelGreeting();
            check(!p.Moving&&p.X==foot.X&&p.Y==foot.Y&&q.Moving&&q.Target==dest&&!w.GreetingActive,
                "换目标或攻击取消接近，双方均从实脚位置继续");
        }
        {
            var (w,p,q,dest)=Scene();
            w.Greet(q,false);w.DirectX=1;w.Advance(1);w.DirectX=0;
            check(!w.GreetingActive&&!p.Moving&&q.Moving&&q.Target==dest,"方向键随时打断接近");
            w.Greet(q,false);w.ReleasePossession();
            check(!w.GreetingActive&&!p.Moving&&q.Moving&&q.Target==dest,"离身取消等候");
        }
        {
            var (w,p,q,dest)=Scene();
            var stationary=w.SpawnAt(0,mid+1,new BirthPlan{Roots=1});
            long before=stationary.Until;
            var foot=w.MotionAt(p);
            check(w.Greet(stationary,false)==null&&w.GreetingReady&&!p.Moving&&p.X==foot.X&&p.Y==foot.Y,
                "近处站定的修士回应后直接打开交往面板，不挪动双方");
            w.CancelGreeting();
            check(stationary.Until==before&&!w.GreetingActive,"辞别恢复站定修士原本行动期限");
            var distant=w.SpawnAt(0,mid+20,new BirthPlan{Roots=1});
            string hash=Storage.Hash(w);
            check(w.Greet(distant,true)!=null&&Storage.Hash(w)==hash&&!p.Moving,"超过招呼距离时不追人");
        }
        {
            var (w,p,q,dest)=Scene();
            q.Mind.Ready[(int)Talk]=Year;
            string hash=Storage.Hash(w);
            check(w.Greet(q,true)!=null&&Storage.Hash(w)==hash&&!p.Moving&&q.Moving&&q.Target==dest,
                "不愿应邀的行人不中断路程、不消耗指令");
        }
        {
            var (w,p,q,dest)=Scene(river:true);
            string hash=Storage.Hash(w);
            check(w.Greet(q,false)!=null&&Storage.Hash(w)==hash&&!p.Moving&&q.Moving&&q.Target==dest,
                "隔水无路时不滞留、不起飞");
        }
        {
            var (w,p,q,_)=Scene();
            w.Greet(q,false);w.Die(q,"试验");
            check(!w.GreetingActive&&!p.Moving,"对方身故立即终止赴约");
            Read(w,"相邀对象已故");
        }
    }
}
