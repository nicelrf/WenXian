using Godot;
using System.Runtime.InteropServices;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    // Dense crowds are sorted by projected foot position (quarter pixels)
    // without moving the actors or allocating a new instance buffer per frame.
    int[] depthOffsets=new int[4800];
    void ResetDepthBuckets(){
        int count=(int)Math.Ceiling((displayBounds.Size.Y+242)*4);
        if(count>depthOffsets.Length)depthOffsets=new int[count];
        else Array.Clear(depthOffsets);
    }
    int DepthBucket(V foot)=>Math.Clamp((int)((foot.Y-ViewTop+41)*4),0,depthOffsets.Length-1);
    void StartDepthBuckets(){
        int cursor=0;
        for(int i=0;i<depthOffsets.Length;i++){
            int next=cursor+depthOffsets[i];depthOffsets[i]=cursor;cursor=next;
        }
    }
    (V v,Actor a,Facing facing,bool flying)[] orderedAgents=new (V,Actor,Facing,bool)[10000];
    void OrderCrowd(){
        if(agents.Count>orderedAgents.Length)Array.Resize(ref orderedAgents,agents.Capacity);
        ResetDepthBuckets();
        foreach(var pair in agents)depthOffsets[DepthBucket(pair.v)]++;
        StartDepthBuckets();
        foreach(var pair in agents)orderedAgents[depthOffsets[DepthBucket(pair.v)]++]=pair;
    }

    // Shared by every map rig, held item, flight, shadow and contact test.
    // Keep screen-space UI and the separate equipment viewer at normal size.
    const float MapFigureScale=.60f;
    float PersonSize=>Math.Max(.62f,zoom*1.16f)*MapFigureScale;
    float PersonHeight(Actor? a)=>a!=null&&world.AuraOf(a)?.Art==SecretArt.Giant?200:a is {Guardian:>0,Playmate:0}?47:a?.Age(world.Tick) switch{<10=>28,<16=>35,_=>40};
    // Keep the actual gait and gestures for another two wheel steps. At atlas
    // scale several companions would occupy the very same handful of pixels.
    const float ActivityZoom=.19f;
    bool VisibleExchanges=>zoom>=.34f||zoom>=ActivityZoom&&formation.Count<160;
    bool Distant(Actor a)=>zoom<.34f&&a.Id!=selected&&!a.Star&&
        !(zoom>=ActivityZoom&&a.Party is {Stage:OutingStage.Walk or OutingStage.Pause}||
          VisibleExchanges&&(a.Encounter!=null||a.TalkWith!=0||a.Act is Work.Teach or Work.Learn||a.Moment.Kind!=Gesture.None));
    static bool Sitting(Actor a)=>a.Step?.Passage==null&&(a.Act is Work.Meditate or Work.Retreat or Work.Calm||a.Pastime==Pastime.Breathe);
    Interior? watchedRoom;
    readonly HashSet<int> visibleResidents=[];
    readonly Dictionary<int,V> socialFeet=[];
    bool WatchingInside(Actor a)=>visibleResidents.Contains(a.Id);
    YoungPose ChildPose(Actor a,Facing facing,double frame,out float arc){
        arc=0;
        if(a.Playmate!=0&&World.WalkingToPlay(frame)||
            a.Guardian!=0&&world.Get(a.Guardian) is {Moving:true})
            return (((int)(frame*1.25)+a.Id)&3) switch{1=>YoungPose.Left,3=>YoungPose.Right,_=>YoungPose.Stand};
        switch(a.Pastime){
            case Pastime.Breathe:return YoungPose.Sit;
            case Pastime.Chat:return ((int)(frame/7)%2==0)==(a.Id<a.Playmate)?YoungPose.Speak:YoungPose.Listen;
            case Pastime.Read:return YoungPose.Read;
            case Pastime.Play:
                if(a.Playmate!=0){
                    arc=-1;
                    float pass=PassPhase(frame);
                    bool kicking=facing==Facing.SouthEast?pass<.18f:pass>.82f;
                    return kicking?YoungPose.Kick:YoungPose.Toss;
                }
                float t=(float)(((frame+a.Id)%12)/12);
                arc=4*t*(1-t);
                return arc<.65f?YoungPose.Kick:YoungPose.Toss;
            default:return YoungPose.Stand;
        }
    }
    static float PassPhase(double frame)=>1-Math.Abs((float)((frame%World.Month)/World.TickRate%2)-1);
    V? focusFoot,focusContact;
    readonly Dictionary<int,V> flightMarks=[];
    readonly List<(V Foot,V Stride,int Id)> mountainMarkers=[];
    readonly List<V> visibleGoods=[];
    void KeepVisible(V v){
        if(zoom>=1.1f&&visibleGoods.Count<48)visibleGoods.Add(v);
    }
    bool BlocksGoods(Prop p){
        if(p.Site>=0||p.Ore!=null||p.Retreat>=0||p.Shadow<=0||visibleGoods.Count==0)return false;
        var min=p.Foot-p.Sprite.Pivot*p.Scale;
        var max=min+p.Sprite.Size*p.Scale;
        foreach(var pt in visibleGoods)
            if(pt.Y<p.Foot.Y&&pt.X>=min.X&&pt.X<max.X&&pt.Y>=min.Y&&pt.Y<max.Y&&Covers(p,pt))return true;
        return false;
    }
    int sharedCave,fringeCount;
    bool prepareFringe;
    TerrainBrush? frozenBrush;
    V brushCamera;
    Rect2 brushBounds;
    float projectedZoom;
    void GatherPeople(){
        rendered.Clear();
        // Terrain edits never advance the world or move its occupants. The
        // depth stream is reusable, but props, masks and picks are redrawn.
        if(terrainBrush!=null&&frozenBrush==terrainBrush&&camera==brushCamera&&
           zoom==projectedZoom&&displayBounds==brushBounds){
            flightMarks.Clear();
            return;
        }
        frozenBrush=null;dotsOnly=preparedDots=false;
        GatherMeetCast();
        GatherField();
        fringeCount=0;
        prepareFringe=zoom>=.34f&&view==Page.Game&&speed<=2&&wing!=null&&
            agents.Count<400&&terrainBrush==null&&lag==0;
        agents.Clear();
        focusFoot=focusContact=null;
        watchedRoom=null;visibleResidents.Clear();socialFeet.Clear();socialParts.Clear();socialHands.Clear();roadParts.Clear();
        sharedCave=-1;
        if(view==Page.Game&&following!=0&&following==selected&&world.Get(selected) is {} watched&&
            world.OnMap(watched)==current&&world.IndoorAt(watched) is {Room:null} room&&
            world.Caves.TryGetValue(room.Site,out var cave)&&cave.Owner>0&&world.CaveAccess(watched,cave))
            sharedCave=room.Site;
        flightMarks.Clear();
        bool remember=!largeSerial&&UseTimeline&&world.PossessedId==0&&speed<=3&&!placing&&terrainBrush==null;
        if(remember&&ReuseCandidates()){
            FinishPeople();return;
        }
        ForgetCandidates();Array.Clear(counts);Array.Clear(locals);
        if(view==Page.Home&&!live)return;
        // A submitted advance invalidates this tick's candidates. Only
        // populate the cache if another presentation can actually reuse it.
        remember&=scheduledSteps<=0;
        if(remember)mapCandidates.EnsureCapacity(world.People.Count);
        if(!largeSerial&&world.Wild&&world.People.Count>=2500&&System.Environment.ProcessorCount>=4){
            GatherProjected(remember);
            if(remember)RememberCandidates();
            FinishPeople();return;
        }
        double t=Math.Min(carry,1);
        foreach(var a in world.People){
            if(world.Wild&&a.BuildingUntil>world.Tick){
                busySites.Add(a.Site);
                if(remember)activeBuildingSites.Add(a.Site);
            }
            int here=world.OnMap(a);if(here<0)continue;
            if(a.Site>=locals.Length)Array.Resize(ref locals,Math.Max(a.Site+1,locals.Length*2));
            counts[here]++;if(!a.Moving&&!(a.Guardian!=0&&world.Get(a.Guardian) is {Moving:true}))locals[a.Site]++;
            if(here!=current||a.InRealm)continue;
            if(ProjectSegment(a)){
                var step=a.Step!;
                if(remember){
                    if(!MayEnter(step))continue;
                    mapCandidates.Add(new(a,step));
                }
                ProjectWalker(a,step,t);continue;
            }
            if(remember)mapCandidates.Add(new(a,null));
            GatherOne(a);
        }
        if(remember)RememberCandidates();
        FinishPeople();
    }
    void FinishPeople(){
        PlaceRambleRunners();
        dotsOnly=PrepareMapDots();
        SeparatePeople();
        GatherSocial();
        WarmFringe(fringeCount);
        if(terrainBrush!=null&&!placingMeet){
            frozenBrush=terrainBrush;brushCamera=camera;projectedZoom=zoom;brushBounds=displayBounds;
        }
    }
    bool VisibleFigure(V foot)=>foot.X>=ViewLeft-100&&foot.X<=ViewRight+100&&
                                foot.Y>=ViewTop-40&&foot.Y<=ViewBottom+200;
    void GatherOne(Actor a){
        var flight=world.FlightFor(a);
        if(flight==null&&a.Guardian!=0&&world.Get(a.Guardian)?.Rescue is {} escort&&FieldTime>=escort.Grip)flight=escort;
        if(flight is {} rescue){
            if(a.InMine>=0&&FieldTime<rescue.Grip)return;
            var pair=RescueSeats(rescue);
            var at=a.Id==rescue.Helper?pair.Pilot:pair.Rider;
            if(at.X<ViewLeft-180||at.Y<ViewTop-100||at.X>ViewRight+180||at.Y>ViewBottom+270)return;
            // At marker scale keep both pilots and passengers selectable.
            // Don't instantiate a full flight viewport for two map dots.
            if(zoom<.34f&&world.Get(rescue.Helper) is {} pilot&&Distant(pilot)&&
                world.Get(rescue.Passenger) is {} rider&&Distant(rider)){
                agents.Add((at,a,pair.Facing,false));
                return;
            }
            rescueFlights[rescue.Helper]=rescue;
            agents.Add((at,a,pair.Facing,true));
            if(a.Id==selected)focusFoot=at;
            return;
        }
        if(a.InMine>=0&&!Swings(a))return;
        // Count residents above, but omit their bodies, labels and pick targets.
        if(world.IndoorAt(a) is {} place){
            bool focus=view==Page.Game&&following==a.Id&&selected==a.Id;
            if(!focus&&(place.Site!=sharedCave||place.Room!=null||!world.CaveAccess(a,world.Caves[sharedCave])||
               a.Act is Work.Teach or Work.Learn))return;
            var (x,y)=world.IndoorPoint(place);
            var foot=Screen(x,y);
            if(!VisibleFigure(foot))return;
            if(focus)watchedRoom=place;
            visibleResidents.Add(a.Id);
            agents.Add((foot,a,a.Facing,false));
            return;
        }
        var pos=world.DisplayMotion(a,Math.Min(carry,1));
        var v=FieldFoot(a,Screen(pos.X,pos.Y));
        bool flying=pos.Airborne&&a.Water==null&&!formation.ContainsKey(a.Id);
        if(flying&&!Distant(a))v.Y-=FlightHeight(a,pos,PersonSize);
        if(!VisibleFigure(v)){
            // The existing visibility margin handles footsteps and hats.
            // Further out only remember possible mesh cache misses.
            if(!flying)RememberFringe(a,v);
            return;
        }
        agents.Add((v,a,pos.Facing,flying));
    }
    readonly Actor?[] fringe=new Actor?[24];
    void RememberFringe(Actor a,V v){
        if(prepareFringe&&fringeCount<fringe.Length&&
           v.X>=ViewLeft-205&&v.X<=ViewRight+205&&v.Y>=ViewTop-130&&v.Y<=ViewBottom+220)fringe[fringeCount++]=a;
    }
    void WarmFringe(int count){
        if(count==0)return;
        if(agents.Count<400&&wing!=null&&wing.MayPrepare){
            int first=sceneFrame%count;
            for(int i=0;i<count;i++){
                Actor p=fringe[(first+i)%count]!;
                if(wing.PrepareOne(world.OutfitOf(p),RescueAge(p),Grouped(p)?2:0))break;
            }
        }
        Array.Clear(fringe,0,count);
    }
    static readonly Color treeShadow=new("102d4275"),footShadow=new("101f35cf"),lit=new("ffb53aa8");
    bool Covers(Prop p,V pt)=>p.Shadow>0&&SolidProp(p,pt);
    bool SolidProp(Prop p,V pt)=>p.MeetProp!=0?MeetPropHit(p,pt):p.FlagCourt>=0?FlagSolid(p,pt):p.Mark!=null?DynastySolid(p,pt):art.Solid(p.Sprite.AtScale(p.Scale),(pt-p.Foot)/p.Scale);
    bool Reveal(Prop p)=>SolidHouse(p)?WatchedHouse(p):!p.FixedNature&&
        (p.Ore==null||world.Get(following) is {} worker&&Swings(worker))&&
        (CoversBattle(p)||focusFoot is {} f&&p.Foot.Y>f.Y&&
        (focusContact is {} point&&Covers(p,point)||Covers(p,f-new V(0,PersonSize*28))||Covers(p,f-new V(0,PersonSize*16))||Covers(p,f-new V(0,PersonSize*6))));
    readonly List<(V Center,V Radius,float Opening)> spiritMasks=[];
    // Only fade foreground foliage where it actually covers the summon.
    // Trunks retain their ordinary depth, picking and collision geometry.
    bool VeilSpirit(Prop p,PixelArt.Sprite crown,float opacity){
        var mid=p.Foot+(crown.Size*.5f-crown.Pivot)*p.Scale;
        var half=crown.Size*(.5f*p.Scale);
        foreach(var (center,radius,opening) in spiritMasks){
            V gap=(mid-center).Abs()-half;
            if(gap.X>radius.X*1.18f||gap.Y>radius.Y*1.18f)continue;
            batch.VeilTree(crown,p.Foot,p.Scale,center,radius,opening,opacity);
            batch.Canopy(true,p.Foot);
            return true;
        }
        return false;
    }
    void DrawProp(in Prop p){
        if(p.MeetProp!=0){DrawMeetProp(p);return;}
        if(p.FlagCourt>=0){
            if(world.Sects.TryGetValue(p.FlagCourt,out var sect))DrawSectFlag(p,sect,Colors.White);
            return;
        }
        if(p.MountainGate>=0){DrawMountainGate(p);return;}
        // Keep the original atlas shortcut for medium and distant trunks.
        bool coversBeast=(beastBounds.Count!=0||huntMarks.Count!=0)&&p.FixedNature&&zoom>=.55f&&WildOccluded(p);
        if(!coversBeast&&p.TrunkCell>=0&&p.Scale<1.85f&&terrainBrush==null){
            MarkProp(p);
            if(spiritMasks.Count==0||!VeilSpirit(p,p.Sprite,1)){
                batch.Draw(MountainSprite(p.Sprite,p.Scale),p.Foot,p.Scale,Colors.White);
                batch.Canopy(true,p.Foot);
            }
            return;
        }
        if(p.Mark!=null){DrawDynasty(p);return;}
        float foliage=DuelFoliage(p);
        if(foliage<=0)return;
        bool fade=coversBeast||!p.Canopy&&Reveal(p)||!p.FixedNature&&!SolidHouse(p)&&BlocksGoods(p);
        var sprite=p.Sprite;
        // Mineral colour follows exhaustion and replenishment while the
        // camera is stationary, without rebuilding the landscape.
        if(p.Ore is {} ore&&!p.Entrance)
            sprite=sprite with{Dye=art.Courts.Length+1+(ore.Remaining>0?ore.Grade:4)};
        var at=p.Foot;
        if(sprite.Uv==art.Cascade.Uv){
            sprite=sprite with {Uv=new(-2,-2),End=new(-3,-3),Size=sprite.Size+new V(0,18)};
        }else if((sprite.Uv.Y==art.CanopyBoat.Uv.Y&&sprite.Region==art.CanopyBoat.Region||sprite.Uv.Y==art.CanopyDown.Uv.Y&&sprite.Region==art.CanopyDown.Region)){
            at.Y+=MathF.Sin(sceneSeconds*2+at.X*.002f)*.32f*p.Scale;
        }
        if(terrainBrush!=null&&OnCanvas&&p.Site<0&&
            at.DistanceSquaredTo(pointer)<Mathf.Pow((BrushRadius*43+48)*zoom,2))fade=true;
        var tint=new Color(1,1,1,foliage*(fade?.31f:1));
        MarkProp(p with{Foot=at},fade||foliage<.48f);
        var detail=art.Detail(sprite,p.Scale);
        if(spiritMasks.Count!=0&&p.TrunkCell>=0&&VeilSpirit(p,detail,tint.A))return;
        batch.Draw(MountainSprite(detail,p.Scale),at,p.Scale,tint);
        if(p.Canopy)batch.Canopy(p.Cover==CoverKind.Tree,at);
        if(p.Ore!=null)OreDetail(p,tint);
        if(p.Light&&!fade)batch.Draw(art.Glow,p.Foot-new V(0,12*p.Scale),p.Scale,lit);
    }
    void DrawPropsTo(ref int next,float depth){
        var props=CollectionsMarshal.AsSpan(scenery);
        while(next<props.Length&&props[next].Foot.Y<=depth)DrawProp(in props[next++]);
    }
    float sceneSeconds;
    static readonly StringName StreamClock=new("stream_clock");
    void EnsureWardrobe(){
        if(mapWardrobe==null){
            mapWardrobe=new MapWardrobe(art,BankShader,grain);
            UpdateSceneryDisplay();
            figureMask?.Bind(mapWardrobe.Material);
            if(tourCraft!=null)mapWardrobe.Material.SetShaderParameter("tour_craft",tourCraft);
            Material=mapWardrobe.Material;
        }
    }
    bool HasMeetMat(Actor a)=>meetCast.Count!=0&&meetCast.TryGetValue(a.Id,out var attendee)&&attendee.Mat>0;
    bool HasGroundMat(Actor a)=>agents.Count<400&&zoom>=.63f&&a.Party is {Stage:OutingStage.Pause} party&&
        RestingTogether(party.Activity)&&socialParts.ContainsKey(a.Id);
    void DrawContactShade(V foot,Actor a,float size){
        if(Swimmer(a)!=null||a.Rescuing!=0||HasMeetMat(a)||HasGroundMat(a))return;
        bool clipToLand=floor.Visible&&!Arena&&!WatchingInside(a);
        if(clipToLand){
            var map=world.Maps[current];
            var at=(foot-new V(720,450))/zoom+camera;
            clipToLand=!map.Bridges.Contains(map.CellAt(at.X,at.Y));
        }
        bool seated=!a.Moving&&(Sitting(a)||WatchingInside(a)&&a.Act==Work.Rest);
        float width=seated?(a.Child?.26f:.34f):(a.Child?.19f:.25f);
        batch.ContactShade(art.Shade,foot,size*width,footShadow.A,clipToLand);
    }
    void DrawScene(){
        EnsureWardrobe();
        sceneFrame++;
        sceneSeconds=capture.Length>0&&command=="life-film"?captureFrame/24f:(Time.GetTicksMsec()%3600000)/1000f;
        if(visibleSprings>0)mapWardrobe!.Material.SetShaderParameter(StreamClock,sceneSeconds);
        bool dense=agents.Count>=1200;
        if(!dense)agents.Sort(static (a,b)=>a.v.Y!=b.v.Y?a.v.Y.CompareTo(b.v.Y):a.a.Id.CompareTo(b.a.Id));
        else if(!dotsOnly)OrderCrowd();
        float size=PersonSize;
        visibleGoods.Clear();painted.Clear();spiritMasks.Clear();
        if(floor.Visible){
            float waterTime=(float)(lifeClock%86400);
            surface.SetShaderParameter(WaterClock,waterTime);
            if(treeLight.Count>0||world.IsGreatWild(current))mapWardrobe!.Material.SetShaderParameter(WaterClock,waterTime);
            if(treeLight.Count>0){
                batch.Begin(GetCanvasItem(),art.Atlas);
                float intensity=Mathf.SmoothStep(.69f,1.48f,zoom);
                foreach(var (sprite,pos,scale,water) in treeLight){
                    batch.TreeShade(sprite,pos,scale,.24f*intensity);
                    if(water)batch.Reflection(sprite,pos,scale,.46f*intensity);
                }
                batch.Flush();
            }
        }
        // The retaining wall covers the last few boards at either end of
        // a bridge. Open water is never paved, so the span stays visible.
        batch.Begin(GetCanvasItem(),art.Atlas);
        foreach(var (sprite,pos,scale) in gardenBase)batch.Draw(MountainSprite(art.Detail(sprite,scale*zoom),scale*zoom),pos,scale*zoom,Colors.White);
        foreach(var (sprite,pos,tint) in passages)
            batch.Draw(sprite,pos,zoom,tint);
        batch.Flush();
        if(view==Page.Game&&terrainBrush==null&&!Arena)DrawProduceSprites(world.Maps[current],true);
        LifeWater();
        DrawPaving();
        batch.Begin(GetCanvasItem(),art.Atlas);
        DrawMeetGround();
        foreach(var foot in tentFeet)foundingMat.Draw(batch,foot,zoom);
        // Shadows and selection rings follow the ground plane. All other
        // sprites interleave using the same contact point, even when walking.
        // Near mountains already cast onto their own irregular foothill mesh.
        foreach(ref readonly var p in CollectionsMarshal.AsSpan(scenery))if(p.Shadow>0&&(p.TrunkCell>=0||p.FlagCourt>=0||!art.Grounded(p.Sprite))){
            float alpha=DuelFoliage(p);
            if(alpha>0)batch.Draw(art.Shade,p.Foot+new V(7,1)*p.Scale*p.Shadow,p.Scale*p.Shadow,
                alpha>=1?treeShadow:new Color(treeShadow,treeShadow.A*alpha));
        }
        StallShadows();
        if(watchedRoom is {} place){
            batch.Flush();
            DrawRoomFloor(place);
            batch.Begin(GetCanvasItem(),art.Atlas);
        }
        if(!dotsOnly)foreach(var (_,caster,_,_) in agents)
            if(caster.Manuals?.Aura is {Art:SecretArt.Marsh} mire&&world.AuraOf(caster)!=null&&caster.Encounter?.Unit?.Out!=true)
                SecretMarsh(mire,(float)(world.Tick-mire.Start+Math.Min(carry,1)));
            else if(caster.Manuals?.Aura is {Art:SecretArt.Giant,StompAt:>=0} giant&&giant.Map==current)
                BrokenEarth(giant,(float)((caster.Encounter?.Live!=null||world.OpeningBody(caster)?.Cast?.Blow.Move==World.Stomp
                    ?CombatTime:WildTime)-giant.StompAt));
        if(!dense)foreach(var (v,a,_,airborne) in agents)if(!Distant(a)&&Swimmer(a)==null&&a.Rescuing==0){
            var contact=v;float lift=0;
            if(meetCast.Count!=0&&meetCast.TryGetValue(a.Id,out var attendee)&&attendee.Mat>0){
                var at=v-V.Down*(3.6f*zoom*attendee.Mat);
                batch.Draw(art.Shade,at+new V(.5f,.5f)*size,size*(.35f+.11f*attendee.Seat),new Color(footShadow,.61f));
                continue;
            }
            if(!airborne&&HasGroundMat(a)&&a.Party is {} party){
                var front=gatheringSpots.TryGetValue(party,out var spot)?
                    ((Screen(spot.X,spot.Y)-v)*new V(1,2)).Normalized():V.Zero;
                var mat=contact+new V(front.X*2.3f,front.Y*1.25f-1.08f)*size;
                batch.Draw(art.Shade,mat+new V(.3f,.4f)*size,size*.46f,new Color(footShadow,.72f));
                batch.Prop(TourPiece.Rush,mat,size*.86f,opacity:.75f);
                continue;
            }
            if(!airborne)continue;
            if(airborne&&a.Mode is Way.Sword or Way.Boat or Way.Escape or Way.Flight){
                var pose=world.DisplayMotion(a,Math.Min(carry,1));
                contact.Y+=FlightHeight(a,pose,size);lift=pose.Lift;
            }
            batch.Draw(art.Shade,contact+new V(1,0)*size,size*(a.Child?.27f:.35f)*(1+.32f*lift),
                lift==0?footShadow:new Color(footShadow,footShadow.A*(1-.64f*lift)));
        }
        batch.Flush();
        OrderHouses(dense);
        bool HideMeetMark(Actor a)=>Arena&&meetView&&meetCast.TryGetValue(a.Id,out var part)&&
            part.Motion is {} moving&&(meetDetail||moving.Boat);
        void FootRing(V v,Actor a,bool raised){
            if(HideMeetMark(a))return;
            if(a.Id==world.Control?.TargetId){
                if(raised)batch.Flush();
                GroundRing(v,(a.Child?10:13)*size,BarMint,2.8f);
                return;
            }
            if(a.Id!=selected&&!a.Star&&(dense||!Sitting(a)||zoom<=1.3f))return;
            if(raised)batch.Flush();
            if(a.Id==selected||a.Star){
                var cl=a.Id==selected?new Color("fff7ba"):sun;
                GroundRing(v,(a.Child?8:11)*size,cl,2.8f);
            }else GroundRing(v,8*size,a.Act==Work.Retreat?gold:new Color("bef9cfab"),1.6f);
        }
        if(!dotsOnly)for(int n=0;n<agents.Count;n++){
            int index=houseOrder.Count==0?n:houseOrder[n].Index;
            var (v,a,_,_)=dense?orderedAgents[index]:agents[index];
            if(houseOrder.Count==0||houseOrder[n].Depth<=v.Y)FootRing(v,a,false);
        }
        DrawBattleEffects(true);
        QueueWildArt();
        GatherHuntMarks();
        GatherFightWolves();
        // All ground figures, including fighters, stay in the same depth
        // order as the building that can hide them. Flying actors draw later.
        int next=0;
        var marker=art.Marker.AtScale(1);
        bool aboveTrees=world.IsGreatWild(current);
        mountainMarkers.Clear();
        if(agents.Count>0&&terrainBrush==null&&figureMask!=null&&
           (scenery.Exists(static p=>p.Canopy)||wildStack.Count!=0)){
            figureMask.Begin(GetViewport(),displayBounds,art.Atlas,dotsOnly);
            batch.Mask=figureMask;
        }
        BeginMotionFrame(agents.Count);
        if(dotsOnly)DrawMapDots(ref next,marker,size);
        else for(int n=0;n<agents.Count;n++){
            int index=houseOrder.Count==0?n:houseOrder[n].Index;
            var (v,a,facing,flying)=dense?orderedAgents[index]:agents[index];
            if(flying&&(!Distant(a)||a.Rescue!=null||a.Rescuing!=0))continue;
            float depth=houseOrder.Count==0?v.Y:houseOrder[n].Depth;
            DrawFightWolves(ref next,depth,size);
            if(wildCursor<wildStack.Count)DrawWildDepth(ref next,depth);
            DrawPropsTo(ref next,depth);
            if(depth>v.Y)FootRing(v,a,true);
            batch.Stride=FootDelta(a);
            bool distant=Distant(a);
            if(distant&&aboveTrees){
                mountainMarkers.Add((v,batch.Stride,a.Id));
                continue;
            }
            if(streamingFeet&&!flying&&!a.Star&&a.Id!=selected)StreamFoot(a.Id,v);
            // The contact shadow and the body use the same depth and the
            // same committed step, including frames rendered by the shader.
            if(!dense&&!distant&&!flying)DrawContactShade(v,a,size);
            if(batch.Mask!=null){
                float height=distant?marker.Size.Y:PersonHeight(a)*size;
                if(!distant&&Sitting(a)&&!a.Moving)height*=.74f;
                if(!distant&&meetCast.Count!=0&&meetCast.TryGetValue(a.Id,out var attendee))height*=1-.17f*attendee.Seat;
                batch.Mask.Stamp(v,height,a.Id==selected||a.Id==following,batch.Stride,batch.MotionSlot,feet.Margin);
            }
            if(distant){
                batch.Marker(marker,v);rendered.Add((v,a.Id,true));continue;
            }
            if(meetCast.Count!=0&&DrawMeetActor(a,v,size))continue;
            if(Swimmer(a)!=null&&FieldActor(a,v,size,facing))continue;
            if(a.Manuals?.Aura?.Art==SecretArt.Giant&&DrawGiantStep(a,v,size))continue;
            float figureSize=a.Manuals!=null||a.Teacher!=0?DrawSecrets(a,v,size):size;
            if(a.Encounter==null&&world.Openings!=null&&formation.ContainsKey(a.Id)&&DrawCombatant(a,v,figureSize))continue;
            if(world.WildCombat.TryGetValue(a.Id,out var hunter)&&DrawHunter(a,hunter,v,figureSize))continue;
            if((world.IsGreatWild(current)||hunter!=null)&&DrawBossOpponent(a,v,figureSize))continue;
            if(figureSize==size&&FastWalker(a,v,size,facing))continue;
            if(DrawCombatant(a,v,figureSize))continue;
            if(DrawLandingStep(a,v,figureSize,facing,false)||DrawArrival(a,v,figureSize,facing))continue;
            bool steppingAside=world.SteppingAside(a);
            if(!steppingAside&&(DrawWarTravel(a,v,figureSize,facing)||DrawRoadTalk(a,v,figureSize,facing)||FieldActor(a,v,figureSize,facing)))continue;
            if(a.Child&&!steppingAside){
                double frame=world.Tick+Math.Min(carry,1);
                var action=ChildPose(a,facing,frame,out float arc);
                bool walk=action is YoungPose.Left or YoungPose.Right||action==YoungPose.Stand&&
                    (a.Moving||a.Guardian!=0&&world.Get(a.Guardian) is {Moving:true}||
                     a.Playmate!=0&&World.WalkingToPlay(frame));
                DressActor(a,v,size,facing,action,walk?((int)(frame*1.25)+a.Id)&3:-1,arc);
                if(arc<0&&facing==Facing.NorthWest&&world.Get(a.Playmate) is {} mate){
                    var other=world.MotionAt(mate,Math.Min(carry,1));
                    art.PassShuttle(batch,socialFeet.GetValueOrDefault(mate.Id,Screen(other.X,other.Y)),v,size*.65f,PassPhase(frame));
                }
                rendered.Add((v,a.Id,false));continue;
            }
            int walkFrame=a.Moving||steppingAside||world.DirectWalking(a)||a.Encounter?.Chase!=null?((int)((world.Tick+Math.Min(carry,1))*1.25)+a.Id)&3:-1;
            if(a.Devil)batch.Draw(art.Glow,v-new V(0,14*size),size,new Color("b61b23a8"));
            bool seated=Sitting(a)||WatchingInside(a)&&a.Act==Work.Rest;
            DressActor(a,v,figureSize,facing,seated&&walkFrame<0?YoungPose.Sit:YoungPose.Stand,walkFrame);
            rendered.Add((v,a.Id,false));
        }
        DrawFightWolves(ref next,float.MaxValue,size);
        batch.Stride=V.Zero;
        DrawWildDepth(ref next,float.MaxValue);
        DrawPropsTo(ref next,float.MaxValue);
        FinishMotionFrame();
        batch.Mask?.Finish();
        batch.Mask=null;
        // Match the beasts' map layer. Record picks after the foreground too.
        foreach(var (foot,stride,id) in mountainMarkers){
            batch.Stride=stride;
            batch.Draw(marker,foot,MountainMarkerScale,Colors.White,true);
            rendered.Add((foot,id,true));
        }
        batch.Stride=V.Zero;
        if(!dotsOnly)foreach(var (v,a,facing,flying) in agents){
            if(!flying||Distant(a)||a.Rescue!=null||a.Rescuing!=0)continue;
            var escort=a.Guardian!=0?world.Get(a.Guardian):null;
            if(escort?.Rescue!=null)continue;
            var pilot=escort??a;
            if(escort!=null&&!Distant(pilot))continue;
            if(world.RidingWave(pilot))SecretWater(pilot,size,(float)(world.Tick%100000+Math.Min(carry,1)));
            DrawJourney(pilot,escort!=null?a:null,size,v);
        }
        foreach(var rescue in rescueFlights.Values){
            if(world.Get(rescue.Helper) is {} pilot&&world.RidingWave(pilot)){
                SecretWater(pilot,size,(float)(world.Tick%100000+Math.Min(carry,1)));
            }
            DrawRescue(rescue,size);
        }
        wing?.FinishGroups();
        batch.Flush();
        LifeAir();
        GatherRoofCover();
        DrawBattleEffects(false);
        DrawRoofPins();
        if(dotsOnly)return;
        foreach(var (v,a,_,flying) in agents)if((a.Id==selected||a.Star)&&!Swings(a)&&!roofPins.ContainsKey(a.Id)){
            if(HideMeetMark(a)||!a.Star&&world.HostileToControl(a))continue;
            var pos=flightMarks.GetValueOrDefault(a.Id,v);
            var mark=pos-new V(0,(PersonHeight(a)+4)*size);
            if(a.Guardian!=0&&mark.Y<192)mark=pos-new V(0,(a.Child?32:44)*size);
            DrawCircle(mark,3*size,a.Id==selected?new Color("fff7ba"):sun);
        }
    }
    void DrawHostileNames(List<Rect2> taken){
        if(world.PossessedId==0)return;
        const int fontSize=16;
        var topBar=new Rect2(16,16,904,74);
        float ascent=serif.GetAscent(fontSize),height=Mathf.Ceil(serif.GetHeight(fontSize))+4;
        foreach(var (foot,id,tiny) in rendered){
            if(world.Get(id) is not {} person||!world.HostileToControl(person)||roofPins.ContainsKey(id))continue;
            float lift=PersonHeight(person)*PersonSize;
            var anchor=flightMarks.GetValueOrDefault(id,foot)-V.Down*(tiny?9:
                person.Star?lift+7*PersonSize+4:lift*.9f+6);
            float width=Mathf.Ceil(TextWidth(serif,person.Name,fontSize))+6;
            float left=ViewLeft+4,right=ViewRight-4-width;
            if(!displayBounds.Grow(8).HasPoint(anchor)||left>right)continue;
            float x=Mathf.Round(Math.Clamp(anchor.X-width*.5f,left,right));
            var bounds=new Rect2(x,Mathf.Round(anchor.Y-ascent-2),width,height);
            for(int row=0;row<2;row++,bounds.Position-=V.Down*(height+2)){
                if(!displayBounds.Encloses(bounds))break;
                if(topBar.Intersects(bounds)||OverlapsLabel(taken,bounds.Grow(2)))continue;
                var point=new V(x,bounds.Position.Y+ascent+2).Round();
                DrawStringOutline(serif,point,person.Name,HorizontalAlignment.Center,width,fontSize,3,new Color("301b1af2"));
                DrawString(serif,point,person.Name,HorizontalAlignment.Center,width,fontSize,new Color("ff9d86"));
                taken.Add(bounds);
                break;
            }
        }
    }
    // A roof hides people behind solid pixels only. Never select someone through it.
    int ActorAt(V point)=>ActorAt(point,out _);
    int ActorAt(V point,out Prop? prop){
        // A pick during a camera preview has been mapped back into the
        // submitted canvas. Use that canvas's body size for the hit test.
        float size=previewMoved?Math.Max(.62f,shownZoom*1.16f)*MapFigureScale:PersonSize;
        float radius=Math.Max(13,20*size+4),best=radius*radius;
        prop=MapPropAt(point,out int firstActor);
        if(agents.Count==0)return 0;
        int chosen=0;
        for(int i=rendered.Count-1;i>=firstActor;i--){
            var pair=rendered[i];
            var actor=world.Get(pair.id);
            float aim=actor?.Child==true?13:19;
            if(!pair.tiny&&meetCast.Count!=0&&meetCast.TryGetValue(pair.id,out var attendee))aim-=7*attendee.Seat;
            if(!pair.tiny&&actor?.Party is {Stage:OutingStage.Pause} group&&RestingTogether(group.Activity)&&socialParts.ContainsKey(pair.id))
                aim-=7*SeatBlend((float)RamblePhase(group));
            V delta=point-(pair.v-new V(0,pair.tiny?0:aim*size));
            if(!pair.tiny)delta.X*=1.45f;
            float d=delta.LengthSquared();
            if(pair.tiny&&d>49)continue;
            if(d<best){best=d;chosen=pair.id;if(d==0)break;}
        }
        return chosen;
    }
}
