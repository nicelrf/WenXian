using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // An address can have many occupants. Allocate individual footprints
    // after route interpolation and before depth sorting, shadows and picking.
    // Bins have exactly the size of a footprint, so at most one foot fits.
    readonly Dictionary<(int,int),V> occupiedFeet=[];
    readonly Dictionary<(int,int),int> nextFoot=[];
    readonly List<int> displaced=[];
    readonly List<V> outward=[],scattered=[];
    float footWidth,footDepth;
    (int,int) FootBin(V v)=>((int)Math.Floor(v.X/footWidth),(int)Math.Floor(v.Y/footDepth));
    bool Vacant(V v){
        var (x,y)=FootBin(v);
        for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)
            if(occupiedFeet.TryGetValue((i,j),out var p)&&Math.Abs(v.X-p.X)<footWidth&&Math.Abs(v.Y-p.Y)<footDepth)return false;
        return true;
    }
    bool ObstructsMarket(V v,bool waiting){
        foreach(var at in pitches){
            float dx=Math.Abs(at.X-v.X);
            if(Math.Abs(at.X+at.Side*2.784f-v.X)<21&&Math.Abs(v.Y-at.Y+(at.North?8:-8))<12)return true;
            if(waiting&&Math.Min(dx,Math.Abs(at.Bay-v.X))<=FairCounter.Pitch/2&&Math.Abs(at.Middle-v.Y)<FairCounter.Lane*1.5f)return true;
        }
        return false;
    }
    void AddRing(){
        int n=1+(int)Math.Sqrt(outward.Count)/2;
        outward.Add(new(-n,0));outward.Add(new(n,0));
        outward.Add(new(0,-n));outward.Add(new(0,n));
        for(int i=1;i<=n;i++)for(int sign=-1;sign<=1;sign+=2){
            outward.Add(new(sign*n,-i));outward.Add(new(sign*n,i));
            if(i<n){outward.Add(new(-i,sign*n));outward.Add(new(i,sign*n));}
        }
    }
    V Offset(int k,bool crowd){
        if(crowd){
            if(k==outward.Count)AddRing();
            return outward[k]*new V(footWidth+.5f,footDepth+.5f);
        }
        // Deterministic spiral breaks up the ranks of an arriving crowd.
        // Discard any candidate whose footprint would touch a neighbour.
        if(k==scattered.Count){
            float angle=k*2.3999632f;
            scattered.Add(new V(MathF.Cos(angle),MathF.Sin(angle))*MathF.Sqrt(1.15f+.43f*k));
        }
        return scattered[k]*new V(footWidth+.5f,footDepth+.5f);
    }
    // Prefer an open view when separating visitors after the trees return
    // on a closed fairground. In thick woods ground safety takes precedence.
    bool UnderCanopy(Region m,int cell,V v){
        var trees=world.Trees(current);
        for(int y=Math.Max(0,cell/m.Width-2);y<=Math.Min(m.Height-1,cell/m.Width+5);y++)
        for(int x=Math.Max(0,cell%m.Width-2);x<=Math.Min(m.Width-1,cell%m.Width+5);x++){
            if(!trees.TryGet(y*m.Width+x,out var tree)||tree.Y<v.Y||Math.Abs(tree.X-v.X)>88*tree.Scale)continue;
            // Test the canopy silhouette at head and chest level. A broad
            // bounding box can otherwise hide every valid spot in a grove.
            var sprite=art.Trees[tree.Species];
            V delta=v-new V(tree.X,tree.Y);
            if(art.Solid(sprite,(delta-new V(0,19))/tree.Scale)||
                art.Solid(sprite,(delta-new V(0,11))/tree.Scale))return true;
        }
        return false;
    }
    V FindFoot(Actor a,V origin,bool flying){
        var m=world.Maps[current];
        bool wet=Swimmer(a)!=null,waiting=!a.Moving&&!formation.ContainsKey(a.Id);
        bool leisure=waiting&&(a.Act==Work.Meditate||a.Pastime is Pastime.Play or Pastime.Chat or Pastime.Breathe||
            a.Party is {Kind:OutingKind.Ramble,Stage:OutingStage.Pause});
        int cell=m.CellAt(origin.X,origin.Y);
        if(world.Wild&&!flying&&!wet&&!m.Land(cell))return origin;
        // Identical destinations resume their search at the first untried
        // offset. A crowd at one gate must not rescan the whole queue per head.
        var key=((int)MathF.Round(origin.X*4),(int)MathF.Round(origin.Y*4));
        int start=nextFoot.GetValueOrDefault(key);
        int limit=Math.Max(168,agents.Count*5);
        V? shaded=null;
        for(int k=start;k<limit;k++){
            if(shaded.HasValue&&k-start>=120)return shaded.Value;
            V p=origin+Offset(k,agents.Count>=1200);
            if(!Vacant(p))continue;
            if(world.Wild&&!flying){
                int c=m.CellAt(p.X,p.Y);
                if(wet){if((uint)c>=m.Cells.Length||m.Cells[c]!=0)continue;}
                else if(!m.Land(c)||ObstructsMarket(p,waiting)||!OpenExchange(origin,p))continue;
                else if(leisure&&!world.AllowsLeisure(a,current,p.X,p.Y))continue;
                else if(waiting&&agents.Count<1200&&UnderCanopy(m,c,p)){shaded??=p;continue;}
            }
            nextFoot[key]=k+1;
            return p;
        }
        if(shaded.HasValue)return shaded.Value;
        // An island or a bridge can be too small to separate everyone.
        // Keep the original feet when the local ground is full.
        if(world.Wild&&!flying){nextFoot[key]=limit;return origin;}
        for(int k=0;;k++){
            V p=origin+Offset(k,agents.Count>=1200);
            if(Vacant(p)&&!ObstructsMarket(p,waiting))return p;
        }
    }
    void SeparatePeople(){
        occupiedFeet.Clear();nextFoot.Clear();displaced.Clear();
        gatheringSpots.Clear();triedSpots.Clear();
        bool dense=agents.Count>=1200;
        float scale=zoom<.34f?1:PersonSize/(.696f*zoom);
        footWidth=dense?19.5f:21.5f*scale;
        footDepth=dense?14f:(FairCounter.Lane-.5f)*scale;
        V centre=new(720,450);
        if(dotsOnly)return;
        // At atlas scale the entire footprint is below one screen pixel.
        // Pick map dots at their actual positions, without walking the house
        // grid and tree canopy to decide which shoulder a model stands on.
        if(zoom*footWidth<1&&!placing&&selected==0){
            bool dots=true;
            foreach(var item in agents)if(!Distant(item.a)){dots=false;break;}
            if(dots)return;
        }
        // The simulation has already checked the whole swept segment. A
        // travelling crowd needs no second spatial index for the same people.
        bool allCommitted=true;
        foreach(var (_,a,_,_) in agents){
            if((!a.Moving&&(agents.Count<400||a.Party?.Stage!=OutingStage.Pause))||!world.WalkingNow(a)){
                allCommitted=false;break;
            }
        }
        if(allCommitted){
            foreach(var (v,a,_,_) in agents)if(a.Id==selected||placing&&a.Id==lastArrival)focusFoot=v;
            return;
        }
        // Reserve each seated group before passing feet can dislodge it.
        // Market furniture is still excluded by ObstructsMarket.
        PlaceGatherings();
        // Tables are fixed. Next protect action poses, then stationary
        // people, then traffic. Reserve clear positions before seeking gaps.
        for(int pass=0;pass<4;pass++){
          for(int i=0;i<agents.Count;i++){
            var (v,a,_,flying)=agents[i];
            if(flying||WatchingInside(a))continue; // Indoor and airborne seats share no ground with the street.
            // A stopped traveller can still have a committed collision step.
            // Use the group seat first, without writing to the route or step.
            if(gatheringSpots.Count!=0&&a.Party is {} o&&gatheringSpots.TryGetValue(o,out var group)){
                if(pass==0){
                    V foot=group+SpotOffset(o.Activity,GuestNumber(o,a.Id),o.Members.Count);
                    agents[i]=(Screen(foot.X,foot.Y),a,a.Facing,false);
                }
                continue;
            }
            // Keep the drawn foot aligned with collision, including manual
            // steps, which update the actor directly without a WalkingStep.
            if(world.WalkingNow(a)||world.IsPossessed(a)&&!a.Child||meetCast.Count!=0&&meetCast.ContainsKey(a.Id)||
               formation.TryGetValue(a.Id,out var fighter)&&fighter.Body!=null){
                if(pass==0)occupiedFeet[FootBin((v-centre)/zoom+camera)]=(v-centre)/zoom+camera;
                continue;
            }
            int priority=sellers.ContainsKey(a.Id)?0:
                formation.ContainsKey(a.Id)||a.Rescue!=null||a.Rescuing!=0?1:a.Moving||flying?3:2;
            if(priority!=pass)continue;
            V origin=(v-centre)/zoom+camera;
            bool shade=false;
            if(priority==2&&!dense&&world.Wild&&locals[a.Site]>1&&!a.BusyField&&
               (a.Act==Work.Rest||a.Party?.Stage==OutingStage.Pause)){
                var m=world.Maps[current];int c=m.CellAt(origin.X,origin.Y);
                shade=c>=0&&UnderCanopy(m,c,origin);
            }
            if(priority==2&&streets.ContainsKey(a.Site)&&!sentries.ContainsKey(a.Id)&&!marchers.ContainsKey(a.Id)&&
               Browse(a,out var position,out var facing)){
                occupiedFeet[FootBin(position)]=position;
                agents[i]=(Screen(position.X,position.Y),a,facing,flying);
                continue;
            }
            if(shade||!Vacant(origin)||priority>=2&&!flying&&ObstructsMarket(origin,priority==2)){
                displaced.Add(i);continue;
            }
            occupiedFeet[FootBin(origin)]=origin;
          }
        }
        foreach(int i in displaced){
            var (v,a,side,flying)=agents[i];
            V origin=(v-centre)/zoom+camera;
            V at=FindFoot(a,origin,flying);
            occupiedFeet[FootBin(at)]=at;
            agents[i]=(Screen(at.X,at.Y),a,side,flying);
        }
        for(int i=agents.Count-1;i>=0;i--){
            var (v,a,_,_)=agents[i];
            if(a.Id==selected||placing&&a.Id==lastArrival)focusFoot=v;
            if(v.X<ViewLeft-180||v.Y<ViewTop-40||v.X>ViewRight+180||v.Y>ViewBottom+200){
                agents[i]=agents[^1];agents.RemoveAt(agents.Count-1);
            }
        }
    }
}
