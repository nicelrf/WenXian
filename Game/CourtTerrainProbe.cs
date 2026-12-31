using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Rebuild the same 60 worlds for each pass. Only the final twelve use
    // imported terrain. Hold surveyed plots fixed across changes to labour
    // and construction time. This tests completed courts, not the economy.
    int surveySeed, surveyCentre, surveyStart, surveyVisitor, surveyIssues;
    bool surveyRepair;
    string surveyType="";
    // Review all the water crossings in the same seeded worlds, including
    // bridgeheads that would otherwise fall behind the bottom toolbar.
    static readonly int[] bridgeCases=[20,23,24,27,28,29,57,58,59,60];
    static readonly int[] sillCases=[55,56,27,31,41,43,48,51,57,58,25,26];
    bool capturingStreet;
    void CourtTerrain(){
        bool close=OS.GetCmdlineUserArgs().Contains("--court-crossings");
        var subset=close?bridgeCases:OS.GetCmdlineUserArgs().Contains("--court-sills")?sillCases:null;
        int n=probeStep++,total=subset?.Length??60;
        if(n>0){
            if(close&&bridgeCases[n-1]==27){
                Snapshot(capturingStreet?"T27-walk":"T27");
                if(!capturingStreet){
                    WalkAcrossStreet(world.Sects[surveyStart]);
                    capturingStreet=true;probeStep--;QueueRedraw();return;
                }
                capturingStreet=false;
            }
            else if(close)Snapshot($"T{bridgeCases[n-1]:00}");
            else InspectTerrain(subset?[n-1]??n);
        }
        if(n==total){
            Expect(surveyIssues==0,$"{total} terrain surveys, {surveyIssues} issues");
            GD.Print("COURT TERRAIN COMPLETE");running=false;GetTree().Quit();return;
        }
        int i=(subset?[n]??(n+1))-1;
        int profile=i/6,family=i%6;
        int seed=870000+100*i;
        while((int)Geography.Shape(seed)!=family)seed++;
        surveySeed=seed;
        byte[]? pixels=null;
        if(profile>=8){
            pixels=new byte[96*96];
            for(int k=0;k<pixels.Length;k++){
                int a=k%96-48,b=k/96-48;
                for(int j=0;j<family%4;j++)(a,b)=(b,-a);
                bool land=profile==8?family switch{
                    0 or 1=>Math.Abs(a)<=2,
                    2 or 3=>Math.Abs(a-b)<=3,
                    _=>Math.Abs(a+b)<=3||Math.Abs(b)<=1
                }:family switch{
                    0 or 1=>a*a+b*b<=23,
                    2 or 3=>a is not (2 or 3),
                    _=>a*a+b*b<17||(a-6)*(a-6)+b*b<14||a< -6
                };
                pixels[k]=(byte)(!land?0:(k+seed)%9==0?2:1);
            }
        }
        var m=Region.Generate(seed,0,96,96,pixels:pixels,
            sea:profile is 0 or 1?30:-1,forest:profile==1?92:profile==0?5:-1,
            mountains:profile is 0 or 1?0:profile is 2 or 6?35:-1);
        surveyType=profile>=8?(profile==8?"strip":family<2?"islet":family<4?"channel":"chain"):Geography.Shape(seed).ToString();
        int best=-1,score=int.MinValue;
        if(pixels!=null)best=Crop;
        else for(int y=11;y<85;y+=2)for(int x=11;x<85;x+=2){
            int c=x+y*m.Width;
            if(!m.OpenGround(c))continue;
            int wet=0,green=0,stone=0;
            for(int v=-7;v<=7;v++)for(int u=-7;u<=7;u++){
                switch(m.Cells[c+u+v*m.Width]){case 0:wet++;break;case 2:green++;break;case 3:stone++;break;}
            }
            int near=0;
            for(int d=0;d<4;d++)if(m.Cells[m.Adjacent(c,d)]==0)near++;
            int rank=profile switch{
                0=>-wet*10-green-stone*3,1=>green-wet,2=>stone-wet*2,
                3=>near*25-Math.Abs(wet-80),4=>-Math.Abs(wet-134)-near*8,
                5=>-Math.Abs(wet-35)+green/4,6=>stone-Math.Abs(wet-43)*2,
                _=>-Math.Abs(wet-10)-Math.Abs(stone-22)
            };
            if(rank>score&&m.LandSize(c)>45){best=c;score=rank;}
        }
        if(best<0)throw new Exception("No legal site "+i);
        surveyCentre=best;
        var cfg=new Dictionary<string,double>(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0};
        for(int attempt=0;;attempt++){
            if(attempt>25)throw new Exception("Cannot found "+i);
            int id=900000+i*1000+attempt*31;
            while(World.FoundingLook(id,1,0)!=i*7%30)id++;
            world=new World(id,0,rules,cfg,maps:[m]);
            var a=Artisan(best,36);world.Promote(a,true);
            if(!world.FoundSect(a))continue;
            var sect=world.Sects[a.Site];sect.Stones=200000;
            m=world.Maps[0];
            surveyStart=sect.Site;
            int expected=profile switch{0=>family%2==0?3:15,1=>7+family,2=>15,3=>3+family,
                4=>12,5=>15,6=>8+family,7=>15,8=>10,_=>13};
            Hall[] surveyHalls=[Hall.Alchemy,Hall.Forge,Hall.Library,Hall.Elder,Hall.Dorm,Hall.Dorm,
                Hall.Dorm,Hall.Dorm,Hall.Dorm,Hall.Elder,Hall.Elder,Hall.Elder];
            foreach(var kind in surveyHalls.Take(expected-sect.Buildings.Count)){
                var plot=sect.Survey(m,kind)??throw new Exception("No plot "+i);
                sect.Buildings.Add(plot);m.OccupiedPlots.Add(plot.Cell(m,sect.Site));
            }
            world.ConstructionRevision++;world.RebuildPaths(0);
            surveyRepair=sect.Broken;
            if(surveyRepair)world.RebuildPaths(0,true,sect);
            break;
        }
        world=Storage.Decode(Storage.Encode(world),rules);
        m=world.Maps[0];
        var hall=world.Sites[surveyStart];
        surveyVisitor=0;
        foreach(var (dx,dy) in new[]{(84,-20),(-84,-33),(0,10),(-20,16),(27,19),(-38,4),(35,6),(0,25),(-8,36)}){
            int x=hall.X+dx,y=hall.Y+dy,cell=m.CellAt(x,y);
            if(!m.Land(cell)||!world.GroundClear(0,x,y,x,y))continue;
            var a=world.Spawn(surveyStart);
            a.X=x;a.Y=y;a.Act=Work.Meditate;a.Until=world.Tick+World.Month;surveyVisitor=a.Id;
            break;
        }
        EnterWorld();Speed(0);ShowCompound(world.Sects[surveyStart]);
        if(close&&m.Bridges.Count>0){
            var mid=m.Bridges.Select(k=>MapPoint(m,k)).ToArray();
            var lo=mid.Aggregate((a,b)=>a.Min(b));var hi=mid.Aggregate((a,b)=>a.Max(b));
            // Show both ends of the street, including the outer stairs.
            if(i==26)foreach(var b in world.Sects[surveyStart].Buildings.Where(b=>b.Kind==Hall.Dorm&&b.Number<=3)){
                V doorstep=new(hall.X+b.Anchor.x,hall.Y+b.Anchor.y);
                lo=lo.Min(doorstep);hi=hi.Max(doorstep);
            }
            camera=(lo+hi)*.5f;
            zoom=Math.Min(4f,Math.Min(1250/(hi.X-lo.X+132),670/(hi.Y-lo.Y+100)));
        }
        labels=false;toastLife=0;pointer=new V(1403,26);QueueRedraw();
    }
    void InspectTerrain(int index){
        var s=world.Sects[surveyStart];var m=world.Maps[0];var t=world.Sites[s.Site];
        string tag=$"T{index:00}";Snapshot(tag);
        var court=art.Courts[s.Appearance];var pin=Screen(t.X,t.Y);
        V Absolute(V screen)=>new V(t.X,t.Y)+(screen-pin)/zoom;
        var problems=new List<string>();var crowded=new List<string>();
        var visitor=agents.FirstOrDefault(q=>q.a.Id==surveyVisitor);
        if(visitor.a==null||Activity(visitor.a)!=FieldCycle.Breathe||world.IndoorAt(visitor.a)!=null||
           ActorAt(visitor.Item1-V.Down*(13*PersonSize))!=surveyVisitor)problems.Add("visitor");
        var items=scenery.Where(p=>p.Site==s.Site&&p.House!=null).ToArray();
        if(items.Length!=s.Buildings.Count)problems.Add("missing");
        int stage=courtStages.TryGetValue(s.Site,out var key)?Convert.ToInt32(key[1..],16):0;
        var pads=s.Buildings.Select(b=>{
            int k=b.Cell(m,s.Site);
            bool wet=bankDecks.Contains(k);
            bool joint=!wet&&plotOrder.Take(stage).Contains((b.Kind,b.Number));
            float size=joint?1:SillSize(k);
            var face=joint?CourtPlinth.InCourt(s.Appearance,b):CourtPlinth.Facing(s.Appearance,b,wet||size<1,size);
            return (b,joint,wet,size,face);
        }).ToArray();
        int padPairs=0;
        for(int i=0;i<pads.Length;i++){
            var a=pads[i];string name=a.b.Kind.ToString()+a.b.Number;
            if(m.CellAt(t.X+a.b.Anchor.x,t.Y+a.b.Anchor.y)!=a.b.Cell(m,s.Site))problems.Add("address-"+name);
            for(int j=0;j<i;j++){
                var b=pads[j];
                if(a.joint&&b.joint)continue;
                padPairs++;
                if(!a.face.Clears(b.face,2))problems.Add("sill-"+name+"-"+b.b.Kind+b.b.Number);
                if(b.joint&&b.b.Kind==Hall.Main&&!CourtPlinth.Forecourt(s.Appearance,b.b,stage>=6).Clears(a.face,2))
                    problems.Add("apron-"+name);
            }
        }
        int direct=0,selectable=0;
        foreach(var p in items){
            var b=p.House!;var (x,y)=b.Anchor;
            string who=b.Kind.ToString()+b.Number;
            if(p.Foot.DistanceTo(pin+new V(x,y)*zoom)>.1f||Math.Abs(p.Scale-HallScale(b.Kind)*zoom)>.001f)problems.Add("anchor-"+who);
            if(!s.InYard(m,b.Cell(m,s.Site)))problems.Add("plot-"+who);
            if(!s.Trail.Contains(b.Cell(m,s.Site)))problems.Add("isolated-"+who);
            bool Pick(int dx,int dy)=>CompoundAt(p.Foot+new V(dx,-dy)*p.Scale)?.House==b;
            bool door=Pick(0,b.Kind==Hall.Main?32:16);
            if(door)direct++;else {
                var hit=p.Foot-new V(0,(b.Kind==Hall.Main?32:16)*p.Scale);
                var front=painted.LastOrDefault(item=>!item.Faded&&SolidProp(item.Item,hit)).Item;
                crowded.Add(who+"-"+(front.House?.Kind.ToString()??(front.TrunkCell>=0?"tree":front.Ore!=null?"mine":"other")));
            }
            if(door||Enumerable.Range(0,12).Any(j=>Enumerable.Range(-6,13).Any(k=>Pick(k*7,4+j*7))))selectable++;
            else problems.Add("hidden-"+who);
            var ground=new HouseBase(s.Appearance,b,t.X,t.Y);
            foreach(var alt in items){
                if(alt.House==b)continue;
                var second=new HouseBase(s.Appearance,alt.House!,t.X,t.Y);
                bool overlap=false;
                for(int j=-3;j<=3&&!overlap;j++)for(int k=-3;k<=3;k++){
                    var q=ground.Inside(k*.33,j*.33);
                    if(second.Contains(q.X,q.Y)){overlap=true;break;}
                }
                if(overlap)problems.Add("overlap-"+who+"-"+alt.House!.Kind+alt.House.Number);
            }
            bool wet=false;
            for(int j=-4;j<=4;j++)for(int k=-4;k<=4;k++){
                var q=ground.Inside(k/4d,j/4d);
                int cell=m.CellAt(q.X,q.Y);
                wet|=cell<0||m.Cells[cell]==0;
            }
            if(wet&&!bankDecks.Contains(b.Cell(m,s.Site)))problems.Add("floating-"+who);
        }
        foreach(var p in scenery){
            if(p.Sprite==court.Garden[5]&&OnPaving(Absolute(p.Foot),0,0))problems.Add("leaf");
            if(p.TrunkCell>=0&&s.InYard(m,p.TrunkCell)&&OnPaving(Absolute(p.Foot),0,0)&&!edgedTrees.Contains(p.TrunkCell))problems.Add("trunk-"+p.TrunkCell);
        }
        if(s.Broken)problems.Add("broken");
        if(bridgeDecks.Count!=m.Bridges.Count||!m.Bridges.SetEquals(bridgeDecks.Select(b=>b.Cell)))problems.Add("deck");
        foreach(var deck in bridgeDecks)for(int d=0;d<4;d++){
            if((deck.Rails&(1<<d))==0)continue;
            int k=m.Adjacent(deck.Cell,d);
            if(k<0||m.Land(k)||!m.Bridges.Contains(m.Adjacent(deck.Cell,d^2))||
                !m.Bridges.Contains(m.Adjacent(deck.Cell,d^3)))problems.Add("rail-"+deck.Cell);
        }
        if(index is 27 or 57 or 58){
            var spans=m.Bridges.ToArray();
            if(spans.Length==0||spans.Select(k=>k%m.Width).Distinct().Count()!=1&&
                spans.Select(k=>k/m.Width).Distinct().Count()!=1||
                spans.Max()-spans.Min()!=(spans.Length-1)*(spans.Max()/m.Width==spans.Min()/m.Width?1:m.Width))
                problems.Add("expected-single-straight-span");
        }
        if(world.HasGate(s)&&!OnPaving(new V(t.X,t.Y+179),0,0))problems.Add("gate-floor");
        if(world.HasGate(s)&&!OnPaving(new V(t.X,t.Y+155),10,8))problems.Add("gate-path");
        if(world.HasGate(s)!=scenery.Any(p=>p.Gate&&p.Site==s.Site))problems.Add("gate");
        var ramps=new List<(int cell,double room)>();
        foreach(var deck in bridgeDecks)for(int d=0;d<4;d++){
            if((deck.Shore&(1<<d))==0)continue;
            int k=m.Adjacent(deck.Cell,d);
            var (x,y)=m.Point(k);
            double room=pads.Min(q=>q.face.Clearance(x-t.X,y-t.Y));
            ramps.Add((k,room));
            GD.Print($"LANDING {tag} {k} room={room:F1}");
            if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||room<Sect.BridgePlan.FootRoom||!s.Trail.Contains(k))
                problems.Add("blocked-landing-"+k);
            if(!OnPaving(new V(x,y),6,4))problems.Add("bare-landing-"+k);
        }
        if(index==27){
            var homes=s.Buildings.Where(b=>b.Kind==Hall.Dorm&&b.Number<=3).OrderBy(b=>b.Anchor.x).ToArray();
            if(homes.Length!=3||homes.Any(b=>!streetDoors.Contains(b.Cell(m,s.Site))))problems.Add("door-street");
            if(world.Trees(0).Streets.SingleOrDefault(r=>r.Site==s.Site) is {} street){
                int y=m.Point(street.Shore).Y+street.Offset;
                double gap=y-t.Y-pads.Where(p=>homes.Contains(p.b)).Max(p=>p.face.FrontY)-BankStreet.HalfWidth*.5;
                GD.Print($"STREET {tag} offset={street.Offset} gap={gap:F2} bottom={Screen(t.X,y+8).Y:F1}");
                if(gap<6||Screen(t.X,y+8).Y>=805)problems.Add("street-clearance");
                if(!streetRamps.Contains((street.Deck,street.Shore)))problems.Add("street-ramp");
                for(int x=t.X+homes[0].Anchor.x+BankStreet.Turn;x<=t.X+homes[^1].Anchor.x-BankStreet.Turn;x+=4)
                    if(!OnPaving(new V(x,y),0,0)||!m.OpenGround(m.CellAt(x,y)))problems.Add("street-gap-"+x);
            }else problems.Add("missing-street");
            if(ramps.Count!=2)problems.Add("missing-landing");
            else if(homes.Length==3){
                int x=m.Point(ramps.MaxBy(q=>m.Point(q.cell).Y).cell).X-t.X;
                if(x<=homes[1].Anchor.x||x>=homes[2].Anchor.x)problems.Add("landing-outside-gap");
            }
        }
        CheckCourtTrips(s,tag,problems);
        surveyIssues+=crowded.Count+problems.Count;
        var row=new{tag,map=surveySeed,seed=world.Seed,shape=surveyType,cell=surveyCentre,site=s.Site,name=s.Name,look=s.Appearance,
            visitor=surveyVisitor,repair=surveyRepair,gate=world.HasGate(s),
            count=items.Length,direct,selectable,bank=bankDecks.Count,steps=m.Steps.Count,bridges=m.Bridges.Count,
            moved=s.Buildings.Count(b=>(b.X,b.Y)!=Sect.Plot(b.Kind,b.Number)),
            decks=bridgeDecks.Select(b=>new{b.Cell,b.Shore,b.Rails}),trail=s.Trail,
            ramps=ramps.Select(q=>new{q.cell,room=Math.Round(q.room,1)}),
            stage,padPairs,sills=pads.Select(q=>new{kind=q.b.Kind.ToString()+q.b.Number,q.joint,q.wet,q.size}),
            plots=items.Select(p=>new{kind=p.House!.Kind.ToString()+p.House.Number,x=p.House.Anchor.x,y=p.House.Anchor.y,plot=p.House.Cell(m,s.Site)}),land=s.Land.GroupBy(k=>m.Cells[k]).ToDictionary(g=>g.Key,g=>g.Count()),crowded,problems};
        var data=System.Text.Json.JsonSerializer.Serialize(row);
        System.IO.File.WriteAllText(System.IO.Path.Combine(capture,tag+".json"),data);
        GD.Print($"AUDIT {tag} {direct}/{items.Length} ",string.Join(" ",problems.Concat(crowded)));
    }
}
