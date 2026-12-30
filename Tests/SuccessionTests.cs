using WenXian.Sim;
using static WenXian.Sim.World;

static class SuccessionTests {
    public static void Run(Rules rules){
        const int side=96,site=48*side+48;
        byte[] plain=Enumerable.Repeat((byte)1,side*side).ToArray();
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["settle"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["courtAid"]=0,["stipend"]=0,["insight"]=0,["findWear"]=0,["annual"]=5,["splitYears"]=1,["declineYears"]=1,["buildMonths"]=1
        };
        void Check(bool ok,string label){
            if(!ok)throw new Exception("M5 succession: "+label);
            Console.WriteLine("PASS   succession · "+label);
        }
        World New()=>new(418,0,rules,config,[Region.Generate(315,0,side,side,pixels:plain)]);
        Actor Born(World w,int cell=site+1,bool promote=true){
            var p=w.SpawnAt(0,cell,new BirthPlan{Type=0,Goal=0});
            if(promote)w.Promote(p,true);
            p.Stones=0;p.Until=Year*5;w.SetConsignment(p,false);return p;
        }
        (World w,Sect s,Actor p) Founded(){
            var w=New();var p=Born(w,site);p.Stones=1000;
            if(!w.FoundSect(p))throw new Exception("failed fixture founding");
            return (w,w.Sects[p.Site],p);
        }
        Actor Join(World w,Sect s,bool promote=true){
            var p=Born(w,promote:promote);
            if(!w.Admit(s,p))throw new Exception("failed fixture admission");
            return p;
        }
        void Flood(World w){
            var tiles=(byte[])plain.Clone();tiles[site]=0;w.Reshape(0,tiles);
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Reject(World w){
            try{Round(w);return false;}catch(InvalidDataException){return true;}
        }
        void Continue(World w,long ticks,string label){
            var other=Round(w);
            Check(Storage.Hash(w)==Storage.Hash(other),label+" · round trip");
            w.Advance(ticks);other.Advance(ticks);
            Check(Storage.Hash(w)==Storage.Hash(other)&&Storage.Hash(w)==Storage.Hash(Round(w)),label+" · replay");
        }
        void Travel(World w,Actor p,int cell){
            if(!w.Send(p,w.Locate(0,cell),true))throw new Exception("fixture travel failed");
            w.Advance(p.Until-w.Tick);
            if(p.Moving||w.Cell(p.Site)!=cell)throw new Exception("fixture arrival failed");
            p.Until=Year*5;
        }
        {
            var (w,s,head)=Founded();var worker=Join(w,s);var away=Join(w,s);
            w.Apply(rules,new(w.Config){["buildMonths"]=120,["courtShare"]=100,["courtAid"]=10,["courtFloor"]=0});
            Travel(w,away,site+25);
            // Isolate payday from active works with a legitimately occupied
            // footprint. The full quote must remain reserved throughout.
            var plot=s.Survey(w.Maps[0],Hall.Alchemy)!;
            var lot=new HouseBase(s.Appearance,plot,w.Sites[s.Site].X,w.Sites[s.Site].Y);
            var guest=Born(w,plot.Cell(w.Maps[0],s.Site));guest.X=lot.X;guest.Y=lot.Y;
            head.Stones=320+w.I("buildWage");
            Check(w.MoveMaterial(s,head,5,true,310+w.I("buildWage"))&&!w.MoveMaterial(s,worker,5,false,311)&&
                s.Income==310+w.I("buildWage")&&s.Expense==0&&s.Accounts.Count==1&&w.CourtReserve(s)==100+w.I("buildWage"),"only completed transfers are posted");
            s.Service[worker.Id]=100;
            w.Advance(Year-w.Tick-1);Continue(w,1,"yearly distribution");
            Check(s.Stones==100+w.I("buildWage")&&s.Distributed==210&&s.Expense==210&&head.Stones==10&&worker.Stones==210&&away.Stones==0&&
                s.Service.Count==0&&s.Accounts.Count==2&&s.Accounts.Last().Balance==100+w.I("buildWage"),"reserve retained, subsistence first, delivery weighted, absent member excluded");
            string before=Storage.Hash(w);w.CourtPayday(s);
            Check(before==Storage.Hash(w),"duplicate payday ignored");
            w.Apply(rules,new(w.Config){["courtShare"]=0});
            Check(w.MoveMaterial(s,worker,5,true,100),"cash returns to the same treasury");
            w.Advance(Year);
            Check(s.Stones==200+w.I("buildWage")&&s.Distributed==0&&s.Income-s.Expense==s.Stones,"zero distribution keeps all surplus");
            for(int i=0;i<65;i++)if(!w.MoveMaterial(s,head,5,true,1)||!w.MoveMaterial(s,head,5,false,1))throw new Exception("journal fixture");
            Check(s.Accounts.Count==120&&s.Stones==200+w.I("buildWage")&&s.Income-s.Expense==s.Stones&&Storage.Hash(w)==Storage.Hash(Round(w)),"journal history bounded, lifetime totals survive");
            s.Expense=-1;Check(Reject(w),"invalid treasury totals rejected");
        }
        {
            var (w,s,head)=Founded();var a=Join(w,s);var b=Join(w,s);var outsider=Born(w);
            var h=Storage.Hash(w);var list=w.Heirs(s);
            Check(list.Count==2&&list[0].Score==list[1].Score&&list[0].Person==a.Id&&h==Storage.Hash(w),"tied score, permanent ID, read-only inspector");
            Check(!w.Designate(s,head.Id)&&!w.Designate(s,outsider.Id)&&w.Designate(s,b.Id)&&w.Designate(s,0)&&w.Designate(s,b.Id),"invalid nominations rejected, nomination revocable");
            var invalid=Round(w);invalid.Sects[s.Site].Heir=outsider.Id;
            Check(Reject(invalid),"save cannot attach a stranger to an existing charter");
            s.Stones=89;w.Promote(a,true);w.Die(head,"易位测试");
            Check(s.Leader==b.Id&&s.Heir==0&&s.Stones==89&&s.Used(Hall.Dorm)==1&&s.Roster.Count==2,"designation over stronger rival, vault intact, bed released");
            Continue(w,Month,"designated successor");
        }
        {
            var (w,s,head)=Founded();var newcomer=Born(w);var early=Join(w,s);w.Advance(1);
            var doomed=Join(w,s);w.Admit(s,newcomer);w.Designate(s,doomed.Id);
            w.Die(doomed,"先故");w.Die(head,"辞世");
            Check(s.Leader==early.Id&&s.Heir==0&&w.Annals.Count(e=>e.Text.Contains("先故"))==1,"designated person predeceased, tied score goes by admission before ID");
        }
        {
            var (w,s,head)=Founded();var a=Join(w,s);Join(w,s);
            var b=Born(w,site+23);b.Stones=1000;w.FoundSect(b);
            var c=Born(w,site+42);c.Stones=1000;w.FoundSect(c);
            w.Die(a,"门人先故");w.Die(b,"邻宗灭亡");
            var clone=Round(w);
            foreach(var x in new[]{w,clone}){
                Join(x,x.Sects[head.Site]);
                var replacement=Born(x,site+23);replacement.Stones=1000;
                if(!x.FoundSect(replacement))throw new Exception("replacement court");
            }
            Check(Storage.Hash(w)==Storage.Hash(clone),"vacated rosters and court addresses reused in the same order after load");
        }
        {
            var (w,s,head)=Founded();var first=Join(w,s);var second=Join(w,s);var supporter=Join(w,s,false);
            w.Promote(first,true);
            supporter.Links[second.Id]=new(){Like=100,Trust=100};
            Check(w.Heirs(s)[0].Person==first.Id,"stronger candidate wins default weights");
            w.Apply(rules,new(w.Config){["heirBacking"]=100,["heirMight"]=1});
            Check(w.Heirs(s)[0].Person==second.Id,"changed weights affect real candidate order");
            w.Die(head,"辞世");
            Check(s.Leader==second.Id,"weight-adjusted successor installed");
        }
        {
            var (w,s,head)=Founded();var unwilling=Join(w,s);var next=Join(w,s);
            unwilling.Goal=1;unwilling.Belonging=20;
            Check(w.Designate(s,unwilling.Id)&&!w.Heirs(s).Single(c=>c.Person==unwilling.Id).Willing,"unwilling nominee is visible");
            w.Die(head,"辞世");
            Check(s.Leader==next.Id&&w.Annals.Count(e=>e.Person==unwilling.Id&&e.Text.Contains("辞谢"))==1,"one refusal, willing successor selected");
            Continue(w,Month,"refusal");
        }
        {
            var (w,s,head)=Founded();var traveller=Join(w,s);Join(w,s);
            traveller.Goal=1;traveller.Belonging=70;
            Check(w.Designate(s,traveller.Id)&&w.Heirs(s).Single(c=>c.Person==traveller.Id).Willing,
                "a traveller who feels at home in the sect can accept");
            w.Die(head,"辞世");
            Check(s.Leader==traveller.Id&&traveller.Goal==1,"traveller succeeds without giving up the aspiration");
            Continue(w,Month,"traveller successor");
        }
        {
            var (w,s,head)=Founded();var b=Join(w,s,false);var wanderer=Born(w);
            w.Die(head,"辞世");
            Check(s.Leader==0&&w.MemberOf(wanderer)==null&&!w.Designate(s,wanderer.Id),"no eligible member, outsider cannot usurp");
            w.Promote(b,true);w.Advance(Month);
            Check(s.Leader==b.Id,"vacant seat filled by a newly eligible member");
        }
        {
            var (w,s,head)=Founded();var preferred=Join(w,s);var rival=Join(w,s);var follower=Join(w,s,false);
            rival.Goal=3;rival.Values[5]=100;rival.Stones=1000;
            follower.Links[rival.Id]=new(){Like=95,Trust=95};
            s.Stones=80;s.Stock.Ore=215;
            long originalOre=s.Stock.Ore+head.Bag.Ore;
            Check(w.Heirs(s)[0].Person==rival.Id&&w.Designate(s,preferred.Id),"personal support changes ranking");
            w.Die(head,"辞世");Check(s.Rival==rival.Id&&s.Leader==preferred.Id,"unsuccessful supported rival persists");
            w.Config["sectSpacing"]=27; // The branch fixture travels exactly 27 cells.
            Travel(w,rival,site+27);
            w.Advance(Year-w.Tick-1);
            Check(w.Sects.Count==1&&s.Roster.SetEquals([preferred.Id,rival.Id,follower.Id]),"no early secession");
            Continue(w,1,"secession");
            var branch=w.Leads(rival);
            Check(branch!=null&&branch.OriginId==s.Id&&branch.Id!=s.Id&&branch.Roster.SetEquals([rival.Id,follower.Id])&&
                s.Roster.SetEquals([preferred.Id])&&s.Rival==0&&w.MemberOf(follower)==branch&&s.Stones==80&&s.Stock.Ore==originalOre&&
                branch.Stock.Ore==0&&branch.Stones==0&&rival.Stones==0&&branch.Used(Hall.Dorm)==1&&s.Used(Hall.Dorm)==0,
                "new identity, real payment, distinct rosters and no duplicated stock");
        }
        {
            var (w,s,head)=Founded();var b=Join(w,s);int id=s.Id;
            w.Designate(s,b.Id);s.Stones=425;
            Flood(w);w.Die(head,"洪水");
            Check(s.Leader==b.Id&&s.Declining&&s.Land.Count==441&&w.DeclineLeft(s)==Year&&s.Has(Hall.Store)&&!w.Admit(s,Born(w)),
                "hall lost with leader, original rights and replacement preserved");
            Continue(w,Month,"destroyed hall");
            Check(s.Declining&&s.SiteWork?.Builder==b.Id,"successor travels before restoring the hall");
            for(int i=0;i<Year&&s.Declining;i++)w.Advance(1);
            Check(s.Id==id&&!s.Declining&&s.Stones==125&&s.DeclinedAt==-1&&w.Annals.Count(e=>e.Text.Contains("复宗"))==1,
                "same identity, one payment and one restoration");
        }
        {
            var (w,s,head)=Founded();var b=Join(w,s,false);s.Stock.Ore=55;s.Stones=22;
            long originalOre=s.Stock.Ore+head.Bag.Ore;
            w.SeedHistoricalArt(b);var manual=w.Laws[b.Arts.Last()];
            Flood(w);w.Die(head,"洪水");w.Advance(Year-1);
            Check(w.DeclineLeft(s)==1&&w.MemberOf(b)==s,"full grace interval");
            Continue(w,1,"decline deadline");
            Check(w.Sects.Count==0&&w.MemberOf(b)==null&&w.Chronicle(court:s.Id).Count(e=>e.Text.Contains("灭宗"))==1&&
                w.Estates.Values.SelectMany(row=>row).Where(x=>x.Owner==0).Sum(x=>x.Bag.Ore)==originalOre,"one extinction, archive retained, surviving stores dropped once");
            Check(manual.Holders==1&&manual.Shrine<0&&manual.Lineage.All(t=>t.Kind!=Succession.Lost),"surviving disciple's law outlives the court without a relic");
        }
        {
            var (w,s,head)=Founded();var next=Join(w,s);
            var neighbor=Born(w,site+30);neighbor.Stones=1000;
            Check(w.FoundSect(neighbor)&&w.Pact(s,w.Leads(neighbor)!,true),"charter alliance");
            int old=s.Site,id=s.Id;
            Travel(w,head,site-24);s.Stones=350;s.Stock.Ore=9;Flood(w);
            Check(w.Resettle(s,head)&&s.Id==id&&s.Site!=old&&!w.Sects.ContainsKey(old)&&w.MemberOf(next)==s&&
                w.Treaty(s,w.Leads(neighbor)!)?.Allied==true&&s.Stones==0&&w.Estates.Values.SelectMany(r=>r).Sum(e=>e.Stones)==50,
                "relocation carries charter and treaty without duplicating old stores");
            Continue(w,Month,"relocated court");
        }
        {
            var w=New();var head=Born(w,site,false);w.SeedHistoricalArt(head);int law=head.Arts.Single();
            w.Promote(head,true);head.Stones=1000;w.FoundSect(head);
            var s=w.Leads(head)!;var pupil=Join(w,s);s.Stones=3*(w.I("expandCost")+w.I("buildWage"));
            for(int i=0;i<2*Year&&!s.Has(Hall.Library);i++)w.Advance(1);
            Check(s.Has(Hall.Library)&&pupil.Stones==3*w.I("buildWage"),"library opens after three paid jobs");
            Check(w.CopyScroll(s,head,law)&&w.StudyScroll(s,pupil,law),"study off-centre inside the actual court");
            var broken=Round(w);broken.Laws[law].Editions!.Clear();
            Check(Reject(broken),"library provenance required");
            w.Die(head,"辞世");
            Check(w.Laws[law].Holders==1&&w.Laws[law].Shrine<0,"living scholar retains the tradition");
            w.Die(pupil,"辞世");
            Check(!w.Sects.Any()&&w.Dynasties.ContainsKey(s.Id)&&w.Laws[law].Lineage.Count(t=>t.Kind==Succession.Lost)==1,
                "no survivors, one lost transmission");
            Continue(w,Month,"extinct library provenance");
            Check(w.Chronicle(court:s.Id,law:law).Single().Text.Contains(s.Name),"sect and law filters recover the actual library after extinction");
            var replacement=Born(w,site);replacement.Stones=1000;
            Check(w.FoundSect(replacement)&&w.Leads(replacement)!.Id!=s.Id,"same address never recycles a charter");
            Continue(w,Month,"reoccupied site");
        }
        {
            var tiles=(byte[])plain.Clone();
            for(int y=0;y<side;y++)tiles[y*side+60]=0;
            tiles[site+24]=3;
            var map=Region.Generate(315,0,side,side,pixels:tiles);map.Manual.Add(new(site+24,site+23,1,1));
            var w=new World(418,0,rules,config,[map]);
            var mine=w.Mines.Values.Single();var head=Born(w,site);head.Stones=1000;w.FoundSect(head);
            var s=w.Leads(head)!;var scout=Join(w,s);w.GiveBoat(scout);
            Travel(w,scout,site+23);
            var news=new MineNews(mine.Site,mine.Mouth,mine.Grade,s.Site,w.Tick,[s.Site]);
            scout.Reports[mine.Site]=new(s.Site,head.Id,news,true,w.Tick+Year);
            scout.TaskMine=mine.Site;scout.Guard=true;scout.Until=w.Tick+1;
            w.Advance(1);
            Check(mine.Flags.Contains(s.Site)&&scout.Moving&&scout.Target==s.Site&&scout.AirStep>=0&&
                !mine.Guards.Contains(scout.Id)&&scout.InMine<0,"returning to report across water takes precedence over guarding the new flag");
            Continue(w,scout.Until-w.Tick,"flag-bearer in flight");
        }
    }
}
