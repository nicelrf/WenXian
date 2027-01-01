namespace WenXian.Sim;

public sealed partial class World {
    const string PrivateLeisure = "此处是私人领地，请另择地方";

    readonly Parcels.Coverage courtLand=new();
    // This is an existence query. Membership, joint ownership and personal
    // permits are checked against the actual current title, never the union.
    bool HasCourtLand(int map,int cell){
        if(Sects.Count<8){
            foreach(var s in Sects.Values)if(Area[s.Site]==map&&s.Land.Contains(cell))return true;
            return false;
        }
        if(courtLand.Courts!=Sects.Count){
            courtLand.Clear();
            foreach(var s in Sects.Values)courtLand.Add(Area[s.Site],s.Land);
            courtLand.Courts=Sects.Count;
        }
        return courtLand.Contains(map,cell);
    }

    // Check the actual ground. A person's travel address can still point to
    // a different tile when they are standing beside a door or a companion.
    public bool AllowsLeisure(Actor p,int map,double x,double y)=>
        p.InRealm||!InPassage(map,x,y)&&AllowsPrivateGround(p,map,x,y);
    bool AllowsPrivateGround(Actor p,int map,double x,double y){
        if(!Wild||p.InRealm)return true;
        var m=Maps[map];
        int cell=m.CellAt(x,y);
        if(cell<0)return false;
        if(HasCourtLand(map,cell)){
            var member=MemberOf(p);
            if(member==null&&p.Child&&Get(p.Guardian) is {} guardian&&Area[guardian.Site]==map)
                member=MemberOf(guardian);
            // A jointly held plot is available to members of either owner.
            if(member==null||Area[member.Site]!=map||!member.Land.Contains(cell))return false;
        }
        if(Caves.Count==0||!Passages(map).NearHomes.Contains(cell))return true;
        int col=cell%m.Width,row=cell/m.Width;
        for(int v=Math.Max(0,row-2);v<=Math.Min(m.Height-1,row+2);v++)
        for(int u=Math.Max(0,col-2);u<=Math.Min(m.Width-1,col+2);u++){
            if(!m.Addresses.TryGetValue(u+v*m.Width,out int site)||
                !Caves.TryGetValue(site,out var cave)||cave.Empty)continue;
            var door=Sites[site];
            // The entrance includes the steps and the small strip in front.
            if(Math.Abs(x-door.X)<=48&&y>=door.Y-18&&y<=door.Y+12+7*(cave.Level+1)&&!CaveAccess(p,cave))
                return false;
        }
        return true;
    }

    bool CanMeditateHere(Actor p){
        if(!Wild||p.InRealm)return true;
        if(p.Child&&Get(p.Guardian) is {} guardian){
            if(IndoorAt(guardian) is {} lodging){
                if(lodging.Room==null&&Caves[lodging.Site] is {Owner:>0} cave&&CaveAccess(p,cave))return true;
                var point=IndoorPoint(lodging);
                return AllowsPrivateGround(p,Area[guardian.Site],point.X,point.Y);
            }
            return CanPlayHere(p,guardian);
        }
        int map=Area[p.Site];
        var room=LodgingAt(p);
        if(room is {Room:null} home&&Caves[home.Site].Owner>0)return true;
        if(room is {} inside&&!OutdoorPost(p)&&p.Cargo.Count==0){
            var point=IndoorPoint(inside);
            return AllowsPrivateGround(p,map,point.X,point.Y);
        }
        var foot=MotionAt(p);
        return AllowsLeisure(p,map,foot.X,foot.Y);
    }

    bool CanPlayHere(Actor p,Actor guardian){
        var foot=Beside(p,guardian,new Motion(guardian.X,guardian.Y,guardian.Facing));
        return AllowsLeisure(p,Area[guardian.Site],foot.X,foot.Y);
    }

    bool PartyLeisure(Outing o,int map,double x,double y){
        foreach(int id in o.Members)
            if(Get(id) is not {} member||!AllowsLeisure(member,map,x,y))return false;
        return true;
    }

    bool RambleGround(Outing o){
        int map=Area[o.Target];
        var site=Sites[o.Target];
        if(!PartyLeisure(o,map,site.X,site.Y))return false;
        foreach(int id in o.Members)
            if(Get(id) is {} p&&!p.Moving&&p.Site==o.Target&&!AllowsLeisure(p,map,p.X,p.Y))return false;
        return true;
    }

    int FindLeisureClearing(int map,int start,Func<double,double,bool> allowed){
        var m=Maps[map];
        if(!m.Land(start))return -1;
        int col=start%m.Width,row=start/m.Width;
        int radius=Math.Min(24,Math.Max(8,2*I("radius")));
        var grid=Houses(map);
        for(int range=1;range<=radius;range++)
        for(int dy=-range;dy<=range;dy++)
        for(int dx=-range;dx<=range;dx++){
            if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=range||
                (uint)(col+dx)>=m.Width||(uint)(row+dy)>=m.Height)continue;
            int cell=start+dx+dy*m.Width;
            if(!m.OpenGround(cell))continue;
            var (x,y)=m.Point(cell);
            if(allowed(x,y)&&m.Connected(start,cell)&&(grid==null||grid.HasWayOut(m,cell))&&GroundClear(map,x,y,x,y))
                return cell;
        }
        return -1;
    }

    void SeekMeditationGround(Actor p){
        int map=Area[p.Site];
        int cell=FindLeisureClearing(map,Maps[map].CellAt(p.X,p.Y),(x,y)=>AllowsLeisure(p,map,x,y));
        if(cell>=0&&Go(p,Locate(map,cell),"另寻清静空地打坐"))return;
        Halt(p,"附近暂无可打坐的空地，先歇歇脚");
    }
}
