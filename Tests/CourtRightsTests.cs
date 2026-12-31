using WenXian.Sim;
using static WenXian.Sim.World;

static class CourtRightsTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int n=96,c=n*48+31;
        World Make(bool mountain=false){
            var pixels=Enumerable.Repeat((byte)1,n*n).ToArray();
            if(mountain)pixels[c-1]=3;
            var m=Region.Generate(315,0,n,n,pixels:pixels);
            if(mountain)m.Manual.Add(new(c-1,c,1,1));
            return new(418,0,rules,new(rules.Default){
                ["visitors"]=0,["sectChance"]=0,["settle"]=0,["shopChance"]=0,["artisanRate"]=0,
                ["insight"]=0,["findWear"]=0,["annual"]=5,["courtShare"]=0,["buildMonths"]=120,
                ["produceEffort"]=0,["medicineEffort"]=0
            },[m]);
        }
        Actor Person(World w,int cell,int roots=3){
            var p=w.SpawnAt(0,cell,new BirthPlan{Type=0,Goal=0,Roots=roots});
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);p.Stones=0;p.Until=Year*5;w.SetConsignment(p,false);return p;
        }
        Sect Found(World w,int site=c){
            var p=Person(w,site);p.Stones=1000;
            if(!w.FoundSect(p))throw new Exception("foundation fixture");
            return w.Leads(p)!;
        }
        bool FloorIsOpen(World w,Sect s,Building room){
            var site=w.Sites[s.Site];
            var box=new HouseBase(s.Appearance,room,site.X,site.Y);
            return w.HouseClear(w.Area[s.Site],box.X,box.Y,box.X,box.Y);
        }
        void House(World w,Sect s,Hall h){
            var m=w.Maps[w.Area[s.Site]];var b=s.Survey(m,h)??throw new Exception("missing test plot");
            if(!m.OccupiedPlots.Add(b.Cell(m,s.Site)))throw new Exception("duplicate test plot");
            s.Buildings.Add(b);
            // SpawnAt may already have cached this yard. As in ExpandHouse,
            // invalidate its trees and walls before placing the next resident.
            w.ConstructionRevision++;
            check(!FloorIsOpen(w,s,b),$"new {h} {b.Number} blocks outdoor placement before saving");
        }
        Actor Join(World w,Sect s,int roots=3,bool elder=false){
            if(elder)House(w,s,Hall.Elder);
            if(!elder&&s.Vacancy(Hall.Dorm)==null)House(w,s,Hall.Dorm);
            var p=Person(w,w.Cell(s.Site)+1,roots);
            if(!w.Admit(s,p,elder))throw new Exception("admit: "+w.AdmissionBlock(s,p,elder));
            return p;
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void StartIndoors(World w,Actor p){
            // Time the shifts from the first month on site, clear of approach traffic.
            p.Site=p.Home;
            var at=w.Sites[p.Home];
            p.X=p.FromX=p.ToX=at.X;p.Y=p.FromY=p.ToY=at.Y;
            check(w.IndoorAt(p)!=null,"worker starts in assigned quarters");
        }
        void Replay(World w,int ticks,string name){
            var copy=Round(w);
            check(Storage.Hash(w)==Storage.Hash(copy),name+" roundtrip");
            if(ticks>1){
                w.Advance(1);copy.Advance(1);
                check(Storage.Hash(w)==Storage.Hash(copy),name+" first tick after reload");
                ticks--;
            }
            w.Advance(ticks);copy.Advance(ticks);
            check(Storage.Hash(w)==Storage.Hash(copy),name+" deterministic replay");
            check(Storage.Hash(w)==Storage.Hash(Round(w)),name+" roundtrip after replay");
        }
        {
            var w=Make();var s=Found(w);var chief=w.Get(s.Leader)!;
            var disciple=Join(w,s);var second=Join(w,s);
            w.Config["courtShare"]=20;
            s.Stones=0;w.Tick=Year;w.CourtPayday(s);
            check(s.Distributed==0&&disciple.Stones==0&&second.Stones==0&&s.Due.Count==0,"空公库不发灵石，不积欠俸");
            s.Stones=5000;w.Tick+=Year;
            long vault=s.Stones,expense=s.Expense,budget=w.RegularBudget(s);
            w.CourtPayday(s);
            long wages=disciple.Stones+second.Stones;
            check(budget>0&&disciple.Stones>0&&second.Stones>0&&chief.Stones==0&&
                wages==budget&&s.Distributed==wages&&vault-s.Stones==wages&&s.Expense-expense==wages&&
                s.Accounts.Where(e=>e.Tick==w.Tick&&e.Reason=="岁末发俸").Sum(e=>-e.Change)==wages,
                $"弟子实收 {wages} 枚，公库从 {vault} 减至 {s.Stones}，支出和公账逐笔相符");
            w.CourtPayday(s);
            check(vault-s.Stones==wages&&disciple.Stones+second.Stones==wages,"同一岁末不会二次结算");
        }
        {
            var w=Make();var s=Found(w);var disciple=Join(w,s);
            // Isolate the yearly payroll from discretionary construction and pill production.
            w.Config["expandCost"]=100000;
            StartIndoors(w,disciple);disciple.Act=Work.Calm;w.Config["courtShare"]=20;
            s.Stones=5000;w.Advance(Year-1);
            long before=s.Stones,expense=s.Expense;
            check(s.Distributed==0,"岁末前未领俸");
            Replay(w,1,"岁末发俸");
            var payroll=s.Accounts.Single(e=>e.Tick==Year&&e.Reason=="岁末发俸");
            check(s.LastShare==Year&&s.Distributed>0&&payroll.Name==disciple.Name&&-payroll.Change==s.Distributed&&
                before-s.Stones==s.Distributed&&s.Expense-expense==s.Distributed,
                $"自然跨年只从本宗公库领俸 {s.Distributed} 枚");
        }
        {
            var w=Make();var s=Found(w);var head=w.Get(s.Leader)!;var elder=Join(w,s,3,true);
            for(int i=0;i<97;i++)Join(w,s);
            check(s.Roster.Count==99&&s.Direct.Count==0,"99 roster has no direct seat");
            var chosen=Join(w,s,1);
            check(s.Seats is >=3 and <=5&&s.Direct.Count==s.Seats&&s.Direct.ContainsKey(chosen.Id)&&
                s.Direct.Values.All(x=>x.Sponsor==head.Id||x.Sponsor==elder.Id),"100 roster single-root first, sponsor fills vacant seats");
            var ordinary=s.Roster.Select(w.Get).OfType<Actor>().First(p=>w.PositionInSect(p)=="弟子");
            s.Stones=1999;
            check(!w.RequiredDuty(s,head)&&w.RequiredDuty(s,elder)&&w.RequiredDuty(s,chosen)&&w.RequiredDuty(s,ordinary),"1999 chief alone exempt");
            check(!w.MoveMaterial(s,ordinary,5,false,1)&&!w.MoveMaterial(s,chosen,5,false,1)&&!w.MoveMaterial(s,ordinary,0,false,1),"no ordinary or direct cash");
            check(w.DismissDirect(s,chosen)&&!s.Direct.ContainsKey(chosen.Id)&&s.Direct.Count==s.Seats,"discretionary removal and replacement");
            int last=s.Direct.Keys.First();w.Die(w.Get(last)!,"测试身故");
            w.FillDirect(s);check(s.Direct.Count==s.Seats-1&&s.Roster.Count==99,"roster drops below 100, no replacement");
            Join(w,s,1);check(s.Direct.Count==s.Seats,"return to 100 fills only vacant seat");
            Replay(w,Month,"100 people");
        }
        {
            // Fill the first dorm through real admissions, with plentiful cash for optional buildings too.
            var w=Make();var s=Found(w);s.Stones=10000;w.Config["buildMonths"]=1;
            for(int i=0;i<Building.DormBeds-1;i++)Join(w,s);
            check(w.NextConstruction(s)==Hall.Alchemy,"one empty bed leaves facilities ahead of expansion");
            Join(w,s);
            check(w.NextConstruction(s)==Hall.Dorm&&s.Count(Hall.Dorm)==1,"a full first dorm takes priority over facilities");
            var next=s.Survey(w.Maps[0],Hall.Dorm)!;
            check(FloorIsOpen(w,s,next),"future dorm footprint open before construction");
            Replay(w,Month,"normal dorm expansion");
            check(s.SiteWork?.Plot.Kind==Hall.Dorm&&!FloorIsOpen(w,s,next)&&s.Count(Hall.Dorm)==1,"scaffold blocks placement but has no beds");
            for(int i=0;i<Year&&s.Count(Hall.Dorm)==1;i++)w.Advance(1);
            check(s.Count(Hall.Dorm)==2&&!FloorIsOpen(w,s,next),"new dorm blocks placement on the completion tick");
            Replay(w,Month,"completed dorm");
        }
        {
            var w=Make();var s=Found(w);s.Stones=10000;
            for(int i=0;i<Building.DormBeds;i++)Join(w,s);
            // Retain the occupied plots, as after selling the rest of the original grant.
            s.Land=new();
            foreach(var b in s.Buildings)s.Land.Add(b.Cell(w.Maps[0],s.Site));
            check(s.Survey(w.Maps[0],Hall.Dorm)==null,"full dorm with no building site within the remaining holdings");
            Replay(w,Year,"necessary expansion of the land grant");
            check(s.SquareRadius==11&&s.Survey(w.Maps[0],Hall.Dorm)!=null,"housing shortage opens one further ring when the yard has no plot");
        }
        {
            var w=Make();w.Config["directSize"]=6;var s=Found(w);
            var chief=w.Get(s.Leader)!;var elder=Join(w,s,3,true);
            for(int i=0;i<8;i++)Join(w,s,1);
            var pupil=w.Get(s.Direct.Keys.First())!;
            check(s.Direct.All(kv=>w.Get(kv.Key)!.RootCount==1),"excess single roots limited by permanent seats");
            s.Stones=1999;
            for(int y=1;y<=10;y++){w.Tick=y*Year;w.CourtPayday(s);}
            check(s.Distributed==0&&s.Due.Count==0&&elder.Stones==0&&pupil.Stones==0,"ten years without stipend incur no debt");
            s.Stones=2000;w.Tick+=Year;w.CourtPayday(s);
            check(elder.Stones==100&&pupil.Stones==20&&s.Distributed==100+s.Seats*20&&w.Austerity(s),"2000 snapshot pays entire roster, immediately returns to duty");
            long before=s.Stones;w.CourtPayday(s);check(s.Stones==before,"no double pay");
            while(s.Vacancy(Hall.Dorm)!=null)Join(w,s);
            s.Stones=2000;w.Config["expandCost"]=1950-w.I("buildWage");w.Tick+=Year;w.CourtPayday(s);
            long debt=s.Due.Values.Sum();
            check(s.FixedPaid==50&&debt==w.FixedCost(s)-50,"reserve first, proportional fixed shortfall");
            w.Tick+=Year;w.CourtPayday(s);
            check(s.Due.Values.Sum()==debt&&s.FixedPaid==0,"historic debt frozen during suspension");
            s.Stones=4000;w.Tick+=Year;w.CourtPayday(s);
            check(s.Due.Count==0&&s.FixedPaid==debt+w.FixedCost(s),"historical debt paid once");
            int[] extra=[25,35,50,65,20,30,35,55,15,20,40,45,35,45,80,75];
            int[] approve=[65,75,70,80,85,90,95,95,60,85,65,90,70,85,75,90];
            int[] loot=[65,45,85,70,25,20,35,40,55,25,75,40,60,30,90,55];
            w.Apply(rules,new(w.Config){["natureWeight"]=0});
            for(int t=0;t<16;t++){chief.Type=t;check(w.ExtraStock(chief)==extra[t]&&w.Approval(chief)==approve[t]&&w.PlunderRate(chief)==loot[t],"MBTI "+Lore.Types[t]);}
            chief.Type=0;
            chief.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="慷慨")];
            w.Apply(rules,new(w.Config){["natureWeight"]=100,["elderBoost"]=0});
            var generous=(stock:w.ExtraStock(chief),approve:w.Approval(chief),loot:w.PlunderRate(chief));
            chief.Type=14;
            check(generous==(w.ExtraStock(chief),w.Approval(chief),w.PlunderRate(chief)),"full nature removes personality-type dependence from ordinary court percentages");
            chief.Type=0;
            w.Apply(rules,new(w.Config){["natureWeight"]=40});
            bool Mixed(int original,int inclination,int actual)=>Math.Abs(.6*original+.4*inclination-actual)<.71;
            check(Mixed(extra[0],generous.stock,w.ExtraStock(chief))&&Mixed(approve[0]-30,generous.approve,w.Approval(chief))&&Mixed(loot[0],generous.loot,w.PlunderRate(chief)),
                "court rates interpolate 60/40 within rounding tolerance");
            int yes=w.Approval(chief),reserve=w.ExtraStock(chief),take=w.PlunderRate(chief);
            chief.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="吝啬")];
            check(w.Approval(chief)<yes&&w.ExtraStock(chief)>reserve&&w.PlunderRate(chief)>take,
                "same chief with a different nature approves less, keeps and seizes more");
            chief.NatureIds=Enumerable.Range(0,Natures.Length).Where(i=>Natures[i].Name is "善良" or "无私" or "慷慨").ToArray();
            int generousBase=w.Approval(chief),light=w.PlunderRate(chief);
            w.Config["elderBoost"]=30;
            check(chief.NatureIds.Length==3&&w.Approval(chief)==Math.Min(100,generousBase+30)&&
                (w.Approval(chief),w.ExtraStock(chief),light)==(79,20,42),
                "elder bonus is added once after blending all three inclinations");
            chief.NatureIds=Enumerable.Range(0,Natures.Length).Where(i=>Natures[i].Name is "邪恶" or "贪婪" or "霸道").ToArray();
            check(chief.NatureIds.Length==3&&(w.Approval(chief),w.ExtraStock(chief),w.PlunderRate(chief))==(61,42,77),
                "same chief's combined motives affect approval and occupation gains");
            w.Config["keepINTJ"]=0;w.Config["plunderINTJ"]=100;
            check(w.ExtraStock(chief)==0&&w.PlunderRate(chief)==100,"explicit zero and full warehouse mandates remain binding");
        }
        {
            var w=Make();w.Config["directSize"]=4;var s=Found(w);var chief=w.Get(s.Leader)!;
            var elder=Join(w,s,3,true);var p=Join(w,s,1);Join(w,s);
            s.Stones=3000;s.Pills=5;s.ReceivedPills=5;
            w.Config["elderBoost"]=0;w.Config["agreeINTJ"]=0;
            check(!w.MovePill(s,elder,false)&&s.Pills==5&&w.RefusedUntil(s,elder,"丹药")==3*Month,"rejected application consumes no stock");
            w.Config["agreeINTJ"]=100;
            check(!w.MovePill(s,elder,false)&&w.MoveMaterial(s,elder,5,false,26),"category cooldown with separate cash approval");
            w.Tick=Month*3;check(w.MovePill(s,elder,false)&&s.Pills==4,"approval after cooldown");
            var blade=Armory.Get(1,BodySlot.Weapon,Affinity.Attack,0);
            w.AcquireWear(chief,blade,true);
            var item=chief.Bag.AttireItems!.Single();
            check(!w.MoveWear(s,chief,item,true)&&w.ChangeWear(chief,item)&&w.MoveWear(s,chief,item,true),"only unworn equipment may enter store");
            p.Site=w.Locate(0,c+26);
            check(!w.AtSect(p,s)&&w.MoveWear(s,p,item,false)&&!w.MoveWear(s,p,item,false)&&p.Wearing(BodySlot.Weapon)==item,"remote physical equipment withdrawal exactly once");
            check(w.RobePreference(chief)==70&&w.RobePreference(elder)==60&&w.RobePreference(p)==5,"role clothing preferences");
            w.Config["robeChief"]=100;long prev=s.Stones;int reserve=399*w.ExtraStock(chief)/100;w.ConsiderRobe(chief);
            check(w.OutfitOf(chief).Fancy&&prev-s.Stones==399+reserve&&chief.Stones==reserve,"chief receives the blended reserve and purchases first robe");
            w.Config["robeElder"]=100;w.ConsiderRobe(elder);
            check(w.OutfitOf(elder).Fancy&&elder.Stones==0,"approved elder robe shortfall");
            w.Promote(p,true);check(w.RobePreference(p)==40,"core preference");
            w.Promote(p,true);check(w.RobePreference(p)==70,"soul preference");
            w.Promote(p,true);check(w.RobePreference(p)==90,"spirit preference");
        }
        {
            var w=Make();var s=Found(w);var actor=Join(w,s);
            actor.Stones=123;
            var gear=Armory.Get(1,BodySlot.Weapon,Affinity.Attack,2);w.AcquireWear(actor,gear,true);
            var piece=actor.Bag.AttireItems!.Single();w.Die(actor,"测试身故");
            check(s.Stones==123&&s.Stock.AttireItems!.Contains(piece)&&!piece.Equipped&&!w.Estates.Values.Any(a=>a.Exists(e=>e.Owner==actor.Id)),"unclaimed estate belongs to public vault");
            Replay(w,1,"equipment provenance in warehouse");
            var water=(byte[])w.Maps[0].Cells.Clone();water[s.Buildings.Single(b=>b.Kind==Hall.Store).Cell(w.Maps[0],s.Site)]=0;
            w.Reshape(0,water);
            check(w.SunkenWear.Contains(piece.Id)&&!s.Has(Hall.Store),"destroyed warehouse retires item IDs");
            Replay(w,1,"lost warehouse");
        }
        {
            var w=Make();var s=Found(w);House(w,s,Hall.Forge);
            var worker=Join(w,s);w.SetVocation(worker,Vocation.Forge);
            StartIndoors(w,worker);
            s.Stones=1500;w.Config["craftMonths"]=1;worker.Shop.Next=Month;
            check(w.SectForge(s,worker,Design.Needle)&&s.Orders.Count==1,"paid raw materials, public work begins");
            s.Orders[worker.Id].Roll=99;s.Orders[worker.Id].Chance=5;
            int duration=s.Orders[worker.Id].Total;
            w.Advance(Month);Replay(w,(duration-1)*Month,"public work in progress");
            check(s.Stock.Gear.Count==0&&s.LabourPaid==2*duration&&worker.Stones==2*duration,"failed order still pays each real shift");
            check(w.SectForge(s,worker,Design.Needle),"repeat public order");
            s.Orders[worker.Id].Roll=0;
            w.Advance(duration*Month);
            check(s.Stock.Gear.Count==1&&s.Stock.Gear[0].Maker==worker.Id,"public product goes to warehouse");
        }
        {
            var w=Make();var a=Found(w);var b=Found(w,c+40);
            var chief=w.Get(a.Leader)!;b.Stones=4000;b.Stock.Ore=200;b.ReceivedPills=b.Pills=20;
            for(int i=0;i<20;i++){
                var blade=Armory.Weapon(1,i%7);
                var donor=Person(w,c+3+i);
                w.AcquireWear(donor,blade,true);var item=donor.Bag.AttireItems!.Single();
                w.ChangeWear(donor,item);donor.Bag.AttireItems?.Clear();(b.Stock.AttireItems??=[]).Add(item);
            }
            check(w.DeclareWar(a,b),"assault on a separate mountain gate");
            var war=w.Campaigns.Single();var site=war.HallTarget;
            check(site==b.Site&&w.CaptureWarehouse(war,a,b)==""&&a.Stones==0,"intact gate blocks plunder");
            war.Hold=w.I("warHold")-1;war.Breached=true;
            check(w.CaptureWarehouse(war,a,b)==""&&a.Stones==0,"breach alone is insufficient");
            war.Hold++;war.Mine=7;
            check(w.CaptureWarehouse(war,a,b)==""&&a.Stones==0,"mine victory blocks plunder");
            war.Mine=-1;war.HallTarget=-1;
            check(w.CaptureWarehouse(war,a,b)==""&&a.Stones==0,"border victory blocks plunder");
            war.HallTarget=site;
            int share=w.PlunderRate(chief);
            int gear=(20*share+(int)(IdentityRoll(w.Seed,war.Id,50181)%100))/100;
            check(w.CaptureWarehouse(war,a,b).Contains("掠库")&&a.Stones==40*share&&a.Stones+b.Stones==4000&&
                a.Stock.Ore==2*share&&a.Pills==share/5&&a.Stock.AttireItems!.Count==gear&&
                a.Stock.AttireItems.Concat(b.Stock.AttireItems!).Select(x=>x.Id).Distinct().Count()==20,"chief percentage, real transfer and unique gear");
            check(w.CaptureWarehouse(war,a,b)==""&&a.Stones==40*share,"same victory cannot pay twice");
        }
        {
            var w=Make();var s=Found(w);var parent=Join(w,s);var child=Join(w,s);
            parent.Family=new();parent.Family.Children.Add(child.Id);parent.Stones=137;
            w.Die(parent,"身故");check(child.Stones==137&&s.Stones==0,"eligible child inherits before the public warehouse");
            var victim=Join(w,s);victim.Stones=251;
            w.Die(victim,"遭劫",child);check(child.Stones==388&&s.Stones==0,"non-war spoils remain private");
        }
        {
            var w=Make();var s=Found(w);House(w,s,Hall.Forge);
            var first=Join(w,s);var second=Join(w,s);
            StartIndoors(w,second);
            w.SetVocation(first,Vocation.Forge);w.SetVocation(second,Vocation.Forge);
            s.Stones=1700;w.Config["craftMonths"]=1;w.Config["courtAid"]=0;
            check(w.SectForge(s,first,Design.Needle),"real public order before a vocation change");
            long after=s.Stones;var batch=s.Orders[first.Id];batch.Roll=0;
            w.SetVocation(first,Vocation.None);
            second.Shop.Next=Month;
            w.Advance(Month);
            long building=s.Accounts.Where(e=>e.Tick==Month&&(e.Reason.StartsWith("营建")||e.Reason.EndsWith("预留工钱"))).Sum(e=>-e.Change);
            check(!s.Orders.ContainsKey(first.Id)&&batch.Done==1&&second.Stones==2&&after-s.Stones==2+building,$"new worker continues batch without buying materials twice ({batch.Done}, {second.Stones}, {after-s.Stones})");
        }
        {
            var w=Make();var s=Found(w);var elder=Join(w,s,3,true);
            // Compare the same free elder before a voluntary journey can begin.
            s.Stones=2000;elder.Until=1;
            var shortfall=Round(w);
            w.Advance(1);
            check(elder.LastSurvey==0,"elder exempt when cash exactly meets threshold");
            shortfall.Sects[s.Site].Stones=1999;
            var worker=shortfall.Get(elder.Id)!;
            shortfall.Advance(1);
            check(worker.LastSurvey==1&&worker.Moving,"mandatory prospecting when no mine is known");
        }
        {
            var w=Make(true);var s=Found(w);var m=w.Mines.Values.Single();var chief=w.Get(s.Leader)!;
            var elder=Join(w,s,3,true);
            check(w.RaiseFlag(chief,m),"owned mine for duty");
            elder.Until=1;w.Advance(8);
            check(elder.TaskMine>=0||elder.QueueMine>=0||elder.InMine>=0,"poor court mobilizes a free elder");
        }
    }
}
