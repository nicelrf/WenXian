namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckDiplomacy(Rules rules,Action<bool,string> check){
        var sample=LeagueTests.SetUp(rules);
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        (World,Sect,Sect,Sect) Courts(){
            var w=Copy(sample);
            return (w,w.CourtById(1)!,w.CourtById(2)!,w.CourtById(3)!);
        }
        // The large-queue path must leave new relays at the tail and give
        // an earlier letter the same view of bulletins as reverse removal.
        foreach(int count in new[]{127,128,2048}){
            var (w,a,b,c)=Courts();
            check(w.Pact(a,b,true),"test allies exchange observations");
            var reference=Copy(w);
            var news=new MineNews(c.Site,c.Site,1,-1,w.Tick,[],1);
            var newer=news with{Revision=2,Grade=2};
            int member=a.Elders.First();
            void Fill(World sim){
                for(int i=0;i<count-3;i++)sim.FieldMail.Add(new(a.Leader,w.Tick+1+i%5,From:b.Leader));
                sim.FieldMail.Add(new(a.Leader,w.Tick,Mine:newer,Report:a.Site,From:b.Leader));
                sim.FieldMail.Add(new(member,w.Tick+3,Mine:news,Bulletin:a.Id,From:a.Leader));
                sim.FieldMail.Add(new(a.Leader,w.Tick,Mine:news,Report:a.Site,From:b.Leader));
            }
            Fill(w);Fill(reference);
            for(int tick=0;tick<=5;tick++){
                for(int i=reference.FieldMail.Count-1;i>=0;i--){
                    if(reference.FieldMail[i].Due>reference.Tick)continue;
                    reference.ReadField(reference.FieldMail[i]);
                    reference.FieldMail.RemoveAt(i);
                }
                w.DeliverFieldMail();
                check(Storage.Hash(w)==Storage.Hash(reference),"reverse mail, pending reports and appended relays agree · "+count+" / "+tick);
                if(tick==0)check(a.Intel[c.Site].Revision==2&&w.FieldMail.Any(l=>l.Report==b.Site&&l.From==a.Leader),
                    "the last correction is recorded and relays wait for their due tick");
                ++w.Tick;++reference.Tick;
            }
        }
        {
            var (w,a,b,c)=Courts();
            w.Dissolve(b,"验算宗门索引");
            check(w.CourtById(b.Id)==null&&w.CourtById(a.Id)==a&&w.CourtById(c.Id)==c,
                "retired IDs cannot resolve to surviving courts");
        }
        foreach(var (key,bad) in new[]{("grudgeYears",0),("grudgeWar",101)}){
            bool refused=false;
            try{rules.Validate(new(rules.Default){[key]=bad});}catch(InvalidDataException){refused=true;}
            check(refused,"reject illegal "+key);
        }
        check(TreatyGrade(-60)=="势同水火"&&TreatyGrade(-20)=="心存芥蒂"&&TreatyGrade(0)=="礼尚往来"&&
              TreatyGrade(20)=="肝胆相照"&&TreatyGrade(60)=="休戚与共","five grades on one signed scale");
        {
            var (w,a,b,c)=Courts();
            var left=w.Get(a.Leader)!;var right=w.Get(b.Leader)!;
            w.EditDiplomacy(a,b,0,2,10);var edge=w.Treaty(b,a)!;
            long truce=edge.PeaceUntil;
            left.PreviouslyMet(right);
            check(w.EditTie(left,right,DivineTie.Teach)==""&&edge.Trust==5&&
                w.EditTie(left,right,DivineTie.Teach)!=""&&edge.Trust==5,"only a successful cross-court apprenticeship counts");
            w.RescueOutcome(left,right,true,false);
            w.RescueOutcome(right,left,true,false);
            check(edge.Trust==11&&edge.ThanksAfter==5*Year&&edge.Next==0&&edge.PeaceUntil==truce&&edge.Disputes==2,
                "reciprocal rescues share a timer independent of diplomacy and truce");
            var backed=Copy(w);
            check(Storage.Hash(w)==Storage.Hash(backed)&&backed.Borders.Single().ThanksAfter==edge.ThanksAfter,"standing timers saved");
            int count=w.Annals.Count;
            right.Stones=0;right.Bag.Gear.Clear();
            check(w.PayRansom(right,left)=="未交财物"&&w.Annals.Count==count&&edge.Trust==11,"no loss without a transfer");
            right.Stones=100;w.PayRansom(right,left);
            check(edge.Trust==3&&w.Annals[^1].Second==right.Id&&w.Annals[^1].ConcernsCourt(a.Id)&&
                w.Annals[^1].ConcernsCourt(b.Id)&&!w.Chronicle().Contains(w.Annals[^1]),"actual robbery leaves one shared local record");
            check(w.MakeAmends(a,b,30)&&edge.Disputes==0&&edge.PeaceUntil>=truce,"paid settlement clears outstanding claims without shortening peace");
            var chosen=w.Get(c.Elders.First())!;
            chosen.PreviouslyMet(left);
            check(w.EditBond(chosen,left,new(100,100,100,100))=="","the heir and neighbouring leader are close friends");
            check(w.EditOffice(c,chosen,DivineOffice.Head)==""&&w.Treaty(a,c)?.Trust==6,"a close friend succeeds as chief");
        }
        {
            var (w,a,b,c)=Courts();
            var applicant=w.Get(a.Leader)!;
            var mine=new Mine{Mouth=applicant.Site,Site=applicant.Site,Flags=[b.Site],Manager=b.Site};
            mine.Replies.Add(new(a.Site,b.Site,b.Leader,true,Year));
            check(w.ApplyJoint(a,mine)&&w.Treaty(a,b)==null,"permission alone is not joint mining");
            w.EditOffice(b,w.Get(b.Elders.First())!,DivineOffice.Head);
            w.ApplyJoint(a,mine);
            var vote=mine.Replies.Single();
            check(vote.Leader==b.Leader&&vote.Expires>Year,"new head reconsiders a predecessor's permission");
            mine.Replies[0]=vote with{Expires=w.Tick};
            w.ApplyJoint(a,mine);
            check(mine.Replies.Single().Expires>w.Tick,"expired vote is renewed");
            w.EditDiplomacy(a,b,0,1,12);
            mine.Replies[0]=new(a.Site,b.Site,b.Leader,false,Year);
            int notes=w.Annals.Count;
            check(!w.RaiseFlag(applicant,mine,true)&&mine.Flags.SequenceEqual([b.Site])&&w.Annals.Count==notes,
                "a fresh truce prevents a planned seizure and honors a cached refusal");
            mine.Replies[0]=new(a.Site,b.Site,b.Leader,true,Year);
            check(w.RaiseFlag(applicant,mine,true)&&mine.Flags.SequenceEqual([b.Site,a.Site])&&w.Treaty(a,b)!.Trust==5&&
                w.Annals.Count==notes+1&&w.Annals[^1].ForeignAffair(),"actual joint flag improves trust once without duplicating history");
        }
        {
            var (w,a,b,c)=Courts();
            w.Get(b.Leader)!.Type=1;
            check(w.Suggest(a,b,Policy.Invite,"守望相助"),"a willing chief proposes an alliance");
            w.Advance(w.I("schemeMonths")*Month);
            check(w.Treaty(a,b) is {Trust:-4,Next:0} edge&&edge.InviteAfter==w.Tick+5*Year&&
                !w.Suggest(a,b,Policy.Invite,"再邀")&&w.WarBlock(a,b)==""&&w.Pact(a,b,true),
                "refusal pauses invitations only, not mandates or other diplomacy");
        }
        {
            var (w,a,b,c)=Courts();
            w.Config["grudgeYears"]=1;w.Config["grudgeWar"]=100;
            w.EditDiplomacy(a,b,-60,2,null);var r=w.Treaty(a,b)!;
            w.Get(a.Leader)!.Type=2;
            w.Config["warWill"]=0;
            check(!w.CanReopen(r)&&!w.Suggest(a,b,Policy.War,"边界重叠"),"zero war will blocks both routes");
            w.Config["warWill"]=200;w.Config["grudgeWar"]=0;
            check(!w.CanReopen(r)&&w.Suggest(a,b,Policy.War,"边界重叠"),"zero old grievance chance leaves new conflicts available");
            a.Debate=null;w.Config["grudgeWar"]=100;
            check(w.CanReopen(r)&&w.Suggest(a,b,Policy.War,OldGrudge),"fresh grounds to reopen a grievance");
            w.Config["schemeMonths"]=12;
            w.Advance(Year);
            check(r.Disputes==1&&w.CampaignSeq==0&&!w.CanReopen(r),"grievance lapses before the final vote");
            w.Advance(Year);
            check(r.Disputes==0&&w.Annals.Count(e=>e.Text.Contains("淡忘旧怨"))==2,"one reduction per pair and interval");
            r.LastDispute=w.Tick+1;
            bool bad=false;try{Copy(w);}catch(InvalidDataException){bad=true;}
            check(bad,"reject future dispute timestamps");
        }
        {
            var (w,a,b,c)=Courts();
            w.EditDiplomacy(a,c,100,0,null);
            check(w.Mediator(a,b)==null,"a one-sided friend cannot mediate");
            w.EditDiplomacy(b,c,100,0,null);
            var other=w.CourtById(4)!;
            w.EditDiplomacy(a,other,25,0,null);w.EditDiplomacy(b,other,80,0,null);
            var leader=w.Get(a.Leader)!;leader.Type=0;w.Config["warWill"]=200;
            w.EditDiplomacy(a,b,-18,1,null);
            a.Claims.Add(b.Land.First(k=>!a.Land.Contains(k)));
            check(w.Suggest(a,b,Policy.War,"边界重叠"),"an aggressive policy reaches debate");
            var before=Storage.Hash(w);
            check(w.Mediator(a,b)==c&&w.Mediator(b,a)==c&&before==Storage.Hash(w),"same strongest common friend and read-only preview");
            var direct=Copy(w);
            check(direct.DeclareWar(direct.CourtById(1)!,direct.CourtById(2)!)&&direct.CampaignSeq==1&&
                !direct.Annals.Any(e=>e.Category=="调停"),"mandates skip peacemaking");
            var lost=Copy(w);var third=lost.CourtById(c.Id)!;
            lost.DeclareWar(third,lost.CourtById(5)!);
            check(lost.Mediator(lost.CourtById(1)!,lost.CourtById(2)!)?.Id==other.Id,"a busy mediator is replaced");
            w.Advance(Month*w.I("schemeMonths")-1);
            var balances=(a.Stones,b.Stones,c.Stones);
            var votes=a.Elders.Select(id=>w.Get(id)!.Belonging).ToArray();
            var clone=Copy(w);
            w.Advance(1);clone.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(clone)&&w.CampaignSeq==0&&w.Treaty(a,b) is {Trust:2,Disputes:0} agreed&&
                agreed.PeaceUntil==w.Tick+w.I("warTruce")*Year&&a.Claims.Count==0&&balances==(a.Stones,b.Stones,c.Stones)&&
                votes.SequenceEqual(a.Elders.Select(id=>w.Get(id)!.Belonging)),"mediation on reload clears claims with no payment or dissent loss");
            check(w.Chronicle().Count(e=>e.Category=="调停")==1&&new[]{a,b,c}.All(s=>w.Chronicle(court:s.Id).Count(e=>e.Category=="调停")==1)&&
                !w.DeclareWar(a,b),"all three courts share one public result and a binding truce");
        }
        {
            var (w,a,b,c)=Courts();
            w.EditDiplomacy(a,c,20,0,null);w.EditDiplomacy(b,c,5,0,null);
            w.EditDiplomacy(a,b,-100,9,null);w.Get(a.Leader)!.Type=14;
            check(w.Suggest(a,b,Policy.War,OldGrudge),"hostile chief considers the mediator");
            w.Tick+=w.I("schemeMonths")*Month;w.State=5;
            check(w.ResolveProposal(a)&&w.CampaignSeq==1&&w.Annals.Any(e=>e.Text.Contains("未接受劝和"))&&
                w.Campaigns[0].Cause==OldGrudge,"failed mediation preserves the original declaration");
        }
    }
}
