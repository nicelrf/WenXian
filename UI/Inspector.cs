using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    const int ProfileLeft=940,ProfileRight=1422,ProfileTop=18,ProfileBottom=882;
    bool controlSheet;
    bool Inspecting=>view==Page.Game&&selected>0&&!Arena&&
        (world.PossessedId!=selected||controlSheet||part!=0);
    bool CompactControl=>view==Page.Game&&!placing&&!Arena&&!Inspecting&&world.Get(world.PossessedId) is {} actor&&
        (actor.Encounter!=null||!world.IsGreatWild(world.OnMap(actor))&&world.WildThreat(actor)==null);
    int FollowOffset=>world.PossessedId!=0&&!Inspecting?0:TrackOffset;
    void CloseProfile(){
        if(world.Get(world.PossessedId) is {} held){
            controlSheet=false;part=index=0;selected=held.Id;
            ResetFields();
            if(following!=0)FollowPerson(held);
        }else selected=following=0;
    }
    bool OverMap=>!Inspecting||pointer.X<ProfileLeft||pointer.X>=ProfileRight;
    const int TrackOffset=720-ProfileLeft/2;
    void RevealPerson(Actor p){
        if(following!=0||world.OnMap(p)!=current)return;
        var pos=world.Where(p);
        Vector2 here=Screen(pos.X,pos.Y);
        if(here.X>ProfileLeft-75)
            camera.X+=(here.X-(ProfileLeft-130))/zoom;
    }

    const int DetailX=ProfileLeft+26,DetailEnd=ProfileRight-26,DetailWidth=DetailEnd-DetailX;
    const int DetailCenter=(DetailX+DetailEnd)/2;
    const int ProfileTabsY=310,DetailY=ProfileTabsY+64;
    static readonly string[] profileTabs=["近况","生平","关系","功法","天道"];
    static readonly Color[] elementColors=[new("ffdb8f"),new("a5dda3"),new("a0d9f3"),new("ffac8b"),new("e8c69d")];

    void Inspect(Actor p){
        // Draw one continuous panel. Its opaque areas also consume clicks on map labels below.
        const int width=ProfileRight-ProfileLeft,height=ProfileBottom-ProfileTop;
        Hit(ProfileLeft,ProfileTop,width,height,()=>{});
        JadeFrame(ProfileLeft,ProfileTop,width,height,true);
        var portrait=PortraitFor(p,true,out bool loading);
        IllustratedIdentity(p,portrait,portrait==null&&!loading);
        ProfileTabs(p);
        switch(part){
            case 0:ProfileNow(p);break;
            case 1:History(p);break;
            case 2:ProfileRelations(p);break;
            case 5:ProfileDebts(p);break;
            case 6:ProfileFamily(p);break;
            case 3:ProfileArts(p);break;
            case HeavenPart:ProfileHeaven(p);break;
            case GrantPart:ProfileGrants(p);break;
            case PouchBookPart:ProfilePouchBook(p);break;
            case FatePart:ProfileFate(p);break;
            case 7:ProfileProgress(p);break;
            case 8:ProfileKit(p);break;
            case 9:ProfilePouch(p);break;
        }

    }

    bool ProfileHover(int x,int y,int width,int height)=>new Rect2(x,y,width,height).HasPoint(pointer);

    // Anchor notes outside the sheet so moving from an entry to its action
    // never obscures the target or intercepts map clicks.
    void ProfileNote(string title,string detail,string context="",int maxLines=6){
        const int x=ProfileLeft-356,w=344,inner=w-42;
        int columns=Measure(detail,16)<=inner?Math.Max(18,detail.Length):18;
        int lines=Math.Clamp(detail.Split('\n').Sum(s=>Wrap(s,columns).Count()),1,maxLines);
        int h=64+lines*23+(context.Length==0?0:32);
        int top=Math.Clamp((int)pointer.Y-h/2,98,818-h);
        Panel(x,top,w,h,true);
        T(x+21,top+37,title,21,jade,inner,0,true);
        Paragraph(x+21,top+67,detail,16,columns,lines,ink);
        if(context.Length>0)T(x+21,top+h-20,context,15,mute,inner);
    }
    void ProfileKinNote(Actor from,int id){
        string name=world.Who(id);
        if(world.Get(id) is {} peer){
            string role=world.MemberOf(peer) is {} sect?sect.Name+" · "+world.PositionInSect(peer):peer.Child?"幼年":"散修";
            string where=CurrentDuty(peer)+"  ·  "+Location(peer);
            string bond=peer.Links.TryGetValue(from.Id,out var b)?$"对方   好感 {b.Like}   信任 {b.Trust}":"未记下对方的感受";
            if(from.Links.TryGetValue(id,out var own))where+=$"\n本人   好感 {own.Like}   信任 {own.Trust}";
            ProfileNote(name+"   "+world.RealmName(peer),$"{peer.Age(world.Tick)} 岁   ·   {role}\n{where}",bond);
        }else if(world.Traceable(id)&&world.Past.TryGetValue(id,out var dead))
            ProfileNote(name+"   ·   已故",Date(dead.Tick)+" 身故于"+world.PlaceAt(dead.Site,dead.Tick)+"，享年 "+dead.Age+" 岁。","点击阅读传记");
    }


    static readonly string[] profileSymbols=["近况","hud-book","关系","卷宗","天道"];
    void ProfileTabs(Actor p){
        const int y=ProfileTabsY+4,step=92,left=ProfileLeft+11,h=57;
        int active=part switch{5 or 6=>2,GrantPart=>HeavenPart,_=>part};

        Line(left,y+h,step*5,line);
        for(int i=0;i<profileTabs.Length;i++){
            int tab=i,x=left+step*i,center=x+step/2;
            bool hot=Hit(x,y,step,h,()=>{
                if(part==GrantPart)LeaveHeavenSection();
                part=tab;index=0;if(tab==1)fullLife=false;if(tab==2)ShowBonds();
            });
            bool on=i==active;
            if(hot)SoftBox(x+5,y+2,step-10,h-5,celadon);
            if(on)Fill(x+12,y+h-2,step-24,3,jade);
            var tone=on||hot?jade:ink;
            if(i==0&&part!=0&&world.Passage(p)!=null){
                T(center,y+24,profileTabs[i],18,tone,step,1,true);
                T(center,y+44,$"跨界 {world.Progress(p):0%}",14,mute,step,1);
            }else{
                Emblem(profileSymbols[i],center,y+16,24,tone);
                T(center,y+48,profileTabs[i],18,tone,step,1,true);
            }
        }
    }

    void ProfileNow(Actor p){
        const int x=975,w=412,end=x+w;
        var sect=world.MemberOf(p);
        T(x,401,"身份",16,mute,44);
        T(x+56,401,sect==null?(p.Child?"未成年":"散修"):sect.Name+"  ·  "+world.PositionInSect(p),18,ink,w-56,0,true);
        Line(x,411,w,line);

        bool crossing=world.Passage(p)!=null;
        bool escort=p.Guardian>0&&world.Get(p.Guardian) is {Moving:true};
        var inside=world.IndoorAt(p);
        var order=inside is {Room.Kind:Hall.Forge} bench?world.Sects[bench.Site].Orders.GetValueOrDefault(p.Id):null;
        string duty=escort?"随行":crossing?"跨界"+p.Action():order==null?CurrentDuty(p):p.Shop.Job==Vocation.Forge?"炼器":"制符";
        bool meeting=socialParts.TryGetValue(p.Id,out var exchange);
        bool showGesture=meeting&&!p.Child&&p.Act is Work.Rest or Work.Meditate;
        string originalDuty=duty;
        if(showGesture)duty=exchange.Verb;
        string alert=p.SevereWound?"重伤":p.Devil?"入魔":p.DisabledByWound?"伤残":"";
        bool peril=alert!=""||p.Encounter!=null||p.Water!=null;
        string location=inside is {} place?place.Room switch{
            {Beds:>0} room=>CN(room.Number)+"号"+Sect.Title(room.Kind)+"内",
            {} room=>room.Title+"内",_=>place.Site==p.Cave?"个人洞府内":"洞府内"
        }:Location(p);
        string why=p.Passenger?"已成年，随"+world.Who(p.Guardian)+"抵达后独自行事":escort?"随监护人"+world.Who(p.Guardian)+"同行":
            p.Child?world.ChildhoodDetail(p):order!=null?$"为宗门制作{order.Name}，已完成 {order.Done}/{order.Total}":p.Why;
        string symbol=peril?"战争":showGesture?"关系":p.OwnJourney||crossing?"飞行":p.Act==Work.Rest?"小憩":p.Act==Work.Meditate?"识海":order!=null?"百工":"近况";
        Emblem(symbol,x+22,440,37,peril?red:jade);
        const int titleSize=21;
        int title=53+Math.Min((int)TextWidth(serif,duty,titleSize)+4,153);
        T(x+53,436,duty,titleSize,peril?red:ink,153,0,true);
        if(alert!=""){
            if(p.DisabledByWound||p.SevereWound)Hit(x+title+8,416,49,25,OpenFate);
            Fill(x+title+8,416,49,25,red);
            T(x+title+32,434,alert,16,white,48,1);
            title+=61;
        }
        int availableWidth=end-x-title-10;
        if(p.OwnJourney){
            string seconds=$"{Math.Max(0,p.Until-world.Tick)/10d:0.#}";
            int units=(int)TextWidth(serif,seconds,23);
            if(availableWidth>units+102){
                T(end-72-units,435,"约",16,mute,25,2);
                T(end-64,435,seconds,23,red,units+4,2,true);
                T(end,435,"秒后抵达",15,mute,64,2);
            }else T(end,435,seconds+" 秒后抵达",16,red,availableWidth,2);
        }else if(inside!=null||!p.Settled||p.Site!=p.Home||sect!=null||p.Act==Work.Retreat)
            T(end,435,location,17,mute,availableWidth,2);
        if(p.Party is {} tour){
            why=world.OutingInfo(tour);
            if(tour is {Kind:OutingKind.Ramble,Stage:OutingStage.Pause})
                why=world.RambleDetail(tour);
        }
        string motion=meeting?(showGesture?SocialResponse(p,exchange):SocialDetail(exchange)):"";
        T(x+53,462,motion.Length==0?why:motion,16,mute,w-53);
        if(ProfileHover(x,412,w,50))ProfileNote(originalDuty+(alert.Length>0?"  ·  "+alert:""),motion.Length==0?why:motion+"\n"+why,location);
        if(p.Party is {} outing)OutingParty(p,outing,x,end);
        else if(p.OwnJourney)JadeJourney(p,x,end);
        else if(p.Act==Work.Retreat){
            float progress=Math.Clamp((float)(world.Tick-p.Since)/Math.Max(1,p.Until-p.Since),0,1);
            JadeScene(art.Retreats[Math.Min(p.Rank,3)],x+35,544,69,77);
            T(x+90,493,p.Refining?"筑基丹炼化":"闭关冲境",20,ink,180,0,true);
            T(end,493,$"{progress:0%}",18,jade,110,2);
            JadeRail(x+90,end,509,progress);
            T(x+90,540,$"尚需 {(p.Until-world.Tick)/(double)World.Year:0.###} 年  ·  {Date(p.Until)} 出关",16,mute,w-89);
        }else{
            string goal=p.Child?"成年后立志":Goals[p.Goal];
            bool focus=Hit(x,480,w,35,SeeTraits);
            T(x,503,"志向",16,mute);
            T(x+55,504,goal+"  ›",18,focus?ink:jade,w-58,0,true);
            if(focus)ProfileNote("志向 · "+goal,p.Child?"成年后立志":p.Intent,"查看人格与心性");
            string home=sect!=null?"居所   "+world.Lodging(p):p.Settled?"定居   "+world.Place(p.Home):"尚未定居";
            if(sect==null&&world.IndoorAt(p) is {Room:null} lodging&&
                world.Caves.TryGetValue(lodging.Site,out var homeCave)&&homeCave.Owner>0&&homeCave.Owner!=p.Id&&
                world.CaveAccess(p,homeCave))home="借居   "+world.Who(homeCave.Owner)+"的洞府";
            T(x,541,home,16,mute,w-4);
            if(ProfileHover(x,515,w,43))ProfileNote(home,"出身   "+world.Place(p.Birthplace),location);
        }
        JadeDivider(x,557,w);
        LatestThought(p);
        ProfileLoadout(p);
        JadeFooter(p);
    }
    void JadeRail(int start,int end,int y,float fraction){
        int at=start+(int)((end-start)*Math.Clamp(fraction,0,1));
        Line(start,y,end-start,jade);
        if(at>start)Fill(start,y-1,at-start,3,jade);
        for(int n=1;n<=6;n++)Rhombus(start+(end-start)*n/7,y,2.7f,jade);
        Fill(at,y-12,1,24,jade);Rhombus(at,y,7,red);Rhombus(at,y,2,ink);
    }
    void OutingParty(Actor p,Outing o,int x,int end){
        int n=o.Members.Count+o.Asked.Count;
        bool pending=o.Stage==OutingStage.Letters;
        bool ramble=o.Kind==OutingKind.Ramble&&o.Stop>0&&o.Stop<=o.Route.Count;
        string status=pending?"相邀 "+(n-1)+" 人":$"同行 {n} 人";
        T(x,486,status,17,jade,110,0,true);
        string detail=pending?World.MonthsLeft(o.Deadline,world.Tick)+"后听回音":
            p.Moving?$"{world.TravelLabel(p)}  ·  {world.Progress(p):0%}":
            o.Stage==OutingStage.Pause?World.MonthsLeft(o.Deadline,world.Tick)+"后结束":"等候同伴";
        if(ramble){
            bool settled=o.Stage==OutingStage.Pause;
            bool over=ProfileHover(x,460,end-x,31);
            string stage=$"第 {o.Stop}/{o.Route.Count} 站";
            string activity=settled?o.ActivityText:World.RambleName(o.Activity);
            detail=stage+"  ·  "+(settled?detail:"拟"+activity+(p.Moving?$"  {world.Progress(p):0%}":""));
            if(over){
                var prior=o.Memories is {Count:>0} list?string.Join("\n",list.Select((s,j)=>$"{j+1}  {s}")):"刚刚启程";
                ProfileNote("同行见闻  ·  "+stage,prior,(settled?"此刻":"在途")+"  ·  "+activity+"  ·  "+world.Place(o.Target));
            }
            T(end,486,detail,16,over?jade:mute,293,2);
        }else T(end,486,detail,16,mute,280,2);
        int cols=n>4?(n+1)/2:n,width=(end-x)/cols;
        for(int i=0;i<n;i++){
            int id=i<o.Members.Count?o.Members[i]:o.Asked[i-o.Members.Count];
            int left=x+(i%cols)*width,top=(n>4?492:503)+27*(i/cols);
            bool hot=p.Id!=id&&world.Get(id)!=null&&Hit(left,top,width-3,26,()=>Select(id,true));
            if(i==0)Rhombus(left+6,top+13,4,red);
            T(left+(i==0?17:3),top+19,world.Who(id),16,hot?jade:id==p.Id?red:jade,width-(i==0?22:7),0,true);
            if(hot)ProfileNote(world.Who(id)+(i==0?"  ·  发起人":pending?"  ·  待回音":"  ·  同行"),
                world.Get(id)!.Why,"点击查看并跟随");
        }
        if(p.Moving)JadeRail(x,end,555,(float)Math.Clamp(world.Progress(p),0,1));
        else if(ramble&&o.Stage==OutingStage.Pause&&o.Deadline>o.PauseStart)
            JadeRail(x,end,555,Math.Clamp((float)(world.Tick-o.PauseStart)/(o.Deadline-o.PauseStart),0f,1f));
    }
    void JadeJourney(Actor p,int x,int end){
        string dest=p.Act==Work.Lodge?world.Lodging(p):p.Act==Work.Stroll?"野外落脚处":p.Target>=0?world.Place(p.Target):"山野";
        string origin=world.Place(p.Site);
        if(world.Passage(p) is {Route:not null} flight){
            origin=world.Maps[world.Area[flight.From]].Name;
            dest=world.Maps[world.Area[flight.To]].Name;
        }
        float progress=Math.Clamp((float)world.Progress(p),0,1);
        JadeScene(art.Trees[19],x+23,517,37,48);
        JadeScene(art.Peaks[11],x+50,521,55,52);
        JadeScene(art.ShoreRocks[2],x+24,522,29,16);
        JadeScene(art.Trees[0],end-72,511,40,38);
        JadeScene(art.Trees[16],end-14,516,35,47);
        JadeScene(art.Courts[10].Arch,end-43,522,58,49);
        JadeRail(x+83,end-101,497,progress);
        DrawPolyline([new(end-107,492),new(end-99,497),new(end-107,502)],jade,1.6f,true);
        T(x,548,origin,16,ink,138);
        T(DetailCenter,548,$"{world.TravelLabel(p)} · {progress:0%}",15,jade,133,1);
        T(end,548,dest,16,ink,138,2);
        if(ProfileHover(x,462,end-x,96))ProfileNote(world.TravelLabel(p),world.Passage(p) is {Route:not null}?
            world.Place(p.Site)+" → "+world.Place(p.Target):origin+" → "+dest,$"进度 {progress:0%}  ·  以一倍速估计抵达时间");
    }
    // Only the selected person's latest quote needs a layout, even while the map is moving.
    string? quoteSource;
    string[] quoteRows=[];
    bool quoteClipped;
    void LayoutThought(string source){
        if(quoteSource==source)return;
        quoteSource=source;
        string text="「"+source+"」";
        const int columns=21;
        // Break at a sentence boundary when both halves fit.
        if(text.Length>columns&&text.Length<=2*columns){
            int pivot=text.LastIndexOfAny(['。','？','！','，','；'],columns-1);
            if(pivot>=7&&text.Length-pivot-1<=columns)text=text.Insert(pivot+1,"\n");
        }
        var rows=text.Split('\n').SelectMany(s=>Wrap(s,columns)).Take(3).ToArray();
        quoteClipped=rows.Length>2;
        quoteRows=quoteClipped?rows[..2]:rows;
        if(quoteClipped)quoteRows[^1]=quoteRows[^1].TrimEnd()+"…";
    }
    void LatestThought(Actor p){
        const int x=975,end=1387,w=end-x;
        bool hot=Hit(x,575,w,93,SeeMind);
        bool controlled=world.IsPossessed(p);
        T(x,596,"心声",21,hot?jade:ink,69,0,true);
        if(p.Voice is {} voice)LayoutThought(voice.Text);
        if(p.Voice is {} v)T(x+65,594,Date(v.Tick),15,mute,195);
        string heading=hot?"进入识海  ·  N  ›":p.Voice!=null&&quoteClipped?"悬停读全文":"";
        T(end,594,heading,15,hot?jade:mute,182,2);
        if(controlled){
            T(x,620,"附身中，心声暂歇",18,ink,w,0,true);
            T(x,643,"志向与心情暂存，经历照常记入生平。",16,mute,w);
            if(hot)ProfileNote("附身",world.ControlStatus());
        }else if(p.Voice is {} latest){
            for(int i=0;i<quoteRows.Length;i++)
                T(x-4,623+i*24,quoteRows[i],18,hot?jade:ink,w+4,0,true);
            if(hot&&quoteClipped)ProfileNote("心声",latest.Text,Date(latest.Tick),7);
        }else T(x,620,"暂无心声",17,mute);
        bool affiliated=world.MemberOf(p) is {WildCourt:true};
        string burden=p.Devil?"已入魔":p.Demon>0?$"心魔 {p.Demon} 层":p.DarkPath?"清醒":p.Scar?"曾入魔":"";
        string mood=p.Mood switch{>=30=>"欣喜",>0=>"愉快",0=>"平静",>-30=>"低落",_=>"苦闷"};
        T(x,684,"心情 · "+mood,15,p.Mood<0?red:mute,152);
        bool travelling=p.Party!=null||p.OwnJourney||p.Act==Work.Retreat;
        string status=travelling&&!p.Child?"志向 · "+Goals[p.Goal]:affiliated?"归属感 "+p.Belonging:"";
        T(end,684,status,15,mute,148,2);
        if(!p.Child&&travelling&&ProfileHover(end-148,668,148,22))
            ProfileNote("当前志向 · "+Goals[p.Goal],p.Intent,p.GoalChangedAt>0?Date(p.GoalChangedAt):"入世志向");
        if(burden!=""||p.Stress>70)
            T(DetailCenter,684,burden!=""?burden:"心魔压力过高",15,red,145,1);
        if(ProfileHover(x,668,p.Child?w:w-148,22))
            ProfileNote("心境 · "+Phase(p),$"心情 {p.Mood:+0;-0;0}，心魔压力 {p.Stress:0.#} / 100。超过 70 点会拖慢修行，满 100 点入魔。","在「功法」中查看兼修与心魔");
    }
    void ProfileLoadout(Actor p){
        // The overview is a compact list of what is worn. Empty slots, spares
        // and the individual variant illustrations belong in the full armory.
        int total=0,at=0;
        for(int i=0;i<Armory.Slots.Length;i++)if(p.Wearing((BodySlot)i)!=null)total++;
        for(int i=0;i<2;i++)if(p.Bag.Worn((GearSlot)i)!=null)total++;
        if(total==0){
            Line(DetailX,706,DetailWidth,line);
            Emblem("装备",DetailCenter,739,30,mute);
            T(DetailCenter,786,"尚未穿戴装备",16,mute,DetailWidth,1);
            return;
        }
        bool single=total<=6;
        int size=single?61:52;
        bool Cell(out int cx,out int cy){
            int column=at%6,row=at++/6,cols=Math.Min(6,total-row*6);
            cx=DetailCenter+(2*column-cols+1)*35;
            cy=single?754:726+row*57;
            bool hot=Hit(cx-31,cy-size/2,62,size,OpenArmory);
            if(hot)DrawCircle(new(cx,cy),size*.51f,celadon,true,-1,true);
            return hot;
        }
        Line(DetailX,697,DetailWidth,line);
        for(int i=0;i<Armory.Slots.Length;i++){
            var slot=(BodySlot)i;
            if(p.Wearing(slot) is not {} item)continue;
            bool hot=Cell(out int cx,out int cy);
            if(slot==BodySlot.Weapon)PieceIcon(slot,item.Info,cx,cy,size);
            else PaintedItem(true,i-1,cx,cy,size,Colors.White);
            if(item.Broken)DrawCircle(new(cx+21,cy+15),4,red,true,-1,true);
            if(hot)ProfileNote(item.Info.Name,Armory.Slots[i]+" · "+Ranks[item.Info.Rank]+(item.Broken?" · 已破损":""),
                $"耐久 {item.Durability}/{item.Capacity}");
        }
        for(int i=0;i<2;i++){
            if(p.Bag.Worn((GearSlot)i) is not {} relic)continue;
            bool hot=Cell(out int cx,out int cy);
            if(PanelStamp.Find(relic.Title,out var stamp))DrawStamp(stamp with{Quality=-1},cx,cy,size,Colors.White);
            if(hot)ProfileNote(relic.Title,Formula.Slots[i]+"法器",$"储灵 {relic.Charge}/{relic.Capacity}");
        }
    }
    void JadeFooter(Actor p){
        Line(966,815,430,line);
        void Link(int x,int width,string icon,string label,Action cb){
            bool hot=Hit(x,818,width,48,cb);
            SoftBox(x-7,822,width+1,42,hot?celadon:paperInset,20);
            Emblem(icon,x+13,843,21,hot?ink:jade);
            T(x+31,849,label,17,hot?jade:ink,width-34,0,true);
        }
        Link(976,100,"储物","储物袋",()=>OpenPouch());
        Link(1084,100,"装备","装备",OpenArmory);
        if(!p.Child){
            Link(1192,100,"百工","百工",()=>OpenKit(KitPage.Workbench));
        }
        Link(1300,96,"衣橱","衣橱",()=>OpenWardrobe(p));
    }

    const int HistoryPerPage=5;
    bool fullLife;
    readonly List<int> milestones=new();
    WeakReference<List<Fact>>? milestoneOwner;
    int historyLength;
    long newestFact;
    static bool IsMilestone(Fact e)=>e.Change!=null||e.Type switch{
        Deed.Leave or Deed.Roam or Deed.Reach or Deed.Return or Deed.Blocked or Deed.Recover
            or Deed.Spar or Deed.Market or Deed.Craft or Deed.Ease=>false,
        Deed.Meet=>e.Tag==FactTag.Visit,
        Deed.Treasure when e.Tag==FactTag.HeavenGrant=>true,
        Deed.Equipment or Deed.Treasure or Deed.Membership=>e.Other>0,
        _=>true
    };
    void IndexMilestones(List<Fact> facts){
        // Keep source positions, so links from temperament still target the original entry.
        long last=facts.Count==0?0:facts[^1].Id;
        if(milestoneOwner!=null&&milestoneOwner.TryGetTarget(out var previous)&&previous==facts){
            if(historyLength==facts.Count&&last==newestFact)return;
        }else milestoneOwner=new(facts);
        milestones.Clear();
        for(int i=0;i<facts.Count;i++){
            var entry=facts[i];
            if(!IsMilestone(entry))continue;
            // A run of changes in demon strength reads as a single outcome.
            if(entry is {Type:Deed.Obsession,Change:null}&&milestones.Count>0&&facts[milestones[^1]] is {Type:Deed.Obsession,Change:null})
                milestones[^1]=i;
            else milestones.Add(i);
        }
        historyLength=facts.Count;newestFact=last;
    }
    void ShowLifeEvent(Actor p,int source){
        Open(Page.Game);part=1;
        IndexMilestones(p.History);
        int found=milestones.BinarySearch(source);
        fullLife=found<0;
        index=(fullLife?p.History.Count-1-source:milestones.Count-1-found)/HistoryPerPage;
    }
    void History(Actor p){
        var h=p.History;
        long born=p.Born;
        IndexMilestones(h);
        bool all=fullLife||milestones.Count==0;
        int count=all?h.Count:milestones.Count;
        int y=DetailY+35;
        if(milestones.Count>0&&milestones.Count<h.Count){
            for(int k=0;k<2;k++){
                bool complete=k==1;
                int left=DetailX+k*105;
                bool hot=Hit(left,DetailY+5,100,47,()=>{fullLife=complete;index=0;});
                T(left+50,y,complete?"全部":"要事",18,all==complete?jade:hot?jade:mute,92,1,true);
                if(all==complete)Fill(left+21,y+15,58,2,jade);
            }
        }
        T(DetailEnd-112,y,$"{count:N0} 则",15,mute,100,2);
        Btn(DetailEnd-100,DetailY+9,100,35,"查阅篇章",()=>OpenLife(p),1);
        Line(DetailX,y+17,DetailWidth,line);
        y+=52;
        Pager(count,HistoryPerPage,DetailCenter,829);
        int start=count-1-index*HistoryPerPage;
        for(int i=0;i<HistoryPerPage&&start>=i;i++){
            int source=all?start-i:milestones[start-i];
            var e=h[source];
            const int rail=DetailX+5, text=DetailX+23;
            if(i>0)Fill(rail,y-74,1,64,line);
            string key=LifeEvent(e);
            bool important=key.Length>0;
            var tone=e.Type==Deed.Tempered?jade:e.Type is Deed.Fail or Deed.Devil or Deed.Injured or Deed.Bereaved or Deed.Grief?red:jade;
            bool hot=Hit(DetailX,y-17,DetailWidth,68,()=>OpenLife(p,source:source));
            if(hot)Fill(text-6,y-18,DetailEnd-text+10,68,celadon);
            DrawCircle(new(rail,y-6),important?5:3,important?tone:mute,true,-1,true);
            if(important)DrawArc(new(rail,y-6),8,0,Mathf.Tau,24,new Color(tone,.5f),1,true);
            T(text,y,Date(e.Tick)+"   ·   "+(e.Tick-born)/World.Year+" 岁",15,important?tone:mute);
            if(important)T(DetailEnd,y,key,17,tone,104,2,true);
            if(hot){
                ProfileNote(Date(e.Tick),e.Text,"点击查阅当时身份、地点与相关人");
            }
            string entry=e.Text;
            if(e.Type==Deed.Tempered)entry=WrapHeartChange(entry,25);
            else if(entry.Length>25){
                // Keep a short book title together when it straddles the line break.
                int book=entry.LastIndexOf('《',24);
                if(book>0&&entry.IndexOf('》',book)>=25&&entry.Length-book<=25)entry=entry.Insert(book,"\n");
            }
            Paragraph(text,y+24,entry,16,25,2,ink,4);
            y+=72;
        }
    }

    static string LifeEvent(Fact e)=>e.Type switch{
        Deed.Rename=>"更名",Deed.Evidence=>"证言",Deed.Gift when !e.Text.Contains("晋入")=>"天道干预",
        Deed.Treasure when e.Tag==FactTag.HeavenGrant=>"天赐",
        Deed.Tempered=>"心性",
        Deed.Counsel when e.Tag==FactTag.FriendConflict=>"友仇两难",
        Deed.Ally when e.Tag==FactTag.ChildhoodFriend=>"儿时好友",
        Deed.Start=>"入世",Deed.Birth=>"降生",Deed.ComingOfAge=>"自立",Deed.Teacher=>"拜师",Deed.Pupil=>"收徒",
        Deed.Win or Deed.Gift=>"晋境",Deed.Fail=>e.Tag==FactTag.Interrupted?"闭关中断":"冲关失利",Deed.Injured=>"负伤",
        Deed.Create=>"悟道",Deed.Pass=>"传法",Deed.Learn=>"习法",Deed.Duel=>"斗法",Deed.Cross=>"跨界",Deed.Move=>"居所",Deed.Obsession=>"心魔",Deed.Membership=>"宗门",Deed.Marriage=>"结缘",Deed.Child=>"添丁",
        Deed.Grief or Deed.Bereaved=>"悼亡",Deed.FoundSect=>"开宗",Deed.Succession=>"传位",
        Deed.Devil=>"入魔",Deed.Clean=>"脱魔",Deed.Discipline=>"择道",Deed.Vow=>"改志",_=>""
    };

    void ProfileDebts(Actor p){
        static string Shift(int before,int after)=>before==after?$"{before} 不变":$"{before} → {after}";
        T(DetailX,DetailY+34,"恩怨与遗愿",18,jade);
        Btn(DetailEnd-219,DetailY+12,115,32,"血仇与伤残",OpenFate);
        Btn(DetailEnd-96,DetailY+12,96,32,"所有关系",()=>ShowBonds());
        var rows=new List<(long tick,string title,string body,string time,bool hurt)>();
        static string When(long tick)=>$"{tick/600+1} 年 {tick/50%12+1} 月";
        if(p.Ties?.Cases is {} matters)foreach(var d in matters){
            string title=(d.Master>0?"师嘱 · ":"")+world.Who(d.Target)+"   "+d.Title+" · "+d.Status;
            string body=(d.Master>0?world.Who(d.Master)+"所嘱 · ":"")+world.Place(d.Site)+(d.Art<0?"":"《"+world.Laws[d.Art].Name+"》");
            if(d.Cause==Offense.Blood)body+="  ·  "+world.FeudDetail(p,d);
            string time=When(d.Origin)+" 事发"+(d.Known>d.Origin?"   "+When(d.Known)+" 知情":"")+(d.Active?"":"   "+When(d.Closed)+" 了结");
            rows.Add((d.Known,title,body,time,d.Active||d.State==Response.Severed));
            if(d.Reactions is not {} reactions)continue;
            foreach(var r in reactions){
                var stance=r.Stance;
                string friend=world.Who(r.Friend);
                string verdict=$"{Hearts[r.Type]} {Types[r.Type]}  ·  {stance.Title}  ·  {stance.Tendency}";
                string change=$"对{friend}    好感 {Shift(r.BeforeLike,r.AfterLike)}    信任 {Shift(r.BeforeTrust,r.AfterTrust)}";
                rows.Add((r.Tick,verdict,change,$"{When(r.Tick)}   得知{friend}与{world.Who(d.Target)}是挚友",
                    r.AfterLike<r.BeforeLike||r.AfterTrust<r.BeforeTrust));
            }
        }
        foreach(var (id,b) in p.Links)if(b.Memories!=null)foreach(var m in b.Memories){
            if(m.Kind==Grace.Absence&&p.Ties?.Cases?.Any(d=>d.Target==id&&d.Origin==m.Tick&&d.Master==0)==true)continue;
            string status=m.Kind==Grace.Absence?m.Returned==0?"失约":"失约 · 已解":m.Title+(m.Returned==0?" · 未报":" · 已报");
            rows.Add((m.Tick,world.Who(id)+"   "+status,world.Place(m.Site)+(m.Art<0?"":"《"+world.Laws[m.Art].Name+"》"),
                When(m.Tick)+(m.Returned>0?"   "+When(m.Returned)+" 了结":""),m.Kind==Grace.Absence));
        }
        if(rows.Count==0){T(DetailCenter,570,"暂无恩怨与遗愿。",17,mute,DetailWidth,1);return;}
        Pager(rows.Count,4,DetailCenter,829);
        int y=DetailY+76;
        foreach(var r in rows.OrderByDescending(r=>r.tick).Skip(index*4).Take(4)){
            T(DetailX,y,r.title,18,r.hurt?red:jade,DetailWidth,0,true);
            T(DetailX,y+26,r.body,16,ink,DetailWidth);
            T(DetailX,y+50,r.time,14,mute,DetailWidth);
            Line(DetailX,y+65,DetailWidth,line);y+=92;
        }
    }

    string ProfileBond(Actor p,int id){
        if(world.SchoolTitle(p,id) is {Length:>0} school)return school;
        if(FamilyTitle(p,id) is {} kin)return kin;
        if(id==p.Teacher)return "师父";
        if(p.Pupils.Contains(id))return "弟子";
        if(bondList?.Siblings.Contains(id)==true)return world.SiblingTitle(p,id);
        if(p.Teacher>0&&(world.Get(id)?.Teacher??world.Past.GetValueOrDefault(id)?.Master)==p.Teacher)return "同门";
        if(bondList?.Friends.Contains(id)==true)return "挚友";
        int visits=p.Links.TryGetValue(id,out var bond)?bond.ChildhoodMeetings:0;
        if(visits>=World.FriendsAfter)return "儿时好友";
        return p.Friend==id?"好友":visits>0?"玩伴":"相识";
    }

    void ProfileArts(Actor p){
        const int x=DetailX;
        T(x,DetailY+31,p.Studies is {Count:>0} courses?$"已学 {p.Arts.Count} 门   ·   研习中 {courses.Count} 门":$"一主两辅   ·   已学 {p.Arts.Count} 门",17,mute);
        if(p.Arts.Count>0)T(DetailEnd,DetailY+31,$"心魔压力 {p.Stress:0.#} / 100",15,p.Stress>70?red:mute,180,2);
        if(p.MainSecret!=SecretArt.None){
            var book=World.BookOf(p.MainSecret);int top=DetailY+51;
            Fill(x,top,DetailWidth,76,new Color(red,.08f));
            T(x+13,top+29,"主修",16,red);
            ItemIcon(book.Name,x+70,top+21,37);
            T(x+94,top+30,book.Name+"  ›",20,jade,DetailWidth-103,0,true);
            T(x+13,top+61,book.Requirement+"  ·  神通冷却 "+book.Cooldown+" 秒",16,jade,DetailWidth-20);
            if(Hit(x,top,DetailWidth,76,()=>{Open(Page.School);sub=2;}))ProfileNote(book.Name,book.Text,"查看秘籍");
        }else if(p.Arts.Count==0)Paragraph(x,DetailY+82,"尚未悟道。可自行感悟、随师修习，或在前人遗迹中获得传承。",17,24,3,ink);
        for(int i=0;i<p.Slots;i++){
            Law f=world.Laws[p.Arts[i]];int y=DetailY+51+(i+p.LawOffset)*87;bool primary=i+p.LawOffset==0;
            bool hot=Hit(x,y,DetailWidth,75,()=>SeeLaw(f,p.Id));
            if(hot)ProfileNote(f.Name,f.Summary(),"点击追溯功法传承");
            Fill(x,y,DetailWidth,76,hot?celadon:new Color(ink,.035f));
            Fill(x,y,3,76,primary?red:jade);
            T(x+13,y+29,primary?"主修":"辅修",16,primary?red:mute);
            ItemIcon(f.Name,x+70,y+21,37,true);
            T(x+94,y+30,f.Name+"  ›",20,hot?jade:ink,DetailWidth-103,0,true);
            string effect=f.Active(p)?f.Category+"  ·  "+(f.HasFixedGain?f.BenefitText:string.Join("、",f.Skills.Select(World.SkillName))):
                p.Suspended?.Contains(f.Id)==true?"已停运   ·   仍可传授":"待运转   ·   需"+f.Requirement;
            T(x+13,y+61,Short(effect,25),16,f.Active(p)?jade:mute,DetailWidth-20);
        }
        var strike=world.PreviewStrike(p);
        string state=strike.Power<=0?"暂无可用招式":
            p.Wearing(BodySlot.Weapon)?.Info.Name==strike.Name?strike.Name+"  ·  兵器普攻":
            p.Bag.Worn(GearSlot.Attack) is {} g&&g.Info.Name==strike.Name?$"{strike.Name} · {(g.Info.Law!=null?g.Info.Effect:"伤害 "+g.FixedPower)} · 耗储灵 {world.GearCost(g)}":
            world.PreviewSchool(p) is {} hit&&strike.Name==hit.Name?$"{hit.Name}  ·  耗灵 {hit.Mana:0.#}":strike.Name+"  ·  符箓";
        int inset=strike.Power>0&&ItemIcon(strike.Name,x+13,718,33)?33:0;
        T(x+inset,724,state,16,jade,255-inset);
        T(DetailEnd,724,p.Rank==0?"炼气":$"{World.PathName(p.Path)}  ·  灵力 {p.Spirit:0.#}",16,mute,171,2);
        bool wolves=p.Path==Discipline.Spirit;
        Btn(x,766,wolves?208:430,45,"功法与秘籍",()=>Open(Page.School),1,18);
        if(wolves)Btn(x+222,766,208,45,$"随行灵狼  {p.Wolves?.Count??0} 只",()=>{Open(Page.School);sub=1;},1,18);
        Btn(x,820,208,40,"兼修与心魔",()=>Open(Page.Cultivation),0,18);
        bool insight=!p.Child&&World.InsightRealm(p.Rank);
        if(insight)Btn(x+222,820,208,40,"参悟新功法",()=>{
            if(!Inspecting||part!=3||selected!=p.Id)return;
            if(!world.Awaken(p,true)){Notice("当前无法参悟");return;}
            var law=world.Laws[^1];
            Notice($"{p.Name}悟出《{law.Name}》  ·  {law.BenefitText}");
        },1,18);
        else{
            Border(x+222,820,208,40,line);
            T(x+326,846,"参悟新功法",18,mute,200,1);
        }
        if(toastLife<=0&&ProfileHover(x+222,820,208,40))ProfileNote("参悟新功法",insight?
            "引导此人自悟一门新功法，记入生平。无需秘籍。":"筑基、结丹或元婴期的成年修士可以参悟。");
    }

}
