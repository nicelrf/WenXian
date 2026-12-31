using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    int wildDepth,wildPick;
    void OpenGreatWild(){
        if(world.Mountains is not {} w){Notice("本世界没有十万大山");return;}
        mountainGateList=false;mountainInvitees=null;
        if(world.Get(world.PossessedId) is {} p&&world.IsGreatWild(world.OnMap(p))){
            int c=world.ActualCell(p);var m=world.Maps[world.GreatWildMap];
            wildPick=w.Dens.IndexOf(w.Dens.MinBy(d=>m.DistanceSquared(d.Cell,c))!);
        }else wildPick=0;
        wildDepth=wildPick/6;
        Open(Page.GreatWild);toastLife=0;
    }
    void WildButton(){
        if(AtlasShown&&world.IsGreatWild(current))return;
        int x=AtlasShown?328:188+world.Maps[current].Name.Length*17,y=AtlasShown?189:104;
        Fill(x,y,134,39,page);
        Shortcut(x,y,134,39,"",world.IsGreatWild(current)?"兽巢   Y":"十万大山   Y",OpenGreatWild,"查看界门、兽巢和山中险情。",false,16);
    }
    void ViewWild(int map,int cell){
        Open(Page.Game);selected=following=0;SwitchMap(map);zoom=2.05f;
        var (x,y)=world.Maps[map].Point(cell);
        if(world.IsGreatWild(map)&&world.Mountains!.Dens.FirstOrDefault(d=>d.Cell==cell) is {} den&&World.LesserBoss(den.Kind)){
            zoom=den.Kind==6?.89f:1.25f;
            camera=new(x,y-(den.Kind==6?132:78));
        }else camera=new(x,y-24);
        toastLife=0;
    }
    void WildTravel(Actor p,int cell){
        string err=world.ControlMove(world.GreatWildMap,cell);
        if(err!=""){Notice(err);return;}
        Open(Page.Game);FocusControl(p);zoom=world.Mountains!.Dens.Any(d=>d.Cell==cell&&World.LesserBoss(d.Kind))?1.18f:Math.Max(zoom,1.8f);
        Notice(speed==0?"已启程，按 0 继续":"已启程");
    }
    void WildReturn(Actor p){
        var err=world.ControlWildReturn();
        if(err!=""){Notice(err);return;}
        Open(Page.Game);FocusControl(p);
        Notice(speed==0?"已安排还界，按 0 继续":"已安排还界");
    }
    void WildOrders(Actor p){
        var beast=world.WildThreat(p);var h=world.WildCombat.GetValueOrDefault(p.Id);
        bool inside=world.IsGreatWild(world.OnMap(p));
        void Order(int x,int width,string title,Action action,string tip)=>Shortcut(x,737,width,45,"",title,action,tip,false,16);
        Order(31,138,inside?"山图  Y":"十万大山  Y",OpenGreatWild,"查看山界的界门、兽巢和妖兽。");
        Order(171,130,"停步  Z",()=>ControlKey(Key.Z),"右键走位，按 Z 停步。停步后可拾取遗材。");
        if(inside)Order(303,143,"拾取遗材",()=>OrderResult(world.GatherWild(p),"遗材已收入储物袋"),"停在巢穴三格内，拾取妖兽留下的材料。");
        else Order(303,143,"储物袋",()=>{FocusControl(p);OpenPouch();},"查看狩猎所得的百工材料与灵石。");
        if(beast!=null){
            Order(448,75,"出招",()=>OrderResult(world.ControlStrikeBeast(p,beast,huntChoice)),"攻击来袭妖兽，也可直接左击目标。");
            Order(526,79,"猎妖换招",()=>NextHuntAttack(p),"当前选招 · "+huntChoice);
            Order(607,130,"闪身  E",()=>OrderResult(world.WildEvade(p),"闪身"),"闪避六刻，耗一成体力，十八刻后可再次闪避。");
        }else{
            Order(448,140,"猎妖换招",()=>NextHuntAttack(p),"当前选招 · "+huntChoice);
            Order(591,143,"储物袋",()=>{FocusControl(p);OpenPouch();},"查看携带的物品。");
        }
        if(inside)Order(739,165,"撤离还界",()=>WildReturn(p),"就近走界门或遁空返回出发地。");
        if(beast==null&&h==null||world.Control!.TargetId!=0||controlPicker!=0||world.Piloting)return;
        Ribbon(20,622,900,50);
        T(39,654,$"气血 {1-(h?.Loss??0):P0}",16,BarWhite,124,0,true);
        Bar(154,644,120,(float)(1-(h?.Loss??0)),BarMint);
        if(beast is {Boss:true,Strike:>0,Cast:{} cast}){
            var art=World.BossArt(beast);
            string wave=art.Waves>1?$" {cast.Wave+1}/{art.Waves}":"";
            T(297,654,$"{art.Name}{wave}  {(beast.Strike-world.Tick)*.1:0.0} 秒   ·   {art.Hint}",16,BarGold,456,0,true);
        }else T(297,654,h?.NextAttack>world.Tick?$"{h.Move}  ·  收招 {(h.NextAttack-world.Tick)*.1:0.0} 秒":beast==null?"脱战后缓慢恢复":beast.Name+"   ·   "+huntChoice+"   ·   左击出招",16,BarGold,456);
        T(903,654,h?.Ready>world.Tick?$"闪身 {(h.Ready-world.Tick)*.1:0.0} 秒":"闪身可用",15,mute,151,2);
    }
    void WildPortrait(int kind,int dir,Rect2 space,float maxSize){
        LiveWilds.Portrait(kind,space,maxSize);
    }
    void WildPanel(){
        if(mountainGateList){MountainGatePanel();return;}
        var w=world.Mountains!;int map=world.GreatWildMap;
        var m=world.Maps[map];
        var p=world.Get(world.PossessedId);
        bool inside=p!=null&&world.IsGreatWild(world.OnMap(p));
        Modal("十万大山","修士可从界门步行入山，也可凭遁术择地落脚。由山麓深入，险情渐重。",110,46,1220,808);
        T(1196,100,$"存活 {w.Beasts.Count(b=>b.Dead<0)}  ·  入山修士 {w.Visits.Count}",17,jade,594,2,true);
        LoadWildLand();
        for(int i=0;i<4;i++){
            int id=i;Btn(146+i*167,174,154,42,World.WildDepth[i],()=>{wildDepth=id;wildPick=id*6;},wildDepth==id?1:0,19);
        }
        if(world.MountainGates.Count>0)Btn(832,122,132,36,"查看界门",()=>OpenMountainGateList(),0,17);
        T(155,249,"守兽与巢位",16,mute);T(473,249,"在巢",16,mute,65,1);T(638,249,"遗材",16,mute,141,1);
        for(int i=0;i<6;i++){
            int index=wildDepth*6+i,y=265+70*i;var d=w.Dens[index];
            var guard=w.Beasts.FirstOrDefault(b=>b.Den==index&&b.Map==map&&b.Scout is {Team:>=0}&&b.Dead<0);
            int displayed=guard?.Kind??d.Kind;
            var beast=World.WildKinds[displayed];
            bool hot=Hit(145,y,658,65,()=>wildPick=index);
            Fill(145,y,658,65,wildPick==index?celadon:hot?new Color(jade,.11f):new Color(ink,.035f));
            if(wildPick==index)Fill(145,y,4,65,jade);
            WildPortrait(displayed,1,new(157,y+4,78,56),1.27f);
            T(248,y+27,beast.Name,20,ink,118,0,true);
            T(248,y+51,guard!=null?"巡山队":World.LesserBoss(d.Kind)?"小首领":"游荡",15,mute,118);
            T(382,y+38,$"({d.Cell%m.Width},{d.Cell/m.Width})",15,mute,100,1);
            T(473,y+38,$"{w.Beasts.Count(b=>b.Den==index&&b.Map==map&&b.Dead<0)}",20,jade,64,1,true);
            T(636,y+38,d.Fresh<=world.Tick?"可拾取":$"还需 {(d.Fresh-world.Tick+49)/50} 月",17,d.Fresh<=world.Tick?jade:mute,130,1);
            T(763,y+39,"›",24,wildPick==index?jade:mute,34,1);
        }
        var den=w.Dens[wildPick];
        var team=w.Patrols.FirstOrDefault(t=>t.Den==wildPick);
        var guards=w.Beasts.Where(b=>b.Den==wildPick&&b.Map==map&&b.Dead<0).ToArray();
        var sentinel=guards.FirstOrDefault(b=>b.Scout is {Team:>=0})??guards.MaxBy(b=>world.BeastHealth(b));
        var skill=World.WildKinds[sentinel?.Kind??den.Kind];
        Fill(832,174,458,236,paperInset);
        void Icon(string key,V foot,float scale){
            if(!wildPieces.TryGetValue(HabitatKey(key,den.Kind),out var piece))return;
            float z=Math.Min(piece.Scale*scale,Math.Min((foot.Y-221)/piece.Pivot.Y,171/piece.Rect.Size.X));
            DrawTextureRectRegion(piece.Texture??wildLand!,new Rect2(foot-piece.Pivot*z,piece.Rect.Size*z),piece.Rect);
        }
        if(WildStage.Rigged(den.Kind))WildSiteIcon(den);
        else{
            Icon("land",new(938,336),1.36f);Icon("den",new(1056,368),1.42f);
            if(den.Fresh<=world.Tick)Icon("detail",new(935,371),1.4f);
        }
        if(sentinel!=null)WildPortrait(sentinel.Kind,3,new(1119,222,162,171),2.6f);
        T(852,208,"兽巢   ·   "+World.WildDepth[wildDepth],19,BarGold,225,0,true);
        T(1272,208,$"({den.Cell%m.Width}, {den.Cell/m.Width})",16,mute,146,2);
        T(846,451,sentinel==null?"兽踪暂歇":sentinel.Title+" · "+sentinel.Name,24,ink,332,0,true);
        T(1277,449,sentinel!=null?$"气血 {sentinel.Hp:P0}":"",17,jade,155,2);
        int wind=skill.Windup;
        bool lesser=World.LesserBoss(den.Kind);
        if(lesser)T(846,489,$"气血上限 {world.BossVitality:N0}   ·   基础伤害 {world.BossPower:N0}",17,ink,429);
        else T(846,489,$"{skill.Art}   ·   蓄势 {Math.Max(4,wind*world.I("wildsWarning")/100)/10d:0.0} 秒   ·   波及 {skill.Radius} 格",17,ink,429);
        if(new Rect2(835,419,451,88).HasPoint(pointer)&&sentinel!=null)
            Hint(sentinel.Name,$"气血 {world.BeastHealth(sentinel)*sentinel.Hp:N0} / {world.BeastHealth(sentinel):N0}，体格 {sentinel.Size}%，攻击距离 {World.WildReach(sentinel):0.#} 格。{World.WildTactic(sentinel.Kind)}");
        T(846,527,$"巢中遗材   {World.WildMaterials[wildDepth>=2?1:0]} × {1+wildDepth/2}",17,jade,429);
        T(846,560,lesser?"强妖有机会掉落雷纹兽骨或蛟龙逆鳞。":"山中猎妖有机会得到百年兽血，强妖可出雷纹兽骨。",16,mute,433);
        Line(846,581,430,line);
        if(lesser){
            var arts=World.BossArts(den.Kind);
            for(int i=0;i<arts.Length;i++){
                var art=arts[i];int y=612+30*i;
                bool active=sentinel is {Strike:>0}&&sentinel.Cast?.Index==i;
                T(846,y,art.Name,17,active?new Color("963e24"):ink,71,0,true);
                T(921,y,$"{world.BossWind(art)*.1:0.0} 秒",15,jade,60);
                T(985,y,art.Hint,15,mute,298);
                if(new Rect2(842,y-22,446,28).HasPoint(pointer)){
                    string extra=art.Waves==1?"":$"，共 {art.Waves} 段，间隔 {world.BossWind(art,1)*.1:0.0} 秒";
                    Hint(art.Name,$"每段为基础伤害的 {art.Force:P0}{extra}。右键走出预警区，或按 E 闪身。");
                }
            }
        }else if(team!=null){
            var members=guards.Where(b=>b.Scout is {Team:>=0}).Select(b=>b.Name).ToArray();
            T(846,612,members.Length>0?"巡山  ·  "+string.Join("、",members):"巡山队暂歇",17,ink,430,0,true);
            T(846,643,$"警戒 {team.Watch} 格　 巡视 {team.Radius} 格　 最远追击 {team.Leash} 格",16,jade,434);
            T(846,674,"同队会分路合围。避开落点，离开追击范围可脱身。",16,mute,434,0,true);
        }else Paragraph(846,615,"附身后左击妖兽出招，右键走位。红圈扩满前按 E 闪身。巢穴三格内停步可拾遗材，气血耗尽会身亡。",16,24,3,mute);
        Line(146,701,1146,line);
        T(148,738,p==null?"先点选人界修士，按 F 附身后再来。":$"{p.Name}  ·  {world.RealmName(p)}   {world.ControlStatus()}",18,ink,637,0,true);
        string supply=p!=null&&w.Visits.TryGetValue(p.Id,out var v)?$"此行斩妖 {v.Slain}  ·  妖材 {v.Collected}  ·  特产 {v.Rarities}":
            $"特产累计   采集 {w.RaritiesGathered} 份  ·  猎获 {w.RaritiesHunted} 份";
        if(ProfileHover(148,755,328,40))Hint("山中特产","按 U 找伴生珍材，采集与猎获的珍材可带回本界寄售。\n"+
            $"历年采集 {w.RaritiesGathered} 份，猎获 {w.RaritiesHunted} 份。另在兽巢拾取遗材 {w.Foraged} 次。");
        T(148,785,supply,16,mute,p==null?478:328);
        if(p!=null)Btn(489,753,124,44,"查看药庐",()=>OpenMedicine(p));
        Btn(841,736,130,55,"观山",()=>ViewWild(map,sentinel?.Scout!=null?sentinel.Cell:den.Cell),0,19);
        if(p!=null)Btn(980,736,151,55,inside?"前往此巢":"遁空入山",()=>WildTravel(p,den.Cell),1,19);
        if(inside)Btn(1141,736,142,55,"撤离还界",()=>WildReturn(p!),0,18);
    }
}
