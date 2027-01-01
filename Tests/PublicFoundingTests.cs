namespace WenXian.Sim;

public sealed partial class World {
    // Optional continuation of a current natural run. Do not alter character
    // intentions, standing funds, decision weights or the map to force a result.
    public static void ObservePublicFounding(World w,int years){
        void Report(){
            Console.WriteLine($"年 {w.Tick/Year} · 在世 {w.People.Count} · 筑基以上 {w.People.Count(p=>p.Rank>=1)} · 累计选址 {w.AssemblySerial} · 筹建 {w.Funds.Count} · 宗门 {w.Sects.Count}");
            foreach(var f in w.Funds)Console.WriteLine($"  {w.Who(f.Organizer)} · {w.Place(f.Site)} · 缺 {f.Short} · 收 {f.Received} · 办过 {f.Held} · {w.Get(f.Organizer)?.Why}");
        }
        Report();
        for(int m=1;m<=years*12;m++){
            var open=w.Funds.Where(f=>f.PublicCall).Select(f=>f.Assembly!.Id).ToArray();
            int courts=w.Sects.Count;
            w.Advance(Month);
            foreach(var f in w.Funds)if(f.PublicCall&&!open.Contains(f.Assembly!.Id))
                Console.WriteLine($"  {w.Tick} · {w.Who(f.Organizer)} 在 {w.Place(f.Assembly.Site)} 开会，{f.Assembly.Heard.Count} 人知情");
            if(m%120==0||m==years*12||courts!=w.Sects.Count)Report();
        }
    }
    public static void CheckPublicFounding(Rules rules,Action<bool,string> check){
        const int size=112,seed=207,k=52*size+27,east=52*size+83;
        byte[] pixels=new byte[size*size];
        for(int i=0;i<pixels.Length;i++)if(i%size is <49 or >61)pixels[i]=(byte)Ground.Grass;
        World New()=>new(seed,0,rules,new(rules.Default){
            ["sectChance"]=0,["visitors"]=0,["shopChance"]=0,["risk"]=0
        },[Region.Generate(seed,0,size,size,pixels:pixels),Region.Generate(seed,1,size,size,pixels:pixels)],greatWild:true);
        Actor Adult(World w,int at,int cash=1200,int map=0){
            var p=w.SpawnAt(map,at);
            p.Stones=cash;
            w.Set(p,Work.Rest,2*Year,"小憩");
            return p;
        }
        (World w,Actor host,Fund f) Start(int cash=1500){
            var w=New();var host=Adult(w,k,cash);
            w.Promote(host,true);
            var f=w.ArrangeFounding(host)??throw new Exception("未能起草");
            check(f.PublicCall&&f.Short==1000&&host.Reserved==0&&f.Assembly!.Site==host.Site,"在公共空地开会，不预扣发起人资金");
            return (w,host,f);
        }
        World Round(World w,int advance=0){
            var copy=Storage.Decode(Storage.Encode(w),rules);
            if(advance>0){copy.Advance(advance);w.Advance(advance);}
            check(Storage.Hash(copy)==Storage.Hash(w),"本版存读与继续推演一致，经过 "+advance+" 刻");
            return copy;
        }
        {
            var (w,h,f)=Start();
            var guest=Adult(w,k+1);var investor=Adult(w,k+size);
            for(int i=0;i<9;i++){
                var other=Adult(w,east+i*size,1200,1);
                w.Promote(other,true);
                w.Funds.Add(new(){Site=other.Site,Leader=other.Id,Founders=[other.Id]});
            }
            check(w.HasFoundingCommitment(h)&&!w.HasFoundingCommitment(guest)&&
                w.DonateFounding(f,guest,10)&&!w.HasFoundingCommitment(guest),"多个项目中普通捐助不占合伙名额");
            check(w.JoinFoundingCall(f,investor,100)&&w.HasFoundingCommitment(investor)&&
                !w.HasFoundingCommitment(investor,foundersOnly:true),"同刻认缴后立即登记合伙人，区别于开山人");
            w.Withdraw(f,investor);
            check(!w.HasFoundingCommitment(investor)&&w.JoinFoundingCall(f,investor,50),"同刻撤回后可再次认缴");
            w.CloseFund(f,false);
            w.Funds.Add(new(){Site=guest.Site,Leader=guest.Id,Founders=[guest.Id]});
            check(!w.HasFoundingCommitment(investor)&&!w.HasFoundingCommitment(h)&&w.HasFoundingCommitment(guest),
                "同刻解散并替换项目，总数不变也要释放原成员");
        }
        {
            var (w,h,f)=Start();
            var guest=Adult(w,k+1);var investor=Adult(w,k+size);
            var remote=Adult(w,east);var across=Adult(w,k+1,1200,1);
            var a=f.Assembly!;
            w.ObserveAssembly(a);
            check(a.Heard.Contains(guest.Id)&&!a.Heard.Contains(remote.Id)&&!a.Heard.Contains(across.Id),"各自神识察觉，远方与异界没有全局告示");
            var letter=w.FieldReport(guest,remote,true);
            w.ReadField(letter);
            check(a.Heard.Contains(remote.Id)&&!w.DonateFounding(f,remote,1)&&!w.JoinFoundingCall(f,remote,600)&&
                !w.DonateFounding(f,across,1)&&!w.JoinFoundingCall(f,across,600),"转述只传播见闻，隔海、异界不能公开出资");
            var wall=w.AssemblyBase(a.Site);
            check(!w.GroundClear(0,wall.X,wall.Y,wall.X,wall.Y),"棚下的实体阻挡通行");
            check(w.FoundingVisitBlock(f,guest)=="","棚前可出资 "+w.FoundingVisitBlock(f,guest));
            check(!w.DonateFounding(f,guest,0)&&!w.DonateFounding(f,guest,1001)&&w.DonateFounding(f,guest,1)&&
                w.DonateFounding(f,guest,199)&&guest.Stones==1000&&guest.Reserved==0&&h.Stones==1500&&f.Short==800,"一枚起捐，实收专款不进私人钱包");
            w.Withdraw(f,guest);
            check(f.Received==200&&guest.Stones==1000,"捐助不能自行撤回");
            check(!w.JoinFoundingCall(f,investor,49)&&w.JoinFoundingCall(f,investor,600)&&!w.JoinFoundingCall(f,investor,50)&&
                investor.Reserved==600&&investor.Stones==1200&&f.Short==200,"认缴只锁定一次，最低五十");
            Round(w,5);
            w.Withdraw(f,investor);
            check(investor.Reserved==0&&f.Short==800&&w.JoinFoundingCall(f,investor,799)&&w.DonateFounding(f,guest,15)&&
                !f.PublicCall&&!w.DonateFounding(f,guest,1)&&!w.JoinFoundingCall(f,remote,1)&&w.GroundClear(0,wall.X,wall.Y,wall.X,wall.Y),"撤回解锁，满额立即收摊、恢复通行、停止收款");
            check(w.CompleteFund(f)&&!w.CompleteFund(f)&&investor.Stones==401&&investor.Reserved==0&&guest.Stones==999&&
                h.Stones==1500&&w.MemberOf(guest)==null&&w.MemberOf(investor)==w.MemberOf(h)&&w.Residence(investor)?.Kind==Hall.Dorm,
                "捐款不再扣，合伙人交割一次，获得开山弟子席与床位");
            Round(w,Month);
        }
        {
            var (w,h,f)=Start(40);
            var guest=Adult(w,k+1);
            var prior=f.Assembly!.Id;
            var stranger=Adult(w,east);
            check(w.DonateFounding(f,guest,300)&&w.PackAssembly(f,h)&&f.Held&&f.Short==660&&h.Reserved==40,"未满收摊保留专款和自筹");
            Round(w,3);
            check(w.PublishFoundingCall(f,h)&&f.PublicCall&&f.Assembly!.Id!=prior,"同一项目再次办会");
            w.ReadField(new(stranger.Id,w.Tick,From:guest.Id,Assembly:prior));
            check(!f.Assembly!.Heard.Contains(stranger.Id),"过期传讯不能告知新一场");
            int before=guest.Stones;
            w.Withdraw(f,h);
            check(guest.Stones==before+300&&h.Reserved==0&&w.Funds.Count==0,$"最终放弃才全额退回，解锁原认缴 {before} -> {guest.Stones} / {h.Reserved} / {w.Funds.Count}");
        }
        {
            var (w,h,f)=Start();
            var heir=Adult(w,k+5);var dead=Adult(w,k+1);var alone=Adult(w,k+size);
            w.FamilyOf(dead).Mate=heir.Id;w.FamilyOf(heir).Mate=dead.Id;
            int spot=f.Assembly!.Site;
            check(w.DonateFounding(f,dead,187)&&w.DonateFounding(f,alone,56),"为多位捐助者逐笔记账");
            w.Die(dead,"寿尽");w.Die(alone,"寿尽");
            int saved=heir.Stones;
            check(f.Received==243,"捐助者身故不提前退还");
            w.Withdraw(f,h);
            check(heir.Stones==saved+187&&w.Estates[spot].Any(e=>e.Owner==0&&e.Stones==56),"在世道侣继承，绝户捐款回原会址");
        }
        {
            var (w,h,f)=Start();
            var co=Adult(w,k+1);w.Promote(co,true);w.Promote(co,true);
            w.FamilyOf(h).Mate=co.Id;w.FamilyOf(co).Mate=h.Id;
            w.Link(h,co).Talked=w.Link(co,h).Talked=new(h.Site,w.Tick);
            h.Friend=co.Id;co.Friend=h.Id;
            check(w.PledgeTo(f,co,500,founder:true),"亲友合资与公开募捐并存");
            f.Leader=w.Elect(f);
            check(f.Leader==co.Id&&w.PackAssembly(f,h)&&co.Reserved==500&&h.Reserved==500&&f.Short==0&&!w.CompleteFund(f),"改选主事仍由原发起人补款，新主事未至不能开宗");
        }
        {
            var (w,h,f)=Start();
            var p=Adult(w,k+3);
            check(w.Possess(p)&&w.TravelToAssembly(f,p)&&p.Moving&&!w.JoinFoundingCall(f,p,200)&&!w.DonateFounding(f,p,1),"附身必须赶赴会场，途中不能出资");
            for(int i=0;i<Month*3&&p.Moving;i++)w.Advance(1);
            string block=w.FoundingVisitBlock(f,p);
            check(!p.Moving&&f.PublicCall&&w.DonateFounding(f,p,1000),"附身实走至棚前可独力补足"+block);
        }
        {
            var w=New();var h=Adult(w,k);w.Promote(h,true);
            for(int i=0;i<7;i++)Adult(w,k+14+i%3+i/3*size);
            var f=w.ArrangeFounding(h)!;
            check(f.Assembly is {Open:false} plan&&plan.Site!=f.Site&&h.Moving&&
                w.Maps[0].DistanceSquared(w.Cell(plan.Site),k+15)<25,"比较当前人流主动走向人群，山门与会址分别选定");
            Round(w,1);
            for(int t=0;t<3*Year&&h.Moving;t++)w.Advance(1);
            check(f.PublicCall&&h.HostingAssembly>0&&h.Site==f.Assembly!.Site,"到达预选空地才搭棚");
            var a=f.Assembly!;
            w.Possess(h);
            var v=Adult(w,w.Cell(a.Site)+4*size);
            check(w.TravelToAssembly(f,v)&&!w.DonateFounding(f,v,1),"自主修士实走，不在途中扣钱");
            Round(w,2);
            for(int t=0;t<Year&&v.Moving;t++)w.Advance(1);
            check(!v.Moving&&a.Visited.Contains(v.Id),"抵达并实际驻足后才决定去留");
        }
        {
            var (w,h,f)=Start();
            var member=Adult(w,k+1);var chief=Adult(w,east);w.Promote(chief,true);
            check(w.FoundSect(chief),"远处宗门落成");
            var s=w.MemberOf(chief)!;
            w.Register(s,member,s.Vacancy(Hall.Dorm));
            long before=s.Stones;
            check(!w.JoinFoundingCall(f,member,200)&&w.DonateFounding(f,member,90)&&member.Stones==1110&&
                w.MemberOf(member)==s&&s.Stones==before,"已有宗门的陌生修士可用私款捐助，不能公开合资，原宗门财产与身份不变");
            w.Die(h,"寿尽");
            check(!w.Funds.Contains(f)&&member.Stones==1200&&w.MemberOf(member)==s,"末位创始人身故退款");
        }
        {
            var (w,h,f)=Start();
            var relay=Adult(w,k+size);
            var friend=Adult(w,east);
            w.ObserveAssembly(f.Assembly!);
            w.Link(relay,friend).Talked=w.Link(friend,relay).Talked=new(h.Site,w.Tick);
            check(w.Possess(relay)&&w.ControlContact(friend,"告知见闻")=="传讯不及","普通修士不能越海传讯");
            w.Promote(relay,true);w.Promote(relay,true);
            check(w.ControlContact(friend,"告知见闻")==""&&w.FieldMail.Any(l=>l.Assembly==f.Assembly!.Id)&&!f.Assembly!.Heard.Contains(friend.Id),"结丹修士可以越海传讯，送达前未知情");
            var due=w.FieldMail.First(l=>l.Assembly>0).Due;
            Round(w,(int)(due-w.Tick));
            check(f.Assembly!.Heard.Contains(friend.Id)&&!w.JoinFoundingCall(f,friend,150),"收讯后只知晓大会，隔海不能加入");
        }
        {
            var (w,h,f)=Start();
            var p=Adult(w,k+1);
            check(w.DonateFounding(f,p,966)&&w.JoinFoundingCall(f,p,34)&&f.Short==0,"不足五十的缺口可由认缴补足");
            w.Withdraw(f,p);
            check(f.Short==34&&p.Stones==234&&p.Reserved==0&&f.Received==966,"收摊后撤资只解锁认缴");
        }
        {
            var (w,h,f)=Start();
            w.Possess(h);
            for(int i=0;i<14;i++)w.SpawnAt(0,k+3+(i%4)+i/4*size).Stones=1100;
            var session=f.Assembly!;
            w.Advance(Year+Month);
            Console.WriteLine($"自发到场 · 收到 {f.Received} · 合伙 {f.PartnerCount} · 末次来客 {session.LastVisitor}");
            check(session.LastVisitor>session.Started||f.Received>0||f.PartnerCount>0,"自主修士由神识察觉后自行赶赴会场");
            check(f.Short==0||h.HostingAssembly==session.Id,"一年普通闲置限制不会解散在办的大会");
        }
        {
            var (w,h,f)=Start(1800);
            var messenger=Adult(w,k+1);
            var listener=Adult(w,k+1);
            w.ObserveAssembly(f.Assembly!);
            f.Assembly!.Heard.Remove(listener.Id);
            w.Converse(messenger,listener);
            messenger.Friend=listener.Id;
            for(int i=0;i<50&&!f.Assembly.Heard.Contains(listener.Id);i++)w.ShareField(messenger,listener,true);
            check(f.Assembly.Heard.Contains(listener.Id)&&f.Received==0,"未出资者也能在当面交谈时转告好友");
            w.Advance(6*Year);
            check(w.MemberOf(h)!=null&&w.Funds.Count==0,"自主发起人收摊、补款并实际开宗");
        }
        {
            var (w,h,f)=Start();
            var leader=Adult(w,east);w.Promote(leader,true);
            check(w.FoundSect(leader),"捐助者已有自己的宗门");
            var s=w.MemberOf(leader)!;
            for(int i=0;i<12&&f.Received==0;i++){
                var donor=Adult(w,k+size+1,4500);
                w.Register(s,donor,s.Vacancy(Hall.Dorm));
                w.AssemblyChoice(donor);
            }
            check(f.Received>0&&f.PartnerCount==0&&f.Gifts.All(g=>w.MemberOf(w.Get(g.Person)!)==s),"已有宗门的修士自主选择捐款，保留身份");
            var record=f.Gifts[0];
            var original=w.Get(record.Person)!;
            w.Die(original,"寿尽");Round(w);
            w.Withdraw(f,h);
            check(w.Estates[record.Site].Any(e=>e.Owner==0&&e.Stones==record.Amount),"孤身捐助者的款项归入交付点遗物");
            Round(w);
        }
        {
            const int width=144,seed2=804;
            var land=Region.Generate(seed2,0,width,width,sea:30,forest:18);
            World w=new(seed2,0,rules,new(rules.Default){["sectChance"]=100,["visitors"]=0,["risk"]=0},[land],greatWild:true);
            int center=width/2*(width+1);
            int spot=Enumerable.Range(0,land.Cells.Length).OrderBy(c=>land.DistanceSquared(center,c))
                .First(c=>c%width>12&&c%width<width-12&&c/width>12&&c/width<width-12&&
                    Enumerable.Range(-4,9).All(x=>Enumerable.Range(-4,9).All(y=>land.Cells[c+x+y*width]==(byte)Ground.Grass)));
            var h=w.SpawnAt(0,spot,new(){Goal=3,Roots=1});w.Promote(h,true);h.Stones=3100;
            for(int i=0;i<10;i++)Adult(w,spot+1+i%4+i/4*width,2500);
            check(w.ConsiderFounding(h)&&w.Funds.Count==1,"生成山野，已有建宗意愿的筑基修士启动筹建");
            var f=w.Funds[0];int opened=0;
            for(int i=0;i<8*Year&&w.Funds.Contains(f);i++){
                w.Advance(1);
                if(f.PublicCall)opened++;
            }
            Console.WriteLine($"山野第 {w.Tick} 刻 · 会期 {opened} 刻 · 捐助 {f.Received} 枚 · 合伙 {f.PartnerCount} 人 · 宗门 {w.Sects.Count} · {h.Why}");
            check(opened>0&&w.MemberOf(h)!=null&&w.Funds.Count==0,"自然山野选址、开会、筹款、返回山门开宗");
            Round(w,Month);
        }
    }
}
