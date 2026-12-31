using System.Diagnostics;
namespace WenXian.Sim;

public sealed partial class World {
    // The old single waypoint search exhausted every attempt in this queue.
    // Leave the movement clock and the pedestrians' collision checks live.
    static void CheckCrowdedGiftRejoin(Rules rules,Action<bool,string> check){
        const int seed=43025,n=128,mid=64*n+64;
        var map=Region.Generate(seed,0,n,n,pixels:Enumerable.Repeat((byte)Ground.Grass,n*n).ToArray());
        var w=new World(seed,0,rules,maps:[map]);
        Actor Born(int cell,int type){
            var p=w.SpawnAt(0,cell,new BirthPlan{Type=type,Roots=1,Goal=0});
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);
            p.Until=Year*5;w.SetConsignment(p,false);return p;
        }
        foreach(int site in new[]{mid-32,mid,mid+32,mid-32*n,mid+32*n}){
            var head=Born(site,6);head.Stones=11500;
            if(!w.FoundSect(head))throw new Exception("gift route fixture: founder");
            var sect=w.Leads(head)!;
            if(!w.MoveMaterial(sect,head,5,true,6500))throw new Exception("gift route fixture: treasury");
            foreach(var delta in new[]{6,-5,n*6}){
                var member=Born(site+delta,5);
                if(!w.Admit(sect,member))throw new Exception("gift route fixture: member");
                if(delta!=6)sect.Elders.Add(member.Id);
            }
        }
        w.Reindex();
        var a=w.CourtById(2)!;var b=w.CourtById(3)!;
        check(w.SendSectGift(a,b,0)==""&&w.AnswerSectGift(b,a,1),"43025 dispatch to the eastern vault");
        var parcel=a.Gift!;var envoy=w.Get(parcel.Envoy)!;var original=envoy.Footpath!;
        for(int i=0;i<36;i++){
            var p=w.SpawnAt(0,original[original.Length/2+i/5%5-2]);
            w.SetConsignment(p,false);p.Until=6*Year;
        }
        while(w.Tick<Year&&a.Gift!=null&&envoy.Step?.YieldSteps!=1)w.Advance(1);
        check(envoy.Step is {YieldSteps:1}&&!w.LocalFlight(envoy),"43025 walking envoy reaches the queue");
        var before=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(1);
        check(envoy.Footpath!=original&&envoy.Mode==Way.Field&&w.ValidJourney(envoy)&&a.Gift==parcel,
            "43025 first detour rejoins beyond the blocked waypoint");
        var after=Storage.Decode(Storage.Encode(w),rules);
        while(a.Gift!=null&&w.Tick<3*Year)w.Advance(1);
        check(a.Gift==null&&envoy.Site==parcel.Destination&&w.AtGiftDoor(envoy.Site,envoy.X,envoy.Y)&&
            a.Accounts.Count(x=>x.Change==-parcel.Amount&&x.Reason.StartsWith("送礼予"))==1&&
            b.Accounts.Count(x=>x.Change==parcel.Amount&&x.Reason.EndsWith("赠礼"))==1,
            "43025 arrives on foot with one debit and one credit");
        w.Advance(Month+5);
        before.Advance(w.Tick-before.Tick);after.Advance(w.Tick-after.Tick);
        var result=Storage.Hash(w);
        check(Storage.Hash(before)==result&&Storage.Hash(after)==result,"43025 both sides of the rejoin restore identically");
    }

    internal static void CheckSectGifts(Rules rules,Action<bool,string> check,string output){
        CheckCrowdedGiftRejoin(rules,check);
        CheckGiftFlights(rules,check);
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        var sample=LeagueTests.SetUp(rules);
        sample.Config["pace"]=10;
        sample.Config["sectGiftChance"]=0;
        var start=Storage.Encode(sample);
        (World,Sect,Sect) Setup(){
            var w=Storage.Decode(start,rules);
            return (w,w.CourtById(1)!,w.CourtById(2)!);
        }
        void SetOpinion(World w,Actor voter,Actor peer,DivineBond bond){
            voter.PreviouslyMet(peer);
            check(w.EditBond(voter,peer,bond)=="","gift council members have the intended opinion");
        }
        void Reject(World w,string label){
            try{Round(w);}catch(InvalidDataException){check(true,"reject "+label);return;}
            check(false,"reject "+label);
        }
        void RunToDoor(World w,Sect a){
            long limit=w.Tick+Year*3;
            while(a.Gift!=null&&w.Tick<limit)w.Advance(1);
            check(a.Gift==null,"courier resolves in real movement");
            Console.WriteLine($"tick={w.Tick}  {w.Annals.Last(e=>e.Category is "退还" or "收礼" or "辞礼").Text}");
        }
        foreach(string key in new[]{"sectGiftChance","sectGiftValue","sectGiftTrust","sectGiftYears"}){
            bool bad=false;
            try{rules.Validate(new(rules.Default){[key]=rules.ById[key].Max+1});}catch(InvalidDataException){bad=true;}
            check(bad,key+" bound enforced");
        }
        {
            var (w,a,b)=Setup();long cash=a.Stones;
            var hash=Storage.Hash(w);
            check(w.GiftBudget(a)==a.Stones-w.CourtReserve(a)-w.I("courtFloor")-w.FixedCost(a),"only surplus is spendable");
            check(w.GiftEnvoy(a)!=null&&w.GiftBlock(a,b,0)==""&&w.GiftCouncil(b,a,w.GiftQuote(a,b,0),true).Agrees&&
                Storage.Hash(w)==hash,"read-only player previews and no private links");
            check(w.SendSectGift(a,a,0)!=""&&w.SendSectGift(a,b,-1)!=""&&w.SendSectGift(a,b,3)!=""&&
                a.Gift==null&&a.Stones==cash,"reject self and invalid tiers");
            a.Due[a.Elders.Min]=w.GiftBudget(a)-29;
            check(w.SendSectGift(a,b,0)!=""&&a.Stones==cash,"respect unpaid stipends");
            a.Due.Clear();b.Stones=1L<<50;
            check(w.SendSectGift(a,b,0)!=""&&a.Stones==cash,"insufficient recipient capacity");
            b.Stones=3000;
            foreach(int id in a.Roster)w.Get(id)!.Act=Work.Heal;
            check(w.SendSectGift(a,b,1)!=""&&a.Stones==cash,"no free member, no charge");
        }
        {
            var (w,a,b)=Setup();w.EditDiplomacy(a,b,10,1,24);
            var edge=w.Treaty(a,b)!;long peace=edge.PeaceUntil,other=edge.Next;
            var p=w.GiftEnvoy(a)!;var q=w.Get(b.Leader)!;
            long before=a.Stones+b.Stones;int purse=p.Stones;int ties=p.Links.Count;int theirs=q.Links.Count;
            var error=w.SendSectGift(a,b,1);
            check(error==""&&a.Gift is {Amount:60,Gain:6}&&a.Gift.Envoy==p.Id&&p.Moving&&p.Action()=="宗门送礼","physical departure · "+error);
            check(a.Stones+b.Stones+a.Gift!.Amount==before&&b.Stones==3000&&edge.Trust==10&&p.Stones==purse&&
                a.Accounts.Last().Change==-60&&a.Accounts.Last().Balance==a.Stones,"exactly one debit, nothing credited on dispatch");
            check(w.SendSectGift(a,b,1)!=""&&w.SendSectGift(b,a,1)!=""&&w.SendSectGift(a,w.CourtById(3)!,1)!="","no duplicate, reverse or second outgoing order");
            w.Advance(7);check(p.Moving&&p.GiftFrom==a&&w.Progress(p)>0,"courier en route");
            w.Apply(rules,new(w.Config){["sectGiftValue"]=5,["sectGiftYears"]=1,["sectGiftTrust"]=1});
            string file=Path.Combine(output,"在途.wxs");
            Storage.Write(file,w);var clone=Storage.Read(file,rules);
            check(Storage.Hash(w)==Storage.Hash(clone)&&clone.Get(p.Id)!.GiftFrom==clone.CourtById(a.Id),"in-transit restore and locked quote");
            RunToDoor(w,a);
            clone.Advance(w.Tick-clone.Tick);
            check(Storage.Hash(w)==Storage.Hash(clone),"same world after interrupted save and continuous delivery");
            check(edge.Trust==16&&edge.Disputes==1&&edge.PeaceUntil==peace&&edge.Next==other&&edge.GiftAfter==w.Tick+5*Year,
                "standing credited once without changing dispute, peace or negotiation clock");
            check(p.Site==w.VaultSite(b)&&p.GiftFrom==null&&p.Stones==purse&&p.Links.Count==ties&&q.Links.Count==theirs,
                "physical vault arrival, no private transfer or new acquaintance");
            check(b.Accounts.Count(v=>v.Change==60&&v.Reason.StartsWith("收"+a.Name))==1&&
                w.Annals.Count(e=>e.Category=="收礼"&&e.ConcernsCourt(a.Id)&&e.ConcernsCourt(b.Id)&&e.Person==p.Id&&e.Second==q.Id)==1&&
                q.History.Any(f=>f.Text.Contains("收下60枚灵石"))&&p.History.Any(f=>f.Text.Contains("送礼")||f.Text.Contains("厚礼")),"bilateral account, history and shared event");
            check(w.Chronicle(court:b.Id).Count(e=>e.Category is "收礼" or "送礼")==2&&
                !w.Chronicle().Any(e=>e.Category is "收礼" or "送礼"),"routine gifts remain in court journals");
            check(w.SendSectGift(b,a,0)!=""&&w.SendSectGift(a,b,0)!="","joint cooldown in both directions");
            var later=Round(w);
            w.Advance(Year);later.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(later)&&w.Annals.Count(e=>e.Category=="收礼")==1,"no replay after another year");
            edge.GiftAfter=w.Tick+31*Year;Reject(w,"invalid cooldown");
        }
        {
            var (w,a,b)=Setup();w.EditDiplomacy(a,b,-100,6,null);
            var r=w.Treaty(a,b)!;
            check(!w.GiftCouncil(b,a,w.GiftQuote(a,b,0),true).Agrees&&w.SendSectGift(a,b,0)=="","mandate can be refused at destination");
            RunToDoor(w,a);
            check(r.Trust==-100&&r.Disputes==6&&r.GiftAfter>w.Tick&&a.Accounts.Last().Change==30&&
                b.Accounts.All(v=>!v.Reason.Contains("赠礼"))&&w.Annals.Count(e=>e.Category=="辞礼")==1,"refusal refunds exactly once without standing gain");
        }
        foreach(string how in new[]{"death","war","road","possession","vault","dissolution","leave"}){
            var (w,a,b)=Setup();long cash=a.Stones;
            check(w.SendSectGift(a,b,2)=="","dispatch before "+how);
            var p=w.Get(a.Gift!.Envoy)!;
            w.Advance(4);
            switch(how){
                case "death":p.Star=true;w.Die(p,"途中病故");break;
                case "war":check(w.DeclareWar(a,b),"war starts while in transit");break;
                case "road":
                    var cells=w.Maps[0].Cells.ToArray();
                    cells[p.Footpath![p.Footpath.Length/2]]=0;w.Reshape(0,cells);
                    break;
                case "possession":check(w.Possess(p),"take control of envoy");break;
                case "vault":
                    var flood=w.Maps[0].Cells.ToArray();
                    flood[w.Cell(a.Gift!.Destination)]=0;w.Reshape(0,flood);
                    break;
                case "dissolution":w.Dissolve(b,"宗门解散");break;
                case "leave":check(w.EditOffice(a,p,DivineOffice.Leave)=="","release travelling member via editor");break;
            }
            Console.WriteLine($"{how} · balance {cash} → {a.Stones} · {string.Join(" / ",a.Accounts.Select(e=>e.Reason+e.Change))}");
            check(a.Gift==null&&a.Stones==cash+a.Accounts.Skip(1).Sum(e=>e.Change)&&p.GiftFrom==null&&a.Accounts.Any(e=>e.Change==120&&e.Reason.StartsWith("退回送礼款"))&&
                w.Annals.Count(e=>e.Category=="退还")==1&&w.Annals.All(e=>e.Category!="收礼"),how+" returns sealed parcel once");
            if(how=="death")check(p.History.Count==0&&w.Books.Any(v=>v.Id==p.Id),"death retention policy preserved");
            var copy=Round(w);copy.Advance(120);
            check(copy.CourtById(1)!.Accounts.Count(e=>e.Reason.StartsWith("退回送礼款"))==1&&
                copy.Annals.All(e=>e.Category!="收礼"),"no stale arrival after "+how);
        }
        {
            var (w,a,b)=Setup();w.SendSectGift(a,b,0);var g=a.Gift!;
            foreach(var (bad,label) in new[]{(g with{To=a.Id},"self target"),(g with{Envoy=b.Leader},"unrelated envoy"),
                (g with{Unit=31},"mismatched debit"),(g with{Destination=b.Site},"wrong door"),
                (g with{Sent=w.Tick+1},"future gift"),(g with{Credit=16},"inflated gain"),(g with{Answer=2},"invalid response"),(g with{Years=0},"missing cooldown")}){
                a.Gift=bad;Reject(w,label);
            }
            a.Gift=null;Reject(w,"missing parcel with outstanding mandate");
            a.Gift=g;
            for(int i=0;i<125;i++){a.Stones++;w.PostVault(a,1,"领地收入");}
            check(Round(w).CourtById(1)!.Gift==g,"in-flight gift survives rolling short journal");
        }
        {
            var (w,a,b)=Setup();w.Config["pace"]=rules.Default["pace"];
            w.EditDiplomacy(a,b,98,0,0);
            check(w.SendSectGift(a,b,2)=="","default walking speed and almost full standing");
            w.Advance(200);
            var saved=Round(w);
            RunToDoor(w,a);saved.Advance(w.Tick-saved.Tick);
            check(w.Treaty(a,b)!.Trust==100&&w.Annals.Any(e=>e.Category=="收礼")&&Storage.Hash(w)==Storage.Hash(saved),
                "standing cap at default speed and same outcome through annual accounts");
        }
        {
            var (w,a,b)=Setup();var chief=w.Get(a.Leader)!;
            w.Pact(a,b,true);w.EditDiplomacy(a,b,38,0,null);b.Stones=1600;
            SetOpinion(w,chief,w.Get(b.Leader)!,new(85,80,80,85));
            a.Stones=9000;w.Config["sectGiftChance"]=100;
            w.Advance(Year+1);
            check(a.Gift!=null,"crowded departure still in transit");
            var parcel=a.Gift!;var envoy=w.Get(parcel.Envoy)!;
            // Put the committed foot at the street-wait threshold. The
            // presence of passers-by varies as the surrounding town changes.
            while(w.Tick<Year+70&&envoy.Step is {} approach&&w.Passages(0).SharedEntry(approach.X,approach.Y))w.Advance(1);
            var held=envoy.Step!;
            held.Wait=w.walking.MayWait=true;held.NextX=held.X;held.NextY=held.Y;
            held.Delayed=Month;held.Missed=32;
            var saved=Round(w);
            var path=envoy.Footpath;var end=envoy.Target;
            while(w.Tick<Year+100&&envoy.Step is not {YieldSteps:>0})w.Advance(1);
            check(envoy.Step is {YieldSteps:>0}&&envoy.GiftFrom==a,"crowded messenger yields without abandoning the parcel");
            var yielding=Round(w);
            while(w.Tick<Year+100&&envoy.Footpath==path){
                var step=envoy.Step!;double x=step.NextX,y=step.NextY;
                w.Advance(1);
                if(envoy.Footpath!=path)check(envoy.FromX==x&&envoy.FromY==y,"detour starts at the actual committed foot");
            }
            check(envoy.Footpath!=path&&envoy.Moving&&envoy.Target==end&&envoy.Focus==end&&envoy.Act==Work.Away&&
                a.Gift==parcel&&envoy.Step is {StreetTries:>0}&&w.ValidJourney(envoy),"same envoy and destination on a new valid trail");
            var detouring=Round(w);
            check(yielding.AnswerSectGift(yielding.CourtById(b.Id)!,yielding.CourtById(a.Id)!,-1),"recipient can decline during the street wait");
            var refuse=Round(yielding);
            RunToDoor(w,a);
            saved.Advance(w.Tick-saved.Tick);detouring.Advance(w.Tick-detouring.Tick);
            check(Storage.Hash(w)==Storage.Hash(saved)&&Storage.Hash(w)==Storage.Hash(detouring),"reload before and after the detour matches uninterrupted delivery");
            check(w.Annals.Count(e=>e.Court==a.Id&&e.Category=="送礼")==1&&
                w.Annals.Count(e=>e.Court==a.Id&&e.Category=="收礼"&&e.Person==envoy.Id)==1&&
                !w.Annals.Any(e=>e.Court==a.Id&&e.Category=="退还")&&
                a.Accounts.Count(e=>e.Change==-parcel.Amount&&e.Reason.StartsWith("送礼予"))==1&&
                b.Accounts.Count(e=>e.Change==parcel.Amount&&e.Reason.EndsWith("赠礼"))==1,
                "blocked departure reaches the vault with exactly one debit and credit");
            refuse.Advance(w.Tick-refuse.Tick);yielding.Advance(w.Tick-yielding.Tick);
            check(Storage.Hash(refuse)==Storage.Hash(yielding)&&refuse.CourtById(a.Id)!.Gift==null&&
                refuse.Annals.Count(e=>e.Court==a.Id&&e.Category=="辞礼")==1&&
                refuse.CourtById(a.Id)!.Accounts.Count(e=>e.Reason.StartsWith("退回送礼款")&&e.Change==parcel.Amount)==1,
                "decline survives a wait, reroute and reload and refunds once");
        }
        foreach(int order in new[]{-1,1}){
            var (w,a,b)=Setup();if(order==1)w.EditDiplomacy(a,b,-100,6,null);
            check(w.SendSectGift(a,b,0)==""&&w.AnswerSectGift(b,a,order)&&!w.AnswerSectGift(a,b,order)&&
                !w.AnswerSectGift(b,a,2)&&b.Stones==3000,"only intended recipient may order a response, no premature transfer");
            var next=Round(w);RunToDoor(next,next.CourtById(a.Id)!);
            check(next.Annals.Count(e=>e.Category==(order==1?"收礼":"辞礼"))==1&&
                !next.AnswerSectGift(next.CourtById(2)!,next.CourtById(1)!,order),"recipient override survives save and expires on arrival");
        }
        {
            var (w,a,b)=Setup();var receipt=w.GiftQuote(a,b,0);
            var chief=w.Get(a.Leader)!;
            chief.Type=1;var shy=w.GiftCouncil(a,b,receipt,false);
            chief.Type=6;var sociable=w.GiftCouncil(a,b,receipt,false);
            check(shy.Head<sociable.Head,"same treasury and ties, different leadership preference");
            foreach(int id in a.Elders)SetOpinion(w,w.Get(id)!,w.Get(b.Leader)!,new(-100,-100,0,0));
            var opposed=w.GiftCouncil(a,b,receipt,false);
            foreach(int id in a.Elders)SetOpinion(w,w.Get(id)!,w.Get(b.Leader)!,new(100,100,0,0));
            var backed=w.GiftCouncil(a,b,receipt,false);
            check(opposed.No==2&&backed.Yes==2&&opposed.Head==backed.Head&&
                !(opposed with{Head=4}).Agrees&&(backed with{Head=4}).Agrees,"elders influence a hesitant leader");
            var cash=a.Stones;
            a.Stones=w.I("courtFloor")+w.CourtReserve(a)+w.FixedCost(a)+30;
            check(w.GiftCouncil(a,b,receipt,false).Head<backed.Head,"financial headroom affects willingness");
            a.Stones=cash;
            check(w.Possess(w.Get(b.Leader)!)&&w.SendSectGift(a,b,0)=="","visitor while receiving chief is possessed");
            RunToDoor(w,a);
            check(w.Annals.Any(e=>e.Category=="辞礼")&&a.Accounts.Any(e=>e.Change==30)&&
                b.Accounts.All(e=>!e.Reason.Contains("赠礼")),"no automated acceptance on behalf of possessed recipient");
        }
        {
            var (w,a,b)=Setup();w.Config["sectGiftChance"]=100;
            w.Pact(a,b,true);w.EditDiplomacy(a,b,38,0,null);b.Stones=1600;
            var leader=w.Get(a.Leader)!;leader.Type=6;
            SetOpinion(w,leader,w.Get(b.Leader)!,new(85,80,80,85));
            // Leave a disciple free on the eastern edge of the court. The two
            // elders in the league fixture share a single departure tile.
            var pupil=w.SpawnAt(0,w.Cell(a.Site)+7,new BirthPlan{Type=6,Roots=1});
            w.PlanPath(pupil,Discipline.Body);w.Promote(pupil,true);pupil.Friend=leader.Id;
            pupil.Until=Year*5;w.SetConsignment(pupil,false);
            check(w.Admit(a,pupil),"available member on home ground");
            a.Stones=9000;
            var control=Round(w);control.Config["sectGiftChance"]=0;
            w.Advance(Year);control.Advance(Year);
            Console.WriteLine($"AI · {a.Debate} / {w.GiftEnvoy(a)?.Name} / {w.GiftBudget(a)} / {w.GiftCouncil(a,b,w.GiftQuote(a,b,1),false)} / {w.Annals[^1].Text}");
            check(a.Gift is {Mandate:false}&&a.Gift.To==b.Id&&control.Sects.Values.All(s=>s.Gift==null),
                "staggered autonomous gift picks friendly poor peer, zero disables only AI");
            var saved=Round(w);RunToDoor(w,a);saved.Advance(w.Tick-saved.Tick);
            check(w.Annals.Any(e=>e.Category=="收礼"&&e.Court==a.Id&&e.Peer==b.Id)&&
                Storage.Hash(w)==Storage.Hash(saved),"autonomous delivery deterministic");
        }
        foreach(var transport in new[]{Way.Sword,Way.Boat,Way.Field}){
            var (w,a,b)=Setup();
            var p=w.GiftEnvoy(a)!;
            check(w.SendSectGift(a,b,0)==""&&w.AnswerSectGift(b,a,1),"dispatch before obstruction");
            // Dispatch with no flight option. Acquire a mount on the road
            // to exercise the separate, reactive fallback during a blockage.
            if(transport==Way.Sword)w.GiveSword(p);
            if(transport==Way.Boat)w.GiveBoat(p);
            w.Advance(6);
            var step=p.Step!;
            step.StreetTries=1;step.Wait=w.walking.MayWait=true;step.YieldSteps=1;
            step.Delayed=Month;step.Missed=36;
            var cold=Round(w);
            w.Advance(1);cold.Advance(1);
            Console.WriteLine($"detour {transport} · {p.Mode}/{cold.Get(p.Id)!.Mode} · {p.Why}");
            check(p.Mode==transport&&p.Since<=w.Tick&&a.Gift is {Answer:1}&&
                Storage.Hash(w)==Storage.Hash(cold),"loaded and live traffic agree on reroute by "+transport);
            var enRoute=Round(w);
            RunToDoor(w,a);enRoute.Advance(w.Tick-enRoute.Tick);
            check(Storage.Hash(enRoute)==Storage.Hash(w)&&a.Accounts.Count(x=>x.Reason.StartsWith("送礼予"))==1&&
                b.Accounts.Count(x=>x.Reason.EndsWith("赠礼"))==1,"reroute saves on its first tick and pays once by "+transport);
        }
        foreach(bool decline in new[]{false,true}){
            var (w,a,b)=Setup();
            w.Config["sectGiftChance"]=100;
            w.EditDiplomacy(a,b,-85,4,24);
            foreach(int id in a.Roster)w.Get(id)!.Type=4;
            foreach(int id in b.Roster)w.Get(id)!.Type=decline?14:4;
            a.Stones=9000;
            var edge=w.Treaty(a,b)!;
            foreach(var c in w.Sects.Values)if(c!=a&&c!=b)
                w.Relations(a.Site,c.Site).GiftAfter=3*Year;
            var pupil=w.SpawnAt(0,w.Cell(a.Site)+7,new BirthPlan{Type=4,Roots=1});
            w.PlanPath(pupil,Discipline.Body);w.Promote(pupil,true);pupil.Friend=a.Leader;
            pupil.Until=Year*5;w.SetConsignment(pupil,false);
            check(w.Admit(a,pupil),"peace envoy available");
            w.Advance(Year);
            check(a.Gift is {Mandate:false,SeeksPeace:true}&&a.Gift.To==b.Id&&edge.Disputes==4&&
                w.Annals.Any(e=>e.Category=="送礼"&&e.Text.Contains("求和")),"deep grievance permits autonomous overture before any reconciliation");
            var g=a.Gift!;var saved=Round(w);
            long peace=edge.PeaceUntil;
            check(saved.CourtById(a.Id)!.Gift==g,"peace purpose survives reload");
            RunToDoor(w,a);saved.Advance(w.Tick-saved.Tick);
            check(Storage.Hash(saved)==Storage.Hash(w)&&edge.PeaceUntil==peace&&edge.GiftAfter==w.Tick+g.Years*Year&&
                !edge.Allied&&w.GiftBlock(b,a,0)!="","peace answer replays, no alliance or change of truce");
            check(decline?edge.Disputes==4&&edge.Trust==-85&&a.Accounts.Last().Change==g.Amount:
                edge.Disputes==3&&edge.Trust==-85+g.Gain&&b.Accounts.Last().Change==g.Amount,
                "council refusal refunds in full, acceptance resolves one dispute");
        }
        {
            var (w,a,b)=Setup();var quote=w.GiftQuote(a,b,0);
            var before=Storage.Hash(w);
            double total=0;
            for(int i=0;i<100;i++)total+=w.GiftCouncil(a,b,quote,false).Head;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            var watch=Stopwatch.StartNew();
            for(int i=0;i<10000;i++)total+=w.GiftCouncil(a,b,quote,false).Head;
            watch.Stop();bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Console.WriteLine($"10000 council previews · {watch.Elapsed.TotalMilliseconds:F3} ms / {bytes} B · sum={total}");
            check(Storage.Hash(w)==before,"evaluation leaves random stream and serialized state untouched");
        }
    }
}
