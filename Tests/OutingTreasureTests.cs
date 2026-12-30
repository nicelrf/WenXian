using WenXian.Sim;

static class OutingTreasureTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int side=64,center=32*side+32;
        Region Map(int index)=>Region.Generate(418,index,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
        var w=new World(418,0,rules,maps:[Map(0),Map(1)]);
        Actor Leave(int cell,int stones,int map=0){
            var owner=w.SpawnAt(map,cell);owner.Stones=stones;w.Die(owner,"寿尽");
            return owner;
        }
        var scout=w.SpawnAt(0,center);
        Leave(center,20);Leave(center+1,20,1);Leave(center+9,30);
        check(w.FindOutingTreasure(scout)==null,"同站、异界和神识范围外的遗物不能邀人夺取");
        var far=Leave(center+8,25);
        check(w.FindOutingTreasure(scout)==(far.Site,far.Id),"神识边缘可见遗物");
        var chosen=Leave(center+3,101);
        var before=Storage.Hash(w);
        check(w.FindOutingTreasure(scout)==(chosen.Site,chosen.Id)&&Storage.Hash(w)==before,
            "只选最近的可达遗物，察看时不占有、不改变世界");
        var leader=w.SpawnAt(0,center+3);var second=w.SpawnAt(0,center+3);var third=w.SpawnAt(0,center+3);
        leader.Stones=60;second.Stones=5;third.Stones=40;
        var other=Leave(center+3,99);
        var drop=w.Estates[leader.Site].Single(d=>d.Owner==chosen.Id);
        long gear=drop.Bag.Gear.Single().Id;
        List<Actor> party=[leader,second,third];
        before=Storage.Hash(w);
        check(!w.FinishTreasureHunt(leader,[leader,second,scout],chosen.Id)&&
            !w.FinishTreasureHunt(leader,[leader,second,second],chosen.Id)&&
            !w.FinishTreasureHunt(leader,[second,third],chosen.Id)&&Storage.Hash(w)==before,
            "有人未到、重复署名或缺发起人均不能提前分宝");
        third.Stones=int.MaxValue;
        check(!w.FinishTreasureHunt(leader,party,chosen.Id)&&leader.Stones==60&&second.Stones==5&&
            w.Estates[leader.Site].Contains(drop),"任一人灵石溢出时，遗物和分账保持原状");
        third.Stones=40;
        var loaded=Storage.Decode(Storage.Encode(w),rules);
        check(w.FinishTreasureHunt(leader,party,chosen.Id)&&leader.Stones==93&&second.Stones==39&&third.Stones==74&&
            second.Bag.Gear.Any(g=>g.Id==gear)&&party.Sum(p=>p.Bag.Gear.Count(g=>g.Id==gear))==1&&
            party.All(p=>p.History.Any(f=>f.Type==Deed.Expedition&&f.Text.Contains("结伴夺宝")))&&
            w.FindEstate(leader)?.Owner==other.Id,"三人平分101枚灵石，唯一实物进囊，另一份遗物不动");
        check(loaded.FinishTreasureHunt(loaded.Get(leader.Id)!,party.AsEnumerable().Reverse().Select(p=>loaded.Get(p.Id)!).ToList(),chosen.Id)&&
            Storage.Hash(w)==Storage.Hash(loaded),"读档后到场次序不同，分宝结果及记录仍相同");
        before=Storage.Hash(w);
        check(!w.FinishTreasureHunt(leader,party,chosen.Id)&&!w.TakeEstate(leader,drop)&&Storage.Hash(w)==before,
            "旧约或旧引用都不能再领取一次");
        var competitor=w.SpawnAt(0,center+3);
        check(w.TakeEstate(competitor,w.FindEstate(competitor)!),"同行途中旁人可以抢先取得遗物");
        var last=Leave(center+3,11);
        before=Storage.Hash(w);
        check(!w.FinishTreasureHunt(leader,party,other.Id)&&Storage.Hash(w)==before&&
            Storage.Hash(Storage.Decode(Storage.Encode(w),rules))==before,"约定的遗物已失，不能冒领后来同站的新遗物");
        foreach(var member in party)member.Bag.Ore=1L<<50;
        before=Storage.Hash(w);
        check(!w.FinishTreasureHunt(leader,party,last.Id)&&Storage.Hash(w)==before,
            "无人能收下行囊时，不得先领走灵石");
        third.Bag.Ore=0;
        check(w.FinishTreasureHunt(leader,party,last.Id)&&third.Bag.Ore==2&&third.Stones==78&&
            second.Stones==43&&leader.Stones==96,"最拮据者行囊已满，实物改由下一名可接收的同伴保管");
        var near=Leave(center+2,80);
        for(int cell=0;w.Estates.Count<300;cell++){
            int site=w.Locate(0,cell);
            w.Estates.TryAdd(site,[new Estate(0,site,11,new Satchel())]);
        }
        int adjacent=w.Locate(0,center+1);
        w.Estates[adjacent]=[new Estate(0,adjacent,50,new Satchel())];
        check(w.FindOutingTreasure(scout)==(near.Site,near.Id),"遗物密集时按周边格搜索，仍跳过无原主编号的物资");
    }
}
