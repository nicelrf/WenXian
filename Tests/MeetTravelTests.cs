namespace WenXian.Sim;

public sealed partial class World {
    static void CheckMeetApproach(Rules rules,Action<bool,string> check){
        var w=MeetFixture.Create(rules,20,20,seed:3721,liveDodge:true);
        w.Advance(MeetNotice);
        var m=w.Meets.Single();
        var flights=new HashSet<(int id,long start)>();
        var seen=new HashSet<(int ring,bool leaving)>();
        bool saved=false;
        World? reload=null;
        // Only follow the early bouts until both outer rings have flown
        // in each direction and an overlapping approach has been reloaded.
        while(m.Announced&&w.Tick<MeetNotice+30*Year&&(!saved||seen.Count<8)){
            foreach(var r in new[]{m.Preparing,m.Rite,m.Returning}){
                if(r==null||r.Phase is not ("离席" or "归席"))continue;
                foreach(int id in new[]{r.First,r.Second}){
                    var p=w.Get(id)!;var trip=w.MeetTrips[id];
                    int ring=1+trip.Berth/MeetRingSeats;
                    if(!w.MeetProcession(p,0,out var now)||!w.MeetProcession(p,.5,out var half)||
                        now.X!=p.X||now.Y!=p.Y||trip.Back||trip.Leg!=MeetLeg.AtMeet)
                        throw new Exception("大会场内换乘改变借舟归途或丢失真实站位");
                    if(now.Boat){
                        if(ring<3||now.LightStep||now.Lift is <0 or >1||!double.IsFinite(now.Lift))
                            throw new Exception("前排误乘舟或升降状态错误");
                        if(now.Lift<.99&&half.Lift<.99&&(now.X!=half.X||now.Y!=half.Y))
                            throw new Exception("飞舟尚未升起或正在着陆时穿越席间");
                        if(now.Lift==1&&half.Lift==1&&(now.X!=half.X||now.Y!=half.Y)){
                            flights.Add((id,r.Since));
                            if(!saved&&reload==null&&r==m.Preparing){
                                reload=Storage.Decode(Storage.Encode(w),rules);
                                var after=reload.Get(id)!;
                                check(reload.MeetRiteFor(after)==reload.Meets.Single().Preparing&&
                                    reload.MeetProcession(after,.5,out var restored)&&restored==half&&
                                    Storage.Hash(reload)==Storage.Hash(w),"提前赴擂途中存读，飞舟高度与半刻位置完全一致");
                            }
                        }
                    }
                    if(w.Tick==r.Until-1){
                        if(flights.Contains((id,r.Since))!=(ring>=3))throw new Exception($"第 {ring} 圈换乘不符 {r.Phase}");
                        seen.Add((ring,r.Leaving));
                    }
                }
            }
            w.Advance(1);
            if(reload!=null&&w.Tick-reload.Tick>=120){
                reload.Advance(w.Tick-reload.Tick);
                check(Storage.Hash(w)==Storage.Hash(reload),"乘舟读档后跨越降落、交接，续推一百二十刻一致");
                saved=true;reload=null;
            }
        }
        check(saved&&seen.Count==8,"二十宗同场，前两圈步行，第三、四圈来回均在场内乘舟");
    }
    internal static void CheckMeetTravel(Rules rules,Action<bool,string> check){
        (World w,Actor p,Sect s,MeetWorld m,MeetEntry e) Ready(){
            var w=LeagueTests.SetUp(rules);
            var s=w.CourtById(1)!;
            var p=w.Get(s.Elders.Min())!;
            s.Elders.Remove(p.Id);
            var m=w.Meets.Single();
            w.FillMeetSeats(m);
            return (w,p,s,m,m.Entries.Single());
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        {
            var (w,p,s,m,e)=Ready();
            check(e.Departed<0&&p.Boat==0&&w.MeetTrips.ContainsKey(p.Id),"大会授舟不占用个人装备");
            w.Config["boatRange"]=1;
            double ordinary=w.AirSpeed(p,Way.Boat);
            w.Advance(1);
            long arrival=p.Until;
            double distance=CellsApart(p.FromX-p.ToX,p.FromY-p.ToY);
            check((p.ToX,p.ToY)==w.MeetDock(m.Site,p.Id)&&p.Exit==0,"飞舟直接降至切线蒲团，末段不绕地格中心");
            check(e.Departed==w.Tick&&e.Arrived<0&&w.AboardMeetBoat(p)&&w.AirSpeed(p,Way.Boat)==12&&p.Boat==0&&distance>1&&
                Math.Abs(arrival-w.Tick-(distance/12+.55)*TickRate)<1.000001,"大会飞舟实际按每秒十二格飞行，另计降落");
            var copy=Copy(w);
            w.Advance(arrival-1-w.Tick);copy.Advance(w.Tick-copy.Tick);
            check(w.MotionAt(p).Airborne&&e.Arrived<0&&Storage.Hash(copy)==Storage.Hash(w),"大会飞舟抵达前保持在途，空中读档续推一致");
            w.Advance(1);copy.Advance(1);
            check(p.MeetWaiting&&e.Arrived==w.Tick&&p.Site==m.Site&&copy.MeetSeat(p.Id)?.Arrived==e.Arrived&&
                Storage.Hash(copy)==Storage.Hash(w),"抵达后进入候场并回写当届名册");
            copy=Copy(w);
            w.Advance(Month+1);copy.Advance(Month+1);
            check(p.MeetWaiting&&copy.Get(p.Id)!.MeetWaiting&&Storage.Hash(copy)==Storage.Hash(w),"候场跨月与读档均保持在场");
            w.FinishMeet(m,"测试闭幕");
            check(p.Moving&&!p.MeetWaiting&&p.Target==s.Site&&p.Mode==Way.Boat,"闭幕后借舟返宗");
            copy=Copy(w);
            w.Advance(p.Until-w.Tick);copy.Advance(w.Tick-copy.Tick);
            check(p.Site==s.Site&&!w.MeetTrips.ContainsKey(p.Id)&&p.Boat==0&&w.AirSpeed(p,Way.Boat)==ordinary&&Storage.Hash(copy)==Storage.Hash(w),
                "返宗落地收舟，返程读档续推一致");
        }
        {
            var (w,p,s,_,e)=Ready();
            w.GiveBoat(p);int owned=p.Boat;
            w.Advance(3);w.Depart(s,p);w.Advance(1);
            w.Advance(Math.Max(1,p.Until-w.Tick));
            check(e.Out&&!w.MeetTrips.ContainsKey(p.Id)&&owned>0&&p.Boat==owned&&p.Bag.Boats.Count==1,
                "途中离宗就近降落，赠一艘普通飞舟并保留自有飞舟");
        }
        {
            var (w,p,s,m,e)=Ready();
            var other=w.Get(s.Elders.Single())!;
            s.Elders.Clear();w.Promote(p,true);w.Advance(1);
            check(e.Out&&e.Departed<0&&!w.MeetTrips.ContainsKey(p.Id)&&m.Entries.Single().Person==other.Id,
                "出发前突破则收舟并允许补派");
        }
        {
            var (w,p,s,m,e)=Ready();
            w.Advance(3);s.Elders.Clear();
            w.Promote(p,true);w.Advance(1);
            var copy=Copy(w);
            w.Advance(Math.Max(1,p.Until-w.Tick));copy.Advance(w.Tick-copy.Tick);
            check(e.Out&&e.Departed>=0&&e.Arrived<0&&m.Entries.Single()==e&&p.Boat==0&&
                w.MeetTrips[p.Id].Leg==MeetLeg.Parked&&w.AirSpeed(p,Way.Boat)!=12&&p.Site==s.Site&&
                Storage.Hash(copy)==Storage.Hash(w),"出发后突破则实飞返宗，不再补派，借舟封存");
            var parked=Copy(w);
            w.FinishMeet(m,"提前闭幕");parked.FinishMeet(parked.Meets.Single(),"提前闭幕");
            check(!w.MeetTrips.ContainsKey(p.Id)&&p.Boat==0&&Storage.Hash(parked)==Storage.Hash(w)&&
                Copy(w).MeetTrips.Count==0,"封存后即时读档，闭幕当刻收舟并可再存读");
            var left=Copy(copy);var q=left.Get(p.Id)!;
            left.Depart(left.CourtById(s.Id)!,q);left.Advance(1);
            check(q.Boat!=0&&!left.MeetTrips.ContainsKey(q.Id)&&Copy(left).Get(q.Id)!.Boat==q.Boat,
                "封存期间离宗，天道将借舟转赠本人");
        }
        {
            var (w,p,s,_,e)=Ready();
            w.Advance(1);w.Advance(p.Until-w.Tick);
            w.Dissolve(s,"试验");w.Advance(1);
            check(e.Out&&!p.MeetWaiting&&p.Boat!=0&&!w.MeetTrips.ContainsKey(p.Id)&&Copy(w).Get(p.Id)!.Boat==p.Boat,
                "候场时灭宗，借舟转赠为个人飞舟并可存读");
        }
        {
            var (w,p,_,_,_)=Ready();
            w.Advance(1);w.Die(p,"旅途病故");
            check(!w.MeetTrips.ContainsKey(p.Id)&&Copy(w).BoatSeq==0,"途中身故即回收借舟，不留遗产");
        }
        {
            var (w,p,_,_,_)=Ready();
            w.Advance(2);
            check(w.Possess(p)&&w.ControlFlight()!=""&&w.AboardMeetBoat(p)&&w.ReleasePossession(),
                "附身不能中途截停或改用大会飞舟");
            w.Advance(p.Until-w.Tick);
            var cells=w.Maps[0].Cells.ToArray();cells[w.ActualCell(p)]=0;
            w.Reshape(0,cells);
            var copy=Copy(w);w.Advance(Month);copy.Advance(Month);
            check(!p.MeetWaiting&&Storage.Hash(copy)==Storage.Hash(w),"候场席被淹后正常脱离，立即存读续推一致");
        }
        {
            var w=MeetFixture.Create(rules,4,0,2);var m=w.Meets.Single();
            var e=m.Entries.First();var p=w.Get(e.Person)!;
            w.PlaceAt(p,w.Locate(1,MeetFixture.Mid));
            m.OpenAt=w.Tick+2;
            w.Advance(1);
            check(e.Departed<0&&w.OnMap(p)==1&&!p.Moving&&!w.LocalFlight(p),"另一界的弟子不能借大会飞舟跨界");
            w.Advance(1);
            check(e.Out&&e.Arrived<0&&w.OnMap(p)==1&&!w.MeetTrips.ContainsKey(p.Id),"逾期缺席收回未启用的借舟，留在原界");
        }
        {
            var w=MeetFixture.Create(rules);var m=w.Meets.Single();
            w.Advance(m.OpenAt-1);
            check(m.Entries.All(e=>w.MeetTrips[e.Person].Berth%2==e.Rank&&
                    w.MeetDock(m.Site,e.Person)==(w.Get(e.Person)!.X,w.Get(e.Person)!.Y))&&
                m.Entries.GroupBy(e=>e.Sect).All(s=>s.Select(e=>w.MeetTrips[e.Person].Berth/2).Distinct().Count()==1)&&
                w.MeetTrips.Values.Select(t=>t.Berth/2).Distinct().Count()==5,"五宗成对分席，独派一人也保留同门空位");
            w.Advance(1);
            int c=w.Cell(m.Site),n=w.Maps[0].Width;
            var walkers=new List<Actor>();
            foreach(int cell in new[]{c+2+8*n,c+3+7*n}){
                var a=w.SpawnAt(0,cell);walkers.Add(a);
                if(w.GuideWalk(a,0,cell-2*n)!="")throw new Exception("观战散步夹具不可达");
            }
            var origins=walkers.Select(a=>(a.FromX,a.FromY)).ToArray();
            for(int i=0;i<4*Month&&w.MeetVisitors.Count<2;i++)w.Advance(1);
            check(w.MeetVisitors.Count==2&&walkers.All(a=>a.Moving&&!w.MeetVisitors[a.Id].Watching)&&
                w.MeetVisitors.Values.Select(v=>v.Cell).Distinct().Count()==2,"路人各自步行靠近，不占用同一观看点");
            var approach=Copy(w);
            for(int i=0;i<4*Month&&walkers.Any(a=>!a.MeetWatching);i++)w.Advance(1);
            approach.Advance(w.Tick-approach.Tick);
            check(walkers.All(a=>a.MeetWatching&&!a.Moving)&&Storage.Hash(w)==Storage.Hash(approach),
                "走近途中存读续推一致，到位后站定观看");
            var pause=Copy(w);var resumed=new HashSet<int>();
            for(int i=0;i<4*Month&&resumed.Count<walkers.Count;i++){
                w.Advance(1);
                for(int j=0;j<walkers.Count;j++){
                    var a=walkers[j];
                    if(a.Act==Work.Rejoin&&(a.ToX,a.ToY)==origins[j])resumed.Add(a.Id);
                }
            }
            pause.Advance(w.Tick-pause.Tick);
            check(resumed.Count==2&&w.MeetVisitors.Count==0&&Storage.Hash(w)==Storage.Hash(pause),
                "驻足时存读，散修看罢继续原活动并按原路程返回");
        }
        {
            var w=LeagueTests.SetUp(rules);var m=w.Meets.Single();
            while(m.SeatPairs<20&&w.ExtendMeetSeats(m)){}
            var seats=Enumerable.Range(0,2*m.SeatPairs).Select(i=>w.MeetCushion(m.Site,i)).ToArray();
            var loaded=Copy(w);
            check(m.SeatRings==4&&m.SeatPairs==24&&seats.Distinct().Count()==48&&
                seats.All(p=>w.Maps[0].MeetReserve!.Contains(w.Maps[0].CellAt(p.X,p.Y)))&&
                seats.SequenceEqual(Enumerable.Range(0,48).Select(i=>loaded.MeetCushion(m.Site,i))),
                "二十宗扩至四圈，余四席空置，四十八个蒲团独立并可读档");
            var center=w.Sites[m.Site];
            double[] angles=[202.5,337.5,157.5,22.5,112.5,67.5];
            check(Enumerable.Range(0,24).All(i=>{
                var a=seats[i*2];var b=seats[i*2+1];
                double angle=angles[i%6]*Math.PI/180,r=256+128*(i/6);
                double x=(a.X+b.X)*.5-center.X,y=a.Y+b.Y-2*center.Y;
                return Math.Abs(x-r*Math.Cos(angle))<=.5&&Math.Abs(y-r*Math.Sin(angle))<=1&&
                    Math.Abs(b.X-a.X+64*Math.Sin(angle))<=1&&Math.Abs(2*(b.Y-a.Y)-64*Math.Cos(angle))<=2&&
                    (y>=0||Math.Abs(x)>-y)&&
                    w.TryMeetMirror(m.Site,2*i,out int twin)&&twin==(i^1)*2;
            }),"每圈六席，双蒲团沿切线镜像，正后两方留空");
        }
        {
            var w=MeetFixture.Create(rules,0,0);int c=MeetFixture.Mid;
            var cells=w.Maps[0].Cells.ToArray();
            for(int k=0;k<cells.Length;k++){
                int r=w.Maps[0].DistanceSquared(c,k);
                if(r>MeetPlotLimit&&r<=24*24)cells[k]=0;
            }
            w.Reshape(0,cells);
            if(w.PlaceMeetSite(0,c)!="")throw new Exception("孤岛会址夹具");
            for(int j=0;j<8;j++)MeetFixture.Found(w,0,j,true);
            var m=w.Meets.Single();
            w.Advance(3*Year);
            check(m.Entries.Count==16&&m.Entries.All(e=>e.Arrived>=0)&&m.Platforms.Count==6&&m.Deck.Count>0&&
                m.Deck.All(k=>w.Maps[0].Cells[k]==0&&!w.Maps[0].Land(k)),"孤岛按需架整圈临时席，不改水面和常规寻路");
            var a=w.Get(w.MeetTrips.First(t=>t.Value.Berth==12).Key)!;
            check(a.MeetWaiting&&w.OnMeetDeck(a,w.ActualCell(a))&&a.Water==null,"真实飞舟降落在水上席");
            var other=w.Maps[0].Cells.ToArray();other[0]=0;
            w.Reshape(0,other);
            var copy=Copy(w);
            w.Advance(Month);copy.Advance(Month);
            check(!a.Moving&&a.Water==null&&a.MeetWaiting&&Storage.Hash(w)==Storage.Hash(copy)&&
                copy.Meets.Single().Platforms.Count==6,"异地画笔与存读不让水上席选手落水");
            w.FinishMeet(m,"孤岛试赛闭幕");
            check(m.Platforms.Count==0&&a.Moving&&a.Water==null,"水上席弟子起飞返宗后拆除临时台基");
            var home=Copy(w);
            w.Advance(3*Month);home.Advance(3*Month);
            check(w.MeetTrips.Count==0&&Storage.Hash(w)==Storage.Hash(home),"离开临时台基后返航可续推");
        }
        CheckMeetApproach(rules,check);
    }
}
