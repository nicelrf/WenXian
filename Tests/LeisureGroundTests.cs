namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckLeisureGround(Rules rules,Action<bool,string> check){
        const int seed=418;
        var map=Region.Generate(seed,0,96,96);
        var w=new World(seed,0,rules,new(rules.Default){
            ["risk"]=0,["visitors"]=0,["sectChance"]=0,["plunder"]=0,["passageRadius"]=1
        },[map]);
        var dry=Enumerable.Range(0,map.Cells.Length).Where(map.OpenGround).ToArray();
        var founder=w.SpawnAt(0,dry[dry.Length/2]);
        w.Promote(founder,true);
        founder.Stones=1000;
        void Stand(Actor p,int cell){
            if(p.TradingAt>=0)w.LeaveDesk(p);
            var (x,y)=map.Point(cell);
            w.StandAtFoot(p,0,cell,new(x,y,Facing.South));
            p.Until=w.Tick+Year;
        }
        foreach(int cell in dry){
            Stand(founder,cell);
            if(w.FoundSect(founder))break;
        }
        var court=w.MemberOf(founder)??throw new Exception("现行山野未找到合适的开宗地");
        int inside=court.Land.First(k=>map.OpenGround(k)&&!map.OccupiedPlots.Contains(k)&&!w.PassageCell(0,k));
        int outside=dry.First(k=>map.Connected(inside,k)&&!court.Land.Contains(k)&&!w.PassageCell(0,k)&&w.GroundClear(0,map.Point(k).X,map.Point(k).Y,map.Point(k).X,map.Point(k).Y));
        var guest=w.SpawnAt(0,inside);
        var (ix,iy)=map.Point(inside);
        var (ox,oy)=map.Point(outside);

        guest.Site=w.Locate(0,outside);
        check(!w.AllowsLeisure(guest,0,ix,iy)&&w.AllowsLeisure(guest,0,ox,oy)&&w.AllowsLeisure(founder,0,ix,iy),
            "宗地按实际落脚格判断，散修只能在界外打坐游玩，本宗门人可在宗内活动");
        Stand(guest,inside);
        court.Permits.Add(guest.Id);
        check(w.Possess(guest)&&w.ControlWork(Work.Meditate)==PrivateLeisure&&guest.Act==Work.Rest,
            "外来修士即使有居住许可，附身也不能在外宗领地打坐");
        w.ReleasePossession();
        w.ActOn(guest,new MindFrame{Choice=Work.Meditate});
        check(guest.Act!=Work.Meditate&&(!guest.Moving||w.AllowsLeisure(guest,0,guest.ToX,guest.ToY)),
            "散修自主打坐遇外宗领地时，只向许可地面移动");
        Stand(guest,inside);
        court.Permits.Remove(guest.Id);

        var companion=w.SpawnAt(0,inside);
        var party=new Outing{Kind=OutingKind.Ramble,Stage=OutingStage.Walk,Leader=guest.Id,
            Origin=guest.Site,Destination=guest.Site,Members=[guest.Id,companion.Id],Route=[guest.Site],
            Stop=1,Stops=[RambleAct.Cultivate]};
        w.Outings.Add(party);guest.Party=companion.Party=party;
        w.BeginRamble(party);
        check(guest.Party==null&&companion.Party==null&&party.Stage!=OutingStage.Pause,
            "队伍抵达外宗领地时不会就地共修");

        int caveCell=outside;
        var owner=w.SpawnAt(0,caveCell);
        w.Promote(owner,true);
        var cave=new Cave{Site=owner.Site,Level=4};
        w.Caves.Add(cave.Site,cave);map.OccupiedPlots.Add(caveCell);
        w.Own(owner,cave,"在山野开辟洞府");
        var step=(X:ox-20,Y:oy+33);
        check(map.CellAt(step.X,step.Y)>=0&&map.CellAt(step.X,step.Y)!=caveCell&&!w.AllowsLeisure(guest,0,step.X,step.Y)&&
            !w.AllowsLeisure(owner,0,ox,oy)&&w.IndoorAt(owner)!=null&&w.CanMeditateHere(owner),
            "洞府门前石阶跨格时仍受保护，主人进屋后可以打坐");
        Stand(guest,caveCell);
        check(w.Possess(guest)&&w.ControlWork(Work.Meditate)==PassageNotice,
            "附身修士不能在别人洞府门前打坐");
        w.ReleasePossession();
        w.Relinquish(owner);
        check(w.AllowsPrivateGround(guest,0,ox,oy)&&!w.AllowsLeisure(guest,0,ox,oy),"无主洞府解除私人限制，洞口仍须通行");

        int clearing=w.FindLeisureClearing(0,inside,(x,y)=>w.AllowsLeisure(guest,0,x,y)&&
            map.CellAt(x,y)!=caveCell);
        check(clearing>=0,"现行山野可找到公共空地");
        Stand(guest,clearing);
        check(w.Possess(guest)&&w.ControlWork(Work.Meditate)==""&&guest.Act==Work.Meditate,
            "公共空地可正常附身打坐");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(Month);copy.Advance(Month);
        check(guest.Xp>0&&Storage.Hash(w)==Storage.Hash(copy),"公共空地打坐可正常积累修为，存读后续推一致");
        w.ReleasePossession();

        Stand(guest,inside);
        var parent=companion;
        while(w.Woman(guest.Id)==w.Woman(parent.Id))parent=w.SpawnAt(0,inside);
        w.Marry(guest,parent);
        w.Marry(parent,guest);
        var child=w.NewChild(guest,parent);
        child.Born=w.Tick-8*Year;
        check(w.Possess(child)&&w.ControlWork(Work.Talk)==PrivateLeisure&&w.ControlWork(Work.Meditate)==PrivateLeisure,
            "幼童随外来监护人时不能在宗地玩耍或吐纳");
    }
}
