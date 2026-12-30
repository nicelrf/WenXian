namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckRealmFlight(Rules rules,Action<bool,string> check){
        Region Plain(int id,int width,int height,bool split=false){
            var cells=new byte[width*height];
            for(int y=4;y<height-4;y++)Array.Fill(cells,(byte)1,y*width+4,width-8);
            if(split)Array.Clear(cells,28*width,3*width);
            return Region.Generate(418,id,width,height,pixels:cells);
        }
        World Make(int[] slots,int chance=0,bool mountain=false,bool split=false){
            var maps=slots.Select((b,i)=>i==0?Plain(i,64,80,split):i==1?Plain(i,103,59):Plain(i,77,94)).ToArray();
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["insight"]=0,["sectChance"]=0,
                ["socialWalk"]=0,["shopChance"]=0,["crossChance"]=chance,["artisanRate"]=0},maps,greatWild:mountain);
            if(!mountain)w.Bearings=slots;
            return w;
        }
        static Actor Born(World w,int map=0,int cell=-1){
            var p=w.SpawnAt(map,cell<0?23*w.Maps[map].Width+36:cell,new BirthPlan{Roots=1});
            w.Promote(p,true);w.Promote(p,true);
            return p;
        }
        static bool Side(Region m,int cell,int b){
            if(cell<0||EdgeDistance(m,cell)!=0)return false;
            int u=cell%m.Width,v=cell/m.Width;
            bool lowU=u==0,lowV=v==0,highU=u==m.Width-1,highV=v==m.Height-1;
            return b switch{1=>lowU||lowV,2=>lowV,3=>highU||lowV,4=>highU,
                5=>highU||highV,6=>highV,7=>lowU||highV,8=>lowU,_=>false};
        }
        World Round(World w,string label){
            var copy=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(copy)==Storage.Hash(w),"存读一致 · "+label);
            return copy;
        }
        void Route(World w,Actor p,int to,int b,bool home=false,bool saves=false){
            var label=Compass.At(b).Label+(home?"返程":"去程");
            int origin=p.Site,from=w.Area[p.Site],map=w.Area[to],distance=w.Distance(origin,to),trips=p.Trips;
            long count=w.Crossings.Count;
            var foot=w.MotionAt(p);
            double left=w.FlightLeft(p,Way.Escape);
            long expected=w.EstimateArrival(p,to);
            check(w.FlightLeft(p,Way.Escape)==left,label+" · 预估行程不扣余程");
            if(home)w.Travel(p,to,Work.Return,"游历已毕，动身回乡");
            else w.StartJourney(p,to,Work.Wander,"想走遍四方，沿途修行");
            var c=w.Passage(p)!;var route=c.Route!;
            check(c.Distance==distance&&w.OnMap(p)==from&&p.Target==to&&c.To==to&&p.Until==expected&&
                c.Start<route.ExitAt&&route.EnterAt-route.ExitAt==(long)Math.Ceiling(distance*TickRate/w.C("flightSpeed"))&&
                route.EnterAt<c.Due&&w.MotionAt(p) is {Airborne:true} launch&&launch.X==foot.X&&launch.Y==foot.Y&&
                launch.Facing==(Facing)(b-1),label+" · 真实起点、预估、原定目标及界距");
            List<World> copies=[];
            void At(long tick,string phase,bool save=false){
                w.Advance(tick-w.Tick);
                if(saves&&save)copies.Add(Round(w,label+" · "+phase));
            }
            At((route.ExitAt+c.Start)/2,"出界途中",true);
            var mid=w.MotionAt(p);
            check(mid.Airborne&&mid.Lift>0&&w.OnMap(p)==from&&w.ActualCell(p)!=w.Cell(origin)&&
                w.MotionAt(p,.5)!=mid&&w.MotionAt(p,.5)==w.DisplayMotion(p,.5),label+" · 飞离起点且帧间连续");
            At(route.ExitAt,"源界边缘",true);
            check(Side(w.Maps[from],w.ActualCell(p),b)&&w.MotionAt(p).Lift==1&&w.OnMap(p)==from,label+" · 对应出界边");
            At(route.ExitAt+1,"界间",true);
            check(w.OnMap(p)<0&&w.ActualCell(p)<0&&w.Passage(p)==c&&c.End<0&&p.Site==origin,label+" · 界间不属于任一张图");
            At(route.EnterAt,"入界边缘",true);
            check(w.OnMap(p)==map&&w.ActualCell(p)==route.Entry&&Side(w.Maps[map],route.Entry,(b+3)%8+1)&&
                w.MotionAt(p) is {Airborne:true,Lift:1}&&p.Water==null,label+" · 从异尺寸地图对侧海面入界");
            At((route.EnterAt+c.Due)/2,"飞向原定落点",true);
            check(w.OnMap(p)==map&&w.ActualCell(p)!=route.Entry&&w.ActualCell(p)!=w.Cell(to)&&w.MotionAt(p).Airborne&&
                c.End<0&&p.Trips==trips&&w.Crossings.Count==count+1&&!p.History.Any(f=>f.Id==c.Id),label+" · 入界仍在飞行，未提前结算");
            At(c.Due-1,"落地前一刻",true);
            At(c.Due,"到达");
            check(Math.Abs(w.FlightLeft(p,Way.Escape)-(left-distance))<1e-7,label+" · 只扣原定两地界距，在途不恢复");
            check(p.Site==to&&w.OnMap(p)==map&&w.ActualCell(p)==w.Cell(to)&&!p.Moving&&p.CrossingId==0&&
                p.Trips==trips+(home?0:1)&&w.Crossings.Count==count+1&&c.End==w.Tick&&c.Result=="抵达"&&
                p.History.Count(f=>f.Id==c.Id&&f.Tag==FactTag.Crossed)==1&&
                w.Chronicle(kind:"跨界").Count(e=>e.Crossing==c.Id)==1,label+" · 原址只结算一次");
            if(!saves)return;
            var reference=Storage.Hash(w);
            foreach(var copy in copies){
                copy.Advance(w.Tick-copy.Tick);
                check(reference==Storage.Hash(copy),label+" · 从各阶段续推至落地一致");
            }
        }
        for(int b=1;b<8;b+=2){
            var w=Make([0,b]);var p=Born(w);
            p.Settled=true;
            int home=p.Site,to=w.Locate(1,29*103+51);
            Route(w,p,to,b,saves:b==3);
            Route(w,p,home,(b+3)%8+1,true,saves:b==3);
        }
        {
            var w=Make([0,7,3]);var p=Born(w,1);
            int dest=w.Locate(2,34*77+31);
            check(w.BorderNeighbor(1,Facing.East)==0&&!w.CanFly(p,dest)&&
                w.Send(p,dest,false)&&w.Area[p.Target]==0,"东西两界之间须经过中州");
            w.Advance(p.Until-w.Tick);
            check(w.Area[p.Site]==0&&p.Target==dest&&w.Crossings.Count==2,"中州落脚后继续前往东界");
        }
        {
            var w=Make([0,8,3]);var p=Born(w,1);
            int dest=w.Locate(2,34*77+31);
            check(!w.Send(p,dest,false)&&w.Crossings.Count==0,"没有正向中转界时不可直飞");
        }
        foreach(int via in new[]{1,7}){
            var w=Make([0,via,8]);var p=Born(w);
            int dest=w.Locate(2,34*77+31),start=p.Site,addresses=w.Locations.Count,oldTrips=p.Trips;
            int stopCell=w.Maps[1].TransferCell();
            int distance=w.FlightDistance(0,w.Cell(start),1,stopCell)+w.FlightDistance(1,stopCell,2,w.Cell(dest));
            w.Apply(rules,new(w.Config){["escape2"]=distance-1});
            check(!w.Send(p,dest,false)&&w.Crossings.Count==0&&w.Locations.Count==addresses,"两段余程差一里无法出发");
            w.Apply(rules,new(w.Config){["escape2"]=distance});
            check(w.RouteHint(p,dest).Contains(w.Maps[1].Name+"中转")&&w.Locations.Count==addresses,"路线提示显示中转并保留原地址表");
            bool control=via==7;
            check(control?w.Possess(p)&&w.ControlMove(2,w.Cell(dest))=="":w.Send(p,dest,false),"下达前往西北的指令");
            check(w.Area[p.Target]==1&&p.Focus==dest&&w.Crossings.Count==1,"首程目标为"+Compass.At(via).Label+"界，保留西北目的地");
            var copy=Round(w,"前往西北途中");var replay=copy.Get(p.Id)!;
            w.Advance(p.Until-w.Tick);copy.Advance(replay.Until-copy.Tick);
            check(w.Area[p.Site]==1&&p.Target==dest&&w.Crossings.Count==2&&w.Crossings[0].End==w.Crossings[1].Start,"在中转界衔接第二程");
            var saved=Round(w,"离开中转界");
            w.Advance(p.Until-w.Tick);copy.Advance(replay.Until-copy.Tick);saved.Advance(w.Tick-saved.Tick);
            check(p.Site==dest&&p.Trips==oldTrips+1&&p.EscapeSpent==distance&&w.Crossings.All(c=>c.Result=="抵达")&&
                Storage.Hash(w)==Storage.Hash(copy)&&Storage.Hash(w)==Storage.Hash(saved),"两次跨界后到达西北，只结算一次最终抵达，存读续推一致");
        }
        {
            var w=Make([0,5]);var p=w.SpawnAt(0,2222);
            int to=w.Locate(1,29*103+51),d=w.Distance(p.Site,to);
            w.Promote(p,true);w.GiveSword(p);w.GiveBoat(p);
            check(!w.Send(p,to,false)&&w.Crossings.Count==0,"筑基持剑乘舟仍不可飞越");
            w.Promote(p,true);
            w.Apply(rules,new(w.Config){["escape2"]=d-1});
            check(!w.Send(p,to,false)&&w.Crossings.Count==0,"少一里不能跨界");
            w.Apply(rules,new(w.Config){["escape2"]=d});
            check(w.Send(p,to,false)&&w.Passage(p)?.Distance==d,"原定两地恰好可达，不重复收费");
            var route=w.Passage(p)!.Route!;
            w.Apply(rules,new(w.Config){["escape2"]=1,["airPace"]=1,["gap"]=500,["flightSpeed"]=1});
            w.Advance(route.EnterAt+1-w.Tick);
            w.Reshape(1,(byte[])w.Maps[1].Cells.Clone());
            var replay=Round(w,"途中变更速度与界距、重绘目标地图");
            w.Advance(p.Until-w.Tick);replay.Advance(w.Tick-replay.Tick);
            check(p.Site==to&&Storage.Hash(w)==Storage.Hash(replay),"沿用起飞时的行程与时刻");
        }
        {
            var w=Make([0,1]);var p=Born(w);
            w.Send(p,w.Locate(1,29*103+51),false);
            var route=w.Passage(p)!.Route!;
            w.Advance(route.EnterAt+2-w.Tick);w.Die(p,"寿元已尽");w.Advance(Year);
            check(w.Crossings.Single().Result=="途中身故"&&!w.Chronicle(kind:"跨界").Any(e=>e.Category=="首渡"),"入界后途中身故不结抵达");
        }
        {
            var w=Make([0,3]);var p=Born(w);
            var companion=w.Spawn(p.Site);
            while(w.Woman(companion.Id)==w.Woman(p.Id))companion=w.Spawn(p.Site);
            w.Link(p,companion);w.Link(companion,p);
            w.Advance(1);w.Marry(p,companion,true);w.Marry(companion,p);
            w.Advance(1);var child=w.NewChild(p,companion);
            int to=w.Locate(1,29*103+51);
            check(w.Send(p,to,false),"监护人带未成年修士起飞");
            var route=w.Passage(p)!.Route!;
            w.Advance(route.ExitAt-w.Tick);
            check(w.OnMap(child)==0&&w.ActualCell(child)>=0&&w.MotionAt(child).Airborne,"随行者到边界时仍在图内");
            w.Advance(1);check(w.OnMap(child)==-1,"随行者同步离界");
            w.Advance(route.EnterAt-w.Tick);
            check(w.OnMap(child)==1&&w.ActualCell(child)>=0&&w.MotionAt(child).Airborne,"随行者同步入界");
            var copy=Round(w,"携幼入界");w.Advance(p.Until-w.Tick);copy.Advance(w.Tick-copy.Tick);
            check(child.Site==to&&child.Trips==0&&child.History.Count(f=>f.Type==Deed.Cross)==1&&
                w.Crossings.Count==1&&Storage.Hash(w)==Storage.Hash(copy),"携幼只结算监护人行程和一次随行记录");
        }
        {
            var w=Make([0,3]);var p=Born(w);
            int to=w.Locate(1,29*103+51);
            p.Step=new(){Site=p.Site,Target=-1,AnchorX=p.X,AnchorY=p.Y,X=p.X+7,Y=p.Y-2,NextX=p.X+7,NextY=p.Y-2};
            var foot=w.MotionAt(p);
            check(w.Send(p,to,false)&&w.MotionAt(p).X==foot.X&&w.MotionAt(p).Y==foot.Y&&foot.X!=p.X,"从实际错身落脚点起飞，不跳回地块中心");
            w.Advance(2);
            var flight=w.Passage(p)!;
            check(w.Possess(p)&&w.ControlStop()!=""&&w.Passage(p)==flight,"中途附身不会清空已开始的跨界");
            var copy=Round(w,"中途附身");
            w.ReleasePossession();copy.ReleasePossession();
            w.Advance(flight.Due-w.Tick);copy.Advance(w.Tick-copy.Tick);
            check(p.Site==to&&w.Crossings.Count==1&&Storage.Hash(w)==Storage.Hash(copy),"再解除附身后仍只落地一次");
        }
        {
            var w=Make([0],mountain:true);var p=Born(w);
            int home=p.Site,site=w.Locate(w.GreatWildMap,w.Mountains!.Dens[0].Cell);
            foreach(var beast in w.Mountains.Beasts)beast.NextAttack=long.MaxValue/2;
            check(w.Send(p,site,false)&&w.Passage(p)?.Route!=null,"遁空前往十万大山，未改走界门");
            w.Advance(w.Passage(p)!.Route!.EnterAt-w.Tick);
            var entry=Round(w,"山界入境");
            check(w.OnMap(p)==w.GreatWildMap&&w.Mountains.Visits.Count==0,"飞越入山边缘未提前登记抵达兽巢");
            w.Advance(p.Until-w.Tick);entry.Advance(w.Tick-entry.Tick);
            check(w.Mountains.Visits[p.Id].Origin==home&&Storage.Hash(w)==Storage.Hash(entry),"入山落地才登记出发原址");
            int back=w.WildReturnDestination(p,w.Mountains.Visits[p.Id]);
            check(back==home&&w.Send(p,back,false)&&w.Passage(p)?.Route!=null,"山界按原起飞点选定返程");
            w.Advance(w.Passage(p)!.Route!.EnterAt-w.Tick);
            var returning=Round(w,"出山返程入人界");
            w.Advance(p.Until-w.Tick);returning.Advance(w.Tick-returning.Tick);
            check(w.Mountains.Returned==1&&p.Site==home&&w.Crossings.Count==2&&w.Mountains.Visits.Count==0&&
                Storage.Hash(w)==Storage.Hash(returning),"十万大山一次入山一次还界，回到原址");
        }
        for(int b=1;b<8;b+=2){
            var w=Make([0],100,mountain:true,split:true);w.Bearings=[0,b];
            var p=Born(w);int home=p.Site;
            w.Apply(rules,new(w.Config){["wildsVisit"]=100});
            check(w.ClosestMountainGate(p,false)<0&&w.WildChoice(p)&&!p.Mind.Guided&&
                w.Passage(p) is {Route:not null}&&w.IsGreatWild(w.Area[p.Target]),
                "界门隔海，仍可自主遁空赴"+Compass.At(b).Label+"方十万大山");
            int to=p.Target;
            var trip=w.Passage(p)!;var path=trip.Route!;
            w.Advance(path.ExitAt-w.Tick);
            check(w.OnMap(p)==0&&Side(w.Maps[0],w.ActualCell(p),b),"向"+Compass.At(b).Label+"抵达人界边缘");
            w.Advance(path.EnterAt-w.Tick);
            check(w.OnMap(p)==w.GreatWildMap&&Side(w.Maps[1],w.ActualCell(p),(b+3)%8+1)&&
                !w.Mountains!.Visits.ContainsKey(p.Id),"从对应反方向飞入大山，未提前算作落地");
            w.Advance(trip.Due-w.Tick);
            // BossLanding keeps a traveller outside an occupied den mouth.
            check(w.Mountains!.Visits[p.Id].Origin==home&&w.IsGreatWild(w.OnMap(p))&&trip.To==to&&trip.Result=="抵达"&&
                w.Maps[1].DistanceSquared(w.ActualCell(p),w.Cell(to))<=9&&
                !w.IsGreatWild(w.Area[p.Home])&&w.Crossings.Count==1&&p.EscapeSpent==trip.Distance,
                "隔海入山，在原定兽巢可采集范围内落地一次，保留人界归处和遁术余程");
            check(!p.Moving&&p.Trips==1,"避开被占的巢口落地后结束行程，不再重复寻路 · "+p.Why);
        }
        {
            var w=Make([0],100,mountain:true);
            var p=Born(w,0,w.Cell(w.HumanMountainGates.Single()));
            bool StaysHome(){
                for(int i=0;i<12;i++){
                    int to=w.ExploreField(p,true);
                    if(to>=0&&w.IsGreatWild(w.Area[to]))return false;
                }
                return true;
            }
            w.Apply(rules,new(w.Config){["wildsVisit"]=0});
            check(StaysHome()&&!w.WildChoice(p),"关闭入山意愿时不自主入山");
            w.Apply(rules,new(w.Config){["wildsVisit"]=100});
            check(StaysHome(),"跨界与入山意愿均为满值时，普通出游也不抽取山界");
            p.NextWild=w.Tick+Year;
            check(!w.WildChoice(p),"自主历练遵守还界后的入山间隔");
            p.NextWild=0;w.Apply(rules,new(w.Config){["crossChance"]=0});
            check(!w.WildChoice(p),"没有跨界意愿不因大山在旁自主出界");
            w.Apply(rules,new(w.Config){["crossChance"]=100});
            check(w.CanFly(p,w.Locate(1,w.Mountains!.Dens[0].Cell))&&w.WildChoice(p)&&
                w.Passage(p) is {Mode:Way.Gate,Route:null}&&p.EscapeSpent==0,
                "独行结丹修士有门可走，即使飞得到兽巢也经门历练");
            var isolated=Make([0],100,mountain:true,split:true);var stranded=Born(isolated);
            isolated.Apply(rules,new(isolated.Config){["wildsVisit"]=100});
            stranded.EscapeSpent=isolated.Range(stranded);
            check(!isolated.WildChoice(stranded),"界门隔海且遁术余程用尽，不飞入大山");
        }
        foreach(int chance in new[]{0,100}){
            var w=Make([0,1,7],chance);
            for(int i=0;i<15;i++)Born(w,0,64*(10+i*3)+28);
            var replay=Round(w,"自主出游前");
            for(int i=0;i<3*Year;i++){
                w.Advance(1);
                foreach(var p in w.People)if(p.CrossingId!=0){
                    _=w.Where(p,.41);_=w.Here(p);_=w.DisplayMotion(p,.72);_=w.ActualCell(p);
                    if(w.Passage(p)?.Route==null||p.Mind.Guided)throw new Exception("自主行程缺失");
                }
            }
            replay.Advance(3*Year);
            check((chance==0?w.Crossings.Count==0:w.Crossings.Any(c=>c.Result=="抵达"))&&Storage.Hash(w)==Storage.Hash(replay),
                $"自然决策 · 出游跨界意愿 {chance}% · {w.Crossings.Count} 程，逐刻观察和离屏批推一致");
        }
    }
}
