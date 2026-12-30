using static WenXian.Sim.Work;
namespace WenXian.Sim;

// Existing friends in fixtures met before the events under test.
internal static class ContactFixture {
    internal static void PreviouslyMet(this Actor a,Actor b){
        if(!a.Links.TryGetValue(b.Id,out var left))a.Links[b.Id]=left=new();
        if(!b.Links.TryGetValue(a.Id,out var right))b.Links[a.Id]=right=new();
        left.Talked=right.Talked=new(a.Site,Math.Max(a.Start,b.Start));
    }
}

public sealed partial class World {
    internal static void CheckKnowledge(Rules rules,Action<bool,string> check){
        World New()=>new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["sectChance"]=0,["meetAgain"]=0},
            [Region.Generate(418,0,128,128),Region.Generate(418,1,128,128)]);
        World Copy(World s)=>Storage.Decode(Storage.Encode(s),rules);
        static Actor At(World s){
            var p=s.SpawnOnLand(0,new(){Woman=false});p.Until=40*Year;return p;
        }
        static void Messenger(World s,Actor p){
            s.PlanPath(p,Discipline.Body);for(int i=0;i<3;i++)s.Promote(p,true);
        }
        var w=New();var a=At(w);var b=At(w);var c=At(w);
        w.Social(a,b,true);Messenger(w,a);a.Friend=b.Id;
        int met=a.Site;w.PlaceAt(b,w.LandSpot(1));w.Groups();
        check(a.KnowsPerson(b.Id)&&b.KnowsPerson(a.Id)&&w.VisitSite(a,b)==met&&b.Site!=met,"访友只记得上次当面交谈地点");
        w.Resent(a,c,Offense.Robbery,w.Tick,a.Site,-1);
        var grievance=a.Ties!.Cases!.Single();
        w.SeekWitness(a,grievance);
        var notice=w.Letters!.Single();
        w.Advance(notice.Due-w.Tick-1);
        check(b.Heard==null&&!b.KnowsPerson(c.Id),"跨界示警送达前毫不知情");
        var copy=Copy(w);w.Advance(1);copy.Advance(1);
        check(Storage.Hash(w)==Storage.Hash(copy)&&b.Heard?[c.Id].Source==a.Id&&b.Heard[c.Id].Tick==w.Tick&&
            !b.Links.ContainsKey(c.Id)&&!b.KnowsPerson(c.Id)&&w.VisitSite(b,c)<0,"示警送达仅记来源和时间，存读续推相同");
        check(w.EditBond(b,c,new(100,100,100,100))!=""&&!w.BeginTalk(b,c,Month),"隔界不能交谈或用好感补造旧识");
        w.PlaceAt(b,met);w.Groups();w.SharedExperience(b,c);
        check(!b.KnowsPerson(c.Id)&&b.Heard!=null,"同地、共同经历仍不相识");
        check(w.BeginTalk(b,c,Month)&&!c.KnowsPerson(b.Id),"开始论道尚未完成交谈");
        w.LeaveTalk(b);w.Set(b,Rest,Month,"论道中断");
        check(!c.KnowsPerson(b.Id)&&!b.KnowsPerson(c.Id)&&b.Heard!=null,"论道中断不记相识");
        check(w.BeginTalk(c,b,Month),"可以重新交谈");
        copy=Copy(w);w.Advance(Month);copy.Advance(Month);
        check(b.KnowsPerson(c.Id)&&c.KnowsPerson(b.Id)&&b.Heard==null&&b.Links[c.Id].Talked==c.Links[b.Id].Talked&&
            Storage.Hash(w)==Storage.Hash(copy),"完成论道才转为双方相识，交谈途中存读一致");
        w=New();a=At(w);b=At(w);c=At(w);
        w.Social(a,b,true);w.Social(b,c,true);
        w.EditBond(a,b,new(100,80,100,80));w.EditBond(b,c,new(100,80,100,80));
        w.Resent(a,c,Offense.Assault,w.Tick,a.Site,-1);grievance=a.Ties!.Cases!.Single();
        w.PlaceAt(b,w.LandSpot(1));w.Groups();w.Reconsider(a);
        check(grievance.Reactions==null,"无法隔界读取好友的挚交名单");
        w.PlaceAt(b,a.Site);w.Groups();w.Reconsider(a);
        check(grievance.Reactions==null,"同地未谈也不知好友与仇人交好");
        w.Social(a,b,true);
        check(grievance.Reactions?.Single().Friend==b.Id,"当面告知后才对这层交情作出反应");
        foreach(bool witness in new[]{false,true}){
            w=New();a=At(w);b=At(w);
            w.Social(a,b,true);w.EditTie(a,b,DivineTie.Teach);
            if(witness){
                c=At(w);w.Social(a,c,true);w.Social(b,c,true);Messenger(w,c);
            }
            int home=w.SpawnOnLand(2).Site;
            var estate=w.Caves[home]=new(){Site=home,Level=1};
            w.Maps[0].OccupiedPlots.Add(w.Cell(home));w.Own(a,estate,"安居");estate.Heir=b.Id;
            w.PlaceAt(b,w.LandSpot(1));w.Groups();w.Die(a,"寿尽");
            check(b.Cave<0,"无人告知前，不能因洞府继承而隔空得知死讯");
            check(!b.KnowsDeath(a.Id)&&!b.History.Any(f=>f.Type==Deed.Grief),"远方师父去世不会立刻得知");
            copy=Copy(w);w.Advance(Year);copy.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(copy)&&b.KnowsDeath(a.Id)==witness&&(b.Cave==estate.Site)==witness&&
                b.History.Count(f=>f.Type==Deed.Grief)==(witness?1:0)&&(!witness||b.DeathSources![a.Id]==c.Id),
                witness?"目击者传讯后才哀悼，记录报信人":"无人目击和报信，过了一年仍不知情");
        }
        w=New();a=At(w);b=At(w);w.Social(a,b,true);
        w.PlaceAt(b,w.SpawnOnLand(1).Site);w.Groups();Messenger(w,a);
        w.Set(b,Heal,Year,"养伤");
        check(w.CanSendOuting(a,b)&&!w.CanAsk(a,b),"远方好友的伤情不影响发信，收到邀约才判断能否赴约");
        w.Set(b,Rest,Year,"休息");
        var frame=new MindFrame();
        check(w.SendLetter(a,b,frame)&&b.Incoming==null&&b.Plan==null,"在途拜帖不让收信人提前停工或预留行程");
        copy=Copy(w);check(copy.Get(b.Id)!.Plan==null&&copy.Get(a.Id)!.Invitation?.Site==a.Site,"读档不提前揭示收信人地址");
        w.Die(b,"寿尽");
        check(a.Invitation!=null&&!a.KnowsDeath(b.Id),"拜帖尚在路上时，远方收信人离世不通知发信人");
        copy=Copy(w);long wait=a.Invitation!.Reply-w.Tick;w.Advance(wait);copy.Advance(wait);
        check(!a.KnowsDeath(b.Id)&&Storage.Hash(w)==Storage.Hash(copy),"未等到回音不推断死亡，保存后照常续推");
        const int size=96,center=48*size+48;
        w=new(418,0,rules,new(rules.Default){["visitors"]=0,["disciples"]=0},
            [Region.Generate(315,0,size,size,pixels:Enumerable.Repeat((byte)1,size*size).ToArray()),Region.Generate(315,1,size,size)]);
        a=w.SpawnAt(0,center);w.PlanPath(a,Discipline.Body);w.Promote(a,true);a.Stones=1000;
        if(!w.FoundSect(a))throw new Exception("矿讯场景未能建宗");
        var sect=w.Leads(a)!;b=w.SpawnAt(0,center+7);c=w.SpawnAt(0,center+9);
        if(!w.Admit(sect,b)||!w.Admit(sect,c))throw new Exception("矿讯场景未能入宗");
        w.PlaceAt(c,w.LandSpot(1));w.Groups();
        w.Maps[0].Cells[center+35]=3;w.Maps[0].ResetLand();
        var mine=w.AddOre(0,new Deposit(center+35,center+34,1,1));
        b.Prospects.Clear();c.Prospects.Clear();sect.Intel.Clear();
        var news=new MineNews(mine.Site,mine.Mouth,mine.Grade,mine.Manager,w.Tick,[..mine.Flags]);
        w.Broadcast(sect,news);
        check(!b.Prospects.ContainsKey(mine.Site)&&!c.Prospects.ContainsKey(mine.Site)&&!b.KnowsPerson(a.Id),"宗门收录矿讯时，弟子不自动知情，也不自动认识宗主");
        var letter=w.FieldMail.Single(l=>l.Bulletin==sect.Id&&l.To==b.Id);
        copy=Copy(w);w.Advance(letter.Due);copy.Advance(letter.Due);
        check(b.Prospects.ContainsKey(mine.Site)&&!c.Prospects.ContainsKey(mine.Site)&&Storage.Hash(copy)==Storage.Hash(w),
            "宗门矿讯只传到能收到的门人，不能隔界广播，读回继续一致");
        w=new(418,100,rules,maps:[Region.Generate(418,0,128,128)]);
        w.Advance(10*Year);copy=Copy(w);w.Advance(Year);copy.Advance(Year);
        var contacts=w.People.Sum(p=>p.Links.Count(x=>p.KnowsPerson(x.Key)));
        check(Storage.Hash(w)==Storage.Hash(copy)&&contacts>0&&Storage.Hash(w)==Storage.Hash(Copy(w)),
            $"自然山野十一年，存读续推一致，存活者持有 {contacts} 条有交谈记录的相识关系");
    }
}
