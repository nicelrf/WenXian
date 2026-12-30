namespace WenXian.Sim;

public sealed partial class World {
    // Count local adults, including wanderers, but never draw support from
    // another world. An unfinished charter competes for the same recruits.
    internal bool NeedsCourt(int map){
        if(IsGreatWild(map))return false;
        int support=I("sectSupport"),courts=0,open=0;
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=map)continue;
            courts++;
            if(s.Declining||s.Leader==0)continue;
            int beds=0;
            foreach(var room in s.Buildings)if(room.Kind==Hall.Dorm)beds+=room.Beds-room.Residents.Count;
            if(I("disciples")>0)beds=Math.Min(beds,Math.Max(0,I("disciples")-s.Disciples));
            // Only count immediate vacancies up to one founding dorm.
            open+=Math.Min(20,beds);
        }
        foreach(var f in Funds)if(Area[f.Site]==map){courts++;open+=20;}
        if(courts==0)return true;
        int adults=0,free=0;
        foreach(var a in People){
            if(a.Child||a.End<=Tick||a.InRealm||OnMap(a)!=map)continue;
            adults++;
            if(MemberOf(a)==null&&a.LeftSectUntil<=Tick)free++;
        }
        return adults/support>courts&&free>=Math.Min(20,support)+open;
    }
    internal bool FoundingMotive(Actor p){
        var n=BehaviorNature(p);
        bool teacher=p.Pupils.Any(id=>Get(id) is {} q&&MemberOf(q)==null);
        if(p.Goal!=3&&p.Aim!=Aspiration.FoundCourt&&!teacher&&
           !HasBehaviorNature(p,"进取")&&!(n.Drive>60&&n.Authority>60))return false;
        if(p.Available>=1000)return true;
        // Fundraising is an invitation to actual supporters. No money is
        // taken from them here. They still decide individually in Council.
        long backing=p.Available;
        foreach(int id in p.Links.Keys){
            if(Get(id) is not {} q||q==p||q.Child||q.End<=Tick||!Friendly(p,q)||
               IsPossessed(q)||!CanMessage(p,q.Site))continue;
            backing+=q.Available/3;
            if(backing>=1000)return true;
        }
        return false;
    }
    int NearestCourtSquared(int map,int cell,Fund? own=null,Sect? moving=null){
        var m=Maps[map];int nearest=int.MaxValue;
        foreach(var s in Sects.Values)if(s!=moving&&Area[s.Site]==map)
            nearest=Math.Min(nearest,m.DistanceSquared(Cell(s.Site),cell));
        foreach(var f in Funds)if(f!=own&&Area[f.Site]==map)
            nearest=Math.Min(nearest,m.DistanceSquared(Cell(f.Site),cell));
        return nearest;
    }
    internal bool FoundingRoom(int map,int cell,Fund? own=null,Sect? moving=null){
        if(IsGreatWild(map))return false;
        int gap=I("sectSpacing");
        return NearestCourtSquared(map,cell,own,moving)>=gap*gap;
    }
    internal int CourtReach(Sect s){
        // A full roster cannot annex the buffer just because the neighbouring
        // court is still raising funds. Preserve the initial ten-cell grant.
        int nearest=NearestCourtSquared(Area[s.Site],Cell(s.Site),moving:s);
        int share=Math.Max(10,((int)Math.Sqrt(nearest)-4)/2);
        return Math.Min(share,Math.Min(I("sectReach"),10+s.Roster.Count));
    }
    bool FreeCourtSquare(int map,int cell,Sect? moving=null){
        foreach(var s in Sects.Values)
            if(s!=moving&&Area[s.Site]==map&&s.Land.TouchesSquare(Maps[map],cell,10))return false;
        return true;
    }
    // Compare locations the founder has explored or can currently sense.
    // Survey without creating persistent addresses for rejected locations.
    internal int ChooseCourtSite(Actor p,Fund? own=null){
        if(IsGreatWild(Area[p.Site]))return -1;
        int map=Area[p.Site],start=Cell(p.Site),sense=Sense(p),gap=I("sectSpacing");
        var m=Maps[map];
        var ranked=new List<(int cell,int nearest,int distance)>();
        void Offer(int k){
            if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||m.Steps.Contains(k))return;
            int nearest=NearestCourtSquared(map,k,own);
            if(nearest<gap*gap)return;
            ranked.Add((k,nearest,m.DistanceSquared(start,k)));
        }
        Offer(start);
        foreach(var note in p.Sights.Values)if(note.Map==map&&note.Cell!=start)Offer(note.Cell);
        int stride=Math.Max(1,sense/12);
        for(int y=-sense;y<=sense;y+=stride)for(int x=-sense;x<=sense;x+=stride){
            int col=start%m.Width+x,row=start/m.Width+y;
            if((uint)col>=m.Width||(uint)row>=m.Height||x*x+y*y>sense*sense)continue;
            Offer(col+row*m.Width);
        }
        ranked.Sort((a,b)=>{
            int order=b.nearest.CompareTo(a.nearest);
            if(order==0)order=a.distance.CompareTo(b.distance);
            return order!=0?order:a.cell.CompareTo(b.cell);
        });
        int from=ActualCell(p);
        if(from<0)return -1;
        var houses=Houses(map);
        if(houses!=null)from=houses.Approach(m,from,p.X,p.Y,true);
        if(!m.Land(from))return -1;
        int last=-1;
        foreach(var (k,_,_) in ranked){
            if(last==k)continue;
            last=k;
            if(!m.Connected(from,k))continue;
            // Leave the whole starting square clear of existing deeds.
            if(!FreeCourtSquare(map,k))continue;
            if(m.Addresses.TryGetValue(k,out int known)&&People.Any(q=>q.BuildingUntil>0&&q.Site==known))continue;
            var (px,py)=m.Point(k);
            if(houses!=null&&houses.Approach(m,k,px,py,false)!=k)continue;
            if(from!=k&&landSearch.Find(m,from,k,0,Math.Max(512,8*(int)Math.Sqrt(m.DistanceSquared(from,k))),houses)==null)continue;
            bool Clear(Hall kind){
                var (u,v)=Sect.Plot(kind,1);
                if((uint)(k%m.Width+u)>=m.Width||(uint)(k/m.Width+v)>=m.Height)return false;
                int c=k+u+v*m.Width;
                return m.OpenGround(c)&&!m.OccupiedPlots.Contains(c)&&m.Connected(k,c);
            }
            if(!Clear(Hall.Store)||!Clear(Hall.Dorm))continue;
            return Locate(map,k);
        }
        return -1;
    }
}
