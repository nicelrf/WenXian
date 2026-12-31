namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckCourtNature(Rules rules,Action<bool,string> check,string output){
        // Each pair uses identical maps, IDs, values and opportunities.
        // Recurring trials restore the decision's input state, not its outcome.
        const int seed=418,width=96,mid=width*48+48,draws=128;
        static int[] Keys(string names)=>names.Split('、').Select(name=>Array.FindIndex(Natures,t=>t.Name==name)).ToArray();
        static ulong Draw(int i)=>1UL+IdentityRoll(seed,i,80557);
        using var csv=new StreamWriter(Path.Combine(output,"宗门与产业心性对照.csv"),false,new System.Text.UTF8Encoding(true));
        csv.WriteLine("场景,结果,每方样本数,甲心性,乙心性,甲实测,乙实测,条件");
        void Pair(string topic,string metric,int trials,string first,string second,long a,long b,string note){
            csv.WriteLine($"{topic},{metric},{trials},{first},{second},{a},{b},{note}");csv.Flush();
            check(a>b,$"{topic} {metric} · {first} {a} > {second} {b}");
        }
        World Make(bool mountain=false){
            byte[] land=Enumerable.Repeat((byte)1,width*width).ToArray();
            if(mountain)land[mid-1]=3;
            var map=Region.Generate(315,0,width,width,pixels:land);
            if(mountain)map.Manual.Add(new(mid-1,mid,1,1));
            return new(seed,0,rules,new(rules.Default){["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,
                ["insight"]=0,["warParty"]=24,["warRelief"]=0},[map]);
        }
        Actor Born(World w,int cell,string names,int type=0,bool promote=true){
            var p=w.SpawnAt(0,cell,new BirthPlan{Roots=1,Goal=0,Type=type,NatureIds=Keys(names),
                Values=Enumerable.Repeat(50,8).ToArray()});
            if(promote){w.PlanPath(p,Discipline.Body);w.Promote(p,true);}
            p.Until=Year*5;p.Stones=100;w.SetConsignment(p,false);return p;
        }
        Sect Found(World w,int cell,string names="质朴",int type=0){
            var chief=Born(w,cell,names,type);chief.Stones=1000;
            if(!w.FoundSect(chief))throw new Exception("test foundation");
            return w.Leads(chief)!;
        }
        Actor Join(World w,Sect s,string names){
            var p=Born(w,w.Cell(s.Site)+1,names);
            if(!w.Admit(s,p))throw new Exception("test admission "+w.AdmissionBlock(s,p,false));
            return p;
        }
        const string affiliative="依附、顺从",solitary="独立、桀骜";
        const string enterprising="进取、霸道",modest="谦和、淡泊";
        const string merciful="善良、无私、慷慨",greedy="邪恶、贪婪、霸道";
        const string pacific="仁慈、平和、善良",aggressive="残暴、好斗、霸道";
        const string loyal="忠义、守信、重情",fickle="薄情、寡信、自私";
        const string open="真诚、坦荡、无私",secret="深沉、自私、薄情";
        const string curious="进取、独立、执着",idle="安逸、知足";
        {
            const int attempts=64;
            (int joined,int caves,int founded,int visits) Housing(bool first){
                int joined=0,caves=0,founded=0,visits=0;
                for(int i=0;i<attempts;i++){
                    var w=Make();var s=Found(w,mid);
                    var student=Born(w,mid+1,first?affiliative:solitary);
                    var owner=Born(w,mid-28,first?solitary:affiliative);
                    // Isolate intent from the vacancy and spacing rules of the
                    // admission fixture. Both contenders face an empty world.
                    var openLand=Make();
                    var head=Born(openLand,mid,first?enterprising:modest);head.Stones=1000;
                    if(FairsEnabled){
                        var trader=Born(w,mid-25*width,"慷慨");trader.Bag.Pills=2;
                        var visitor=Born(w,mid-25*width+8,first?"圆滑、进取":"深沉、安逸",promote:false);
                        visitor.Stones=5000;visitor.Bag.Pills=0;
                        w.SetConsignment(trader,true);w.SetConsignment(visitor,true);
                        if(!w.PlanFair(trader)||w.FairInterest(visitor,trader)==0)throw new Exception("no matching fair offer");
                        w.Fairs.Single().Informed.Add(visitor.Id);
                        w.State=Draw(i);if(w.ConsiderFair(visitor)&&visitor.Moving)visits++;
                    }
                    w.Config["sectChance"]=0;
                    w.State=Draw(i);w.ConsiderHousing(student);
                    if(w.MemberOf(student)==s)joined++;
                    w.State=Draw(i);w.ConsiderHousing(owner);
                    openLand.Config["settle"]=0;
                    openLand.State=Draw(i);openLand.ConsiderHousing(head);
                    // Self-funding now follows the public call. Give only the first
                    // proposal time to close, pay and reach the chosen site.
                    if(openLand.Funds.Any(f=>f.Organizer==head.Id)){
                        openLand.Config["sectChance"]=0;
                        for(int j=0;j<8*Year&&openLand.Funds.Count>0&&openLand.Leads(head)==null;j++)openLand.Advance(1);
                        if(openLand.Leads(head)!=null&&head.Stones==0)founded++;
                    }
                    if(owner.BuildingUntil>0){
                        w.Tick=owner.BuildingUntil;w.AgeCaves();
                        if(owner.Cave>=0&&owner.Stones==0&&w.Caves[owner.Cave].Owner==owner.Id)caves++;
                    }
                }
                return(joined,caves,founded,visits);
            }
            var a=Housing(true);var b=Housing(false);
            Pair("定居","实际入宗",attempts,affiliative,solitary,a.joined,b.joined,"山门有空位、关闭自主开宗");
            Pair("定居","自费建府",attempts,solitary,affiliative,a.caves,b.caves,"筑基、百枚灵石、关闭自主开宗");
            Pair("定居","自费开宗",attempts,enterprising,modest,a.founded,b.founded,"筑基、千枚灵石、关闭安居");
            if(FairsEnabled)Pair("集市","启程赴集",attempts,"圆滑、进取","深沉、安逸",a.visits,b.visits,"同一摊主有筑基丹、同距离且买得起");
        }
        {
            (int opened,int attack,int defend,long taken) War(bool first){
                var w=Make();var a=Found(w,mid-25,first?aggressive:pacific,2);var b=Found(w,mid+25);
                a.Stones=b.Stones=4000;
                bool suggested=w.Suggest(a,b,Policy.War,"旧怨");
                w.Tick+=w.I("schemeMonths")*Month;
                bool opened=w.ResolveProposal(a);
                check(suggested==opened&&opened==(w.WarOf(a)!=null),"议案走完议事期限，实际开战与先前表决一致");
                if(!opened)check(w.DeclareWar(a,b),"宗主反对时仍可由天道直接宣战");
                var war=w.WarOf(a)!;
                for(int i=0;i<16;i++){
                    Join(w,a,first?aggressive:pacific);
                    Join(w,b,first?loyal:fickle);
                }
                w.Muster(war,a,war.SideA);w.Muster(war,b,war.SideB);
                int[] attack=[..war.SideA],defend=[..war.SideB];
                for(int i=0;i<12;i++){w.Muster(war,a,war.SideA);w.Muster(war,b,war.SideB);}
                check(attack.Contains(a.Leader)&&defend.Contains(b.Leader)&&attack.SequenceEqual(war.SideA)&&defend.SequenceEqual(war.SideB),
                    "同场战事反复征召不会把原先拒绝者重新抽到入伍");
                w.Get(a.Leader)!.NatureIds=Keys(first?greedy:merciful);
                war.Breached=true;war.Hold=w.I("warHold");
                check(w.CaptureWarehouse(war,a,b).Contains("掠库")&&a.Stones+b.Stones==8000&&
                    a.Stones-4000==40*w.PlunderRate(w.Get(a.Leader)!),"攻入大殿后按宗主公开掠库比例转账，两库总额不变");
                return(opened?1:0,attack.Length-1,defend.Length-1,a.Stones-4000);
            }
            var a=War(true);var b=War(false);
            Pair("议事","自主宣战",1,aggressive,pacific,a.opened,b.opened,"同一 ENTJ 宗主、势均力敌、有旧怨");
            Pair("战争","弟子应征进攻",16,aggressive,pacific,a.attack,b.attack,"两宗已开战、无长老、排除宗主");
            Pair("战争","弟子应征守山",16,loyal,fickle,a.defend,b.defend,"两宗已开战、无长老、排除宗主");
            Pair("战争","攻破大殿后掠库灵石",1,greedy,merciful,a.taken,b.taken,"固定占领达标、公库各四千枚");
        }
        {
            (int approvals,int payments,int reports) Administration(bool first){
                var w=Make(true);var s=Found(w,mid,first?merciful:greedy);
                var head=w.Get(s.Leader)!;var elder=Join(w,s,"质朴");s.Elders.Add(elder.Id);
                var scout=Join(w,s,first?open:secret);
                var ore=w.Mines.Values.Single();var note=new MineNews(ore.Site,ore.Mouth,ore.Grade,ore.Manager,w.Tick,[]);
                int approvals=0,payments=0,reports=0;bool conserved=true;
                for(int i=0;i<draws;i++){
                    s.Refusals.Clear();s.Pills=1;s.ReceivedPills=1;elder.Bag.Pills=0;elder.Belonging=60;
                    w.State=Draw(i);if(w.MovePill(s,elder,false))approvals++;
                    conserved&=s.Pills+elder.Bag.Pills==1;
                    head.Stones=100;s.Stones=0;
                    w.State=Draw(i);if(w.Pay(s,100))payments++;
                    conserved&=s.Stones==0&&head.Stones is 0 or 100;
                    s.Intel.Clear();scout.Reports.Clear();
                    w.State=Draw(i);w.ReportMine(scout,s,note);
                    if(s.Intel.ContainsKey(ore.Site))reports++;
                    var old=w.State;w.ReportMine(scout,s,note);conserved&=old==w.State;
                }
                check(conserved,"批丹、垫资账实相符，同一矿讯不重复抽取是否上报");
                return(approvals,payments,reports);
            }
            var a=Administration(true);var b=Administration(false);
            Pair("内政","实批长老请丹",draws,merciful,greedy,a.approvals,b.approvals,"同一 INTJ 宗主、无驳回冷却");
            Pair("内政","自费补足营建差额",draws,merciful,greedy,a.payments,b.payments,"公库空、宗主有百枚灵石");
            Pair("矿务","禀报后矿讯进入宗门情报",draws,open,secret,a.reports,b.reports,"同一矿脉、门内普通弟子、消息尚未禀报");
        }
        {
            const string principled="公正",partial="偏私";
            int Appointment(string names,bool heir){
                var w=Make();var s=Found(w,mid,names);var head=w.Get(s.Leader)!;
                var pupil=Join(w,s,"质朴");var peer=Join(w,s,"质朴");
                pupil.Teacher=head.Id;head.Pupils.Add(pupil.Id);
                if(heir){
                    head.Goal=3;s.Elders.Add(peer.Id);
                    w.Config["heirPrestige"]=40;w.Config["heirMight"]=1;w.Config["heirBacking"]=59;
                    var ranked=w.Heirs(s);
                    check(ranked[0].Person==peer.Id&&ranked.All(h=>h.Willing),"自动提名之前，长老威望更高且双方均愿继位");
                    w.ReviewCourt(s,head);
                    int elected=s.Heir;
                    check((elected==peer.Id||elected==pupil.Id)&&w.Designate(s,elected==peer.Id?pupil.Id:peer.Id)&&
                        s.Heir!=elected,"天道可撤换宗主自行提名的人选");
                    return elected==peer.Id?1:0;
                }
                w.Config["directMin"]=w.Config["directMax"]=1;w.Config["directSize"]=3;
                pupil.Born=-170L*Year;pupil.End=100L*Year;
                w.FillDirect(s);
                return s.Direct.Single().Key==peer.Id?1:0;
            }
            Pair("内政","录取较年轻的非私徒",1,principled,partial,Appointment(principled,false),Appointment(partial,false),
                "一席亲传、同灵根同境界、年长者为宗主私徒");
            Pair("传位","自主提名非私徒长老",1,principled,partial,Appointment(principled,true),Appointment(partial,true),
                "威望40、实力1、拥戴59、同一对候选人");
        }
        {
            int Joint(string names){
                var w=Make(true);var s=Found(w,mid,names);var other=Found(w,mid+28);
                var ore=w.Mines.Values.Single();
                check(w.RaiseFlag(w.Get(s.Leader)!,ore),"联合开采前由本宗先占矿口");
                int accepted=0;bool stable=true;
                for(int i=0;i<draws;i++){
                    // Each draw starts neutral, independently of earlier refusals.
                    if(w.Treaty(s,other) is {} edge)edge.Trust=0;
                    ore.Replies.Clear();w.State=Draw(i);
                    bool agreed=w.ApplyJoint(other,ore);if(agreed)accepted++;
                    ulong old=w.State;stable&=w.ApplyJoint(other,ore)==agreed&&old==w.State;
                }
                check(stable,"批复有效期内同一宗主对同一申请不重复投签");
                return accepted;
            }
            Pair("矿务","同意邻宗联合开采",draws,merciful,greedy,Joint(merciful),Joint(greedy),"一宗持旗、两宗无盟无战");
        }
        {
            var w=Make(true);var s=Found(w,mid);var leader=w.Get(s.Leader)!;
            var mine=w.Mines.Values.Single();
            var student=Join(w,s,"质朴");
            var unclaimed=w.MineObservation(mine);
            check(w.RaiseFlag(leader,mine),"同刻无主矿立旗");
            var claimed=s.Intel[mine.Site];
            w.ReadField(new(leader.Id,w.Tick,Mine:unclaimed,Report:s.Site));
            w.LearnMine(leader,unclaimed);
            check(s.Intel[mine.Site].Owner==s.Site&&leader.Prospects[mine.Site].Owner==s.Site,
                "立旗前的同刻旧讯不得覆盖宗门、宗主已知的新旗");
            var saved=Storage.Decode(Storage.Encode(w),rules);
            var copy=saved.Sects[s.Site];var ore=saved.Mines[mine.Site];
            saved.RemoveFlag(copy,ore);
            saved.ObserveField(saved.Get(copy.Leader)!);
            saved.Broadcast(copy,claimed);
            check(copy.Intel[mine.Site].Owner<0&&saved.Get(copy.Leader)!.Prospects[mine.Site].Owner<0,
                "存读后同刻撤旗仍能更新，迟来的旧旗消息不得覆盖");
            var letters=saved.FieldMail.Where(l=>l.To==student.Id&&l.Bulletin==copy.Id&&l.Mine?.Site==ore.Site).ToArray();
            foreach(var letter in letters.Reverse())saved.ReadField(letter);
            check(letters.Any(l=>l.Mine!.Owner==s.Site)&&letters.Any(l=>l.Mine!.Owner<0)&&
                saved.Get(student.Id)!.Prospects[ore.Site].Owner<0,"立旗通知在途时仍要补发撤旗消息，颠倒收取顺序也不会回滚");
        }
        {
            const string serving="忠义、顺从、无私",independent="桀骜、薄情、自私";
            int Duty(string names){
                var w=Make(true);var s=Found(w,mid);var chief=w.Get(s.Leader)!;
                var ore=w.Mines.Values.Single();var p=Join(w,s,names);
                s.Direct[p.Id]=new(w.Tick,chief.Id,"测试亲传");
                check(w.RaiseFlag(chief,ore),"宗门立旗后向亲传发出矿务邀请");
                int accepted=0,compulsory=0;
                for(int i=0;i<draws;i++){
                    void Ask(long stones){
                        s.Stones=stones;p.TaskMine=-1;ore.Approaching=0;w.State=Draw(i);
                        w.GovernMines(s,chief);
                    }
                    Ask(w.I("courtFloor"));if(p.TaskMine==ore.Site)accepted++;
                    Ask(w.I("courtFloor")-1);if(p.TaskMine==ore.Site)compulsory++;
                }
                check(compulsory==draws,$"公库跌破下限，亲传强制服役无豁免 {compulsory}/{draws}");
                return accepted;
            }
            Pair("矿务","亲传自愿受命",draws,serving,independent,Duty(serving),Duty(independent),"公库恰达下限、有空闲矿位");
        }
        {
            const string honest="守信、公正、忠义",deceitful="虚伪、贪婪、自私";
            var w=Make(true);var s=Found(w,mid);var chief=w.Get(s.Leader)!;
            var ore=w.Mines.Values.Single();var p=Born(w,mid,"质朴");
            check(w.RaiseFlag(chief,ore)&&w.QueueShift(p,ore,true),"散修承接真实矿班、接受公示抽成");
            w.Advance(3*Month-1);
            int earned=p.ShiftStones,due=earned*p.Percent/100,stones=p.Stones;
            check(due>0&&p.Employer<0&&p.InMine==ore.Site,"已采得足够矿款且尚未交割");
            int Missing(string names,int weight,bool desperate=false){
                p.NatureIds=Keys(names);
                if(w.NatureWeight!=weight)w.Apply(rules,new(w.Config){["natureWeight"]=weight});
                int missing=0;bool balanced=true;
                for(int i=0;i<draws;i++){
                    p.Cargo.Clear();p.Stones=desperate?0:stones;p.ShiftStones=earned;
                    p.InMine=ore.Site;if(!ore.Workers.Contains(p.Id))ore.Workers.Add(p.Id);
                    int start=p.Stones;w.State=Draw(i);w.FinishShift(p,ore);w.WorkMineExits();
                    var load=p.Cargo.Single();
                    if(load.Missing>0)missing++;
                    balanced&=load.Amount+load.Missing==due&&p.Stones-start+load.Amount==earned;
                }
                check(balanced,"每次重放同笔矿款，实缴加私留等于产出");
                return missing;
            }
            int a=Missing(deceitful,40),b=Missing(honest,40);
            Pair("矿务","出洞时私吞矿款",draws,deceitful,honest,a,b,"同笔矿款、同一约定、无人旁观");
            check(b==0&&Missing(deceitful,0)==Missing(honest,0)&&Missing(honest,40,true)==0&&Missing("守信",40,true)==0,
                "守信者身无分文也不侵吞，关闭心性后两方结果相同");
        }
        {
            int Entry(string names,int chance){
                var w=Make();w.Config["learnTrade"]=chance;
                int result=0;bool persistent=true;
                for(int i=0;i<draws;i++){
                    var p=Born(w,mid,names);p.Bag.Drawings[(int)Design.Fire]=1;
                    w.LearnTrade(p,null,CraftEntry.Drawing);
                    if(p.Shop.Job==Vocation.Scribe&&p.Shop.Scribe.Study==Design.Fire)result++;
                    var job=p.Shop.Job;w.Config["learnTrade"]=100;
                    w.LearnTrade(p,null,CraftEntry.Drawing);persistent&=p.Shop.Job==job;
                    w.Config["learnTrade"]=chance;
                }
                check(persistent,"同类图谱接触机会一生一次");
                return result;
            }
            Pair("百工","得图后入行制符",draws,curious,idle,Entry(curious,35),Entry(idle,35),"同批编号、首次研读火球符图谱、基础35%");
            check(Entry(curious,0)==0&&Entry(idle,100)==draws,"后天入行的禁用和必定设置生效");
        }
        {
            Design Craft(string names,Design? order=null){
                var w=Make();var p=Born(w,mid,names);var shop=p.Shop;
                w.SetVocation(p,Vocation.Scribe);
                shop.Known=(1UL<<(int)Design.Spring)|(1UL<<(int)Design.Fire);shop.Shifts=1;
                p.Bag.Papers.Clear();Array.Clear(p.Bag.Drawings);
                p.Bag.Sheets=32;p.Bag.Ink=4;p.Bag.Brushes=1;
                if(order is {} d)w.Commission(p,d);
                if(!w.PracticeCraft(p)||shop.Scribe.Batch is not {Recipe:{} actual} batch)throw new Exception("no batch");
                check(p.Bag.Sheets==32-BatchCost(actual)&&p.Bag.Ink==3&&batch.Chance==w.MakeChance(p,actual)&&
                    batch.Total==w.BatchTurns(actual),"选方后按原配方、原工时、原成功率投料");
                return actual;
            }
            var a=Craft(pacific);var b=Craft(aggressive);
            check(a==Design.Spring&&b==Design.Fire&&Craft(aggressive,Design.Spring)==Design.Spring,
                "同资材同技能自主选择回春或攻击符，明确订单优先");
            Pair("百工","自主开工回春符",1,pacific,aggressive,a==Design.Spring?1:0,b==Design.Spring?1:0,
                "可制"+Formula.All[(int)a].Name+"与"+Formula.All[(int)b].Name+"、库存均空");
        }
        {
            const string hoard="吝啬、深沉";
            int Transfer(string sellerNames,string buyerNames,bool two){
                var w=Make();var seller=Born(w,mid,sellerNames,two?14:8);var buyer=Born(w,mid,buyerNames,8);
                seller.Bag.Papers.Clear();buyer.Bag.Papers.Clear();
                seller.Stones=two?0:3;buyer.Stones=5000;
                seller.Bag.AddPaper(Design.Fire,0,0,two?10:1);
                if(two)seller.Bag.AddPaper(Design.Spring,0,0,10);
                w.SetConsignment(seller,true);w.SetConsignment(buyer,true);
                int total=buyer.Stones+seller.Stones;
                bool sold=w.SeekGoods(buyer);
                check(total==buyer.Stones+seller.Stones&&seller.Bag.Papers.Concat(buyer.Bag.Papers).Sum(x=>x.Count)==(two?20:1)&&
                    sold==(buyer.Bag.Papers.Count==1)&&sold==(seller.Stones>(two?0:3)),"寄售实物及双方灵石守恒，成交才有收入");
                return sold?(int)buyer.Bag.Papers.Single().Kind:-1;
            }
            var a=Transfer(merciful,"质朴",false);var b=Transfer(hoard,"质朴",false);
            Pair("寄售","售出仅有的一张火球符",1,merciful,hoard,a>=0?1:0,b>=0?1:0,"同一买家需要、同一卖家持三枚灵石");
            a=Transfer(merciful,pacific,true);b=Transfer(merciful,aggressive,true);
            check(a==(int)Design.Spring&&b==(int)Design.Fire,"同价且均有需要时，买方与制作时的用途偏好一致");
            Pair("交易","买入回春符",1,pacific,aggressive,a==(int)Design.Spring?1:0,b==(int)Design.Spring?1:0,
                "同价同级、两符均有需求、只购其一");
        }
    }
}
