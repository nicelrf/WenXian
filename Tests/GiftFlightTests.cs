namespace WenXian.Sim;

public sealed partial class World {
    static void CheckGiftFlights(Rules rules,Action<bool,string> check){
        (World w,Sect s,Sect peer,Actor pupil) Setup(){
            var w=LeagueTests.SetUp(rules);
            var s=w.CourtById(1)!;
            var p=w.SpawnAt(0,w.Cell(s.Site)+6,new BirthPlan{Type=5,Roots=1});
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);p.Friend=s.Leader;
            p.Until=Year*5;w.SetConsignment(p,false);
            if(!w.Admit(s,p))throw new Exception("gift flight pupil");
            w.Reindex();return (w,s,w.CourtById(2)!,p);
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        foreach(var mode in new[]{Way.Sword,Way.Boat,Way.Escape}){
            var (w,s,peer,pupil)=Setup();
            var elder=w.Get(s.Elders.First())!;
            if(mode==Way.Sword)w.GiveSword(elder);
            else if(mode==Way.Boat)w.GiveBoat(elder);
            else w.Promote(elder,true);
            int boat=++w.BoatSeq;s.Stock.Boats.Add(boat);
            var before=Storage.Hash(w);
            var choice=w.PreviewGiftTrip(s,peer);
            check(choice.Envoy==elder&&choice.Travel==WayName(mode)&&Storage.Hash(w)==before,"gift preview prefers capable elder over walking pupil "+mode);
            check(w.SendSectGift(s,peer,0)==""&&s.Gift?.Envoy==elder.Id&&elder.AirStep==0&&elder.Mode==mode&&
                elder.GiftFlight==null&&s.Stock.Boats.SequenceEqual(new[]{boat}),"personal flight before stock "+mode);
            w.Advance(8);
            check(w.MotionAt(elder).Airborne&&Storage.Hash(Round(w))==Storage.Hash(w),"actual direct flight restores "+mode);
        }
        foreach(string end in new[]{"accepted","declined","death","possession","war","leave","dissolution"}){
            var (w,s,peer,p)=Setup();int boat=++w.BoatSeq;
            s.Stock.Boats.Add(boat);
            check(w.SendSectGift(s,peer,1)==""&&s.Gift?.Envoy==p.Id&&p.GiftFlight?.Number==boat&&
                p.Boat==0&&s.Stock.Boats.Count==0&&p.Mode==Way.Boat&&p.AirStep==0,"borrow identified boat "+end);
            w.AnswerSectGift(peer,s,end=="declined"?-1:1);
            w.Advance(8);
            check(w.MotionAt(p).Airborne&&!w.LocalFlight(p)&&!p.Bag.Boats.Contains(boat),"loan grants no personal equipment");
            if(end=="accepted"){
                s.Stock.Boats.Add(boat);
                bool rejected=false;try{Round(w);}catch(InvalidDataException){rejected=true;}
                s.Stock.Boats.Clear();
                check(rejected,"duplicate leased boat rejected");
            }
            if(end=="death")w.Die(p,"途中病故");
            if(end=="possession")check(w.Possess(p),"take over borrowed flight");
            if(end=="war")check(w.DeclareWar(s,peer),"recall borrowed flight");
            if(end=="leave")check(w.EditOffice(s,p,DivineOffice.Leave)=="","leave during loan");
            if(end=="dissolution")w.Dissolve(peer,"宗门解散");
            if(end is not ("accepted" or "declined"))
                check(s.Gift==null&&s.Accounts.Any(x=>x.Change==60&&x.Reason.StartsWith("退回送礼款")),"cancel mandate before landing "+end);
            var clone=Round(w);long start=w.Tick;
            while((s.Gift!=null||p.GiftFlight!=null)&&w.Tick<2*Year)w.Advance(1);
            clone.Advance(w.Tick-start);
            check(s.Gift==null&&p.GiftFlight==null&&s.Stock.Boats.SequenceEqual(new[]{boat})&&
                w.BoatSeq==boat&&p.Boat==0&&Storage.Hash(clone)==Storage.Hash(w),"same boat returned once after "+end);
            check(w.Annals.Count(e=>e.Court==s.Id&&e.Category=="收礼")== (end=="accepted"?1:0),"arrival outcome "+end);
        }
        {
            var (w,s,peer,p)=Setup();
            w.GiveSword(p);w.Config["swordRange"]=1;
            s.Stock.Boats.Add(++w.BoatSeq);
            check(w.SendSectGift(s,peer,0)==""&&p.GiftFlight!=null&&p.Sword!=0,"short sword range uses available court boat");
        }
        {
            var (w,s,peer,p)=Setup();
            w.Config["boatRange"]=1;s.Stock.Boats.Add(++w.BoatSeq);
            check(w.SendSectGift(s,peer,0)==""&&p.AirStep<0&&s.Stock.Boats.Count==1,"unreachable by boat keeps stock and walks");
        }
    }
}
