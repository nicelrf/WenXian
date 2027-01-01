namespace WenXian.Sim;

public sealed partial class World {
    // Compare indexed results against the actual geometry. Never rely on
    // the machine's speed or on a particular worker scheduling order.
    internal static void CheckSpatialIndexes(Rules rules,Action<bool,string> check){
        const int width=192,height=128;
        var maps=Enumerable.Range(0,2).Select(i=>Region.Generate(418,i,width,height,
            pixels:Enumerable.Repeat((byte)Ground.Grass,width*height).ToArray())).ToArray();
        var w=new World(418,0,rules,maps:maps);
        var m=w.Maps[0];var trees=w.Trees(0);
        {
            var bins=new DoorBins();
            bins.Reset(m);
            var bank=new PassageDoors.BankBin{(0,0,-2)};
            bins[(-1,-1)]=bank;
            bins[(-10000,2)]=[(9,14,101)];
            bins[(10000,2)]=[(3,7,102)];
            check(bins[(-1,-1)]==bank&&bins[(-10000,2)]![0].Court==101&&bins[(10000,2)]![0].Court==102,
                "门口索引保留负坐标及地图两侧越界的建筑");
            bins[(10000,2)]=null;
            check(bins[(10000,2)]==null&&bins[(-10000,2)]!=null,"越界门口可以单独拆除");
            bins.Reset(m);
            check(bins[(-1,-1)]==null&&bins[(-10000,2)]==null,"更换地形后门口数组和边缘索引同时作废");
        }
        int center=64*width+96;
        var (x,y)=m.Point(center);
        var grid=new HouseGrid(m,trees);
        var shapes=new List<(HouseBase Shape,int Plot)>();
        void Rebuild(){
            grid.Begin(trees);
            var fresh=new HouseGrid(m,trees);
            foreach(var (shape,plot) in shapes){grid.Include(shape,plot);fresh.Add(m,shape,plot);}
            grid.Finish();
            for(int j=-8;j<=8;j++)for(int i=-8;i<=8;i++){
                int c=center+j*width+i;
                var a=m.Point(c);
                if(grid.BlockedMask(m,c)!=fresh.BlockedMask(m,c)||
                   grid.Entry(a.X,a.Y,x,y)!=fresh.Entry(a.X,a.Y,x,y)||
                   grid.Round(a.X,a.Y,x,y,out var dx,out var dy)!=fresh.Round(a.X,a.Y,x,y,out var u,out var v)||
                   dx!=u||dy!=v)throw new Exception($"局部更新后墙体或绕行方向与重建不一致 {c}");
            }
        }
        shapes.Add((new(x+6,y,67,35,-20),center));Rebuild();
        shapes.Add((new(x-12,y+6,91,45,37),center));Rebuild();
        shapes.Insert(0,(AssemblyBase(x+32,y+16),center+1));Rebuild();
        shapes.RemoveAt(1);Rebuild();Rebuild();
        shapes.Reverse();Rebuild();
        shapes.Clear();Rebuild();
        check(grid.BlockedMask(m,center)==0,"相交地基新增、调序、拆除后，墙体掩码、碰撞和绕行与全量重建相同");

        // A walled neck separates a small pocket from a large walkable
        // island. The first pocket is larger than the old 48-cell probe.
        foreach(int heightInside in new[]{5,16}){
            int door=center-1,goal=center+4,start=center-40;
            for(int j=-1;j<=heightInside;j++)for(int i=-1;i<=10;i++){
                int cell=center+j*width+i;
                m.Cells[cell]=(byte)(cell!=door&&(j==-1||j==heightInside||i==-1||i==10)?0:1);
            }
            m.ResetLand();
            var at=m.Point(door);
            grid.Begin(trees);grid.Include(new(at.X,at.Y,15,15,0),door);grid.Finish();
            var search=new LandSearch();
            var ward=new LandWards(width,[new(1,1,1,false)]);
            check(m.Connected(start,goal)&&!grid.OreRoad(search,start,goal)&&
                search.Find(m,start,goal,17,int.MaxValue,grid,forbidden:ward)==null,
                $"地貌相连但门口封闭，{heightInside*10} 格范围无法通行");
            grid.Begin(trees);grid.Finish();
            check(grid.OreRoad(search,start,goal)&&
                search.Find(m,start,goal,17,int.MaxValue,grid,forbidden:ward) is {} via&&grid.OpenTrail(via)&&via.Contains(door),
                "撤墙后旧的禁行结果失效，矿工和普通步行都能通过");
            for(int j=-1;j<=heightInside;j++)for(int i=-1;i<=10;i++)m.Cells[center+j*width+i]=1;
            m.ResetLand();
        }

        // The non-square map also exercises the projection's origin offsets.
        var walker=w.SpawnAt(0,center-16);
        void Route(int[] cells,int air=-1){
            walker.Act=Work.Wander;walker.Target=w.Locate(0,cells[^1]);walker.AirStep=air;
            walker.Since=w.Tick;walker.Until=w.Tick+200;
            (walker.X,walker.Y)=m.Point(cells[0]);walker.FromX=walker.X;walker.FromY=walker.Y;
            (walker.ToX,walker.ToY)=m.Point(cells[^1]);
            walker.Route=new(walker.Site,walker.Target,Way.Field,cells,width,air,1);
        }
        var cave=new Cave{Site=w.Locate(0,center)};
        var plot=new HouseBase(x,y,24,18,25);
        Route([center-16,center+15]);
        check(!w.CheckPlot(0,plot,decaying:cave)&&cave.BlockingActor==walker.Id&&
            w.StillObstructed(0,plot,cave),"路段两端都在地基外，仍能找到中途穿越的路段");
        Route([center-16,center+15],0);
        check(w.CheckPlot(0,plot,decaying:cave),"改成飞越后上次命中的地面路段不再拦截");
        Route([center-16,center-12]);
        check(w.CheckPlot(0,plot,decaying:cave),"同一刻重新规划后立即使用新路段");
        walker.ToX=x;walker.ToY=y;
        check(!w.PlotFree(0,plot),"目标落脚点超出预制路线包围范围也不能盖房");
        walker.ToX=walker.FromX;walker.ToY=walker.FromY;
        w.surveyingPlots=true;
        try{
            check(w.PlotFree(0,plot),"宗门勘察先排除完全在外的路线");
            walker.ToX=x;walker.ToY=y;w.SyncActivity();
            check(!w.PlotFree(0,plot),"不换路线只挪落脚点，活动索引更新后仍须复查");
            Route([center-16,center+16]);w.SyncActivity();
            check(!w.PlotFree(0,plot),"同刻调往另一侧，检查新路线穿过的地基");
            Route([center-16,center+16],0);
            check(w.PlotFree(0,plot),"改为飞越地基后不再挡住地面施工");
            Route([center-16,center-12]);
        }finally{w.activity.PlotEdits=null;w.surveyingPlots=false;}
        var host=w.SpawnAt(0,center);host.X=x;host.Y=y;
        var visitor=w.SpawnAt(0,center);visitor.X=x+18;visitor.Y=y+10;
        new FootTraffic().CheckPreparedSweep(w,host,visitor,check);
        var tent=AssemblyBase(x,y);
        check(!w.CheckPlot(0,tent,host:host,x:x,y:y)&&w.PlotFree(0,tent),
            "棚前迎客区与棚墙分别检查，访客不能堵住迎客区");
        visitor.Y+=10;
        check(w.CheckPlot(0,tent,host:host,x:x,y:y),"访客离开迎客区即重新放行");
        var near=w.Passages(0);int home=host.Site;
        var local=new WalkingStep();var distant=new WalkingStep();
        var (fx,fy)=m.Point(10*width+15);
        near.Remember(local,x,y);near.Remember(distant,fx,fy);
        var beforeHome=w.TreeKey(0);
        var previousTrees=w.Trees(0);
        var originalTrees=new TreeLayout(w,0);
        w.Caves.Add(home,new(){Owner=host.Id,Site=home});w.CaveOpened(0,w.Caves[home],beforeHome);
        var built=w.Passages(0);var homeTrees=w.Trees(0);
        void SameTrees(TreeLayout a,TreeLayout b){
            for(int k=0;k<m.Cells.Length;k++)
                if(a.TryGet(k,out var left)!=b.TryGet(k,out var right)||left!=right)
                    throw new Exception($"局部更新树木位置不符 {k}");
        }
        SameTrees(previousTrees,originalTrees);
        SameTrees(homeTrees,new TreeLayout(w,0));
        check(homeTrees!=previousTrees,"新洞府的草木避让逐格符合重建结果，旧场景保持不变");
        check(!built.StillEmpty(local,x,y)&&built.Homes.Contains(home)&&built.SharedEntry(x,y),
            "新建洞府使旧禁停检查失效，入口进入避让索引");
        check(built.StillEmpty(distant,fx,fy),"同一地图远处空旷区域仍可复用，附近洞府不影响异地驻留");
        built.Remember(local,x,y);
        w.StructureChanged(0,through:LayoutLayer.Walls);
        var temporary=w.Passages(0);
        check(temporary!=built&&temporary.Doors==built.Doors&&w.Trees(0)==homeTrees&&temporary.SharedEntry(x,y),
            "临时大棚刷新通道判断，已建洞府的避让和树木索引保留");
        var entries=temporary.Doors.Version;
        w.Caves[home].Level++;
        w.CaveLevelChanged(0);
        var expanded=w.Passages(0);
        check(expanded!=temporary&&expanded.Doors.Version==entries&&w.Trees(0)!=homeTrees&&
            expanded.SharedEntry(x,y)&&expanded.Contains(x,y),
            "洞府扩建后刷新地形及驻留判断，原址入口继续避让");
        foreach(int level in new[]{2,3,4,1}){
            w.Caves[home].Level=level;
            w.CaveLevelChanged(0);
            SameTrees(w.Trees(0),new TreeLayout(w,0));
        }
        check(true,"只改洞府等级时，全部树木和全量重建一致");
        w.Caves.Remove(home);w.StructureChanged(0,addedHomes:-1);
        var removed=w.Passages(0);
        check(!removed.StillEmpty(local,x,y)&&!removed.Homes.Contains(home)&&!removed.SharedEntry(x,y),
            "拆除洞府后不能拿复用过的门口表冒充旧表");

        for(int i=w.People.Count;i<2107;i++){
            int map=i%7==0?1:0,cell=(3+i*13%120)*width+6+i*29%180;
            var p=w.SpawnAt(map,cell);
            p.Rank=i%4;p.Act=Work.Rest;
            if(i%61==0)p.InRealm=true;
            if(i%79==0)p.MatureAt=Year;
        }
        var child=w.People[314];child.Guardian=host.Id;child.MatureAt=Year;
        bool ready=false;
        for(int j=0;j<14;j++){
            int site=w.Locate(j%2,center+47-j*5);
            var a=new FoundingAssembly{Site=site,Heard=[host.Id]};
            var b=new FoundingAssembly{Site=site,Heard=[host.Id]};
            var expectedListeners=w.People.Where(p=>w.SenseAssembly(a,p)).Select(p=>p.Id).Append(host.Id).ToHashSet();
            w.ObserveAssembly(a);w.ReviewAudience(b,ref ready);
            if(!a.Heard.SetEquals(expectedListeners)||!b.Heard.SetEquals(expectedListeners))
                throw new Exception("月度大会知情范围不一致");
        }
        check(ready,"多地图并行大会感知与逐人检查一致，保留已知者并排除未成年和秘境人物");
        w.surveyingPlots=true;
        try{
            for(int j=0;j<68;j++){
                int map=j%2;
                var point=maps[map].Point(center-54+j*2);
                var area=new HouseBase(point.X,point.Y,37,27,17*j);
                var full=new PlotTraffic();
                full.Collect(w,map,new PlotRange(area),null);
                if(w.CheckPlot(map,area,full)!=w.PlotFree(map,area))
                    throw new Exception("宗门勘察与逐人路线检查不一致");
                var mover=w.People[10+j];
                mover.X=point.X;mover.Y=point.Y;
                w.SyncActivity();
            }
            check(true,"跨地图和网格边界的地基勘察保留同刻人物变化");
        }finally{w.activity.PlotEdits=null;w.surveyingPlots=false;}

        // Arrange an actual tree under a foot, then compare with an ordered
        // serial pass. Children still need the live protector's terrain.
        var forest=w.Trees(0);
        for(int i=0,placed=0;i<m.Cells.Length&&placed<30;i++)if(forest.TryGet(i,out var root)){
            var p=w.People[30+placed++];
            p.X=root.X;p.Y=root.Y;
        }
        var original=m.SuppressedTrees.ToArray();
        foreach(var p in w.People){
            if(w.OnMap(p)!=0||p.InRealm||p.InMine>=0||p.Water!=null)continue;
            var foot=w.MotionAt(p);
            if(!foot.Airborne)NaturalHit(m,forest,foot.X,foot.Y,foot.X,foot.Y,cut:true);
            if(!p.Moving||p.Route is not {} route)continue;
            var end=m.Point(route.Cells[^1]);
            NaturalHit(m,forest,end.X,end.Y,p.ToX,p.ToY,cut:true);
        }
        var expected=m.SuppressedTrees.ToArray();
        m.SuppressedTrees.Clear();m.SuppressedTrees.UnionWith(original);
        w.ProtectFeet(0);
        check(expected.Length>original.Length&&m.SuppressedTrees.SequenceEqual(expected),
            "并行地形检查与顺序检查保留相同的行人、路线、随行儿童和树木处理顺序");

        host.BuildingUntil=w.Tick+Month;
        check(w.HasBuilder(home)&&!w.HasBuilder(home,host),"首次建索引前，工地排除本人");
        w.SyncActivity();
        visitor.BuildingUntil=w.Tick+1;
        check(w.HasBuilder(home,host)&&w.HasBuilder(home,visitor),"同刻新增施工者立即可见");
        visitor.Site=w.Locate(1,center);
        check(!w.HasBuilder(home,host)&&w.HasBuilder(visitor.Site),"施工者移到另一界后使用新地址");
        visitor.BuildingUntil=host.BuildingUntil=0;
        check(!w.HasBuilder(home)&&!w.HasBuilder(visitor.Site),"同刻取消施工后释放工地");

        for(int i=0;i<9;i++){
            int site=w.Locate(i%2,center+10+i);
            w.Sects.Add(site,new(){Site=site});
        }
        var a0=w.Sects.GetAt(0).Value;var a2=w.Sects.GetAt(2).Value;
        a0.Land.Add(center);a2.Land.Add(center);
        var oldTrail=a0.Trail;
        a0.Trail=[center-2];
        var streetTrees=new TreeLayout(w,0);
        a0.Trail=[center-3];
        check(!streetTrees.CanAddHome(center),"同样长度的宗门干道改线后不可沿用旧林地预留区");
        a0.Trail=oldTrail;
        var titleTrees=new TreeLayout(w,0);
        check(!w.AllowsPrivateGround(host,0,x,y)&&w.AllowsPrivateGround(host,1,x,y),
            "不同界域的同编号地块分开判断，外人不得在宗地驻留");
        w.members[host.Id]=(a0,null);
        check(w.AllowsPrivateGround(host,0,x,y)&&!w.CanBuild(host,home),
            "共有人可以驻留，施工仍需另一方许可");
        a2.Permits.Add(host.Id);
        check(w.CanBuild(host,home),"取得所有共有人许可才可以施工");
        a0.Land.Remove(center);a0.Land.Add(center+1);
        check(!titleTrees.CourtsUnchanged(),"宗地等量置换后重算庭院植树范围");
        check(!w.AllowsPrivateGround(host,0,x,y)&&w.HasCourtLand(0,center+1),
            "同刻宗地总数未变也要更新地块权限");
        a2.Land.Clear();
        check(w.AllowsPrivateGround(host,0,x,y)&&!w.HasCourtLand(0,center),"最后一个业主退出后恢复公共地面");

        for(int i=0;i<20;i++)w.Funds.Add(new(){Site=w.Locate(i%5==0?1:0,center+30+i)});
        var own=w.Funds[1];
        for(int i=0;i<2048;i++)w.courtChoices.Add((i*11,0,0));
        bool SameRanking(Fund? exclude){
            w.RankCourtSites(0,center,exclude);
            return w.courtChoices.All(c=>c.nearest==w.NearestCourtSquared(0,c.cell,exclude)&&
                c.distance==m.DistanceSquared(center,c.cell));
        }
        check(SameRanking(own),"开宗候选距离与逐项检查一致，排除本筹建组及其他界域");
        own.Site=w.Locate(0,11);
        check(SameRanking(null)&&w.courtChoices[1].nearest==0,"同刻更换筹建地址后下次选址立即看到新位置");
        int close=w.Locate(0,center+2),border=w.Locate(0,center+6*width+8),outside=w.Locate(0,center+6*width+9);
        w.Caves.Clear();
        w.Caves.Add(border,new(){Site=border,Owner=visitor.Id});
        w.Caves.Add(close,new(){Site=close,Owner=walker.Id});
        w.Caves.Add(outside,new(){Site=outside,Owner=child.Id});
        check(w.NeighboringOwner(m,center,own)?.Site==Math.Min(close,border),"十格边界包含在开宗议事范围内，同范围按地址顺序择主");
        own.Founders.Add(walker.Id);
        {
            var second=w.Funds[6];
            var firstTent=own.Assembly=new(){Site=home,Open=true,Host=walker.Id,Id=1};
            var secondTent=second.Assembly=new(){Site=second.Site,Open=true,Host=host.Id,Id=2};
            w.AssemblyChanged(firstTent);w.AssemblyChanged(secondTent);
            check(w.HasFoundingCommitment(walker,true)&&!w.HasFoundingCommitment(visitor,true)&&
                w.openCalls.SequenceEqual(new[]{own,second}),"非发起人按筹建顺序查看开放募捐大会");
            firstTent.Open=false;w.AssemblyChanged(firstTent);
            check(!w.HasFoundingCommitment(visitor,true)&&w.openCalls.SequenceEqual(new[]{second}),
                "同刻收棚后不再列入下一人的参会选择");
            own.Assembly=second.Assembly=null;w.AssemblyChanged(secondTent);
            int before=visitor.Site,spot=w.Locate(1,width*height-1);
            var prior=visitor.Act;
            visitor.Site=spot;visitor.Act=Work.Rest;
            check(w.VisitorSpotTaken(spot),"到达当刻立即占用大会访客位置");
            visitor.HostingAssembly=1;
            check(!w.VisitorSpotTaken(spot),"主持人不占访客位置");
            visitor.HostingAssembly=0;visitor.Act=Work.Wander;
            check(!w.VisitorSpotTaken(spot),"同刻离开即释放访客位置");
            visitor.Site=before;visitor.Act=prior;
        }
        check(w.NeighboringOwner(m,center,own)?.Site==border,"同刻排除新加入的发起人，保留圆形边界洞主");
        w.Caves[border].Owner=0;
        check(w.NeighboringOwner(m,center,own)==null,"腾空的洞府和圆外相邻地块均不再影响议事");
        var nearby=w.Passages(0);
        int relocated=w.Locate(0,center-30);
        w.Caves.Remove(close);w.Caves.Add(relocated,new(){Site=relocated,Owner=walker.Id});
        w.StructureChanged(0);
        var changed=w.Passages(0);
        check(changed.Doors==nearby.Doors&&!changed.NearHomes.Contains(center+2)&&
            changed.NearHomes.Contains(center-30)&&changed.Homes.Contains(relocated),
            "同刻拆旧建新时，门口与私人驻留范围同时更新");
        w.SyncActivity();
        foreach(int removedSlot in new[]{0,63,64,127,2048}){
            var departing=w.People[removedSlot];
            var next=w.People[removedSlot+1];
            next.Rank=0;next.MatureAt=Year;next.Site=relocated;
            next.BuildingUntil=Month;next.TaskMine=3;
            w.RemovePerson(departing);w.Index.Remove(departing.Id);w.SyncActivity();
            if(next.ActivitySlot!=removedSlot||next.PeerSlot!=removedSlot||
                (w.activity.MineTrips[removedSlot>>6]&(1UL<<removedSlot))==0||
                w.rows[removedSlot].Person!=next||!w.activity.Builders.Contains(next))
                throw new Exception($"移除修士后错位 {removedSlot}");
            int guests=w.People.Count(p=>p.Site==relocated&&p.Rank==0&&!p.Moving&&!p.BusyField);
            if(w.guestCounts.GetValueOrDefault(relocated)!=guests)throw new Exception("洞府客人数不符");
        }
        check(w.People.Select((p,i)=>p.ActivitySlot==i&&p.PeerSlot==i).All(equal=>equal),
            "人员减少时保留跨字边界的任务、访客及施工顺序");
        CheckWalkingOrder(check);
        new FootTraffic().CheckForecast(rules,check);
        // Discover hundreds of small islands first, then a single run
        // spanning multiple pages. Never alias two full component IDs.
        var pixels=new byte[768*64];
        for(int i=0;i<640;i+=2)pixels[i]=1;
        Array.Fill(pixels,(byte)1,1536,768);
        var islands=Region.Generate(181,0,768,64,pixels:pixels);
        for(int i=0;i<640;i+=2)if(islands.LandSize(i)!=1)
            throw new Exception("孤岛面积不符");
        check(!islands.Connected(508,510)&&!islands.Connected(0,512)&&
            islands.Connected(1536,2303)&&islands.LandSize(1700)==768,
            "连通区编号超过单字节后，分段索引仍区分孤岛和跨页长岸");
        islands.Cells[509]=1;islands.ResetLand();
        check(islands.Connected(508,510)&&islands.LandSize(509)==3&&!islands.Connected(508,512),
            "改变地形后同步失效高编号和普通岛屿索引");
    }

    sealed partial class FootTraffic {
        internal void CheckForecast(Rules rules,Action<bool,string> check){
            const int side=128;
            var map=Region.Generate(179,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
            var w=new World(179,0,rules,maps:[map]);
            int start=side*43+15;
            int[] path=Enumerable.Range(start,40).Concat(Enumerable.Range(1,40).Select(i=>start+39+i*side)).ToArray();
            var p=w.SpawnAt(0,start);var end=map.Point(path[^1]);
            w.FollowField(p,w.Locate(0,path[^1]),end.X,end.Y,path,Work.Wander,"远行");
            p.Since=0;p.Until=180;p.Step=new(){Site=p.Site,Target=p.Target,AnchorX=p.X,AnchorY=p.Y};
            w.SyncActivity();Reserve(1);
            bool consumed=false;
            for(w.Tick=7;w.Tick<152;w.Tick++){
                if(w.Tick==41)p.Until+=5;
                if(w.Tick==72)map.ResetLand();
                if(w.Tick==90)p.Leg=p.Leg! with{FatigueOffset=.12};
                if(w.Tick==102)p.Exit+=.1;
                if(w.Tick==114)p.Entry+=.1;
                w.SyncActivity();
                FindLane(p.Route!,map);
                SampleRoute(w,in w.rows[0],0,out var at,out var next,out _);
                int hint=-1;
                var a=w.TrailMotion(p,0,ref hint,out _);
                var b=w.TrailMotion(p,1,ref hint,out double distance);
                if(at.X!=a.X||at.Y!=a.Y||at.NextCell!=a.NextCell||next!=b)
                    throw new Exception($"路线更新后预采样与即时坐标不一致，刻 {w.Tick}");
                if(p.Leg is {Style:not Gait.Stroll} leg&&w.activity.Stamina[0]!=(w.Tick+1,leg.Spent(distance)))
                    throw new Exception($"路线更新后预采样体力不一致，刻 {w.Tick}");
                consumed|=w.activity.Trail[0].Cursor>0;
                p.Step!.NextCell=next.NextCell;
            }
            check(consumed,"连续路段预采样在等待、地形更新、体力调整、转弯和进出点变化后仍与即时计算一致");
        }
        internal void CheckPreparedSweep(World w,Actor first,Actor second,Action<bool,string> check){
            Reserve(2);count=2;intents=new Intent[2];sweep=new SweepBounds[2];
            var step=new WalkingStep();
            people[0]=new(){Map=0,Person=first,X=-20};
            people[1]=new(){Map=0,Person=second,X=-64,AX=-64,VX=6,Speed=6,WalkStep=step};
            Insert(0);Insert(1);
            var alone=IsolatedStride(1,6,0);
            check(alone&&Clear(1,6,0),"远方的人尚未移动，当前步的扫掠范围为空");
            intents[1]=new(){Prepared=true,Allowed=true,Isolated=alone,DX=6};
            Accept(ref people[0],-90,0);
            check(!Clear(1,6,0),"先走者高速横穿原本空旷的路段，两个终点都在碰撞范围外");
            Steer(w,1,true);
            check(step.NextX==-64&&step.NextY==0,"同刻已有大步移动，后走者必须撤销预判并重新避让");

            var dice=new Random(405);
            for(int i=0;i<4096;i++){
                Array.Clear(heads);Array.Clear(sweep);
                ref var a=ref people[0];ref var b=ref people[1];
                a.Map=i%7==0?1:0;
                b.X=dice.Next(-64,64);b.Y=dice.Next(-64,64);
                a.X=b.X+dice.Next(-80,81);a.Y=b.Y+dice.Next(-80,81);
                Insert(0);Insert(1);
                double dx=dice.Next(-92,93),dy=dice.Next(-92,93);
                bool isolated=IsolatedStride(1,dx,dy);
                Accept(ref a,dice.Next(-12,13),dice.Next(-12,13));
                if(isolated&&!Clear(1,dx,dy))throw new Exception($"预判漏掉扫掠碰撞，样本 {i}");
            }
            check(true,"跨地图、负坐标、不同方向和网格边界的空路段预判均通过完整扫掠检查");
        }
    }

    // An independent queue with a total (score, insertion) order. Visit all
    // eight directions with Region.Step, including those the fast path skips.
    static void CheckWalkingOrder(Action<bool,string> check){
        const int width=192,height=224;
        var random=new Random(9711);
        var pixels=Enumerable.Range(0,width*height).Select(i=>(byte)(i%width==96&&i/width<height-2?
            Ground.Peak:i%5==0?Ground.Valley:i%3==0?Ground.Wood:Ground.Grass)).ToArray();
        var m=Region.Generate(322,0,width,height,pixels:pixels);
        var costs=new FootCosts();costs.Reset(2200,pixels.Length);
        var expectedCosts=new int[pixels.Length];
        for(int i=0;i<2000;i++){
            int k=random.Next(pixels.Length),cost=i%3==0?32:8;
            expectedCosts[k]+=cost;costs.Add(k,cost);
        }
        check(Enumerable.Range(0,pixels.Length).All(k=>expectedCosts[k]==costs.GetValueOrDefault(k)),
            "稀疏脚步索引与逐格相加的拥挤代价一致");
        var search=new LandSearch();
        int largest=0;
        void Compare(int start,int goal,uint salt,int budget,bool reach=false,LandWards? wards=null){
            var actual=search.Find(m,start,goal,salt,budget,occupied:costs,forbidden:wards,reachOnly:reach);
            var queue=new PriorityQueue<(int cell,int cost),(int score,int order)>();
            var known=new Dictionary<int,(int cost,int parent)>{{start,(1,-1)}};
            queue.Enqueue((start,1),(0,0));
            int order=0,pops=0;
            while(pops<budget&&queue.TryDequeue(out var item,out _)){
                pops++;
                int c=item.cell;
                if(item.cost!=known[c].cost)continue;
                if(c==goal){
                    var expected=new List<int>();
                    for(int k=c;k!=-1;k=known[k].parent)expected.Add(k);
                    expected.Reverse();
                    if(actual==null||!actual.SequenceEqual(expected))throw new Exception($"路线逐格不一致 {start} → {goal}，盐值 {salt}");
                    largest=Math.Max(largest,pops);return;
                }
                if(pops>16384&&budget==int.MaxValue)known[c]=(-item.cost,known[c].parent);
                for(int side=0;side<8;side++){
                    int d=(side+(int)(salt&7))%8,n=m.Step(c,d);
                    if(!m.Land(n))continue;
                    if(wards!=null&&(wards.Blocks(n)||d>=4&&
                       (wards.Blocks(c/width*width+n%width)||wards.Blocks(n/width*width+c%width))))continue;
                    int x=n%width,y=n/width;
                    uint patch=unchecked((uint)(x/4+y/4*1024)*2654435761u+salt);
                    int fee=costs.GetValueOrDefault(n)+(salt==0?0:(int)((patch^(patch>>13))%5));
                    int next=item.cost+(d<4?10:14)+fee;
                    if((m.Cells[c]==0)!=(m.Cells[n]==0)){
                        int ramp=m.BridgeLanding(m.Cells[c]==0?c:n);
                        if(ramp>=0&&ramp!=c&&ramp!=n)next+=36;
                    }
                    if(reach)next=1;
                    if(known.TryGetValue(n,out var before)&&next>=before.cost)continue;
                    known[n]=(next,c);
                    int dx=Math.Abs(x-goal%width),dy=Math.Abs(y-goal/width);
                    int h=Math.Max(dx,dy)*10+Math.Min(dx,dy)*4;
                    queue.Enqueue((n,next),(reach?h:next+h*13/10,++order));
                }
            }
            if(actual!=null)throw new Exception($"搜索预算或可达性不一致 {start} → {goal}");
        }
        Compare(8*width+12,8*width+172,28318491,int.MaxValue);
        check(largest>16384,"大范围绕行跨越搜索关闭阈值，逐格路线和优先级与完整八向搜索一致");
        int deck=34*width+35;
        for(int i=0;i<4;i++){m.Cells[deck+i]=0;m.Bridges.Add(deck+i);m.Steps.Add(deck+i);}
        m.Cells[deck+width+1]=(byte)Ground.Peak;m.ResetLand();
        var ward=new LandWards(width,[new LandWard(18,18,3,false)]);
        for(uint i=0;i<8;i++){
            Compare(deck-3,deck+7,i,512);
            Compare(0,36*width+36,i,4096,wards:ward);
            Compare(4*width+2,48*width+43,i,10);
            Compare(width*height-1,width*height-50,i,4096,true);
        }
        check(true,"八种寻路方向、桥头、阵法、地图边界、短预算和返程检查逐格一致");
        // All initial scores overflow the bucket table. Interrupt one
        // search with queued ties, then reuse the frontier in both modes.
        int origin=110*width+40;
        costs.Reset(2200,pixels.Length);
        check(Enumerable.Range(0,pixels.Length).All(k=>costs.GetValueOrDefault(k)==0),
            "改换地图或游戏刻后不沿用先前的拥堵信息");
        costs.Reset(8);
        for(int d=0;d<8;d++)costs.Add(m.Step(origin,d),140000);
        Compare(origin,origin+16,0,4);
        Compare(origin,origin+16,0,int.MaxValue);
        costs.Reset(8);
        Compare(origin,origin+16,0,int.MaxValue);
        check(true,"拥堵代价超出常规队列后，同分顺序及下一次寻路与参考队列一致");
    }
}
