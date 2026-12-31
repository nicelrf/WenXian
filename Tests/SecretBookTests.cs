using static WenXian.Sim.SecretArt;
namespace WenXian.Sim;
public sealed partial class World {
    internal static void TestBooks(Rules rules,Action<bool,string> check,string output){
        Dictionary<string,double> config=new(rules.Default){["visitors"]=0,["shopChance"]=0,["insight"]=0,
            ["artisanRate"]=0,["concede"]=0,["evadeWill"]=0,["duelForce"]=1,["findWear"]=0,["sectChance"]=0};
        World Make(int seed=418)=>new(seed,0,rules,config);
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        Actor Add(World w,Discipline path=Discipline.None,int roots=31,bool female=false){
            var p=w.SpawnOnLand(0,new BirthPlan{Roots=roots,Woman=female});
            if(path!=Discipline.None){w.PlanPath(p,path);w.Promote(p,true);}
            p.Until=100*Year;p.End=200*Year;p.Stones=5000;return p;
        }
        static string Pair(World w,Actor p,Actor q){
            p.PreviouslyMet(q);return w.EditTie(p,q,DivineTie.Pair);
        }
        static void Know(Actor p,SecretArt book)=>(p.Manuals??=new()).Known|=1<<(int)book;
        static bool Give(World w,Actor p,SecretArt id)=>w.GiveTreasure(p,BookOf(id).Key);
        static bool Close(double a,double b)=>Math.Abs(a-b)<1e-6;
        void RejectPurchase(World w,Actor p,SecretArt art){
            string key=BookOf(art).Key;var before=Storage.Hash(w);
            check(w.SecretBlock(p,art)==""&&w.PurchaseBlock(p,key)=="仅可天赐"&&!w.OfferFor(w.Catalogue()[key]).Available(1)&&
                !w.SetOffer(key,new(0,1))&&!w.BuyTreasure(p,key)&&!w.BuyForBag(p,key)&&Storage.Hash(w)==before,
                "no purchase or offer changes for eligible reader: "+art);
        }
        void Continue(World w,int steps,string note){
            var restored=Copy(w);w.Advance(steps);restored.Advance(steps);
            check(Storage.Hash(w)==Storage.Hash(restored),note);Copy(w);
        }
        foreach(var book in Manuscripts){
            var w=Make();var art=book.Art;
            var p=Add(w,art switch{Swords or Giant=>Discipline.Body,Marsh or Waves=>Discipline.Spell,WolfGod=>Discipline.Spirit,_=>Discipline.None});
            if(art==Waves)w.Promote(p,true);
            var mate=art==Lovers?Add(w,female:true):null;
            if(mate!=null)check(Pair(w,p,mate)=="","结为道侣后再传卷");
            string before=Storage.Hash(w);
            check(w.InstantSecret(p,art)!=""&&Storage.Hash(w)==before,"无卷不能直接学会 "+book.Name);
            check(Give(w,p,art)&&p.Reading(art)!=null,"普通赐卷依然需要研习 "+book.Name);
            w.Advance(9);
            check(w.InstantSecret(p,art)==""&&p.Knows(art)&&p.Manuals!.Reading==null&&w.Tick==9&&p.Stones==5000&&
                p.Bag.CopiesOf(art)==1&&w.OfferedManuals(p,art)==1&&
                p.History.Any(h=>h.Type==Deed.Learn&&h.Tick==9&&h.Text.Contains("天道点拨")&&h.Text.Contains(book.Name)),
                "瞬间学会、保留卷册、释放留用并记入生平 "+book.Name);
            before=Storage.Hash(w);
            check(w.InstantSecret(p,art)!=""&&Storage.Hash(w)==before,"重复操作不会再赐卷或记事 "+book.Name);
            if(art is Swords or Giant)check(p.MainSecret==art,"正常自动主修 "+book.Name);
            if(mate!=null){
                check(!mate.Knows(Lovers)&&mate.Reading(Lovers)?.Due==9+15*Year&&mate.Bag.CopiesOf(Lovers)==0,"只点化一人，道侣照常接卷");
                w=Copy(w);mate=w.Get(mate.Id)!;
                check(w.InstantSecret(mate,Lovers)==""&&mate.Knows(Lovers)&&mate.Bag.CopiesOf(Lovers)==0,"接卷者可单独学会且不复制书卷");
            }
            Continue(w,Month,"瞬间学会后存读续推 "+book.Name);
        }
        {
            var w=Make();var p=Add(w,Discipline.Body,1);p.ManualArts=true;
            check(Give(w,p,Giant)&&Give(w,p,Swords),"同人两卷并读");
            var pending=p.Reading(Swords)!;long due=pending.Due;
            check(w.InstantSecret(p,Giant)==""&&p.Reading(Swords)==pending&&pending.Due==due&&!p.Knows(Swords)&&p.MainSecret==None,
                "只完成所选卷，保留其他进度及手动搭配");
            check(Give(w,p,Yin)&&!p.Knows(Yin)&&p.Reading(Yin)!=null&&p.Bag.CopiesOf(Yin)==1,"赐卷只入袋并照常研习");
            check(w.InstantSecret(p,Yin)==""&&p.Knows(Yin)&&p.Bag.CopiesOf(Yin)==1&&w.Tick==0,"暂停时可指定已赐的秘籍瞬间学习");
            var before=Storage.Hash(w);
            check(new[]{None,(SecretArt)99,Waves,Marsh,Lovers,WolfGod}.All(a=>w.InstantSecret(p,a)!="")&&Storage.Hash(w)==before,
                "无效书目、境界、灵根、流派或道侣不符时不会暗中赐卷");
            Continue(w,Month,"多卷并读存读续推");
        }
        {
            var w=Make();var p=Add(w,Discipline.Spell,1);
            check(Give(w,p,Marsh)&&w.InstantSecret(p,Marsh)!=""&&!p.Knows(Marsh),"缺土灵根不可跳过");
            p.Roots=31;
            check(p.Reading(Marsh)==null&&w.InstantSecret(p,Marsh)==""&&p.Knows(Marsh),"条件满足即使尚未起读也能直接学会");
            var q=Add(w);Give(w,q,Yin);w.Die(q,"寿尽");
            check(w.InstantSecret(q,Yin)!=""&&!q.Knows(Yin),"身故后旧按钮无效");
        }
        {
            var w=Make();var p=Add(w);var author=Add(w,Discipline.Body);
            w.Advance(1);
            var shop=p.Shop;
            check(w.SetVocation(p,Vocation.Forge)&&w.GiveTreasure(p,"gear.plan.0")&&w.GiveTreasure(p,"gear.plan."+(int)Design.Fire),"携带图纸和符谱");
            shop.Forge.Study=Design.Mirror;shop.Forge.Progress=1;
            check(w.InstantDesign(p,Design.Fire)!=""&&w.InstantDesign(p,Design.Mirror)!=""&&w.InstantDesign(p,Design.Needle)==""&&
                shop.Forge.Study==Design.Mirror&&shop.Forge.Progress==1&&shop.Forge.Skill==2&&shop.WorkTurns==0&&p.Bag.Drawings[0]==1,
                "图纸只跳过读图工时，保留另一本的推演进度，不换职业或凭空造图");
            const Design high=Design.WindNail;
            w.ForgeBooks[high]=new(){Author=author.Id,Insight=1,Written=1};
            p.Bag.Drawings[(int)high]=1;
            check(w.Commission(p,high)&&w.InstantDesign(p,high)==""&&shop.Order==null&&shop.Knows(high)&&w.ForgeBlock(p,high)!=""&&
                w.InstantDesign(p,high)!=""&&shop.Forge.Skill==4,"锻造法读毕清理指定研读，炼制仍要求境界和熟练");
            check(w.SetVocation(p,Vocation.Scribe)&&w.InstantDesign(p,Design.Fire)==""&&shop.Scribe.Skill==2&&shop.Knows(Design.Fire),
                "制符师直接学会随身符谱");
            Continue(w,Month,"图谱与锻造法存读续推");
        }
        {
            var w=Make();var master=Add(w,Discipline.Body);var pupil=Add(w,Discipline.Body);
            int id=master.Arts[0];var law=w.Laws[id];
            check(w.GuideLesson(master,pupil,id)&&pupil.Act==Work.Learn,"开始面授筑基初悟");
            var course=pupil.Studying(id)!;
            check(w.InstantArt(master,course)!=""&&w.InstantArt(pupil,course)==""&&pupil.Arts.Contains(id)&&law.Holders==2&&law.Lineage[^1].Kind==Succession.Lesson&&
                law.Lineage[^1].Source==master.Id&&master.Pending==-1&&pupil.Pending==-1&&w.Tick==0,"师徒即刻结课，传承记录归原师父");
            Continue(w,w.I("lesson")*Month+1,"越过原授业期限后存读一致");
            check(law.Holders==2&&pupil.Arts.Count(i=>i==id)==1,"授业到期不会重复入谱");
        }
        {
            var w=Make();var teacher=Add(w,Discipline.Body);var pupil=Add(w,Discipline.Body);
            check(w.Awaken(teacher,true)&&w.Awaken(teacher,true),"两门自悟功法");
            var first=w.Laws[^2];var second=w.Laws[^1];
            check(w.DivineGrant(pupil,first)==""&&w.DivineGrant(pupil,second)=="","同时取得两门待研习功法");
            var keep=pupil.Studying(first.Id)!;var chosen=pupil.Studying(second.Id)!;
            w.Advance(10);int spent=keep.Spent;
            check(w.InstantArt(pupil,chosen)==""&&pupil.Studying(first.Id)==keep&&keep.Spent==spent&&
                pupil.Studying(second.Id)==null&&pupil.Arts.Contains(second.Id)&&!pupil.Arts.Contains(first.Id)&&
                second.Lineage[^1].Receipt==chosen.Receipt&&second.Lineage[^1].Tick==w.Tick&&
                pupil.History.Any(e=>e.Art==second.Id&&e.Text.Contains("天道点拨")&&!e.Text.Contains("累计")),
                "跳过指定一门的年限，保留其他进度、原来源和真实学成时间");
            string before=Storage.Hash(w);
            check(w.InstantArt(pupil,chosen)!=""&&before==Storage.Hash(w),"失效功法按钮无副作用");
            Continue(w,Month,"混合功法进度存读一致");
            var peer=Add(w,Discipline.Body);
            check(w.GiveTreasure(peer,"scroll."+first.Id,2),"赐予两卷抄本");
            int left=first.CopiesLeft;
            var copy=peer.Bag.Copies.First(c=>c.Law==first.Id);
            check(w.InstantCopy(peer,copy)==""&&peer.Arts.Contains(first.Id)&&peer.Bag.Copies.Count(c=>c.Law==first.Id)==1&&
                first.CopiesLeft==left&&first.Lineage[^1].Kind==Succession.PersonalCopy&&first.Lineage[^1].Source==copy.Source&&
                w.InstantCopy(peer,copy)!="","读抄本耗一卷，不另扣抄录额度，保留抄录人");
            Continue(w,Month,"抄本瞬学后存读续推");
        }
        {
            var w=Make();var master=Add(w,Discipline.Spell);var pupil=Add(w,Discipline.Spell);
            check(w.Awaken(master,true)&&w.GuideLesson(master,pupil,w.Laws[^1].Id),"面授一门公开功法");
            var f=w.Laws[^1];var course=pupil.Studying(f.Id)!;
            w.Advance(7);w.Die(master,"寿尽");
            check(w.InstantArt(pupil,course)!=""&&course.Spent==7&&f.Holders==0,"面授中断不直接补齐缺失的传授");
            check(w.GiveTreasure(pupil,"scroll."+f.Id)&&w.InstantCopy(pupil,pupil.Bag.Copies.Single())==""&&
                f.Holders==1&&f.Shrine<0&&pupil.Studying(f.Id)==null&&f.Lineage[^1].Kind==Succession.PersonalCopy,
                "另得同卷抄本后可即刻续成，不遗留遗迹或待学记录");
            Continue(w,Month,"面授改抄本学成后存读续推");
        }
        {
            var w=Make();var p=Add(w);
            check(w.Catalogue().Values.Count(t=>t.Category=="秘籍"&&t.GiftOnly)==7,"seven gift-only manuals in the treasury");
            RejectPurchase(w,p,Yin);
            var mate=Add(w,female:true);
            check(Pair(w,p,mate)=="","pair eligible for secret purchase check");
            RejectPurchase(w,p,Lovers);
            p.NatureIds=[HeartId("善良")];int slow=w.StudyYears(p,Yin);
            p.NatureIds=[HeartId("邪恶")];int fast=w.StudyYears(p,Yin);
            check(fast==10&&slow==50&&Give(w,p,Yin),"gift Yin, 10 to 50 years by nature");
            w.Advance(Year*10-1);check(!p.Knows(Yin),"no instant mastery");
            Continue(w,1,"remaining tick resumes exactly");check(p.Knows(Yin),"Yin mastered");
        }
        foreach(var art in new[]{Swords,Marsh,WolfGod,Giant}){
            var w=Make();var p=Add(w,art switch{Marsh=>Discipline.Spell,WolfGod=>Discipline.Spirit,_=>Discipline.Body});
            Know(p,art);w.AutoSecret(p);
            p.X=p.FromX=p.ToX=p.Y=p.FromY=p.ToY=0;
            string name=BookOf(art).Name;
            check(w.Possess(p)&&w.ControlAttacks().Contains(name),name+" 单人场景可用");
            int count=w.Seq;
            w.ControlAim(63,-6);
            check(w.ControlAttack(null,name)==null&&w.AuraOf(p) is {Untargeted:true,X:63,Y:-6}&&
                w.SecretReady(p,art)>w.Tick&&w.Seq==count&&w.ActiveDuels.Count==0,name+" 无目标照常施展并冷却，不生成陪练");
            if(art==Giant){
                w.ControlAim(-108,0);
                check(w.ControlAttacks().SequenceEqual([Stomp])&&w.ControlAttack(null,Stomp)==null,name+" 无目标巨灵践踏");
                var c=w.OpeningBody(p)!.Cast!;
                Continue(w,(int)(c.End-w.Tick),name+" 踩空前摇存读");
                check(c.Miss&&c.Power>0&&c.AimX==-StompReach&&w.AuraOf(p)!.StompAt==w.Tick,"践踏按原射程落地且不误伤");
            }else{
                var q=Add(w,Discipline.Body);q.X=q.FromX=q.ToX=52;q.Y=q.FromY=q.ToY=0;
                check(w.Challenge(q,p,DuelMotive.Wealth)!=null,name+" 空放中入战");
                var live=p.Encounter!.Live!;live.A.Ready=w.Tick+40;
                Continue(w,8,name+" 空放后入战存读");
                check(!live.A.Mired&&live.A.PushUntil==0&&p.Encounter?.Reply.Loss==0&&w.AuraOf(p)?.Blades==null&&w.AuraOf(p)?.LastClaw<0,
                    name+" 空放不把后来的对手作为目标");
            }
        }
        foreach(var art in new[]{Swords,Marsh,WolfGod,Giant,Waves}){
            var w=Make();var p=Add(w,art switch{WolfGod=>Discipline.Spirit,Marsh or Waves=>Discipline.Spell,_=>Discipline.Body},1);
            if(art==Waves){check(w.SecretBlock(p,art)!="","waves requires core");w.Promote(p,true);}
            if(art is Waves or Marsh){check(w.SecretBlock(p,art)!="","root check "+art);p.Roots=31;}
            var f=BookOf(art);
            RejectPurchase(w,p,art);
            if(art is Giant or Swords)w.AcquireWear(p,Armory.Weapon(1,2),true);
            check(Give(w,p,art)&&p.Stones==5000&&!w.Sales.ContainsKey(f.Key)&&p.Reading(art)!=null,"gift "+art);
            w.Advance(f.Years*Year-1);
            check(!p.Knows(art)&&p.Reading(art)!.Due==w.Tick+1,"study duration "+art);
            Continue(w,1,"finish after reload "+art);check(p.Knows(art),"mastery "+art);
            if(art is Giant or Swords){
                check(p.MainSecret==art&&p.Wearing(BodySlot.Weapon)==null&&!w.AcquireWear(p,Armory.Weapon(1,1),true)&&
                    w.AcquireWear(p,Armory.Weapon(1,0),true)==(art==Swords),"main weapon rule "+art);
                check(w.SelectSecret(p,None)&&w.AcquireWear(p,Armory.Weapon(1,1),true),"remove main restriction "+art);
            }
        }
        {
            var w=Make();var p=Add(w,Discipline.Spell,1);
            check(Give(w,p,Marsh)&&p.Bag.CopiesOf(Marsh)==1&&p.Reading(Marsh)==null,"a gifted manual waits in the bag for eligibility");
            p.Roots=31;
            Continue(w,Month,"gifted manual starts after eligibility and survives reload");
            check(p.Reading(Marsh)!=null,"eligible owner starts reading a held manual");
        }
        foreach(var book in Manuscripts){
            var w=Make();var art=book.Art;
            w.SetOffer(PillKey,new(w.I("pillPrice"),0,false));
            Actor Reader(){
                var p=Add(w,art switch{Swords or Giant=>Discipline.Body,WolfGod=>Discipline.Spirit,Marsh or Waves=>Discipline.Spell,_=>Discipline.None});
                if(art==Waves)w.Promote(p,true);
                if(art==Lovers&&Pair(w,p,Add(w,female:true))!="")throw new Exception("manual market spouse");
                return p;
            }
            var seller=Reader();var buyer=Reader();var recipient=Reader();
            seller.Links[recipient.Id]=new(){Like=72,Trust=35};recipient.Links[seller.Id]=new(){Like=72,Trust=35};
            seller.PreviouslyMet(recipient);
            check(Give(w,seller,art)&&w.OfferedManuals(seller,art)==0&&!w.CanOfferGift(seller,recipient),"reserve sole study copy "+art);
            check(w.GiveTreasure(seller,book.Key,2)&&w.OfferedManuals(seller,art)==2,"post only two surplus volumes "+art);
            var lines=new List<MarketLine>();
            MarketLine Quote(Actor viewer){
                w.ReadMarket(viewer,lines);
                return lines.Single(q=>q.IsManual);
            }
            var quote=Quote(buyer);
            var loaded=Copy(w);loaded.ReadMarket(loaded.Get(buyer.Id)!,lines);
            check(quote.Wanted&&quote.Total==2&&lines.Single(q=>q.IsManual)==quote&&Storage.Hash(w)==Storage.Hash(loaded),
                "local offer restores with the same quote "+art);
            w.SetConsignment(seller,false);string before=Storage.Hash(w);
            check(!w.BuyPosted(buyer,quote.Product,quote.Price)&&!w.FinishGiftVisit(seller,recipient)&&Storage.Hash(w)==before,
                "paused consignments block purchase and automatic gift "+art);
            w.SetConsignment(seller,true);int buyerCash=buyer.Stones,sellerCash=seller.Stones;
            quote=Quote(buyer);before=Storage.Hash(w);
            check(!w.BuyPosted(buyer,quote.Product,quote.Price+1)&&Storage.Hash(w)==before,"stale quotes cannot debit buyer "+art);
            bool bought=art==Marsh?w.SeekGoods(buyer,quote.Product/32):w.BuyPosted(buyer,quote.Product,quote.Price);
            check(bought&&buyer.Stones==buyerCash-quote.Price&&seller.Stones==sellerCash+quote.Price&&
                buyer.Bag.CopiesOf(art)==1&&seller.Bag.CopiesOf(art)==2&&buyer.Reading(art)==null&&Quote(buyer).Total==1,
                "buy one local volume, requote stock and settle exact funds "+art);
            check(!Quote(buyer).Wanted&&!w.CanOfferGift(seller,buyer)&&w.OfferedGiftName(seller,recipient).Contains(book.Name)&&
                w.FinishGiftVisit(seller,recipient)&&seller.Bag.CopiesOf(art)==1&&recipient.Bag.CopiesOf(art)==1&&
                recipient.Reading(art)==null&&recipient.Stones==sellerCash&&!w.CanOfferGift(seller,recipient),
                "gift the remaining surplus and avoid duplicate copies "+art);
            w.ReadMarket(buyer,lines);
            check(lines.All(q=>!q.IsManual)&&w.PurchaseBlock(buyer,book.Key)=="仅可天赐"&&!w.BuyTreasure(buyer,book.Key),
                "gift withdraws the listing while treasury stays gift-only "+art);
            Continue(w,Month,"trade and gift continue identically after reload "+art);
            check(buyer.Reading(art)!=null&&recipient.Reading(art)!=null,"both new readers start separate study "+art);
            var next=Reader();
            check(w.InstantSecret(seller,art)==""&&Quote(next) is {Wanted:true,Total:1} last&&
                w.BuyPosted(next,last.Product,last.Price)&&seller.Knows(art)&&seller.Bag.CopiesOf(art)==0&&
                next.Bag.CopiesOf(art)==1&&!next.Knows(art)&&buyer.Reading(art)!=null&&recipient.Reading(art)!=null,
                "瞬间学成后留用卷可立即成交，买方仍须学习 "+book.Name);
        }
        {
            var w=Make();var seller=Add(w,Discipline.Body);var buyer=Add(w,Discipline.Spell,16);var unfit=Add(w,Discipline.Body);
            seller.Links[buyer.Id]=new(){Like=72,Trust=35};seller.Links[unfit.Id]=new(){Like=72,Trust=35};
            seller.PreviouslyMet(buyer);seller.PreviouslyMet(unfit);
            check(Give(w,seller,Marsh)&&w.OfferedManuals(seller,Marsh)==1&&!w.CanOfferGift(seller,unfit)&&w.CanOfferGift(seller,buyer),
                "seller offers the only unusable volume to a compatible friend");
            var lines=new List<MarketLine>();w.ReadMarket(unfit,lines);
            var quote=lines.Single(q=>q.IsManual);
            check(!quote.Wanted&&!w.BuyPosted(unfit,quote.Product,quote.Price),"an incompatible cultivator cannot buy the volume");
            w.Advance(buyer.Id%Month);
            check(buyer.Bag.CopiesOf(Marsh)==1&&seller.Bag.CopiesOf(Marsh)==0&&w.Trades.LastItem.Contains(BookOf(Marsh).Name),
                $"the scheduled market visit buys the compatible volume without player input (last sale {w.Trades.LastItem}, seller {seller.Bag.CopiesOf(Marsh)}, buyer {buyer.Bag.CopiesOf(Marsh)}, actions {seller.Act}/{buyer.Act})");
        }
        {
            var w=Make();var p=Add(w);var q=Add(w,female:true);
            check(Pair(w,p,q)==""&&Give(w,p,Lovers)&&q.Reading(Lovers)==null,"one couple starts one shared volume");
            w.Advance(Year*15);
            check(p.Knows(Lovers)&&!q.Knows(Lovers)&&q.Reading(Lovers)?.Due==30*Year,"hand-off at year 15");
            p.Act=q.Act=Work.Meditate;
            check(w.DualRate(p)==1,"one reader gets no bonus");
            Continue(w,15*Year,"dual course saved and completed at 30");
            check(q.Knows(Lovers)&&w.DualRate(p)==3&&w.DualRate(q)==3,"couple qi multiplier");
            w.Promote(p,true);check(w.DualRate(p)==2,"couple foundation multiplier");
            w.Promote(p,true);check(w.DualRate(p)==1.5,"couple core multiplier");
            q.Act=Work.Rest;check(w.DualRate(p)==1,"no solo benefit");
        }
        {
            bool ok=false,fail=false;
            for(int seed=20;seed<180&&(!ok||!fail);seed++){
                var w=Make(seed);var p=Add(w,Discipline.Spirit);var q=Add(w,Discipline.Body,1);var other=Add(w);
                w.Apprentice(p,other,true);w.Apprentice(p,q,true);
                p.NatureIds=[HeartId("邪恶")];Know(p,Yin);p.End=10*Year+1;
                w.Advance(1);if(p.Manuals?.Mark!=q.Id)throw new Exception("mark failed");
                w.Advance(3*Year-1);if(w.Get(p.Id)==null)throw new Exception("too early");
                var replay=Copy(w);int sum=p.Stones+q.Stones;long ore=p.Bag.Ore+q.Bag.Ore;
                int[] arts=p.Arts.ToArray();int gear=p.Bag.Gear.Count+q.Bag.Gear.Count;
                var start=p.History.First();
                w.Advance(1);replay.Advance(1);
                if(Storage.Hash(w)!=Storage.Hash(replay))throw new Exception("rebirth roll drift");
                if(w.Get(q.Id)==null){
                    var soul=w.People.Single(x=>x.Manuals?.Former==p.Id);
                    check(soul.Roots==1&&soul.Name==q.Name&&soul.Stones==sum&&soul.Bag.Ore==ore&&soul.Bag.Gear.Count==gear&&
                        soul.Type==p.Type&&soul.Path==p.Path&&soul.Arts.SequenceEqual(arts)&&soul.History[0]==start&&soul.Voice!=null&&
                        soul.NatureIds.SequenceEqual(p.NatureIds)&&soul.Links.Count==0&&soul.Teacher==0&&w.Get(p.Id)==null,"rebirth body, soul, bag, relations, history seed "+seed);
                    if(!ok)Continue(w,2*Month,"rebirth save continuation");ok=true;
                }else{
                    check(w.Get(p.Id)==null&&q.Voice!.Text.Contains("夺舍")&&q.History.Last().Text.Contains("夺舍"),"backfire noticed by apprentice seed "+seed);
                    Continue(w,2*Month,"backfire save continuation");fail=true;
                }
            }
            check(ok&&fail,"both fates exercised");
        }
        {
            (long time,double spent) Fly(bool learned,bool sea){
                const int A=32*64+13,B=A+37;
                var m=new Region{Name="中州",Width=64,Height=64,Cells=Enumerable.Repeat((byte)1,4096).ToArray(),Wild=true};
                for(int c=0;c<4096;c++)if(c%64 is >=26 and <38)m.Cells[c]=(byte)(sea?Ground.Sea:Ground.Peak);
                var w=new World(41,0,rules,config,[m]);var p=w.SpawnAt(0,A,new(){Roots=4});
                w.Promote(p,true);w.Promote(p,true);
                if(learned)Know(p,Waves);
                if(!w.Send(p,w.Locate(0,B),false)||p.Mode!=Way.Escape)throw new Exception("water route");
                long due=p.Until;double qi=p.Spirit;
                w.Advance(due/2);
                Continue(w,(int)(due-w.Tick),"flight continuation "+learned+"/"+sea);
                return (due,qi-p.Spirit);
            }
            var a=Fly(false,true);var b=Fly(true,true);
            check(a.time>b.time&&Close(a.spent,12)&&Close(b.spent,6),$"sea leg {a} vs {b}");
            check(Fly(false,false)==Fly(true,false),"no mountain discount or speedup");
        }
        {
            var w=Make();var p=Add(w,Discipline.Spell,16);w.GiveSword(p);p.NatureIds=[HeartId("善良")];
            w.Config["shopChance"]=100;w.Advance(Year);
            check(Manuscripts.All(book=>!w.Sales.ContainsKey(book.Key)&&p.Bag.CopiesOf(book.Art)==0)&&p.Manuals==null,
                "maximum shopping chance with eligible funded AI still yields no manual purchase");
            check(Give(w,p,Marsh),"gift Marsh after a year of autonomous shopping");
            w.Advance(5*Year);check(p.Knows(Marsh),"AI completes five years after the gift");
            var q=Add(w,Discipline.Body);
            p.X=p.FromX=p.ToX=0;q.X=q.FromX=q.ToX=90;
            p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=0;
            check(w.Possess(p)&&w.PlayerChallenge(p,q,DuelMotive.Wealth)=="","possessed combat");
            int slot=Array.IndexOf(w.PlayerAttacks(p),BookOf(Marsh).Name);
            check(slot>=0&&w.PlayerStrike(p,90,0,slot)==""&&w.AuraOf(p)!.Contains(90,0)&&
                !w.PlayerAttacks(p).Contains(BookOf(Marsh).Name),"manual ground cast, one cooldown");
            Continue(w,12,"manual marsh continuation");
        }
        {
            var w=Make();var p=Add(w);var q=Add(w,female:true);
            Pair(w,p,q);q.Act=Work.Meditate;
            var before=new MindFrame();w.Observe(p,before);
            Know(p,Lovers);Know(q,Lovers);var after=new MindFrame();w.Observe(p,after);
            check(after.Weight[(int)Work.Meditate]>before.Weight[(int)Work.Meditate],"actual meditation decision weight increases with partner");
            p.Act=Work.Meditate;double start=p.Xp,gain=w.Rate(p)/12;w.Advance(Month);
            check(Close(p.Xp-start,gain)&&w.DualRate(p)==3,"joint monthly cultivation reaches XP");
            w.EditTie(p,q,DivineTie.Unpair);check(w.DualRate(p)==1,"no benefit after divorce");
        }
        {
            var w=global::FreeWarTests.Field(rules,1,19,encircle:true);
            var campaign=w.Campaigns.Single();
            var caster=w.Get(campaign.SideA.Single())!;
            check(campaign.SideB.All(id=>OwnBody(w.Get(id)!)!=null),"nineteen opponents entered same campaign field");
            // Deployment can push the outermost fighters beyond the radius.
            // Start the measured tick with all nineteen in the ring.
            var me=OwnBody(caster)!;
            int k=0;
            foreach(int id in campaign.SideB){
                var e=OwnBody(w.Get(id)!)!;double angle=k++*Math.Tau/19;
                e.X=e.PrevX=e.HomeX=me.X+Math.Cos(angle)*64;
                e.Y=e.PrevY=e.HomeY=me.Y+Math.Sin(angle)*38.4;
            }
            w.Advance(1);
            int hits=caster.Encounter!.Rounds.Where(r=>r.Attack.Move=="万剑一发").Select(r=>r.Target).Distinct().Count();
            check(hits==18,"campaign 1 v 19, eighteen unique hits, no friendly fire");
            Continue(w,18,"campaign blade contacts replay");
            Continue(w,110,"war settlement replay");
        }
        {
            double Walk(bool giant,bool marsh,bool controlled){
                var w=Make();var p=Add(w,Discipline.Body);var q=Add(w,Discipline.Spell);
                // Measure the movement multiplier before the optional melee sprint
                // or the giant's close-range stopping distance affects the stride.
                p.X=p.FromX=p.ToX=0;q.X=q.FromX=q.ToX=56;
                p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=0;
                if(!giant&&!controlled&&!w.AcquireWear(p,Armory.Weapon(1,2),true))throw new Exception("stride fixture spear");
                if(giant){Know(p,Giant);w.AutoSecret(p);}
                if(marsh)Know(q,Marsh);
                if(controlled)w.Possess(p);
                var d=w.Challenge(p,q,DuelMotive.Wealth)??throw new Exception("walk duel");
                if(controlled){
                    if(giant)w.InvokeSecret(p,0,0,56,0);
                    w.PlayerMove(p,60,0);
                }
                w.Advance(1);
                var b=d.Live!.A;
                double distance=LengthOf(b.X-b.PrevX,b.Y-b.PrevY);
                Continue(w,7,"movement reload "+giant+"/"+marsh+"/"+controlled);
                return distance;
            }
            foreach(bool controlled in new[]{false,true}){
                double step=Walk(false,false,controlled);
                check(step>0&&Close(Walk(true,false,controlled),step*5)&&Close(Walk(true,true,controlled),step*1.25),
                    "fivefold steps and 75% mire reduction, player="+controlled);
            }
        }
        {
            var w=Make();var p=Add(w,Discipline.Body);var q=Add(w,Discipline.Body);
            Know(p,Giant);w.AutoSecret(p);
            p.X=p.FromX=p.ToX=0;q.X=q.FromX=q.ToX=25;
            p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=0;
            check(w.Possess(p)&&w.PlayerChallenge(p,q,DuelMotive.Wealth)=="","begin stomp duel");
            check(w.PlayerStrike(p,25,0,Array.IndexOf(w.PlayerAttacks(p),BookOf(Giant).Name))==""&&
                w.PlayerAttacks(p).SequenceEqual(new[]{Stomp})&&w.PlayerStrike(p,25,0)=="","only stomp while transformed");
            for(int t=0;t<12&&OwnBody(p)?.Cast==null;t++)w.Advance(1);
            var shot=OwnBody(p)!.Cast!;
            check(shot.Blow.Move==Stomp&&shot.Kind==CastKind.Ground&&shot.Release>w.Tick&&shot.Power==0,"stomp lifts before damage");
            Continue(w,(int)(shot.Release-w.Tick),"mid-stomp save through release");
            check(shot.Resolved==w.Tick&&!shot.Miss&&shot.Power>0&&p.Encounter!.Rounds.Any(r=>r.Attack.Move==Stomp),"stomp lands once on release");
            check(!Touches(shot,new(){X=shot.X+StompRadius+1,Y=shot.Y},out _),"outside landing footprint is not hit");
        }
        {
            var w=global::FreeWarTests.Field(rules,2,6,stomp:true);
            var war=w.Campaigns.Single();
            var p=w.Get(war.SideA.First(i=>w.Get(i)!.Knows(Giant)))!;
            var me=OwnBody(p)!;
            for(int k=0;k<45&&me.Cast==null;k++)w.Advance(1);
            var shot=me.Cast!;
            check(shot is {Kind:CastKind.Ground}&&shot.Blow.Move==Stomp,"giant AI commits to ground attack");
            w.Advance((int)(shot!.Release-w.Tick-1));
            void Place(int id,double x,double y){
                var b=OwnBody(w.Get(id)!)!;
                b.X=b.PrevX=b.HomeX=shot.AimX+x;
                b.Y=b.PrevY=b.HomeY=shot.AimY+y*.6;
            }
            var targets=war.SideB.ToArray();
            for(int j=0;j<5;j++)Place(targets[j],32*Math.Cos(j*1.2566),32*Math.Sin(j*1.2566));
            Place(targets[5],85,0);Place(war.SideA.Single(id=>id!=p.Id),0,0);
            Continue(w,1,"campaign stomp restores through impact");
            check(shot.Victims.Length==5&&shot.Victims.ToHashSet().SetEquals(targets.Take(5)),"all five foes, no cap, no ally or distant foe "+string.Join(',',shot.Victims));
            var hits=p.Encounter!.Rounds.Where(r=>r.Attack.Move==Stomp&&r.Launched==w.Tick).ToArray();
            check(hits.Length==5&&hits.All(h=>h.Targets==5&&h.Attack.Loss>0)&&w.AuraOf(p)?.StompAt==w.Tick,"five individual damage records");
            Console.WriteLine($"STOMP at {w.Tick} radius={shot.Radius} targets={string.Join(',',shot.Victims)} ally=0 outside=0");
            Continue(w,4,"campaign five impacts survive reload without double damage");
        }
        {
            const int mid=48*96+48;
            var w=global::WorldCollisionTests.Field(rules,Ground.Peak);
            var m=w.Maps[0];var (x,y)=m.Point(mid);var p=w.SpawnAt(0,mid+96-1);
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);Know(p,Giant);w.AutoSecret(p);
            var q=w.SpawnAt(0,mid+96-1);
            p.X=p.FromX=p.ToX=x-49;p.Y=p.FromY=p.ToY=y;
            q.X=q.FromX=q.ToX=x-78;q.Y=q.FromY=q.ToY=y;
            check(w.Possess(p)&&w.PlayerChallenge(p,q,DuelMotive.Wealth)==""&&w.InvokeSecret(p,p.X,p.Y,q.X,q.Y),"giant at mountain wall");
            var me=OwnBody(p)!;
            check(w.GroundClear(0,me.X,y,me.X,y)&&!w.GroundClear(0,me.X,y,me.X+22.5,y),"clear start and wall within a giant stride");
            w.PlayerMove(p,x+90,y);
            w.Advance(1);
            check(me.X==me.PrevX&&w.GroundClear(0,me.PrevX,me.PrevY,me.X,me.Y),$"oversized step cannot cross blocked ground, wall {x},{y} from {me.PrevX},{me.PrevY} to {me.X},{me.Y} clear {w.GroundClear(0,me.PrevX,me.PrevY,me.X,me.Y)}");
        }
        {
            var w=Make();var p=Add(w,Discipline.Body);
            Know(p,Giant);w.AutoSecret(p);double stride=w.StrideLength(p);
            w.InvokeSecret(p,0,0,30,0);w.Advance(99);
            check(Close(w.StrideLength(p),5*stride),"stride active on last tick");
            w.Advance(1);check(Close(w.StrideLength(p),stride)&&w.PreviewSchool(p)?.Name!=Stomp,"normal stride and punch return at ten seconds");
        }
        {
            const int mid=48*96+48;
            var w=global::WorldCollisionTests.Field(rules);
            var p=w.SpawnAt(0,mid);
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);Know(p,Giant);w.AutoSecret(p);
            // Keep the intended journey free until the scheduled departure.
            p.Until=Year;
            w.InvokeSecret(p,p.X,p.Y,p.X,p.Y);
            w.Advance(95);
            check(w.GuideWalk(p,0,mid+30)==""&&p.Leg is {GiantTicks:5,Flight:0}&&p.Until>w.Tick+10,
                "ordinary journey straddles transformation expiry");
            var leg=p.Leg!;double length=p.Until-p.Since;
            double At(int tick)=>leg.At(tick/length,p);
            check(Close(At(4)-At(3),5*(At(9)-At(8))),"only the first five ticks get longer strides");
            Continue(w,10,"mid-journey restore through giant expiry");
        }
        {
            var w=Make();var p=Add(w,Discipline.Spirit);Know(p,WolfGod);
            p.X=p.FromX=p.ToX=0;p.Y=p.FromY=p.ToY=0;
            check(w.InvokeSecret(p,0,0,130,0),"wolf takes a free physical position");var a=w.AuraOf(p)!;
            check(w.SecretPower(p,a,2,130,0,130)==0,"wolf cannot hit from its summon point");
            w.Advance(3);
            w.StepWolfGod(p,a,2,0,0,130,0);
            double power=w.SecretPower(p,a,2,130,0,130);
            check(Close(power,2*w.FightingStats(p).Damage)&&w.SecretPower(p,a,2,130,0,130)==0,"claw double damage in contact range, once per interval");
            w.Advance(40*TickRate-1-w.Tick);
            check(!w.InvokeSecret(p,0,0,30,0),"wolf on cooldown at 39.9 seconds");
            w.Advance(1);check(w.InvokeSecret(p,0,0,30,0),"wolf available at 40 seconds");
        }
        foreach(var art in new[]{Swords,Marsh,WolfGod,Giant}){
            var w=Make();var p=Add(w,art switch{WolfGod=>Discipline.Spirit,Marsh=>Discipline.Spell,_=>Discipline.Body});
            var q=Add(w,Discipline.Body);
            p.X=p.FromX=p.ToX=0;q.X=q.FromX=q.ToX=58;
            p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=0;
            Know(p,art);w.AutoSecret(p);
            var before=w.FightingStats(p);
            var d=w.Challenge(p,q,DuelMotive.Wealth)??throw new Exception("duel start");
            var live=d.Live!;
            w.Advance(1);
            var aura=w.AuraOf(p);
            check(aura?.Art==art&&w.SecretReady(p,art)==1+BookOf(art).Cooldown*TickRate,"AI cast and cooldown "+art);
            if(art==Swords)check(aura!.Blades?.Count==1&&p.Encounter!.Rounds.Any(r=>r.Attack.Move=="万剑一发"),"contact hit and sword round");
            if(art==Giant)check(Close(w.FightingStats(p).Damage,before.Damage*2)&&Close(w.FightingStats(p).Defense,before.Defense*2),"giant doubles stats");
            if(art==Marsh)check(live.B.Mired&&!live.A.Mired&&live.B.Mobility==.25&&aura!.Contains(58,0)&&!aura.Contains(300,0),"oriented enemy-only marsh");
            if(art==WolfGod){
                check(w.PackLimit(p)==0&&live.B.PushUntil>w.Tick&&aura!.Wolf is {Placed:true}&&p.Encounter!.Rounds.Count==0,
                    "howl, physical deployment and wolf exclusion");
                for(int i=0;i<22&&p.Encounter?.Rounds.Any(r=>r.Attack.Move.Contains("爪击"))==false;i++)w.Advance(1);
                check(p.Encounter?.Rounds.Any(r=>r.Attack.Move.Contains("爪击"))==true,"wolf god closes before claw contact");
            }
            File.WriteAllBytes(Path.Combine(output,art+".wxs"),Storage.Encode(w));
            Continue(w,23,"in-flight combat continuation "+art);
            Continue(w,77,"combat expiration "+art);
            check(w.AuraOf(p)==null&&!w.InvokeSecret(p,0,0,30,0)&&
                (art!=WolfGod||w.PackLimit(p)>0),"ten seconds end, cooldown not reset "+art);
        }
        {
            var w=Make();var p=Add(w,Discipline.Body);Know(p,Swords);w.AutoSecret(p);
            w.InvokeSecret(p,0,0,0,0);var a=w.AuraOf(p)!;
            int hits=0;
            for(int id=2;id<=20;id++)if(w.SecretPower(p,a,id,33,0,33)>0)hits++;
            check(hits==18&&a.Blades!.Select(x=>x.Blade).Distinct().Count()==18&&w.SecretPower(p,a,2,33,0,33)==0,"18 different flying swords, no duplicate strikes");
            w.Advance(TickRate);check(Close(w.SecretPower(p,a,2,0,0,0),w.FightingStats(p).Damage*1.2),"120% once per second");
        }
    }
}
