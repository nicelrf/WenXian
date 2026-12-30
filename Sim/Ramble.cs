using R=WenXian.Sim.RambleAct;

namespace WenXian.Sim;

public sealed partial class World {
    // Save ids are sparse. Index scratch storage by id, but only offer
    // activities that still exist. Reuse the choices across all parties.
    static readonly R[] RambleOptions=Enum.GetValues<R>();
    const int RambleSlots=(int)R.Guard+1;

    static bool RestoreRetiredStop(Outing o){
        // Keep the route, duration and any history already earned in v39.
        // Preserve unknown-id validation. Only retired stops become scenery.
        static bool Retired(R k)=>(byte)k is 17 or 22 or 23 or 24 or 26 or 27;
        if(o.Stops is not {Count:>=1 and <=4} stops)return false;
        bool current=Retired(o.Activity)&&o.Stop>0&&o.Stop<=stops.Count&&stops[o.Stop-1]==o.Activity;
        for(int i=0;i<stops.Count;i++)if(Retired(stops[i])){
            stops[i]=R.View;o.Relic=-1;o.ForgeSect=0;
        }
        if(!current)return false;
        o.Activity=R.View;o.ViewCell=-1;o.Winner=0;o.Scene=null;
        return true;
    }

    bool ValidRamble(Outing o){
        if(o.Host<0||o.Host>Seq||o.Relic< -1||o.Relic>=Laws.Count||o.ForgeSect<0)return false;
        if(o.Stop==0)return o.Stops==null&&o.Memories==null&&Enum.IsDefined(o.Activity);
        if(o.Stops==null||o.Stops.Count!=o.Route.Count||o.Stops.Any(k=>!Enum.IsDefined(k))||
            o.Route.Distinct().Count()!=o.Route.Count||o.Route.Contains(o.Origin)||
            o.Activity!=o.Stops[o.Stop-1]||(o.Memories?.Count??0)!=o.Stop-1||
            o.Memories?.Any(s=>string.IsNullOrWhiteSpace(s)||s.Length>256)==true)return false;
        if(o.Stage!=OutingStage.Pause)return o.Showman==0&&o.Winner==0&&o.ViewCell==-1&&o.Scene==null;
        if(o.SkyRace&&o.Activity!=R.Race||o.Scene is {Length:>32})return false;
        bool contest=o.Activity is R.Chess or R.Chase or R.Skim or R.Race or R.Spell;
        if(contest?!o.Members.Contains(o.Winner):o.Winner!=0&&
            (o.Activity!=R.Fish||o.Winner!=o.Showman))return false;
        if(o.Activity is R.Skim or R.Splash or R.Fish or R.Shade or R.Flowers&&o.ViewCell<0)return false;
        return o.Members.Contains(o.Showman)&&
            o.PauseStart>=0&&o.PauseStart<=Tick&&o.Deadline>Tick&&
            (o.Deadline-o.PauseStart==Month||o.Deadline-o.PauseStart==2*Month)&&
            o.ViewCell>=-1&&o.ViewCell<Maps[Area[o.Origin]].Cells.Length&&
            o.Members.All(id=>Get(id) is {} a&&a.Since==o.PauseStart);
    }
    static void PlanRambleLeg(Outing o){
        o.Activity=o.Stops![o.Stop-1];
        o.PauseStart=0;o.SkyRace=false;o.Scene=null;o.Showman=o.Winner=0;o.ViewCell=-1;
    }
    // A route is drawn only once, after everyone arrives. Existing tastes
    // (including the user's personality / nature mix) drive both the distance
    // and the activity. The party leader has a second vote.
    double RambleVotes(Outing o,Span<double> votes){
        votes.Clear();
        double wander=0;
        Span<int> axes=stackalloc int[8];
        var guide=Get(o.Leader)!;
        foreach(int id in o.Members){
            var p=Get(id)!;int weight=id==o.Leader?2:1;
            DecisionAxes(p,axes);
            var n=p.Temper;
            bool close=p!=guide&&(Friendly(p,guide)||IsCloseFriend(p,guide.Id));
            wander+=weight*(Disposition(p,Work.Wander)+(p.Goal==1?18:0)+(close?7:0)-p.Fatigue*35);
            foreach(var k in RambleOptions){
                var (axis,motive)=k switch{
                    R.Talk or R.Poetry=>(7,(n.Candor+n.Social)/2),
                    R.Tea or R.Qin or R.Wine or R.Picnic=>(6,(n.Social+n.Trust+n.Giving)/3),
                    R.Shade or R.Fish=>(2,(n.Prudence+100-n.Drive)/2),
                    R.Flowers or R.Paint=>(6,(n.Curiosity+100-n.Authority)/2),
                    R.View or R.Stars=>(0,(n.Curiosity+n.Independence)/2),
                    R.Chase or R.Skim or R.Splash=>(3,(n.Social+n.Courage+100-n.Discipline)/3),
                    R.Race or R.Spell=>(3,(n.Courage+2*n.Drive)/3),
                    R.Chess=>(4,(n.Curiosity+n.Drive+n.Discipline)/3),
                    R.Sense=>(1,n.Score(Work.Explore)),
                    R.Arts=>(5,n.Score(Work.Learn)),
                    R.Guard=>(7,(n.Loyalty+n.Giving)/2),
                    _=>(0,n.Score(Work.Meditate))
                };
                double value=BlendNature(axes[axis],motive);
                if(close&&k is R.Picnic or R.Wine or R.Tea or R.Guard or R.Splash)value+=20;
                if(p.Stress>55&&k is R.Cultivate or R.Shade or R.Qin or R.Flowers)value+=24;
                if(p.Goal==3&&k is R.Talk or R.Arts||p.Goal==0&&k==R.Cultivate)value+=20;
                double interest=Math.Clamp(value,10,130)/50;
                votes[(int)k]+=weight*interest*interest;
            }
        }
        return Math.Clamp(wander/(o.Members.Count+1),5,90);
    }

    readonly record struct RamblePlace(int Water,int Wood,int Peak,int Room);
    RamblePlace SurveyRamble(int map,int cell){
        var m=Maps[map];
        int water=-1,wood=-1,peak=-1,room=0;
        for(int d=0;d<8;d++){
            int c=m.Adjacent(cell,d);if(c<0)continue;
            switch((Ground)m.Cells[c]){
                case Ground.Sea:if(!m.Bridges.Contains(c))water=c;break;
                case Ground.Wood:wood=c;break;
                case Ground.Peak:peak=c;break;
                case Ground.Grass:case Ground.Valley:room++;break;
            }
        }
        return new(water,wood,peak,room);
    }
    static bool SuitablePlace(R kind,RamblePlace spot)=>kind switch{
        R.Skim or R.Splash or R.Fish=>spot.Water>=0,
        R.Flowers or R.Shade=>spot.Wood>=0,
        R.Race or R.Chase or R.Spell=>spot.Room>=4,
        _=>true
    };
    bool CanPrepare(Actor p)=>p.Rank<4&&(p.Rank!=3||p.Roots==31)&&p.Mind.Bias[(int)Work.Retreat]!=2&&
        p.Mind.Ready[(int)Work.Retreat]<=Tick&&p.Mind.Again[(int)Work.Retreat]<=Tick&&
        (p.Rank==0&&CanAffordPills(p)&&p.End>Tick+Month+RefiningTicks||
         p.Xp+Rate(p)/12>=Need(p)&&p.Retry<=Tick&&p.End>Tick+Month+RetreatTicks(p));
    bool CanDemonstrate(Actor p,R k)=>k switch {
        R.Spell=>p.Path==Discipline.Spell&&p.Arts.Count>0&&p.Spirit>=1,
        R.Guard=>CanPrepare(p),R.Arts=>p.Arts.Count>0,
        _=>true
    };
    // Sampling nearby sites avoids scanning mountains, sects, or the full
    // population while a large number of parties prepare to leave.
    bool ChooseScenery(Outing o){
        int map=Area[o.Origin],radius=Math.Min(8,I("radius"));
        var m=Maps[map];int start=Cell(o.Origin);
        Span<double> votes=stackalloc double[RambleSlots];
        double eagerness=RambleVotes(o,votes);
        int count=2+(Chance(eagerness)?1:0)+(Chance(eagerness*.45)?1:0);
        o.Stops=new(count);
        foreach(var k in RambleOptions){
            bool can=false;
            foreach(int id in o.Members)if(CanDemonstrate(Get(id)!,k)){can=true;break;}
            if(!can)votes[(int)k]=0;
        }
        var grid=Houses(map);
        Span<int> places=stackalloc int[RambleSlots];
        Span<double> quality=stackalloc double[RambleSlots],weights=stackalloc double[RambleSlots];
        for(int leg=0;leg<count;leg++){
            bool final=leg==count-1;
            places.Fill(-1);quality.Clear();
            bool found=false;
            for(int i=0;i<42||!found&&i<50;i++){
                int c;
                if(i<42){
                    int dx=Pick(2*radius+1)-radius,dy=Pick(2*radius+1)-radius;
                    if(dx*dx+dy*dy>radius*radius||Math.Abs(dx)+Math.Abs(dy)<3||
                        (uint)(start%m.Width+dx)>=m.Width)continue;
                    c=start+dx+dy*m.Width;
                }else c=m.Adjacent(start,i-42);
                if(!AvailableClearing(o,map,start,c)||grid!=null&&!grid.HasWayOut(m,c))continue;
                found=true;
                var spot=SurveyRamble(map,c);
                double qi=m.Qi(c,Tick);
                double basis=1+spot.Room*.12+(m.ClearPatch(start,c)?2:0)+Pick(20)*.05;
                foreach(var k in RambleOptions){
                    int j=(int)k;
                    if(votes[j]==0)continue;
                    if(k==R.Guard&&!final||!SuitablePlace(k,spot))continue;
                    double score=basis+(k switch{
                        R.Guard or R.Cultivate or R.Sense=>qi*3,
                        R.View or R.Paint or R.Poetry=>spot.Water>=0||spot.Peak>=0?4:0,
                        R.Picnic or R.Qin or R.Tea=>spot.Water>=0||spot.Wood>=0?2:0,
                        _=>0
                    });
                    if(score>quality[j]){quality[j]=score;places[j]=c;}
                }
            }
            if(votes[(int)R.Talk]>0&&FindRambleHost(o,m,start,radius))
                places[(int)R.Talk]=Cell(Get(o.Host)!.Site);
            double sum=0;
            foreach(var k in RambleOptions){
                int j=(int)k;
                int importance=k switch{
                    R.Guard=>12,
                    R.Spell=>8,R.Arts=>4,
                    R.Splash or R.Fish or R.Skim or R.Flowers or R.Shade=>3,
                    R.Talk when o.Host>0=>18,R.Cultivate or R.Talk=>2,_=>1
                };
                weights[j]=places[j]<0?0:votes[j]*importance;
                sum+=weights[j];
            }
            int best=-1;var choice=R.Talk;
            if(sum>0){
                double ticket=sum*Pick(1000000)/1000000d;
                foreach(var k in RambleOptions)if((ticket-=weights[(int)k])<0){choice=k;best=places[(int)k];break;}
            }
            if(best<0)break;
            votes[(int)choice]=0;
            if(choice!=R.Talk&&votes[(int)R.Talk]>0)o.Host=0;
            o.Stops.Add(choice);o.Route.Add(Locate(map,best));start=best;
        }
        if(o.Route.Count==0)return false;
        o.Destination=o.Route[^1];return true;
    }
    bool AvailableClearing(Outing o,int map,int start,int cell){
        var m=Maps[map];
        if(cell==start||!m.OpenGround(cell)||
            m.Addresses.TryGetValue(cell,out int id)&&(id==o.Origin||o.Route.Contains(id)))return false;
        var (x,y)=m.Point(cell);
        return PartyLeisure(o,map,x,y)&&m.Connected(start,cell);
    }

    bool FindRambleHost(Outing o,Region m,int start,int radius){
        int map=Area[o.Origin],reach=Math.Min(radius,Sense(Get(o.Leader)!));
        bool Near(int site)=>Area[site]==map&&m.DistanceSquared(start,Cell(site))<=reach*reach&&
            AvailableClearing(o,map,start,Cell(site));
        bool Host(int id){
            if(Get(id) is not {} friend||!CanRecognize(Get(o.Leader)!,friend)||MemberOf(friend) is not {} home||
                !AtSect(friend,home)||!Near(friend.Site)||!CanHost(o,friend))return false;
            o.Host=id;return true;
        }
        // Consider only known contacts in reach of the party.
        foreach(int id in o.Members){
            var p=Get(id)!;
            if(Host(p.Friend)||Host(p.Teacher))return true;
            int probes=0;
            foreach(var pair in p.Links){
                if(++probes>8)break;
                if(pair.Value.Like>20&&Host(pair.Key))return true;
            }
        }
        return false;
    }
    bool CanHost(Outing o,Actor p)=>!o.Members.Contains(p.Id)&&OutingFree(p)&&p.Act is Work.Rest or Work.Meditate&&
        !Solitary(p)&&!Shuns(p,o.Leader)&&!Shuns(Get(o.Leader)!,p.Id)&&Receptive(p,Work.Talk);
}
