using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    sealed partial class Flagstones {
        // Look up the submitted triangles, independent of the wider
        // planting mask. Ignore the translucent edging shadow.
        public bool UnderFoot(Vector2 foot){
            for(int i=0;i<indices.Count;i+=3){
                if(colors[indices[i]].A<1)continue;
                var a=points[indices[i]];var b=points[indices[i+1]];var c=points[indices[i+2]];
                if(Math.Abs((b-a).Cross(c-a))<.01f)continue;
                float u=(b-a).Cross(foot-a),v=(c-b).Cross(foot-b),w=(a-c).Cross(foot-c);
                if(u>=-.01f&&v>=-.01f&&w>=-.01f||u<=.01f&&v<=.01f&&w<=.01f)return true;
            }
            return false;
        }
    }
    // Capture the live crossing before the next survey replaces this
    // isolated world. Do not position or pose the visitor by hand.
    void WalkAcrossStreet(Sect s){
        var m=world.Maps[0];
        var street=world.Trees(0).Streets.Single(r=>r.Site==s.Site);
        var leader=world.Get(s.Leader)!;
        leader.Act=Work.Calm;leader.Until=world.Tick+World.Year;
        var p=world.Spawn(world.Locate(0,street.Doors[0]));
        Expect(world.Send(p,world.Locate(0,street.Doors[^1]),true,out string error),"walk across row "+error);
        var (x,y)=m.Point(street.Doors[1]);
        long until=p.Until+World.Month;
        while(p.Moving&&world.Tick<until){
            var foot=world.MotionAt(p);
            if(Math.Abs(foot.X-x)<=2&&Math.Abs(foot.Y-y-street.Offset)<=4){
                GD.Print($"STREET CROSSING foot=({foot.X},{foot.Y}) middle=({x},{y})");
                return;
            }
            world.Advance(1);
        }
        throw new Exception("visitor missed the street in front of the middle room");
    }

    // T27 has three distinct dorms on the far bank. Each trip starts from
    // the same saved layout. Never change the survey, its RNG or its actors.
    void CheckCourtTrips(Sect s,string tag,List<string> problems){
        if(tag!="T27")return;
        var saved=Storage.Encode(world);
        var dorms=s.Buildings.Where(b=>b.Kind==Hall.Dorm&&b.Number<=3).OrderBy(b=>b.Number).ToArray();
        if(dorms.Length!=3){problems.Add("walk-missing-dorms");return;}
        var main=s.Buildings.Single(b=>b.Kind==Hall.Main);
        for(int i=0;i<3;i++){
            Trip(main,dorms[i],true);
            Trip(dorms[i],dorms[(i+1)%3],false);
        }

        void Trip(Building from,Building to,bool crossing){
            var copy=Storage.Decode(saved,rules);
            var m=copy.Maps[0];var site=copy.Sites[s.Site];
            int start=from.Cell(m,s.Site),end=to.Cell(m,s.Site);
            string id=$"{from.Kind}{from.Number}-{to.Kind}{to.Number}";
            void Fail(string why){
                problems.Add("walk-"+id);
                GD.Print($"TRIP {tag} {id} FAIL {why}");
            }
            // Keep the host from volunteering to extend the yard mid-test.
            if(copy.Get(s.Leader) is {} leader){
                leader.Act=Work.Calm;leader.Until=copy.Tick+World.Year;
            }
            int destination=copy.Locate(0,end);
            var p=copy.Spawn(copy.Locate(0,start));
            bool resident=crossing&&to.Number==1;
            if(resident&&(!copy.Admit(copy.Sects[s.Site],p)||p.Home!=destination||copy.IndoorAt(p)!=null)){
                Fail("resident assignment");return;
            }
            bool AtDoor(Building room){
                var foot=copy.MotionAt(p);var (dx,dy)=room.Anchor;
                double x=site.X+dx,y=site.Y+dy+6;
                int cell=m.CellAt(foot.X,foot.Y),door=m.CellAt(x,y);
                return m.Land(cell)&&m.Land(door)&&m.ClearPatch(cell,door)&&
                    Math.Pow(foot.X-x,2)+4*Math.Pow(foot.Y-y,2)<=34*34&&
                    copy.GroundClear(0,foot.X,foot.Y,x,y);
            }
            if(!AtDoor(from)){Fail("origin outside doorway");return;}
            if(!copy.Send(p,destination,true,out string error)){Fail(error);return;}
            if(p.Mode!=Way.Field||p.AirStep>=0||p.Footpath is not {} path||!copy.ValidFootpath(m,p)){
                Fail("no valid ground route");return;
            }
            var visited=new HashSet<int>();
            var road=copy.Trees(0).Streets.Single(r=>r.Site==s.Site);
            int laneY=m.Point(road.Shore).Y+road.Offset;
            int samples=0,middle=0,steps=0,off=0;
            var through=from==dorms[0]&&to==dorms[1];
            var otherPads=dorms.Where(b=>b!=from&&b!=to).Select(b=>CourtPlinth.Wide(s.Appearance,b)).ToArray();
            bool resumed=false;
            int landing=-1,previous=start;
            long begin=copy.Tick,deadline=p.Until+2*World.Month;
            while(p.Moving&&copy.Tick<deadline){
                var foot=copy.MotionAt(p);
                int k=m.CellAt(foot.X,foot.Y);
                if(foot.Y>=laneY-road.Offset+22){
                    steps++;
                    if(!flagstones.UnderFoot(Screen((float)foot.X,(float)foot.Y))){
                        if(off++==0)GD.Print($"MISSTEP {id} {foot.X:F1},{foot.Y:F1}");
                    }
                }
                if(Math.Abs(foot.Y-laneY)<=5){
                    samples++;
                    if(Math.Abs(foot.X-site.X-dorms[2].Anchor.x)<=12)middle++;
                }
                if((!crossing||landing>=0)&&otherPads.Any(pad=>pad.Clearance(foot.X-site.X,foot.Y-site.Y)<0)){
                    Fail($"walked onto unrelated plinth at {foot.X},{foot.Y}");return;
                }
                if(foot.Airborne||p.Mode!=Way.Field||p.AirStep>=0||p.Water!=null||!m.Land(k)||
                   !copy.GroundClear(0,foot.X,foot.Y,foot.X,foot.Y)){
                    Fail($"invalid foot at {k} tick {copy.Tick}");return;
                }
                if(m.Bridges.Contains(previous)&&!m.Bridges.Contains(k)){
                    landing=k;
                    if(!m.OpenGround(k)||m.BridgeLanding(previous)!=k||m.OccupiedPlots.Contains(k)){
                        Fail($"missed open landing at {previous}->{k}");return;
                    }
                }
                previous=k;
                if(m.Bridges.Contains(k)&&visited.Add(k)&&!resumed){
                    int idBefore=p.Id;
                    copy=Storage.Decode(Storage.Encode(copy),rules);p=copy.Get(idBefore)!;m=copy.Maps[0];
                    if(!copy.ValidFootpath(m,p)||copy.MotionAt(p)!=foot){Fail("changed foot after reload");return;}
                    resumed=true;
                }
                copy.Advance(1);
            }
            GD.Print($"TRIP {tag} {id} ticks={copy.Tick-begin} paving={steps-off}/{steps} street={samples} middle={middle} path={string.Join(",",path)} bridge={string.Join(",",visited)} landing={landing} reload={resumed}");
            if(off!=0)Fail("off the paving");
            if(samples==0||through&&middle==0)Fail("missed the front lane");
            if(p.Moving||p.Site!=destination||!AtDoor(to)){Fail("did not reach doorway");return;}
            if(path.Any(m.Bridges.Contains)!=crossing||(visited.Count>0)!=crossing||(landing>=0)!=crossing)
                Fail(crossing?"missed bridge":"unnecessary crossing");
            if(!resident){
                if(copy.IndoorAt(p)!=null)Fail("visitor admitted as resident");
                return;
            }
            var inside=copy.IndoorAt(p);var seat=copy.Where(p);
            if(inside is not {} room||room.Room!=copy.Residence(p)||!copy.InteriorBase(room).Contains(seat.X,seat.Y)){
                Fail("resident not inside assigned room");return;
            }
            if(!copy.Send(p,s.Site,true,out error)||copy.IndoorAt(p)!=null||!AtDoor(to)||p.Mode!=Way.Field){
                Fail("exit from assigned room "+error);return;
            }
            deadline=p.Until+2*World.Month;
            while(p.Moving&&copy.Tick<deadline)copy.Advance(1);
            if(p.Site!=s.Site||p.Moving||!AtDoor(main)||copy.IndoorAt(p)!=null)Fail("return to hall");
            else GD.Print($"TRIP {tag} resident enters dorm, exits and returns to hall on foot");
        }
    }
}
