using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Camera and controls only. The existing world keeps moving at the player's speed.
    bool inArena,meetView,meetDetail,meetSideFocus;
    int arenaMap;
    Duel? watched;
    Campaign? trackedWar;
    float warZoom;
    V warCamera;
    double cameraTick;
    bool Arena=>inArena&&view==Page.Game&&current==arenaMap&&!placing&&!compassOpen&&terrainBrush==null;
    void ExitArena(){
        inArena=meetView=meetDetail=meetSideFocus=false;watched=null;dodgeGuide=null;toastLife=0;hits.Clear();
        trackedWar=null;
        if(world.Get(following) is {} a)Track(a);
    }
    void ToggleArena(){
        if(inArena){ExitArena();return;}
        if(world.PossessedId!=0){Notice("附身时在原地图操控，可滚轮拉近");return;}
        if(placing||compassOpen||view!=Page.Game)return;
        // The close-up is only for an individual duel. Campaigns stay on the map.
        if(world.Get(selected) is not {Encounter:{CampaignId:0} d} actor||world.Area[d.Site]!=current)return;
        inArena=true;arenaMap=current;watched=d;toastLife=0;hits.Clear();dodgeGuide=null;
        meetView=d.MeetPriority>0;meetDetail=false;
        trackedWar=null;zoom=meetView?MeetZoom:3.95f;following=selected;Track(actor);
    }
    // The gallery is open on the stele side. Fit the complete outer arc
    // including empty places, the standards and the inscription.
    static (float Top,float Bottom) GalleryBounds(MeetWorld m)=>
        (Math.Max(172,.191342f*m.OuterRadius+64),.46194f*m.OuterRadius+35);
    V GalleryCentre(MeetWorld meet){
        var (top,bottom)=GalleryBounds(meet);
        return SitePoint(meet.Site)+new V(0,(bottom-top)*.5f);
    }
    float MeetZoom{
        get{
            if(world.MeetAt(current) is not {Site:>=0} meet)return 2.42f;
            galleryRings=meet.SeatRings;
            var (top,bottom)=GalleryBounds(meet);
            return Math.Min(690f/(top+bottom),680f/(.92388f*meet.OuterRadius+65));
        }
    }
    int galleryRings;
    // The ring has priority. During the hand-off a waiting pair can
    // already be in view, and the last pair still has to sit down.
    static MeetRite? MeetCeremony(MeetWorld m)=>m.Rite??(m.Running==null?m.Preparing??m.Returning:null);
    static bool OnMeetRoute(MeetRite? r,int id)=>r!=null&&(id==r.First||id==r.Second);
    void WatchMeetPerson(int id,bool side=false){
        if(world.Get(id) is not {} a)return;
        selected=following=id;
        meetDetail=true;meetSideFocus=side;
        Track(a);
    }
    void WatchGallery(MeetWorld m){
        if(!m.Announced||m.Site<0)return;
        if(inArena)ExitArena();
        ViewWild(m.Map,world.Cell(m.Site));
        if(world.PossessedId!=0){Notice("大会观战　·　F6 查看签表");return;}
        inArena=meetView=true;meetDetail=meetSideFocus=false;arenaMap=m.Map;trackedWar=null;
        zoom=MeetZoom;toastLife=0;hits.Clear();dodgeGuide=null;watched=null;
        camera=GalleryCentre(m);
        selected=following=0;carry=0;Speed(1);SyncArena();
    }
    void ToggleMeetDetail(){
        if(world.MeetAt(arenaMap) is not {Announced:true} meet)return;
        meetDetail=!meetDetail;
        if(!meetDetail){meetSideFocus=false;SyncArena();}
        zoom=MeetZoom;camera=GalleryCentre(meet);
        if(world.Get(selected) is {} p){following=p.Id;Track(p);}
    }
    void FrameMeet(Actor actor,MeetWorld meet){
        var origin=SitePoint(meet.Site);
        camera=GalleryCentre(meet);
        if(!meetDetail)return;
        // Take in both fighters at the salute. Close in on the same person
        // coming back, retaining the table, stair treads and feet in frame.
        camera=origin-new V(0,13);zoom=3.38f;
        if(world.MeetRiteFor(actor) is not {} rite||!world.MeetProcession(actor,carry,out var motion))return;
        float u=(float)Math.Clamp((FieldTime-rite.Since)/Math.Max(1,rite.Until-rite.Since),0,1);
        if(rite.Phase is "收势" or "还礼" or "转向"){
            // Keep the two figures together, even when the last contact was
            // at the edge of the dais. Hold the composition through the bow.
            if(world.Get(actor.Id==rite.First?rite.Second:rite.First) is {} rival&&
               world.MeetProcession(rival,carry,out var other)){
                var a=new V((float)motion.X,(float)motion.Y);
                var b=new V((float)other.X,(float)other.Y);
                var span=(a-b).Abs();
                float blend=rite.Phase=="收势"?Mathf.SmoothStep(0,1,u):
                    rite.Phase=="还礼"?1:1-Mathf.SmoothStep(0,1,u);
                camera=camera.Lerp((a+b)*.5f-new V(0,13),blend);
                zoom=Mathf.Lerp(zoom,Math.Min(6.1f,Math.Min(1120/(span.X+60),550/(span.Y+66))),blend);
            }
            return;
        }
        float follow=rite.Phase switch{
            "行礼"=>0,
            "登台"=>1-Mathf.SmoothStep(.05f,1,u),
            "退台"=>Mathf.SmoothStep(0,.93f,u),
            _=>1
        };
        if(follow==0)return;
        var subject=new V((float)motion.X,(float)motion.Y);
        // Keep the horizontal landing in frame instead of panning for every
        // vertical weight transfer. Follow the eyes a little ahead of the feet.
        if(motion.Stair!=0)subject.Y=(float)motion.StairLineY;
        float x=subject.X-origin.X;
        float centre=origin.X+Math.Sign(x)*154;
        subject.X=Mathf.Lerp(centre,subject.X,Mathf.SmoothStep(11,44,Math.Abs(subject.X-centre)));
        float lift=motion.Boat?(float)motion.Lift:0;
        camera=camera.Lerp(subject-new V(0,12+7*lift),follow);
        zoom=Mathf.Lerp(zoom,7.4f-3*lift,follow);
    }
    void FocusCampaign(Campaign c){
        if(inArena)ExitArena();
        Open(Page.Game);selected=following=0;SwitchMap(world.Area[c.Site]);
        KeepWarInView(c,true);
    }
    Rect2 WarBounds(Campaign c,out bool fighting){
        // Start at the nearest advancing attacker. A very distant escort
        // should not force the whole realm into a single screen.
        V goal=SitePoint(c.Site);
        V? lead=null;
        Rect2 bounds=default;
        fighting=false;
        foreach(var d in world.ActiveDuels){
            if(d.CampaignId!=c.Id||d.Unit is not {Out:false}||d.Live==null)continue;
            // Independent skirmishes can be kilometres apart. Frame the
            // primary contact. A roster click follows a different front.
            if(c.Front>=0&&d.Site!=c.Front&&
                (SitePoint(d.Site)-SitePoint(c.Front)).LengthSquared()>420*420)continue;
            var at=BattlefieldPoint(d.Live.A);
            bounds=fighting?bounds.Expand(at):new Rect2(at,V.Zero);
            fighting=true;
        }
        bool pursuit=false;
        foreach(var d in world.ActiveDuels){
            if(d.CampaignId!=c.Id||d.Chase==null||
                OnMarch(c,d.First) is not {} runner||OnMarch(c,d.Second) is not {} hunter)continue;
            // The two names share a chase record. A single-frame transition
            // from field to pursuit must keep both bodies on camera.
            if(!fighting&&!pursuit)bounds=new Rect2(runner,V.Zero);
            if(bounds.Grow(fighting?290:530).HasPoint(runner)){
                bounds=bounds.Expand(runner).Expand(hunter);pursuit=true;
            }
        }
        if(!fighting&&!pursuit){
            int id=Vanguard(c,c.SideA,goal);
            if(id!=0)lead=OnMarch(c,id);
            if(lead==null&&c.Front<0&&c.Hold<=0&&c.SideA.Count==0&&world.CourtById(c.Attacker) is {} home)
                lead=SitePoint(home.Site);
            bounds=new Rect2(lead??SitePoint(c.FocusSite),V.Zero);
        }
        bool nearFight=fighting||pursuit;
        var near=bounds.GrowIndividual(nearFight?238:980,nearFight?146:560,nearFight?238:980,nearFight?146:560);
        void Include(List<int> side){
            foreach(int id in side){
                if(OnMarch(c,id) is {} at&&near.HasPoint(at))bounds=bounds.Expand(at);
            }
        }
        Include(c.SideA);Include(c.SideB);
        if(!nearFight&&near.HasPoint(goal)||c.Hold>0&&near.HasPoint(goal))bounds=bounds.Expand(goal);
        return bounds;
    }
    void KeepWarInView(Campaign c,bool snap=false){
        // An explicit pan or mouse-wheel zoom wins over automatic tracking.
        if(!snap&&(trackedWar!=c||camera!=warCamera||zoom!=warZoom)){
            trackedWar=null;return;
        }
        var bounds=WarBounds(c,out bool fighting);
        var span=bounds.Size;
        var center=bounds.GetCenter()-V.Down*18;
        float target=Math.Min(fighting?2.53f:1.94f,Math.Min(966/(span.X+74),568/(span.Y+99)));
        float dt=(float)Math.Max(0,FieldTime-cameraTick);
        float blend=snap?1:1-MathF.Exp(-.31f*dt);
        zoom=Mathf.Lerp(zoom,target,blend);
        // Let the group move within the frame. A single sidestep or a
        // fallen fighter should not shake the entire landscape.
        V shift=center-camera;
        if(!snap&&fighting)shift-=shift.Clamp(new V(-16,-9),new V(16,9));
        if(!snap&&dt<4)shift=shift.LimitLength(160/zoom);
        camera+=shift*blend;
        // Preserve room for the map controls and the fighters' heads on
        // sudden arrivals. Zoom in progressively after a flank withdraws.
        if(!snap&&fighting){
            zoom=Math.Min(zoom,Math.Min(1016/(span.X+44),650/(span.Y+80)));
            float x=510/zoom-18,y=300/zoom-51,b=355/zoom-21;
            camera.X=Math.Clamp(camera.X,bounds.End.X-x,bounds.Position.X+x);
            camera.Y=Math.Clamp(camera.Y,bounds.End.Y-b,bounds.Position.Y+y);
        }
        trackedWar=c;warCamera=camera;warZoom=zoom;cameraTick=FieldTime;
    }
    bool ArenaCamera(Actor a){
        if(!Arena)return false;
        trackedWar=null;
        if(meetView&&world.MeetAt(arenaMap) is {Announced:true} m){
            FrameMeet(a,m);return true;
        }
        if(a.Encounter is not {CampaignId:0,Live:{} duel} d)return false;
        watched=d;
        var p=BattlefieldPoint(duel.A);var q=BattlefieldPoint(duel.B);
        var span=(p-q).Abs();
        zoom=Math.Min(zoom,Math.Min(1130/(span.X+52),540/(span.Y+55)));
        camera=(p+q)*.5f-new V(0,18);
        return true;
    }
    void SyncArena(){
        if(!inArena){
            if(trackedWar is {} mapWar){
                if(!world.Campaigns.Contains(mapWar)||current!=world.Area[mapWar.Site]||selected!=0||placing||compassOpen||terrainBrush!=null)
                    trackedWar=null;
                else if(view==Page.Game)KeepWarInView(mapWar);
            }
            return;
        }
        if(current!=arenaMap||placing||compassOpen||terrainBrush!=null){ExitArena();return;}
        if(view!=Page.Game)return;
        if(meetView){
            if(world.MeetAt(arenaMap) is not {Announced:true} meet){
                selected=following=0;ExitArena();
                Notice("大会已闭幕，点击大会碑查看结果");
            }else{
                var rite=MeetCeremony(meet);
                int first=rite?.First??meet.Running?.First??0;
                int second=rite?.Second??meet.Running?.Second??0;
                watched=meet.Running is {} live?world.Get(live.First)?.Encounter:null;
                if(meetSideFocus&&meetDetail&&
                    (OnMeetRoute(meet.Preparing,selected)||OnMeetRoute(meet.Returning,selected)))return;
                meetSideFocus=false;
                if(first==0){
                    bool reset=selected!=0||galleryRings!=meet.SeatRings;
                    selected=following=0;
                    if(reset){zoom=MeetZoom;camera=GalleryCentre(meet);}
                    return;
                }
                if(selected!=first&&selected!=second&&world.Get(first) is {} fighter){
                    selected=following=first;Track(fighter);
                }
            }
            return;
        }
        if(world.Get(selected)?.Encounter is {} d){
            if(d.CampaignId!=0)ExitArena();
            else watched=d;
            return;
        }
        if(watched is {Ongoing:true} last)
            watched=world.Duels.LastOrDefault(x=>x.First==last.First&&x.Second==last.Second&&x.Started==last.Started);
        if(watched==null||world.Tick-watched.Tick>55)ExitArena();
        else following=0;
    }
    static readonly Color arenaInk=new("f6f3ec"),arenaLine=new("cdcac0"),arenaCoral=new("a5402a"),arenaMint=new("266657");
    void ArenaSlab(float x,float y,float w,float h)=>Frame(x,y,w,h);
    void ArenaBtn(int x,int w,string label,Action cb,bool light=false)=>Btn(x,826,w,48,label,cb,light?1:0,17);
    // Use the margins of the score strip, leaving the whole arena clear.
    // Each name is a separate shot. Switching shots never changes the duel.
    void MeetSideNames(MeetWorld m){
        var main=MeetCeremony(m);
        void Pair(MeetRite? r,int x,string title){
            if(r==null||r==main)return;
            ArenaSlab(x,15,122,74);
            T(x+61,35,title,15,jade,110,1);
            void Name(int id,int y){
                bool focus=meetDetail&&selected==id;
                if(Hit(x+5,y,112,23,()=>WatchMeetPerson(id,true))||focus)
                    Fill(x+5,y,112,23,new Color("36786a94"));
                T(x+61,y+17,world.Who(id),16,focus?jade:ink,106,1);
            }
            Name(r.First,39);Name(r.Second,62);
        }
        if(m.Preparing is {} next)Pair(next,9,"下一场 · "+next.Phase);
        if(m.Returning is {} last)Pair(last,1309,"上一场 · "+last.Phase);
    }
    void GalleryHud(MeetWorld m){
        var rite=MeetCeremony(m);
        ArenaSlab(141,15,1158,74);
        if(rite==null){
            T(720,48,"天下宗门斗法交流大会",22,jade,480,1,true);
            T(720,74,m.Drawn?"下一场即将开始":Lore.Date(m.OpenAt)+" 开赛",16,ink,449,1);
        }else{
            void Name(int id,bool left,Color color){
                if(Hit(left?173:853,23,414,61,()=>WatchMeetPerson(id)))Fill(left?173:853,22,414,60,new Color("36786a72"));
                T(left?180:1260,60,world.Who(id)+(meetDetail&&selected==id?"  ◇":""),23,color,180,left?0:2,true);
                T(left?568:872,59,world.MeetSeat(id)?.Court??"",18,mute,201,left?2:0);
            }
            Name(rite.First,true,arenaCoral);Name(rite.Second,false,arenaMint);
            T(720,49,World.MeetRank(rite.Rank),22,jade,240,1,true);
            string phase=rite.Phase switch{
                "整衣"=>"起身整衣","候场"=>"阶前候场","就位"=>"移步阶前","上阶"=>"拾级登台","下阶"=>"沿阶下台",
                "收势"=>"收势站定","还礼"=>"拱手还礼","转向"=>"转身退台","转身"=>"回身入席",_=>rite.Phase
            };
            if(OnMeetRoute(rite,selected)&&world.Get(selected) is {} who&&
               world.MeetProcession(who,carry,out var travel)&&travel.Boat)
                phase=rite.Leaving?"乘舟归席":"乘舟赴擂";
            T(720,74,phase,16,ink,220,1);
        }
        string note=rite switch{
            {Leaving:true} r=>world.Who(r.Winner)+" 胜　　"+world.Who(r.Winner==r.First?r.Second:r.First)+" 气血降至 10 点",
            {Phase:"整衣"}=>"两宗弟子起身整衣",
            {Phase:"离席"}=>"双方离席，前往石阶",
            {Phase:"候场"}=>"双方在阶前候场",
            {Phase:"就位"}=>"双方前往登台处",
            {Phase:"上阶"}=>"双方沿石阶登台",
            {Phase:"登台"}=>"双方登台",
            {Phase:"行礼"}=>"双方见礼，礼毕开赛",
            _=>m.Drawn?"换场":"诸宗入席　　静候开赛"
        };
        ArenaSlab(104,815,1232,70);
        ArenaBtn(124,121,speed>0?"暂停  空格":"继续  空格",()=>Speed(speed==0?resume:0),speed==0);
        T(277,856,note,18,rite?.Leaving==true?jade:ink,500);
        ArenaBtn(794,137,meetDetail?"全景观战":"近观选手",ToggleMeetDetail,meetDetail);
        T(976,856,speed==0?"已暂停":speed+" ×",15,mute,80,1);
        ArenaBtn(1025,133,"签表  F6",OpenDuels);
        ArenaBtn(1172,142,"返回地图  V",ExitArena);
    }
    void ArenaHud(){
        if(meetView&&world.MeetAt(arenaMap) is {} meet){
            MeetSideNames(meet);
            if(watched==null){GalleryHud(meet);return;}
        }
        if(watched is not {CampaignId:0} d)return;
        bool tournament=d.MeetPriority>0;
        // Stable colours and side names, including when the two fighters cross.
        void Wing(bool east,Color color){
            int x=east?853:173;
            bool first=east!=tournament;
            int id=first?d.First:d.Second;
            string name=world.Who(id);
            var b=first?d.Live?.A:d.Live?.B;
            int dir=east?-1:1;
            double ratio=1-(first?d.Reply.Loss:d.Attack.Loss);
            string state=b==null?d.Ongoing?d.Stage(id):d.Fallen==id?"身故":"收招":BodyState(b,d.Live!.Deadline);
            string line=b?.Cast is {Resolved:0} s?state+" · "+s.Blow.Move:state;
            if(b?.Meet is {} body){
                ratio=body.Health/body.MaxHealth;
                line=$"{Math.Ceiling(body.Health)} / {Math.Ceiling(body.MaxHealth)}　{state}";
            }
            if(world.Get(id)!=null&&Hit(x,23,414,61,()=>{
                if(tournament&&meetDetail)WatchMeetPerson(id);else Select(id);
            }))Fill(x,22,414,60,new Color("36786a72"));
            if(formation.TryGetValue(id,out var post)){
                GroundRing(post.Foot,14*PersonSize,color,2.0f);
                if(selected==id){
                    V t=post.Foot+V.Down*(10*PersonSize+7);
                    DrawColoredPolygon([t,t+new V(-7,9),t+new V(7,9)],color);
                }
            }
            T(east?x+414:x,52,name+(selected==id&&id>0?"  ◇":""),22,color,186,east?2:0,true);
            T(east?x:x+414,51,Short(line,14),16,ink,219,east?0:2);
            if(!d.Ongoing)return;
            Fill(x,64,414,5,Main.line);
            float bar=(float)Math.Clamp(ratio,0,1)*414;
            if(bar>0)Fill(x+(dir<0?414-bar:0),64,bar,5,color);
        }
        ArenaSlab(141,15,1158,74);
        Wing(false,tournament?arenaCoral:arenaMint);Wing(true,tournament?arenaMint:arenaCoral);
        T(720,49,d.Title,23,jade,195,1,true);
        string phase=(speed==0?"已暂停":speed+" ×");
        if(!tournament)T(720,73,phase,14,mute,208,1);
        else{
            T(720,73,world.MeetSeat(d.First)?.Court+" 对 "+world.MeetSeat(d.Second)?.Court,14,mute,231,1);
        }
        if(GuidingDodge)DodgeArrow(dodgeGuide!,selected==d.Second?arenaMint:arenaCoral);
        if(!d.Ongoing){
            string note=d.Verdict+"   ·   "+d.Result;
            float w=Math.Clamp(Measure(note,17)+60,200,850);
            ArenaSlab(720-w/2,110,w,40);
            T(720,136,note,17,jade,w-28,1);
        }
        ArenaSlab(104,815,1232,70);
        ArenaBtn(124,121,speed>0?"暂停  空格":"继续  空格",()=>Speed(speed==0?resume:0),speed==0);
        if(d.MeetPriority>0&&world.MeetAt(arenaMap) is {} m){
            T(976,856,phase,15,mute,80,1);
            T(269,856,World.MeetRank(m.LastRank)+" · "+(m.Running?.Title??"换场")+"　"+world.Who(d.MeetPriority)+" 执先手签　气血至 10 即止战",16,mute,518);
            ArenaBtn(794,137,meetDetail?"全景观战":"近观选手",ToggleMeetDetail,meetDetail);
        }else if(d.Live!=null&&world.Get(selected) is {} p){
            var reason=world.DodgeBlock(p);
            ArenaBtn(259,142,GuidingDodge?"取消选向  Q":"指引闪身  Q",ToggleDodgeGuide,GuidingDodge);
            string prompt=GuidingDodge?"左键点地面指定方向，Esc 取消":reason==""?"E 朝鼠标方向闪身":reason;
            T(425,856,Short(p.Name,5)+"  ·  "+prompt,17,mute,442);
        }else T(272,856,"按 V 返回地图，可查看修士近况",17,mute,565);
        if(spearTraining&&world.Tick<300&&world.Seq==2)ArenaBtn(887,124,"再试一次",OpenSpearTrial,!d.Ongoing);
        ArenaBtn(1025,133,d.MeetPriority>0?"签表  F6":"斗法录  F6",OpenDuels);
        ArenaBtn(1172,142,"返回地图  V",ExitArena);
    }
}
