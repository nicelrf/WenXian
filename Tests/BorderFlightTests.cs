namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckBorderFlight(Rules rules,Action<bool,string> check){
        const int n=64,center=32*n+32;
        Region Plain(int id,int width=n,int height=n,int sea=0){
            var pixels=Enumerable.Repeat((byte)1,width*height).ToArray();
            if(sea>0)for(int k=0;k<pixels.Length;k++)
                if(k%width<sea||k/width>=height-sea)pixels[k]=0;
            var m=Region.Generate(418,id,width,height,pixels:pixels);
            for(int k=0;k<pixels.Length;k++)m.SuppressedTrees.Add(k);
            return m;
        }
        World Make(int[] slots,int start=0,int destinationSea=0,int rank=3,Way mode=Way.Escape,bool wild=false){
            var maps=slots.Select((_,i)=>i==1&&start!=1?Plain(1,80,72,destinationSea):Plain(i)).ToArray();
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["sectChance"]=0,
                ["insight"]=0,["shopChance"]=0,["artisanRate"]=0},maps,start,greatWild:wild);
            if(!wild)w.Bearings=slots;
            var p=w.SpawnAt(start,center,new BirthPlan{Roots=1});
            for(int i=0;i<rank;i++)w.Promote(p,true);
            if(mode==Way.Boat)w.GiveBoat(p);
            if(mode==Way.Sword)w.GiveSword(p);
            if(!w.Possess(p)||w.ToggleFlight(mode)!=null)throw new Exception("不能起飞");
            return w;
        }
        static Actor Flyer(World w)=>w.Get(1)!;
        static void Fly(World w,int bearing){
            var d=Compass.At(bearing);
            w.DirectX=d.X;w.DirectY=d.Y;
            for(int i=0;i<400&&Flyer(w).Pilot!=null;i++){
                var at=w.MotionAt(Flyer(w));
                w.Advance(1);
                if(w.MotionAt(Flyer(w))==at)break;
            }
            w.DirectX=w.DirectY=0;
        }
        static void Arrive(World w){
            var p=Flyer(w);
            if(w.Passage(p)==null)throw new Exception("未能跨界 "+w.TakeFlightNotice());
            w.Advance(p.Until-w.Tick);
        }
        World Round(World w,string label){
            var copy=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(copy)==Storage.Hash(w),"存读一致 · "+label);return copy;
        }
        for(int b=1;b<8;b+=2){
            var w=Make([0,b]);var p=Flyer(w);var label=Compass.At(b).Label;
            Fly(w,b);
            var trip=w.Passage(p);
            check(trip is {Mode:Way.Flight,BorderPilot:not null}&&w.OnMap(p)==-1&&p.Pilot==null&&w.Crossings.Count==1&&
                p.Facing==(Facing)(b-1)&&trip.Due-trip.Start==(long)Math.Ceiling(trip.Distance*TickRate/w.C("flightSpeed")),
                label+"出界并按跨界速度计时");
            double remaining=trip!.BorderPilot!.Remaining;
            check(remaining>0&&remaining<900-trip.Distance&&w.ToggleFlight(Way.Escape)!=null,label+"扣除本界与跨界航程，途中不能再起飞");
            w.Advance(1);
            var copy=Round(w,label+"向在途");Arrive(w);Arrive(copy);
            int cell=w.ActualCell(p);var m=w.Maps[1];int u=cell%m.Width,v=cell/m.Width;
            bool side=b switch{1=>u==m.Width-1||v==m.Height-1,2=>v==m.Height-1,3=>u==0||v==m.Height-1,
                4=>u==0,5=>u==0||v==0,6=>v==0,7=>u==m.Width-1||v==0,_=>u==m.Width-1};
            check(side&&cell>=0&&EdgeDistance(m,cell)==0&&w.OnMap(p)==1&&p.Pilot?.Remaining==remaining&&
                w.MotionAt(p).Airborne&&p.Facing==(Facing)(b-1)&&w.Crossings.Single().End==w.Tick&&
                trip.BorderPilot==null&&Storage.Hash(copy)==Storage.Hash(w),label+"异尺寸对侧悬停，续推相同");
            copy=Round(w,label+"向入界");w.Advance(3);copy.Advance(3);
            check(p.Pilot?.Remaining==remaining&&Storage.Hash(copy)==Storage.Hash(w)&&w.Crossings.Count==1,label+"悬停不重扣");
            var rider=Flyer(copy);
            check(copy.ToggleFlight(Way.Road)==null&&copy.ToggleFlight(Way.Escape)==null&&
                Math.Abs(rider.Pilot!.Remaining-remaining)<1e-7,label+"入界后落地再飞不重置余程");
            Fly(w,(b+3)%8+1);Arrive(w);
            check(w.OnMap(p)==0&&p.Pilot?.Remaining<remaining&&w.Crossings.Count==2,label+"反向跨回原界");
        }
        {
            var w=Make([0,2,4,7],1,rank:2);
            check(w.BorderNeighbor(1,Facing.South)==2&&w.BorderNeighbor(1,Facing.SouthWest)<0&&
                w.BorderNeighbor(3,Facing.East)==0,"两外围世界按正向选界，同向取近");
            Fly(w,5);Arrive(w);check(w.OnMap(Flyer(w))==2,"结丹从东北往南直达东南");
        }
        foreach(int b in new[]{2,4,6,8}){
            var w=Make([0,b],rank:4);Fly(w,b);
            check(w.Piloting&&w.Crossings.Count==0&&w.TakeFlightNotice().Contains("中转"),"化神也不能向"+Compass.At(b).Label+"直飞跨界");
        }
        {
            var w=Make([0,1,8],rank:4);var p=Flyer(w);
            Fly(w,8);
            check(w.Piloting&&w.Crossings.Count==0,"中州西北触边不越界");
            Fly(w,1);Arrive(w);
            check(w.OnMap(p)==1&&w.Piloting,"先向正北越界");
            var copy=Round(w,"西北中转");
            Fly(copy,7);Arrive(copy);
            check(copy.OnMap(Flyer(copy))==2&&copy.Crossings.Count==2,"从北界向正西进入西北界");
        }
        foreach(var mode in new[]{Way.Sword,Way.Boat}){
            var w=Make([0,3],mode:mode);Fly(w,3);
            check(w.Piloting&&w.Crossings.Count==0&&w.TakeFlightNotice().Contains("仅限本界"),"元婴使用"+WayName(mode)+"不可跨界");
        }
        {
            var w=Make([0,3]);int sites=w.Sites.Count;
            Fly(w,7);check(w.Crossings.Count==0&&w.Sites.Count==sites&&w.Piloting&&w.TakeFlightNotice().Contains("西方"),"无西界不转向东界");
            var p=Flyer(w);p.Pilot!.Limit=p.Pilot.Distance+4;Fly(w,7);
            check(w.Piloting&&w.Crossings.Count==0,"重复触边不落地");
        }
        {
            var w=Make([0,3]);var p=Flyer(w);p.Pilot!.Limit=60;int sites=w.Sites.Count;
            Fly(w,3);double left=p.Pilot!.Remaining;
            check(w.Crossings.Count==0&&left>0&&w.TakeFlightNotice().Contains("余程")&&sites==w.Sites.Count,"余程不足，原地提示且不注册地点");
            Fly(w,3);check(p.Pilot!.Remaining==left,"受阻不重复扣费");
        }
        {
            var probe=Make([0,3]);Fly(probe,3);
            double total=probe.Passage(Flyer(probe))!.BorderPilot!.Distance;
            var exact=Make([0,3]);var rider=Flyer(exact);
            exact.ToggleFlight(Way.Escape);rider.EscapeSpent=900-total;exact.ToggleFlight(Way.Escape);
            Fly(exact,3);Arrive(exact);
            check(exact.OnMap(Flyer(exact))==1&&!exact.Piloting&&exact.TakeFlightNotice().Contains("航程已尽"),
                "余程刚好够跨界时在对岸安全落地");
            check(exact.FlightLeft(rider,Way.Escape)==0&&exact.ToggleFlight(Way.Escape)!=null,"出界前用过的余程在入界后仍然生效");
            var shortBy=Make([0,3]);Flyer(shortBy).Pilot!.Limit=total-.1;Fly(shortBy,3);
            check(shortBy.Piloting&&shortBy.Crossings.Count==0,"差零点一里也不能越界");
        }
        {
            var w=Make([0,3],destinationSea:6);Fly(w,3);int arriveMap=w.Area[Flyer(w).Target];
            var released=Round(w,"海上跨界");released.ReleasePossession();Arrive(released);
            check(released.OnMap(Flyer(released))==1&&!released.Piloting&&released.Maps[1].Land(released.ActualCell(Flyer(released))),"途中解除附身，安全落地");
            Arrive(w);var p=Flyer(w);
            check(arriveMap==1&&w.Piloting&&w.Maps[1].Cells[w.ActualCell(p)]==0&&w.ToggleFlight(Way.Road)!=null,"西岸海面上空入界，不能落水");
            var copy=Round(w,"海面入界");w.DirectX=copy.DirectX=1;w.Advance(22);copy.Advance(22);
            check(Storage.Hash(w)==Storage.Hash(copy)&&w.OnMap(p)==1&&w.ToggleFlight(Way.Road)==null,"过海后手动降落");
        }
        {
            var w=Make([0,3],destinationSea:100,rank:4);Fly(w,3);
            check(w.Piloting&&w.Crossings.Count==0&&w.TakeFlightNotice().Contains("安全落点"),"无落点世界不能误入");
        }
        for(int b=1;b<8;b+=2){
            var w=Make([0],wild:true);w.Bearings=[0,b];
            w.Apply(rules,new(w.Config){["crossChance"]=0,["wildsVisit"]=0});
            Fly(w,b);Arrive(w);
            var p=Flyer(w);int cell=w.ActualCell(p),u=cell%WildSide,v=cell/WildSide;
            bool side=b switch{1=>u==WildSide-1||v==WildSide-1,2=>v==WildSide-1,3=>u==0||v==WildSide-1,
                4=>u==0,5=>u==0||v==0,6=>v==0,7=>u==WildSide-1||v==0,_=>u==WildSide-1};
            check(w.OnMap(p)==w.GreatWildMap&&w.Mountains!.Visits.ContainsKey(1)&&side&&w.Piloting&&p.Facing==(Facing)(b-1),
                "附身向"+Compass.At(b).Label+"飞入十万大山，从对侧入境，NPC 意愿不限制操控");
            var copy=Round(w,"十万大山上空");
            var d=Compass.At(b);copy.DirectX=d.X;copy.DirectY=d.Y;
            copy.Advance(7);
            check(copy.Piloting&&EdgeDistance(copy.Maps[1],copy.ActualCell(Flyer(copy)))>1,
                "入山后沿"+d.Label+"继续前飞穿过外缘");
            Fly(copy,(b+3)%8+1);Arrive(copy);
            check(copy.OnMap(Flyer(copy))==0&&!copy.Mountains!.Visits.ContainsKey(1),"从大山反向出界结算");
        }
    }
}
