namespace WenXian.Sim;

public sealed partial class World {
    // The letter names one deceased owner. Neither another drop at the same
    // address nor an anonymous cache from a flooded building can replace it.
    internal (int Site,int Owner)? FindOutingTreasure(Actor leader){
        if(!Wild||Estates.Count==0||Solitary(leader)||!HasKit(leader)||leader.Moving||leader.BusyField)return null;
        int origin=ActualCell(leader);
        if(origin<0)return null;
        int map=Area[leader.Site],radius=Sense(leader);
        var m=Maps[map];
        int nearest=radius*radius,place=-1,owner=0;
        void Consider(int site,List<Estate> drops){
            if(site==leader.Site||Area[site]!=map)return;
            int cell=Cell(site),distance=m.DistanceSquared(origin,cell);
            if(distance>nearest||distance==nearest&&place>=0&&site>=place||!m.OpenGround(cell))return;
            for(int i=drops.Count-1;i>=0;i--){
                if(drops[i].Owner<=0)continue;
                if(Next(leader,site)<0)return;
                place=site;owner=drops[i].Owner;nearest=distance;
                return;
            }
        }
        // On an old map a novice's small field of view costs at most one
        // lookup per nearby cell. Read only existing addresses, never Locate.
        int x=origin%m.Width,y=origin/m.Width;
        int left=Math.Max(0,x-radius),right=Math.Min(m.Width-1,x+radius);
        int top=Math.Max(0,y-radius),bottom=Math.Min(m.Height-1,y+radius);
        if(Estates.Count<(right-left+1)*(bottom-top+1)){
            foreach(var (site,drops) in Estates)Consider(site,drops);
        }else{
            for(int row=top;row<=bottom;row++)for(int col=left;col<=right;col++){
                int cell=row*m.Width+col;
                if(m.DistanceSquared(origin,cell)<=nearest&&m.Addresses.TryGetValue(cell,out int site)&&
                    Estates.TryGetValue(site,out var drops))Consider(site,drops);
            }
        }
        return place<0?null:(place,owner);
    }

    internal bool FinishTreasureHunt(Actor leader,List<Actor> party,int owner){
        if(owner<=0||party.Count<2||!party.Contains(leader)||!Estates.TryGetValue(leader.Site,out var drops)||
            drops.Find(e=>e.Owner==owner) is not {} drop)return false;
        var members=party.OrderBy(p=>p.Available).ThenBy(p=>p.Id).ToArray();
        int each=drop.Stones/members.Length,extra=drop.Stones%members.Length;
        int Share(int index)=>each+(index<extra?1:0);
        for(int i=0;i<members.Length;i++){
            var p=members[i];
            if(!HasKit(p)||p.Site!=leader.Site||p.Moving||p.BusyField||p.Encounter!=null||Solitary(p)||
                i>0&&p==members[i-1]||Share(i)>int.MaxValue-p.Stones)return false;
        }
        // Offer the belongings to the least solvent member first. Collect
        // checks all stack limits and claims the exact bag once, atomically.
        int holder=0;
        while(holder<members.Length&&!Collect(members[holder],drop,false,stoneShare:Share(holder)))holder++;
        if(holder==members.Length)return false;
        var keeper=members[holder];
        for(int i=0;i<members.Length;i++){
            var p=members[i];
            int amount=Share(i);
            if(p!=keeper&&amount>0){
                p.Stones+=amount;
                p.Shop.Note(Tick,$"结伴夺宝，分得灵石{amount}枚");
                Windfall(p,amount,"与同伴分得"+Who(owner)+"的遗物",owner);
                RefreshOffers(p);
            }
            string company=p==leader?"邀"+(members.Length-1)+"位同道":"应"+leader.Name+"之邀";
            string reward=amount>0?$"分得灵石{amount}枚":"未分得灵石";
            string goods=p==keeper?"收下遗物中的物件":"物件归"+keeper.Name;
            FactOf(p,Deed.Expedition,$"{company}结伴夺宝，寻得{Who(owner)}的遗物，{reward}，{goods}",
                p==leader?members.First(q=>q!=leader).Id:leader.Id,personal:true);
            React(p,p==keeper?"同伴肯将这些物件让给我，我会好好用。":amount>0?
                "这一趟有同伴照应，还分到了灵石。":"虽未分到灵石，总算没让同伴白跑一趟。");
        }
        return true;
    }
}
