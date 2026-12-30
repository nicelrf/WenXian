namespace WenXian.Sim;

public sealed partial class World {
    static void CheckRaidWards(Func<int,int,World> sample,Rules rules,Action<bool,string> check){
        var w=sample(423,0);
        var mark=w.Get(5)!;
        int home=mark.Site;
        Actor Parent(Actor guardian){
            var mate=w.Spawn(home,new BirthPlan{Woman=!w.Woman(guardian.Id)});
            w.Link(guardian,mate);w.Link(mate,guardian);
            w.Marry(guardian,mate,true);w.Marry(mate,guardian);
            return mate;
        }
        var mate=Parent(mark);
        var neighbor=w.Spawn(home);
        var spouse=Parent(neighbor);
        w.Advance(1);
        var child=w.NewChild(mark,mate);
        var playmate=w.NewChild(neighbor,spouse);
        child.Pastime=playmate.Pastime=Pastime.Play;
        child.Playmate=playmate.Id;playmate.Playmate=child.Id;
        var thieves=w.People.Take(4).ToList();
        foreach(var p in thieves)p.Site=home;
        w.BeginRaid(thieves,mark,w.CovetedPrize(thieves[0],mark)!);
        w.Advance(1);
        // In the wild the encounter retains its original site until settlement.
        // Reproduce the last step of a retreat across a cell boundary.
        var rows=w.RaidField(thieves[0].Id);
        var body=rows.Single(r=>r.Person==mark).Body;
        (body.X,body.Y)=w.Maps[0].Point(w.Cell(home)+2);
        body.Withdrawing=true;
        w.EndRaid(rows);
        check(mark.Site!=home&&child.Site==mark.Site&&child.Guardian==mark.Id&&
            child.X==mark.X&&child.Y==mark.Y&&playmate.Site==home&&
            child.Pastime==Pastime.None&&playmate.Pastime==Pastime.None&&
            child.Playmate==0&&playmate.Playmate==0,"遭劫撤至邻地，孩子随监护人落脚，原地玩伴双方结束游戏");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(w)==Storage.Hash(copy)&&copy.Get(mark.Id)!.Wards?.Single().Id==child.Id,
            "撤离结算当刻存读一致，监护关系完整");
    }
}

