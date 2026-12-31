using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    int fieldSite=-1;
    void OpenField(int tab=0,int site=-1){
        foundingDetail=null;
        Open(Page.Field);sub=tab==0&&world.Get(selected)==null?1:tab;fieldSite=site;
    }
    static readonly string[] fieldTabs=["修士行止","个人洞府","灵石矿脉","临时集市","筹资与领地","药庐  U","山野妖兽","山野物产"];
    Rect2 FieldTabBounds(int tab){
        int first=world.Get(selected)==null?1:0;
        int span=920/(fieldTabs.Length-first-(World.FairsEnabled?0:1));
        int position=tab-first-(!World.FairsEnabled&&tab>3?1:0);
        return new(260+position*span,195,span-12,42);
    }
    void FieldPanel(){
        // A traveller can still own a cave in another world. Only its
        // detail view belongs there. Lists always describe the map on screen.
        int fieldMap=fieldSite>=0?world.Area[fieldSite]:current;
        Modal("山野见闻",world.Maps[fieldMap].Name+"  ·  每格一里");
        int first=world.Get(selected)==null?1:0;
        for(int j=first;j<fieldTabs.Length;j++){
            if(j==3&&!World.FairsEnabled)continue;
            int id=j;var tab=FieldTabBounds(j);
            ArchiveTab((int)tab.Position.X,(int)tab.Position.Y,(int)tab.Size.X,(int)tab.Size.Y,fieldTabs[j],
                ()=>{if(id==5)OpenMedicine();else if(id==7)OpenProduce();else OpenField(id);},j==sub,18);
        }
        int y=259;
        void Row(string title,string text,int site,Action? detail=null,string verb="详情",bool urgent=false){
            bool hot=detail!=null&&Hit(260,y,691,72,detail);
            if(hot||urgent)Fill(260,y,918,72,hot?celadon:new Color(red,.06f));
            Rhombus(271,y+23,4,urgent?red:jade);
            T(288,y+29,title,19,urgent?red:ink,650,0,true);
            T(288,y+57,text,16,mute,656);
            Line(261,y+75,910,line);
            if(detail!=null)Btn(962,y+15,95,40,verb,detail,1);
            if(site>=0)Btn(1068,y+15,94,40,"定位",()=>{Open(Page.Game);selected=0;Locate(site);zoom=1.75f;});
            y+=80;
        }
        void Empty(string caption)=>T(720,450,caption,20,mute,820,1);
        if(sub==6){
            if(!world.IsGreatWild(fieldMap)){
                Empty("妖兽只在十万大山出没。");
                if(world.Mountains!=null)Btn(629,481,182,44,"查看十万大山",OpenGreatWild,1,18);
                return;
            }
            var beasts=world.BeastsOn(fieldMap).Where(b=>b.Dead<0).OrderByDescending(b=>b.Mountain&&b.Boss)
                .ThenByDescending(b=>b.Boss).ThenBy(b=>b.Id).ToArray();
            foreach(var b in beasts.Skip(index*6).Take(6)){
                var m=world.Maps[fieldMap];
                string place=world.GeoName(fieldMap,b.Cell%m.Width,b.Cell/m.Width);
                if(place=="")place="山野";
                string spoils=World.BeastYield(b);
                if(ProfileHover(260,y,692,72)){
                    var track=world.BeastClue(b);
                    Hint(b.Name,spoils+"\n"+(track==""?"":track+"\n")+World.WildTactic(b.Kind));
                }
                Row($"{b.Name}    ·    {place} ({b.Cell%m.Width}, {b.Cell/m.Width})",spoils,-1,
                    ()=>ViewWild(fieldMap,b.Cell),"定位",b.Mountain&&b.Boss);
                if(b.Boss)continue;
                Btn(1068,y-65,94,40,"循迹",()=>{
                    string clue=world.BeastClue(b,out var spot,out var herb);
                    if(spot is {} h)GoToProduce(h);
                    else if(herb is {} plant)GoToHerb(plant);
                    Notice(clue);
                });
            }
            if(beasts.Length==0)Empty("山中暂未见妖兽。");
            T(260,796,"悬停看栖地、踪迹与取材线索",16,mute,300);
            Pager(beasts.Length,6,720,771);return;
        }
        if(sub==0){
            var p=world.Get(selected)!;
            int location=world.OnMap(p);
            if(location<0||p.CrossingId!=0||p.Guardian>0&&world.Get(p.Guardian) is {CrossingId:>0}){
                Empty(p.Name+"正在跨界途中，抵达后可查看当地见闻。");
                Btn(625,482,190,43,"查看近况",()=>{Open(Page.Game);part=0;},1);
                return;
            }
            if(location!=current){
                Empty(p.Name+"身在"+world.Maps[location].Name+"，当前查看的是"+world.Maps[current].Name+"。");
                Btn(625,482,190,43,"前往并跟随",()=>Select(p.Id,true),1);
                return;
            }
            string address=p.Settled?"常住 "+world.Place(p.Home):p.BuildingUntil>0?"开辟中，尚未定居":"尚未定居";
            bool pressure=world.Wild&&!p.Child;
            ArchiveNight(260,258,918,pressure?181:148);
            if(Hit(276,264,304,131,()=>Select(p.Id)))Fill(276,264,304,131,new Color(jade,.09f));
            T(288,305,p.Name,27,jade,161,0,true);
            T(454,304,p.Action(),17,ink,122);
            T(288,343,address,16,mute,287);
            T(288,377,world.RealmName(p)+"  ·  "+p.Age(world.Tick)+" 岁",16,ink,281);
            Fill(588,277,1,110,new Color(mute,.35f));
            ArchiveStat(700,300,172,"神识",world.Sense(p)+" 里",ink,true);
            ArchiveStat(878,300,160,"已知灵地",p.Sights.Count+" 处",mute,true);
            ArchiveStat(1060,300,158,"已知矿脉",p.Prospects.Count+" 座",jade,true);
            string funds=p.Cargo.Count>0?$"在途 {p.Cargo.Sum(d=>d.Amount+d.Wage):N0} 灵石":world.SavingFor(p);
            T(621,379,(p.Hidden?"隐藏气息":"气息外显")+(funds==""?"":"    ·    "+funds),16,mute,540);
            y=418;
            if(pressure){
                var needs=world.CultivationNeeds(p);
                Line(288,392,859,line);
                void Score(int left,string label,int value,string tip){
                    T(left,423,label,17,ink,92);
                    T(left+139,423,value.ToString(),19,value>=75?red:jade,46,2,true);
                    if(ProfileHover(left,395,170,42))Hint(label+"  "+value+" / 100",tip);
                }
                Score(288,"修仙压力",needs.Total,"取居所、灵石和寿限三项的平均值。压力大时更看重修炼，少约人出游、入山。");
                Score(510,"居所压力",needs.Housing,"露宿缺少庇护，打坐也慢。借住可暂缓压力，洞府越好越安心，有宗门床位也能安居。");
                string oreView=world.LocalOreDoubt(p) switch{
                    98=>"多方勘察未见矿脉，转谋生计，偶尔复勘。",
                    80=>"多处勘察未果，认为此地少矿，减少探矿。",
                    40=>"几次探矿扑空，开始怀疑此地少矿。",
                    _=>"山脉外围容易出矿，具体矿口要亲自发现或打听。"};
                if(p.RidgeSearch is {Ridge:>=0} survey&&survey.Map==location&&survey.Revision==world.Maps[location].Revision&&
                   !p.Prospects.Values.Any(n=>n.Mouth>=0&&world.Area[n.Mouth]==location&&
                       world.Maps[location].Connected(world.Cell(p.Site),world.Cell(n.Mouth))))
                    oreView+="\n已选定山脉，正准备沿山脚逐段勘察。";
                Score(732,"灵石压力",needs.Stones,world.SavingFor(p)+"\n按尚缺的比例计算。\n"+oreView);
                Score(954,"寿限压力",needs.Time,"按此地修炼速度，比较修到下一次冲关所需的时间与余寿，预留闭关时间。");
                y=450;
            }
            Row($"当地灵气 {world.Aura(p.Site):0.##}    打坐效率 {world.Efficiency(p):P0}    预计年增修为 {world.Rate(p):N0}",
                world.Place(p.Site)+(string.IsNullOrEmpty(p.Intent)?"":"   ·   "+p.Intent),p.Site);
            if(world.FlightFor(p) is {} flight){
                bool ore=flight.Store!=null;
                var step=flight.Step(world.Tick) switch{RescueStep.Approach=>ore?"接应运矿人":"飞往求救处",RescueStep.Reach=>"俯身伸手",
                    RescueStep.Lift=>"拉起同乘",_=>ore?"同乘赴库":"同乘返岸"};
                string left=flight.Range==int.MaxValue?"不限":flight.Left(world.Tick).ToString("0.##")+" 格";
                int other=p==world.Get(flight.Helper)?flight.Passenger:flight.Helper;
                Row(World.WayName(flight.Mode)+" · "+step+"  ·  "+world.Get(other)!.Name,
                    $"本次剩余航程 {left}    {(ore?"赴库":"返岸")}预留 {flight.ReturnSpan*(1-flight.Back(world.Tick)):0.##} 格",flight.Bank,()=>Select(other),"同行者");
            }
            else if(p.Water is {} w)Row("落水求救",$"体力 {w.Stamina:F1}   气血 {w.Health:F1}   响应 {w.Help.Count} 人",p.Site,urgent:true);
            else if(p.Stranded)Row("孤岛呼救",$"岛上无处落脚，等待修士飞来接应    响应 {p.IslandCalls?.Count??0} 人",p.Site,urgent:true);
            else if(p.InMine>=0)Row(p.Trapped?"矿洞封闭，原地求救":"洞内采矿",$"本次所得 {p.ShiftStones}   本年已采 {p.Worked} 刻   意愿参考 {world.MineBudget(p)} 刻",p.InMine,()=>OpenField(2,p.InMine),urgent:p.Trapped);
            else if(p.Cargo.Count>0){
                var shipment=p.Cargo[0];
                string payee=shipment.Recipient<0?"等待主事交接":world.Sects.GetValueOrDefault(shipment.Recipient)?.Name??"原宗门已解散";
                Row("送缴中  ·  "+payee,$"待交库 {shipment.Amount}    交付后领取 {shipment.Wage}    共携带 {p.Cargo.Count} 批",shipment.Mine);
            }
            else if(p.Worked>0)Row("本年采矿 "+p.Worked+" 刻","已离开矿洞",-1);
            if(p.Cave>=0){
                var home=world.Caves[p.Cave];Row(home.Level+"级个人洞府",home.Heir>0?"指定继承人 "+world.Who(home.Heir):"未指定继承人",home.Site,()=>OpenField(1,home.Site));
            }
            if(world.MemberOf(p) is {} sect)Row(sect.Name+" · "+world.PositionInSect(p),world.Lodging(p),sect.Site,()=>OpenSect(sect));
            var nearby=world.People.Select(q=>world.Perceived(p,q)).Where(n=>n!="").Take(3).ToList();
            T(268,y+35,"神识所察",17,jade,89,0,true);
            T(368,y+35,nearby.Count==0?"暂未察觉他人":string.Join("    ",nearby),16,mute,806);
            return;
        }
        if(sub==1){
            var entries=world.Caves.Values.Where(c=>world.Area[c.Site]==fieldMap&&(fieldSite<0||c.Site==fieldSite)).ToList();
            if(entries.Count==0)Empty("本界还没有洞府。筑基后才可开辟，一级需一百枚灵石。");
            foreach(var c in entries.Skip(index*6).Take(6)){
                string status=c.Empty?$"无主 · 距降级尚余 {20-c.Decay/1200d:0.#} 空置年":c.Donated>=0?"宗门公产":world.Who(c.Owner)+"  ·  "+(c.Heir==0?"未指定继承人":"留给"+world.Who(c.Heir));
                Row(c.Level+"级洞府  ·  "+status,$"{world.Place(c.Site)}   灵气 {world.Aura(c.Site):F2}   打坐 {100*c.Efficiency:0}%"+(c.Inlaid?"   灵髓聚灵":"")+(c.Owner>0?"   道侣、父母、子女可同修":""),c.Site,c.Owner>0?()=>Select(c.Owner):null,"洞主");
            }
            Pager(entries.Count,6,720,771);return;
        }
        if(sub==2&&fieldSite>=0&&world.Mines.TryGetValue(fieldSite,out var v)){
            Row(v.Name+"  ·  "+(v.Mouth<0?"封洞停采":v.Refill>0?"采空休养":v.Manager<0?v.Flags.Count==0?"无主":"协商主事":world.Sects[v.Manager].Name+"主事"),
                $"余量 {v.Remaining/600d:0.##} / {v.Full/600} 人年    开采 {v.Workers.Count(id=>world.Get(id)?.Trapped==false)} / {v.Capacity} 人    散修上缴 {v.Quote}%    共采 {v.Flags.Count} 宗",v.Site,()=>OpenField(2),"全部矿脉",v.Mouth<0);
            T(282,y+34,v.Mouth<0?"洞内被困名单":"洞内采矿名单   ·   点击姓名查看详情，开启跟随后显示挥镐动作",17,jade,850);y+=50;
            foreach(int id in v.Workers.Skip(index*4).Take(4)){
                var a=world.Get(id)!;Row(a.Name,a.Action(),-1,()=>Select(id,false),"查看");
                Btn(1068,y-65,94,40,"跟随",()=>{Select(id,true);zoom=2.6f;Track(a);});
            }
            string location=v.Mouth<0?"同山暂无可用入口":world.Place(v.Mouth);
            string state=v.Refill>world.Tick?$"距复矿 {(v.Refill-world.Tick)/(double)World.Year:0.##} 年":v.Mouth<0?"洞内呼救，不消耗体力":$"本班登记 {v.Queue.Count} 人    驻守 {v.Guards.Count} 人";
            T(282,723,location+"   ·   "+state,16,jade,885);
            if(v.Flags.Count>0)T(282,748,"立旗    "+string.Join("、",v.Flags.Select(id=>world.Sects[id].Name)),16,mute,885);
            Pager(v.Workers.Count,4,720,771);return;
        }
        if(sub==2){
            var entries=world.Mines.Values.Where(v=>world.Area[v.Site]==current).ToList();
            foreach(var deposit in entries.Skip(index*6).Take(6))Row(deposit.Name+"  ·  "+world.Place(deposit.Site),
                deposit.Mouth<0?"矿口封闭":$"开采 {deposit.Workers.Count} / {deposit.Capacity} 人    剩余 {deposit.Remaining/600d:0.##} 人年    立旗 {deposit.Flags.Count} 宗",deposit.Site,()=>OpenField(2,deposit.Site),urgent:deposit.Mouth<0);
            if(entries.Count==0)Empty("本界暂无矿脉，可在地形画笔中放置矿山。");
            Pager(entries.Count,6,720,771);return;
        }
        if(sub==3&&fieldSite>=0){
            var fair=world.Fairs.FirstOrDefault(f=>f.Site==fieldSite&&world.FairSite(f.Site));
            if(fair==null){Empty("此处集市已散。点击上方临时集市查看其他地点。");return;}
            Row((fair.Open?"开市":"筹备中")+"  ·  "+world.Place(fieldSite)+(fair.Open?"  ·  "+fair.Stalls.Count+" 摊":"  ·  "+world.Who(fair.Host)+" 携货相邀"),
                fair.Open?"点看摊主，按 F4 可查此地全部挂单。":"邀集者须备足余货，三人到场且买卖相合才开市。",fieldSite,()=>OpenField(3),"全部集市");
            index=Math.Clamp(index,0,Math.Max(0,(fair.Stalls.Count-1)/5));
            foreach(int id in fair.Stalls.Skip(index*5).Take(5)){
                if(world.Get(id) is not {} seller)continue;
                Row(seller.Name+"  ·  "+world.RealmName(seller),world.StallSummary(seller),
                    -1,()=>Select(id,true),"看摊主");
            }
            Pager(fair.Stalls.Count,5,720,771);return;
        }
        if(sub==3){
            var entries=world.Fairs.Where(f=>world.Area[f.Site]==current&&world.FairSite(f.Site)).ToList();
            foreach(var f in entries.Skip(index*6).Take(6))Row((f.Open?"开市":"筹备中")+"  ·  "+world.Place(f.Site),
                (f.Host==0?"自然聚集":world.Who(f.Host)+"相邀")+(f.Open?"   摊主 "+f.Stalls.Count+" 人   ·   "+string.Join("、",f.Stalls.Take(5).Select(world.Who)):"   携货候客，尚未开市"),f.Site,()=>OpenField(3,f.Site));
            if(entries.Count==0){
                Empty("暂无集市。相邀须三人到场，自发开市须五里内五人买卖相合。");
                T(720,492,$"宗门领地外，寄售余货底价合计满 {world.I("fairValue")} 灵石可设摊。零星货可当面交易。",17,mute,820,1);
            }
            Pager(entries.Count,6,720,771);return;
        }
        if(foundingDetail is {} detail){FoundingDetail(detail);return;}
        var lines=new List<Action>();
        foreach(var f in world.Funds.Where(f=>world.Area[f.Site]==fieldMap))
            lines.Add(()=>{
                var leader=world.Get(f.Leader);
                string stage=f.LandShort>0?$"购地款尚缺 {f.LandShort}":f.Short>0?"筹资中":
                    leader==null?"待推举主事":!world.CanBuild(leader,f.Site)?"山门选址暂不可建":
                    leader.Site!=f.Site||leader.Moving?(f.RecheckPlot<0?"已另择山门":"待主事归位")+" · "+leader.Action():
                    f.RecheckPlot>0?"上次地基被占 · 待复勘":
                    "主事在场 · 待勘定空地并动工";
                string title=f.PublicCall&&f.Short>0?"建宗募捐大会":"筹备开宗";
                Row(title+"  ·  "+world.Who(f.Leader),
                    $"已筹 {World.FoundingCost-f.Short:N0} / {World.FoundingCost:N0}    实收捐款 {f.Received}    {stage}",f.Assembly?.Site??f.Site,
                    ()=>OpenFoundingDetail(f),"筹资详情");
            });
        foreach(var s in world.Sects.Values.Where(s=>world.Area[s.Site]==current))
            lines.Add(()=>Row(s.Name+"   ·   "+(s.Declining?"衰败":s.Broken?"断路":"山门安定")+"   ·   战力 "+world.SectPower(s).ToString("0.##"),
                $"领地 {s.Land.Count} 格   争议 {s.Claims.Count} 格   弟子 {s.Disciples} 人    占矿 {world.Mines.Values.Count(v=>v.Flags.Contains(s.Site))} 座   参考上限 {world.Quota(s)} 座",s.Site,()=>OpenSect(s)));
        foreach(var d in world.Borders.Where(d=>d.Event!=""&&world.Area[d.A]==current))
            lines.Add(()=>Row(world.Sects[d.A].Name+" · "+world.Sects[d.B].Name,d.Event+(d.War?" · 交战中":""),d.A));
        if(lines.Count==0)Empty("尚无人筹备开宗。独创或合创均需一千枚灵石。");
        foreach(var show in lines.Skip(index*6).Take(6))show();
        Pager(lines.Count,6,720,771);
    }
}
