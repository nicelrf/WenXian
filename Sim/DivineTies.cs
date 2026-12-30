using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class World {
    string DivinePair(Actor p,Actor q){
        if(p==q)return "请选择另一位修士";
        if(DivineActor(p,allowPossessed:true) is {Length:>0} error)return error;
        return DivineActor(q,allowPossessed:true);
    }
    public string EditBond(Actor p,Actor q,DivineBond d){
        if(DivinePair(p,q) is {Length:>0} denied)return denied;
        if(!KnownGuest(p,q))return "须两人当面交谈相识后，才能调整交情";
        if(d.Like is <-100 or >100||d.Trust is <-100 or >100||d.PeerLike is <-100 or >100||d.PeerTrust is <-100 or >100)
            return "好感和信任须在 −100 到 100 之间";
        if(p.Links.TryGetValue(q.Id,out var a)&&q.Links.TryGetValue(p.Id,out var b)&&
            d==new DivineBond(a.Like,a.Trust,b.Like,b.Trust))return "本页尚未改动";
        void SetBond(Actor who,Actor to,int like,int trust){
            var link=Link(who,to);link.Like=like;link.Trust=trust;
            if(like>0&&(who.Friend==0||who.Affinity(who.Friend)<like))who.Friend=to.Id;
            if(like<=0&&who.Friend==to.Id)who.Friend=0;
            FactOf(who,Deed.Gift,$"受天道干预，对{to.Name}的好感为{like}、信任为{trust}",to.Id,personal:true);
            RefreshOffers(who);
        }
        SetBond(p,q,d.Like,d.Trust);SetBond(q,p,d.PeerLike,d.PeerTrust);
        if(!p.Child&&!q.Child)MarkFriendship(p,q);
        return "";
    }
    public string EditTie(Actor p,Actor q,DivineTie action){
        if(DivinePair(p,q) is {Length:>0} denied)return denied;
        if(p.Child||q.Child)return "双方成年后方可更改师承和姻缘";
        if(action is DivineTie.Study or DivineTie.Teach or DivineTie.Pair or DivineTie.Admire&&!KnownGuest(p,q))
            return "须两人当面交谈相识后，才能指定关系";
        if(action is DivineTie.Study or DivineTie.Teach){
            var (master,pupil)=action==DivineTie.Study?(q,p):(p,q);
            if(master.Family?.Mate==pupil.Id)return "道侣不可结为师徒";
            if(pupil.Teacher!=0)return "已有师承，请先解除旧师承";
            if(master.Pupils.Count>=PupilLimit)return "师门名额已满";
            if(WouldCycle(master,pupil))return "此举会令师承循环";
            master.Pupils.Add(pupil.Id);pupil.Teacher=master.Id;pupil.TeacherSince=Tick;
            CourtEncounter(master,pupil,$"天道指定{master.Name}收{pupil.Name}为徒",5);
            Link(master,pupil);Link(pupil,master);
            FactOf(master,Deed.Pupil,"经天道指定，收"+pupil.Name+"为徒",pupil.Id);
            FactOf(pupil,Deed.Teacher,"经天道指定，师事"+master.Name,master.Id);
            return "";
        }
        if(action==DivineTie.Unbind){
            var (master,pupil)=p.Teacher==q.Id?(q,p):(p,q);
            if(pupil.Teacher!=master.Id)return "两人不是直接师徒";
            if(master.Ties?.Told?.Contains(pupil.Id)==true)return "师嘱尚系于此人，暂不可解除";
            if(pupil.Act==Work.Learn&&pupil.Focus==master.Id)EndDivineLesson(pupil);
            master.Pupils.Remove(pupil.Id);pupil.Teacher=0;pupil.TeacherSince=null;
            FactOf(master,Deed.Gift,"天道解除与"+pupil.Name+"的师徒名分",pupil.Id);
            FactOf(pupil,Deed.Gift,"天道解除与"+master.Name+"的师徒名分",master.Id);
            return "";
        }
        if(action==DivineTie.Unpair){
            if(p.Family?.Mate!=q.Id||q.Family?.Mate!=p.Id)return "两人尚未结为道侣";
            if(p.Family.Children.Count>0||q.Family.Children.Count>0)return "已有子嗣，须保留家谱中的双亲关系";
            foreach(var (a,b) in new[]{(p,q),(q,p)}){
                var f=a.Family!;f.Mate=f.ExtraYears=0;f.Married=0;
                f.SharedSite=-1;f.LastTogether=f.StayUntil=f.ReturnBy=0;
                FactOf(a,Deed.Gift,"天道解缘，与"+b.Name+"不再是道侣",b.Id);
            }
            return "";
        }
        if(action==DivineTie.ClearAdmiration){
            if(p.Beloved!=q.Id)return "尚未倾慕此人";
            ForgetInterest(p,q.Id);CancelDate(p,q.Id);
            FactOf(p,Deed.Gift,"天道解缘，放下对"+q.Name+"的倾慕",q.Id);return "";
        }
        if(action is not (DivineTie.Admire or DivineTie.Pair))return "未知关系";
        if(p.Family?.Mate>0||q.Family?.Mate>0)return "其中一人已有道侣";
        if(Woman(p.Id)==Woman(q.Id)||Related(p.Id,q.Id)||p.Teacher==q.Id||q.Teacher==p.Id)
            return "须符合婚配规则，近亲与师徒不可结缘";
        if(action==DivineTie.Admire){
            if(p.Beloved==q.Id)return "已经倾慕此人";
            Link(p,q);p.Beloved=q.Id;p.Interests=null;
            FactOf(p,Deed.Gift,"天道牵线，倾慕"+q.Name,q.Id);return "";
        }
        foreach(var (a,b) in new[]{(p,q),(q,p)}){
            Link(a,b);var f=FamilyOf(a);f.Mate=b.Id;f.Married=Tick;a.Beloved=0;
            FactOf(a,Deed.Marriage,"经天道指定，与"+b.Name+"结为道侣",b.Id);
        }
        MakeHome(p,q);
        CourtEncounter(p,q,$"天道指定{p.Name}与{q.Name}结为道侣",8);
        return "";
    }
    public string EditArt(Law law,DivineArt d){
        if((uint)law.Id>=Laws.Count||Laws[law.Id]!=law)return "功法已不在本界";
        if(law.HasFixedGain)return "参悟成书后，属性、数值和品阶固定";
        string name=d.Name.Trim();
        if(name!=law.Name&&!ValidDivineName(name,18))return "功法名限一至十八字，可用汉字、字母、数字和间隔号";
        if(d.Kind is <0 or >3||d.Power is <1 or >100||d.Cost is <0 or >100||!Enum.IsDefined(d.Condition))
            return "增益限 1 到 100，冲突代价限 0 到 100";
        if(d.Up is <0 or >7||d.Down is <0 or >7||d.Up==d.Down)return "契合与相冲请选不同的维度";
        if(name==law.Name&&law.Kind==d.Kind&&law.Power==d.Power&&law.Cost==d.Cost&&law.Up==d.Up&&law.Down==d.Down&&law.Condition==d.Condition)
            return "本页尚未改动";
        string old=law.Name;
        law.Name=name;law.Kind=d.Kind;law.Power=d.Power;law.Cost=d.Cost;law.Up=d.Up;law.Down=d.Down;law.Condition=d.Condition;
        if(law.School==Discipline.None)law.Skills=[(Skill)law.Kind];
        Annals.Add(new Annal(Tick,law.Site,$"天道改定《{old}》{(old!=name?"，更名为《"+name+"》":"")}，{law.Effect}提高{law.Power}%，代价{law.Cost}%。",
            "人物",law.Author,Law:law.Id,Category:"细记"));
        return "";
    }
    public string DivineGrant(Actor p,Law law){
        if(DivineActor(p) is {Length:>0} denied)return denied;
        if((uint)law.Id>=Laws.Count||Laws[law.Id]!=law)return "功法不存在";
        if(law.PrivateTeaching)return "初悟功法只能经师徒传授";
        if(DivineBusy(p) is {Length:>0} busy)return busy;
        if(p.Arts.Contains(law.Id))return "已经掌握此法";
        if(p.Studying(law.Id) is {NeedsTeacher:false})return "已经在研习此法";
        if(!CanStudy(p,law))return "修途或境界不符，无法修习";
        ReceiveArt(p,law,Succession.Treasury,law.Author);
        FactOf(p,Deed.Learn,"经天道授予，"+(law.TimedStudy?"开始研习":"习得")+"《"+law.Name+"》",art:law.Id,personal:true);
        RefreshOffers(p);return "";
    }
    public string EditCourt(Sect s,string title,DivineWealth d,Actor? member=null,int? loyalty=null){
        if(!Exists(s))return "宗门已不复存在";
        title=title.Trim();
        if(title!=s.Name&&ReservedGeoName(title))return "已有同名山河，请另取宗名";
        if(title!=s.Name&&!ValidDivineName(title,12))return "宗门名限一至十二字，可用汉字、字母、数字和间隔号";
        if(d.Error(1L<<50) is {Length:>0} error)return error;
        var changed=d!=DivineWealth.Read(s.Stones,s.Pills,s.Stock);
        if(changed&&!s.Has(Hall.Store))return "库房未建成，暂时只能更名";
        if(changed&&WarOf(s)!=null)return "请待战事结算后再改公产";
        if(loyalty!=null){
            if(member==null)return "请先选中一位门人";
            if(EditLoyalty(s,member,loyalty.Value) is {Length:>0} denied)return denied;
        }
        if(title==s.Name&&!changed)return loyalty==null?"本页尚未改动":"";
        var msg=title==s.Name?s.Name+"经天道调整公产":s.Name+"经天道更名为"+title;
        var prior=s.Stones;s.Name=title;s.Stones=d.Stones;
        if(d.Pills>s.Pills)s.ReceivedPills+=d.Pills-s.Pills;
        s.Pills=d.Pills;d.Write(s.Stock);
        PostVault(s,d.Stones-prior,"天道调整公库");
        CourtEvent(s,msg+(changed?$"，现有灵石{d.Stones}枚、筑基丹{s.Pills}颗":""),s.Leader);
        return "";
    }
    public string EditLoyalty(Sect s,Actor p,int value){
        if(DivineActor(p) is {Length:>0} denied)return denied;
        if(!Exists(s)||!s.WildCourt||MemberOf(p)!=s)return "请选择本人所属的宗门";
        if(value is <0 or >100)return "归属感限 0 到 100";
        if(value==p.Belonging)return "归属感没有改变";
        p.Belonging=value;
        FactOf(p,Deed.Membership,"经天道调整，对"+s.Name+"的归属感为"+value,personal:true);
        return "";
    }
    public string EditOffice(Sect s,Actor p,DivineOffice action){
        if(DivineActor(p) is {Length:>0} denied)return denied;
        if(!Exists(s)||!s.WildCourt)return "请选择在世的山野宗门";
        if(p.Child)return "成年方能入宗";
        if(DivineBusy(p)!=""||InCampaign(p)||p.Cargo.Count>0||s.Orders.ContainsKey(p.Id)||s.SiteWork?.Builder==p.Id||p.TaskMine>=0)
            return "本人有未完事务，暂不可变更门籍";
        if(WarOf(s)!=null)return "参战期间暂不可变更职分";
        string prior=PositionInSect(p);
        if(action==DivineOffice.Enter){
            if(MemberOf(p)!=null)return "已有所属宗门，请先离宗";
            if(s.Declining||s.Leader==0||Area[s.Site]!=Area[p.Site])return "须与宗门同界，且大殿和宗主均在";
            Register(s,p,AcceptsCave(p)?null:s.Vacancy(Hall.Dorm));
            p.LeftSectUntil=0;
        }else{
            if(MemberOf(p)!=s)return "请先加入此宗";
            if(p.Id==s.Leader)return "请先选另一名门人接掌宗门";
            if(action is DivineOffice.Elder or DivineOffice.Head or DivineOffice.Heir&&p.Rank<1)return "须达到筑基";
            switch(action){
                case DivineOffice.Leave:
                    if(s.Roster.Count==1)return "仅余最后一名门人";
                    Depart(s,p);break;
                case DivineOffice.Elder:
                    if(s.Elders.Contains(p.Id))return "已是长老";
                    if(s.Elders.Count>=4)return "已有四位长老";
                    EndSeat(s,p,"天道升任长老");s.Elders.Add(p.Id);break;
                case DivineOffice.Disciple:
                    if(!s.Elders.Contains(p.Id)&&!s.Direct.ContainsKey(p.Id))return "此人已是普通弟子";
                    if(s.Debate?.Author==p.Id)s.Debate=null;
                    if(s.Circle?.Elder==p.Id)s.Circle=null;
                    s.Elders.Remove(p.Id);s.Refusals.Remove(p.Id);EndSeat(s,p,"天道免职");
                    if(members[p.Id].room is {Kind:Hall.Elder} room){
                        room.Residents.Remove(p.Id);members[p.Id]=(s,null);p.CaveHome=p.Cave>=0;SyncHome(p);
                    }
                    break;
                case DivineOffice.Heir:
                    if(s.Leader==0)return "暂无宗主，请直接任命";
                    s.Heir=s.Heir==p.Id?0:p.Id;
                    break;
                case DivineOffice.Head:
                    var head=Get(s.Leader);
                    if(head!=null&&(IsPossessed(head)||head.Encounter!=null))return "现任宗主正在附身或交战";
                    if(head!=null&&s.SiteWork?.Builder==head.Id)StandDown(s,head);
                    s.Heir=0;ClearDispute(s);SeatLeader(s,p,"奉天道之命");
                    if(head!=null){
                        head.CaveHome=head.Cave>=0;SyncHome(head);
                        FactOf(head,Deed.Membership,"奉天道之命，卸下"+s.Name+"宗主之位",p.Id);
                    }
                    break;
                default:return "未知门籍变更";
            }
        }
        string change=action switch{
            DivineOffice.Enter=>"加入"+s.Name,DivineOffice.Leave=>"离开"+s.Name,
            DivineOffice.Heir=>s.Heir==0?"不再是"+s.Name+"继承人":"获指定为"+s.Name+"继承人",
            _=>"由"+prior+"改任"+s.Name+PositionInSect(p)
        };
        CourtEvent(s,"奉天道之命，"+p.Name+change,p.Id);
        FactOf(p,Deed.Membership,"奉天道之命，"+change,personal:true);RefreshOffers(p);return "";
    }
    public string EditDiplomacy(Sect a,Sect b,int trust,int disputes,int? truceMonths){
        if(!Exists(a)||!Exists(b)||!a.WildCourt||a==b||Area[a.Site]!=Area[b.Site])return "请选同界内两个不同宗门";
        if(trust is <-100 or >100||disputes is <0 or >1000000||truceMonths is <0 or >120000)
            return "信任限 −100 到 100，争端限百万次，休兵限十二万月";
        if(truceMonths.HasValue&&AtWar(a,b))return "请先结束两宗之间的战争";
        if(truceMonths==null&&Treaty(a,b) is {} old&&old.Trust==trust&&old.Disputes==disputes)return "本页尚未改动";
        var edge=Relations(a.Site,b.Site);
        if(edge.Disputes!=disputes){edge.LastDispute=Tick;edge.GrudgeSpent=false;}
        edge.Trust=trust;edge.Disputes=disputes;
        if(truceMonths is int months)edge.PeaceUntil=Tick+(long)months*Month;
        edge.Event=$"天道调整两宗关系，信任{trust}，争端{disputes}次"+(truceMonths.HasValue?$"，休兵{truceMonths}月":"");
        CourtEvent(a,$"{a.Name}与{b.Name} · "+edge.Event,a.Leader,b);return "";
    }
}
