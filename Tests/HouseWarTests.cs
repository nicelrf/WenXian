using WenXian.Sim;
using static WenXian.Sim.World;
internal static class HouseWarTests {
    const int Width=96,Mid=Width*48+48;
    static World Yard(Rules rules,int growth=120,int seed=761,bool narrow=false){
        var land=Enumerable.Repeat((byte)1,Width*Width).ToArray();
        // Two strips of water leave just one tile between the banks.
        if(narrow)for(int i=-18;i<=18;i++)if(i!=0)land[Mid+i*Width]=0;
        var map=Region.Generate(315,0,Width,Width,pixels:land);
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["insight"]=0,["buildMonths"]=growth,["warKill"]=0
        };
        var w=new World(seed,0,rules,config,[map]);
        var founder=w.SpawnAt(0,Mid,new BirthPlan{Roots=1});
        w.PlanPath(founder,Discipline.Body);w.Promote(founder,true);
        founder.Stones=5000;founder.Until=Year*3;
        if(!w.FoundSect(founder)||!w.MoveMaterial(w.Leads(founder)!,founder,5,true,w.I("courtFloor")+w.I("expandCost")))
            throw new Exception("founding a test court failed");
        return w;
    }
    static Actor Walker(World w,int cell){
        var p=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
        p.Until=Year*2;w.SetConsignment(p,false);
        return p;
    }
    // Independent wall geometry from the baked atlas. The painter projects depth
    // at 1/2 before placement. Walking distances use another ratio, so do not use
    // combat distance here. The mirrored wings reverse X around each hall anchor.
    readonly record struct Wall(double X,double Y,double Scale,int Mirror,double C,double S,double Width,double Depth){
        public static Wall Of(World w,Sect s,Building b){
            int row=Math.Max(0,b.Number-1)/2;
            (int width,int depth,int angle,int dx,int dy,double scale)=b.Kind switch{
                Hall.Main when s.Appearance/Sect.Tones==0=>(115,56,-11,0,-22,1.18),
                Hall.Main when s.Appearance/Sect.Tones==1=>(108,54,-15,0,-23,1.18),
                Hall.Main=>(116,54,-12,0,-22,1.18),
                Hall.Store=>(57,33,24,-7,-10,1),
                Hall.Forge=>(49,32,24,-7,-9,.94),
                Hall.Alchemy=>(43,36,24,-7,-10,.94),
                Hall.Library=>(49,34,24,-7,-10,1.01),
                Hall.Elder when row%2==1=>(53,32,25,-7,-9,.92),
                Hall.Elder=>(52,35,24,-7,-10,.92),
                Hall.Dorm when row%3==1=>(57,28,32,-7,-10,.96),
                Hall.Dorm when row%3==2=>(63,32,12,-7,-9,.96),
                Hall.Dorm=>(68,29,18,-7,-9,.96),
                _=>throw new ArgumentOutOfRangeException()
            };
            int mirror=b.Kind!=Hall.Main&&b.Anchor.x>0?-1:1;
            double a=angle*Math.PI/180;
            var t=w.Sites[s.Site];
            return new(t.X+b.Anchor.x+mirror*scale*dx,t.Y+b.Anchor.y+scale*dy,scale,mirror,
                Math.Cos(a),Math.Sin(a),width,depth);
        }
        public (double X,double Y) Point(double u,double v)=>(X+Scale*Mirror*(u*C-v*S),Y-.5*Scale*(u*S+v*C));
        public (double U,double V) Local(double x,double y){
            double a=(x-X)*Mirror/Scale,b=-2*(y-Y)/Scale;
            return (a*C+b*S,b*C-a*S);
        }
        public bool Inside(double x,double y){
            var (u,v)=Local(x,y);
            return Math.Abs(u)<Width/2-1e-5&&Math.Abs(v)<Depth/2-1e-5;
        }
        public bool Cuts(double ax,double ay,double bx,double by){
            var a=Local(ax,ay);var b=Local(bx,by);
            double enter=0,exit=1;
            bool Cross(double from,double to,double radius){
                radius-=1e-5;
                double d=to-from;
                if(Math.Abs(d)<1e-10)return Math.Abs(from)<radius;
                double t0=(-radius-from)/d,t1=(radius-from)/d;
                enter=Math.Max(enter,Math.Min(t0,t1));
                exit=Math.Min(exit,Math.Max(t0,t1));
                return enter<exit;
            }
            return Cross(a.U,b.U,Width/2)&&Cross(a.V,b.V,Depth/2);
        }
    }
    static void Geometry(World w,Action<bool,string> check){
        // Compare independent projections against each colour, mirror and row
        // without changing actual court ownership or moving any inhabitants.
        int shapes=0,samples=0;
        foreach(int look in Enumerable.Range(0,Sect.Looks)){
            var s=new Sect{Appearance=look,Site=w.Sects.Values.Single().Site};
            var t=w.Sites[s.Site];
            foreach(Hall kind in Enum.GetValues<Hall>()){
                int count=kind switch{Hall.Elder=>4,Hall.Dorm=>6,_=>1};
                for(int index=1;index<=count;index++){
                    var (x,y)=Sect.Plot(kind,index);
                    var b=new Building(kind,index,x,y);
                    Wall reference=Wall.Of(w,s,b);
                    var model=new HouseBase(look,b,t.X,t.Y);
                    shapes++;
                    foreach(double u in new[]{-.55,-.49,0,.49,.55})
                        foreach(double v in new[]{-.55,-.49,0,.49,.55}){
                            var a=reference.Point(u*reference.Width,v*reference.Depth);
                            if(model.Contains(a.X,a.Y)!=reference.Inside(a.X,a.Y))
                                throw new Exception($"projected wall mismatch {look}/{kind}/{index} at {a}");
                            samples++;
                        }
                }
            }
        }
        check(shapes==450&&samples==11250,"independent wall projections agree on all court styles, wings, mirrors and rows");
        var actual=w.Sects.Values.Single();
        var main=Wall.Of(w,actual,actual.Buildings.Single(b=>b.Kind==Hall.Main));
        var left=main.Point(-main.Width,0);var right=main.Point(main.Width,0);
        check(!main.Inside(left.X,left.Y)&&!main.Inside(right.X,right.Y)&&!w.HouseClear(0,left.X,left.Y,right.X,right.Y)&&
            !w.HouseClear(0,right.X,right.Y,left.X,left.Y),"the segment between two clear feet cannot cut through a hall");
        var step=w.Sites[actual.Site];
        check(w.HouseClear(0,step.X,step.Y+14,step.X,step.Y+37),
            "the front steps remain accessible below the wall");
        // V32, the Lu courtyard. Compressed sprites include roof and paving,
        // so an apparent overlap in the old recording is not always a hit.
        HouseBase Legacy(Hall kind){
            var (u,v)=Sect.Plot(kind,1);
            return new HouseBase(6,new Building(kind,1,u,v),352,224);
        }
        var forge=Legacy(Hall.Forge);var library=Legacy(Hall.Library);
        check(forge.Contains(216.20704,267.21117)&&forge.Contains(225.71,270.02)&&
            Legacy(Hall.Main).Contains(323.23213,192.17972)&&library.Contains(194.71420,189.58101),
            "the old chase, dodge and library impacts lie inside the corresponding walls");
        check(!library.Contains(221.44120,194.10469)&&!forge.Contains(223.03,255.51)&&
            !Legacy(Hall.Main).Contains(352,320),"nearby actors and the old objective stay outside the walls");
    }
    static List<(Building building,Wall wall)> Survey(World w)=>
        w.Sects.Values.SelectMany(s=>s.Buildings.Select(b=>(b,Wall.Of(w,s,b)))).ToList();
    sealed class Watch {
        readonly Dictionary<int,(double X,double Y)> prior=[];
        readonly HashSet<Building> standing=new(ReferenceEqualityComparer.Instance);
        public int Samples,Segments,Hits,Obstructions,Motion,Crowd,InChase,Retreat;
        public string Error="";
        public void Scan(World w,double portion,Actor? one=null){
            var walls=Survey(w);
            foreach(var p in w.People){
                if(one!=null&&p!=one)continue;
                var now=w.MotionAt(p,portion);
                if(now.Airborne){prior.Remove(p.Id);continue;}
                bool seen=prior.TryGetValue(p.Id,out var last);
                if(seen&&(now.X!=last.X||now.Y!=last.Y))Motion++;
                if(p.Encounter?.Chase!=null)InChase++;
                if(p.Encounter?.Live!=null)Crowd++;
                if(p.RestAfterEscape>0)Retreat++;
                Samples++;
                foreach(var (b,wall) in walls){
                    bool inside=wall.Inside(now.X,now.Y);
                    bool crossed=seen&&standing.Contains(b)&&wall.Cuts(last.X,last.Y,now.X,now.Y);
                    if(!inside&&!crossed)continue;
                    Hits++;
                    if(Error=="")Error=$"tick {w.Tick}+{portion:F3} actor {p.Id} {p.Name} {p.Why} vs {b.Title} at ({now.X:F3},{now.Y:F3})";
                }
                if(!w.GroundClear(0,seen?last.X:now.X,seen?last.Y:now.Y,now.X,now.Y)){
                    Obstructions++;
                    if(Error=="")Error=$"tick {w.Tick}+{portion:F3} actor {p.Id} {p.Name} at ({now.X:F3},{now.Y:F3})";
                }
                if(seen)Segments++;
                prior[p.Id]=(now.X,now.Y);
            }
            foreach(var (b,_) in walls)standing.Add(b);
        }
        public void Tick(World w,Actor? one=null){
            for(int sub=0;sub<3;sub++)Scan(w,sub/3d,one);
            w.Advance(1);
        }
    }
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,int steps,string note){
            var fresh=Copy(w);
            check(Storage.Hash(w)==Storage.Hash(fresh),note+" restores the current state");
            w.Advance(steps);for(int i=0;i<steps;i++)fresh.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(fresh)&&Storage.Hash(w)==Storage.Hash(Copy(w)),note+" resumes identically");
        }
        var yard=Yard(rules);
        Geometry(yard,check);
        var walker=Walker(yard,Mid-6*(Width+1));
        var dest=yard.Locate(0,Mid+6*(Width+1));
        check(yard.Send(walker,dest,true)&&walker.Moving,"a walker can reach the far side of the courtyard");
        var watch=new Watch();
        long arrival=walker.Until;
        for(int i=0;yard.Tick<arrival&&walker.Moving;i++){
            if(i==12)Replay(Copy(yard),80,"a walk around the main hall");
            watch.Tick(yard,walker);
        }
        watch.Scan(yard,0,walker);
        check(walker.Site==dest&&watch.Motion>50&&watch.Hits==0,"crossing the yard avoids the main hall "+watch.Error);
        var slim=Yard(rules,narrow:true);
        var traveller=Walker(slim,Mid-8);
        int bank=slim.Locate(0,Mid+8);
        bool crossed=slim.Send(traveller,bank,true)&&traveller.Moving;
        var obstacle=new Watch();
        long passage=traveller.Until;
        while(slim.Tick<passage&&traveller.Moving)obstacle.Tick(slim,traveller);
        obstacle.Scan(slim,0,traveller);
        check(obstacle.Hits==0&&!traveller.Moving&&(!crossed||traveller.Site==bank),"a narrow passage never forces a walk through a wall "+obstacle.Error);
        Replay(slim,Month,"narrow passage");

        var cut=Enumerable.Repeat((byte)1,Width*Width).ToArray();
        for(int y=0;y<Width;y++)if(y!=48)cut[y*Width+48]=0;
        var divided=new World(761,0,rules,maps:[Region.Generate(315,0,Width,Width,pixels:cut)]);
        var builder=divided.SpawnAt(0,Mid);
        divided.PlanPath(builder,Discipline.Body);divided.Promote(builder,true);builder.Stones=5000;
        check(divided.FoundSect(builder),"hall built over the only land crossing");
        var stranded=divided.SpawnAt(0,Mid-10);var target=divided.SpawnAt(0,Mid+10);
        check(divided.Next(stranded,target.Site)>=0&&!divided.Send(stranded,target.Site,false,out var reason)&&
              reason.Contains("受阻")&&!stranded.Moving&&divided.Local[stranded.Site].Contains(stranded)&&
              !stranded.History.Any(h=>h.Type==Deed.Leave),"blocked guidance records no departure and keeps the local actor");

        // Two adjacent cave fronts can leave the gap open at an angle that
        // none of the eight grid edges follows. Walk every bit of that gap.
        var plain=Enumerable.Repeat((byte)1,Width*Width).ToArray();
        var gap=new World(418,0,rules,maps:[Region.Generate(315,0,Width,Width,pixels:plain)]);
        var ground=gap.Maps[0];
        foreach(int k in new[]{Mid,Mid+Width+1}){
            int address=gap.Locate(0,k);
            gap.Caves[address]=new Cave{Site=address};
            ground.OccupiedPlots.Add(k);
        }
        var trapped=Walker(gap,Mid);
        var origin=ground.Point(Mid);int link=Mid+2-Width;
        bool Cuts(int cell){
            var q=ground.Point(cell);
            return !gap.GroundClear(0,origin.X,origin.Y,q.X,q.Y);
        }
        check(Enumerable.Range(0,8).All(i=>Cuts(ground.Adjacent(Mid,i)))&&!Cuts(link),
            "eight obstructed edges leave a clear diagonal exit between cave fronts");
        var one=Copy(gap);var oneWalker=one.Get(trapped.Id)!;
        check(one.GuideWalk(oneWalker,0,link)==""&&oneWalker.Footpath?.Length==1,
            "the visible exit can itself be a guided destination");
        Replay(one,3,"one-segment guidance");
        var corner=gap.Locate(0,Mid+10-Width);
        check(gap.Send(trapped,corner,true)&&trapped.Footpath![0]==link&&trapped.Entry>2&&
            gap.MotionAt(trapped).X==origin.X&&gap.MotionAt(trapped).Y==origin.Y,
            "a trapped pedestrian starts at the actual feet and budgets the exit");
        var last=gap.MotionAt(trapped);
        for(int n=0;n<500&&trapped.Moving;n++){
            gap.Advance(1);
            var now=gap.MotionAt(trapped);
            if(!ground.Land(ground.CellAt(now.X,now.Y))||!gap.GroundClear(0,last.X,last.Y,now.X,now.Y)||
               Math.Abs(now.X-last.X)+2*Math.Abs(now.Y-last.Y)>18)
                throw new Exception("discontinuous passage through cave fronts");
            last=now;
            if(n==2)Replay(Copy(gap),30,"mid-passage between cave fronts");
        }
        check(trapped.Site==corner&&!trapped.Moving,"the pedestrian reaches the far side of the gap");
        check(gap.Send(trapped,gap.Locate(0,Mid),false)&&trapped.Footpath![^1]==link&&
            trapped.ToX==origin.X&&trapped.ToY==origin.Y,"the reverse trip keeps the original doorway");
        gap.Advance(trapped.Until-gap.Tick);
        check(!trapped.Moving&&trapped.Site==gap.Locate(0,Mid),"the reverse trip arrives at the actual address");

        var byAir=Copy(divided);var flyer=byAir.Get(stranded.Id)!;
        check(byAir.GiveSword(flyer)&&byAir.Send(flyer,target.Site,false)&&flyer.Mode==Way.Sword,
            "a legal flight can clear a building that blocks the sole land crossing");
        Replay(byAir,5,"flight over a blocked land crossing");
        var returnAir=Copy(divided);var guidedFlyer=returnAir.Get(stranded.Id)!;
        check(returnAir.GiveBoat(guidedFlyer)&&returnAir.GuideWalk(guidedFlyer,0,Mid+10)==""&&guidedFlyer.Mode==Way.Boat,
            "a guided crossing can use a returnable boat route over the obstruction");
        returnAir.Advance(guidedFlyer.Until-returnAir.Tick);
        var restored=Copy(returnAir);var inbound=restored.Get(stranded.Id)!;
        restored.Advance(inbound.Until-restored.Tick);
        check(!inbound.Moving&&inbound.Site==stranded.Site&&restored.ActualCell(inbound)==Mid-10,
            "guidance returns to the original bank after reloading");
        var standOff=Copy(divided);
        Sect Camp(int cell){
            var p=Walker(standOff,cell);
            standOff.PlanPath(p,Discipline.Body);standOff.Promote(p,true);p.Stones=5000;
            if(!standOff.FoundSect(p))throw new Exception("building a camp on a separated bank");
            return standOff.Leads(p)!;
        }
        var left=Camp(Mid-26);var right=Camp(Mid+26);
        check(standOff.DeclareWar(left,right,"隔岸",target.Site),"a campaign orders a march over the blocked crossing");
        standOff.Advance(Month-1);
        var soldier=standOff.Get(left.Leader)!;
        check(!soldier.Moving&&soldier.History.Count(f=>f.Type==Deed.Blocked)==1,
            "a genuinely sealed crossing does not issue another failed order every tick");
        Replay(standOff,Month,"waiting for a new march route");

        var dry=Yard(rules);var home=dry.Sects.Values.Single();
        var store=home.Buildings.Single(b=>b.Kind==Hall.Store);
        var house=Wall.Of(dry,home,store);
        bool Blocked(World w)=>!w.HouseClear(0,house.X,house.Y,house.X,house.Y);
        check(Blocked(dry)&&Blocked(Copy(dry)),"both fresh and loaded worlds block a built store");
        var shifted=Copy(dry);
        var guest=Walker(shifted,Mid+10);
        double realX=guest.X,realY=guest.Y;
        guest.X=guest.FromX=guest.ToX=house.X;guest.Y=guest.FromY=guest.ToY=house.Y;
        guest.Step=new WalkingStep{Start=shifted.Tick,Site=guest.Site,Target=guest.Target,
            AnchorX=guest.X,AnchorY=guest.Y,X=realX,Y=realY,NextX=realX,NextY=realY};
        check(!shifted.PlotFree(0,new HouseBase(house.X,house.Y,15,15,0)),
            "a foundation cannot cover a stationary anchor after a sidestep");
        check(shifted.GuideWalk(guest,0,Mid+13)==""&&guest.FromX==realX&&guest.FromY==realY,
            "guidance leaves a covered anchor from the committed exterior foot");
        Replay(Copy(shifted),20,"departure from a covered anchor");
        var land=(byte[])dry.Maps[0].Cells.Clone();
        land[store.Cell(dry.Maps[0],home.Site)]=0;dry.Reshape(0,land);
        check(!home.Has(Hall.Store)&&!Blocked(dry)&&!Blocked(Copy(dry)),
            "a destroyed house no longer blocks the courtyard, including on reload");
        Replay(dry,10,"washed-out store");

        var grow=Yard(rules,1);
        var court=grow.Sects.Values.Single();
        var plan=court.Survey(grow.Maps[0],Hall.Alchemy)!;
        var spot=Wall.Of(grow,court,plan);
        var visitor=Walker(grow,grow.Maps[0].CellAt(spot.X,spot.Y));
        visitor.X=visitor.FromX=visitor.ToX=spot.X;
        visitor.Y=visitor.FromY=visitor.ToY=spot.Y;
        grow.Reindex();
        check(grow.HouseClear(0,spot.X,spot.Y,spot.X,spot.Y),"a planned house does not reserve empty ground");
        grow.Advance(Month-1);Replay(grow,1,"building on an occupied site");
        var at=grow.Where(visitor);
        check(Survey(grow).All(b=>!b.wall.Inside(at.X,at.Y)),"an expansion cannot leave anyone embedded in a wall");
        if(!court.Has(Hall.Alchemy)){
            grow.Send(visitor,grow.Locate(0,Mid+13),true);
            for(int i=0;i<Year&&!court.Has(Hall.Alchemy);i++)grow.Advance(1);
        }
        check(court.Has(Hall.Alchemy),"the planned expansion completes once the site is clear");
        var added=Wall.Of(grow,court,court.Buildings.Single(b=>b.Kind==Hall.Alchemy));
        check(!grow.HouseClear(0,added.X,added.Y,added.X,added.Y)&&!Copy(grow).HouseClear(0,added.X,added.Y,added.X,added.Y),
            "a new building invalidates the previous clear-ground result");

        var during=Yard(rules,1);
        var growing=during.Sects.Values.Single();
        int plot=growing.Survey(during.Maps[0],Hall.Alchemy)!.Cell(during.Maps[0],growing.Site);
        var passing=Walker(during,plot-7*(Width+1));
        var goal=during.Locate(0,plot+7*(Width+1));
        during.Advance(Month-10);
        check(during.Send(passing,goal,true)&&passing.Moving,"a route can begin before construction");
        var moving=new Watch();
        // Avoiding the new walls can extend the original estimate. Bound the detour.
        long due=passing.Until+Month;
        for(int i=0;during.Tick<due&&passing.Moving;i++){
            if(i==12)Replay(Copy(during),60,"a route interrupted by construction");
            moving.Tick(during,passing);
        }
        moving.Scan(during,0,passing);
        check(growing.Has(Hall.Alchemy)&&moving.Hits==0&&!passing.Moving&&passing.Site==goal,
            "construction on a future path preserves the trip without crossing the walls "+moving.Error);

        // Two detachments within contact range but separated by a third
        // court's actual main hall. Coordinates are set only before departure.
        var blocked=Yard(rules);
        var center=Survey(blocked).Single(q=>q.building.Kind==Hall.Main).wall;
        Sect Outrider(int direction){
            var p=Walker(blocked,Mid+direction*25);
            blocked.PlanPath(p,Discipline.Body);blocked.Promote(p,true);p.Stones=1800;
            if(!blocked.FoundSect(p))throw new Exception("outrider court");
            var at=center.Point(0,direction*center.Depth*.74);
            p.Site=blocked.Locate(0,blocked.Maps[0].CellAt(at.X,at.Y));
            p.X=p.FromX=p.ToX=at.X;p.Y=p.FromY=p.ToY=at.Y;
            blocked.RefreshOffers(p);
            return blocked.Leads(p)!;
        }
        var west=Outrider(1);var east=Outrider(-1);blocked.Reindex();
        var raider=blocked.Get(west.Leader)!;var guard=blocked.Get(east.Leader)!;
        var a=blocked.Where(raider);var b=blocked.Where(guard);
        double separation=Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow((a.Y-b.Y)/.6,2));
        check(separation<blocked.I("warContact")&&!blocked.HouseClear(0,a.X,a.Y,b.X,b.Y)&&
            blocked.DeclareWar(west,east,"绕行",blocked.Locate(0,Mid+7*(Width+1))),"a hall separates enemies already within normal contact range");
        var skirmish=blocked.Campaigns.Single();
        var column=new Watch();column.Tick(blocked);
        check(skirmish.Clash==0&&blocked.ActiveDuels.Count==0&&raider.Moving&&guard.Moving,
            "enemies cannot engage through a wall and both set off");
        for(int i=0;i<180&&skirmish.Clash==0&&blocked.Campaigns.Count!=0;i++)column.Tick(blocked);
        column.Scan(blocked,0);
        a=blocked.Where(raider);b=blocked.Where(guard);
        // A sight line is thinner than the three-unit allowance around walking feet.
        var sight=new SkillCast{Kind=CastKind.Bolt,PrevX=a.X,PrevY=a.Y,X=b.X,Y=b.Y};
        check(skirmish.Clash>1&&!center.Cuts(a.X,a.Y,b.X,b.Y)&&double.IsPositiveInfinity(blocked.WallHit(skirmish.Site,sight))&&
            column.Hits==0&&column.Obstructions==0,"the first contact waits for clear sight around the hall "+column.Error);
        Replay(Copy(blocked),Month,"contact beside the building");
        for(int i=0;i<180&&blocked.Campaigns.Count!=0;i++)column.Tick(blocked);
        check(column.Crowd>0&&column.Hits==0,"nearby attacks and retreats respect the hall "+column.Error);

        // Recreate the current opening from source so the test does not rely
        // on the previous release's save format or modify the shipped preset.
        string file=Path.Combine(output,"house-preview.wxs");
        CourtPreview.Build(rules,file);
        var preview=Storage.Decode(File.ReadAllBytes(file),rules);
        var battle=preview.Campaigns.Single();long start=preview.Tick;
        var frames=new Watch();var twin=Copy(preview);
        int max=preview.Sects.Values.Sum(s=>s.Buildings.Count),initial=max;
        int turns=0;
        // The victors may only afford a new hall after the campaign. Allow a year
        // for the returning workforce to gather timber and reach the site.
        long until=battle.End+Year+preview.I("buildMonths")*Month;
        while(preview.Tick<until&&(preview.Campaigns.Count>0||turns<20||max<=initial)){
            if(preview.Campaigns.Count==0)turns++;
            frames.Tick(preview);
            twin.Advance(1);
            max=Math.Max(max,preview.Sects.Values.Sum(s=>s.Buildings.Count));
            if(preview.Tick%Month==0||preview.Tick==battle.Clash){
                twin=Copy(twin);
                if(Storage.Hash(twin)!=Storage.Hash(preview))throw new Exception("court replay diverged at "+preview.Tick);
            }
        }
        frames.Scan(preview,0);
        check(battle.Clash>start&&battle.Bouts>=12&&preview.Campaigns.Count==0&&max>initial&&
            frames.Crowd>0&&frames.InChase>0&&frames.Retreat>0,"the sample includes battle, pursuit, retreat and construction");
        check(Storage.Hash(twin)==Storage.Hash(preview),"the same result survives reloads during combat and construction");
        check(frames.Hits==0&&frames.Samples>1000&&frames.Motion>500,
            $"all {frames.Samples} ground positions and {frames.Segments} connecting segments clear the walls "+frames.Error);
        check(frames.Obstructions==0,"the full replay clears every terrain obstacle "+frames.Error);
        WorldCollisionTests.Run(rules,check,output);
    }
}
