using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    Actor PrepareAimTest(Discipline path=Discipline.Body){
        const int n=96;
        var region=Region.Generate(418,0,n,n);
        int mid=Enumerable.Range(0,region.Cells.Length).Where(k=>region.OpenGround(k)&&k%n is >10 and <86&&k/n is >10 and <86)
            .OrderBy(k=>region.DistanceSquared(k,48*n+48))
            .First(k=>region.ClearPatch(k-8*n-8,k+8*n+8));
        var center=region.Point(mid);
        foreach(var (first,last) in TerrainBrush.Rows(region,mid,12))
            for(int k=first;k<=last;k++)region.SuppressedTrees.Add(k);
        world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,
            ["insight"]=0,["evadeWill"]=0,["duelForce"]=1,["artisanRate"]=0},[region]);
        Actor Add(string name,double x){
            var a=world.SpawnAt(0,mid,new BirthPlan{Name=name,Roots=1});
            a.Until=World.Year*5;a.X=a.FromX=a.ToX=center.X+x;a.Y=a.FromY=a.ToY=center.Y;
            a.Site=world.Locate(0,region.CellAt(a.X,a.Y));a.Home=a.Site;
            a.Bag.Papers.Clear();world.RefreshOffers(a);return a;
        }
        var hero=Add("许乘风",-86);Add("顾清澜",66);Add("方知远",0);
        world.PlanPath(hero,path);world.Promote(hero,true);
        return hero;
    }
    void PossessAimTest(){
        if(++captureFrame%4!=0)return;
        try{
            int step=++probeStep;
            if(step==1){
                var hero=PrepareAimTest();
                Expect(world.AcquireWear(hero,Armory.Weapon(1,Armory.Bow),true),"装备长弓");
                hero.Bag.AddPaper(Design.Fire,0,0);hero.Bag.AddPaper(Design.Thunder,0,0);world.RefreshOffers(hero);
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);zoom=2.3f;Press(Key.F);Press(Key.Key0);
                return;
            }
            var p=world.Get(1)!;var q=world.Get(2)!;var passer=world.Get(3)!;
            void Aim(V delta){
                var target=Screen(p.X,p.Y)+delta;
                GetViewport().PushInput(new InputEventMouseMotion{Position=target,GlobalPosition=target},true);
                UpdateAim(p);
            }
            SkillCast Shot()=>world.OpeningBody(p)!.Cast!;
            void NameView(float magnification,float x=745){
                var foot=rendered.First(r=>r.id==passer.Id).v;
                var at=camera+(foot-LayoutCenter)/zoom;
                following=0;zoom=magnification;
                camera=at+(LayoutCenter-new V(x,465))/zoom;
                pointer=new(-500,-500);toastLife=0;
            }
            void Recover(){
                for(int i=0;i<80&&world.OpeningBody(p)!=null;i++)world.Advance(1);
                Expect(world.OpeningBody(p)==null&&p.Encounter==null&&q.Encounter==null&&passer.Encounter==null,"落空后无人开战");
            }
            switch(step){
                case 2:{
                    var point=rendered.First(r=>r.id==2).v-V.Down*(16*PersonSize);
                    Click(point.X,point.Y);
                    Expect(world.Control?.TargetId==2&&following==1,"只选目标不移交控制权");
                    Aim(new(230,-135));Press(Key.Key4);
                    Expect(world.OpeningBody(p)?.Cast is {Kind:CastKind.Bolt}&&world.Control!.Slots[3]==Formula.All[(int)Design.Fire].Name,
                        "按 4 使火球符 "+toast);
                    world.Advance(Shot().Release-world.Tick);break;
                }
                case 3:
                    Expect(Shot().Power>0&&p.Bag.Papers.All(s=>s.Kind!=Design.Fire),"偏射火球也消耗一张符");
                    Snapshot("fire");Recover();Press(Key.Key4);
                    Expect(toast.Contains("用完")&&world.OpeningBody(p)==null&&p.Bag.Papers.Any(s=>s.Kind==Design.Thunder),"按 4 不会自动改用落雷符");
                    Press(Key.X);break;
                case 4:{
                    Snapshot("choose");
                    int i=Array.IndexOf(world.ControlAttacks(),Formula.All[(int)Design.Thunder].Name);
                    Expect(i>=0,"落雷符仍可选择");
                    int rows=(world.ControlAttacks().Length+4)/5;
                    Click(95+175*(i%5),801-rows*43-54+63+43*(i/5));
                    Expect(world.Control!.Slots[3]==Formula.All[(int)Design.Thunder].Name,"X 选招可更换同类符纸");
                    Aim(new(295,0));Press(Key.Key1);
                    Expect(world.OpeningBody(p)?.Cast is {IsArrow:true},"1 拉弓 "+toast);
                    Press(Key.Key0);HoldKey(Key.D,true);
                    liveX=p.X;
                    world.Advance(Shot().Release-world.Tick-1);
                    HoldKey(Key.D,false);Press(Key.Key0);
                    Expect(p.X>liveX&&world.ControlPaceScale==.5&&q.Encounter==null,"蓄力半速，扫过对方尚未开战");
                    Aim(new(-178,-164));break;
                }
                case 5:
                    Snapshot("redirect");
                    Expect(Shot().AimX<p.X&&Shot().AimY<p.Y&&Shot().Release-world.Tick==1,"离弦前最后一刻左上改向");
                    world.Advance(1);liveX=Shot().AimX;liveY=Shot().AimY;
                    Expect(Shot().FromX==p.X&&world.ControlPaceScale==1,"从实际脚下释放，恢复移速");
                    Aim(new(200,0));world.Advance(2);break;
                case 6:
                    Expect(Shot().AimX==liveX&&Shot().AimY==liveY,"离弦后不随鼠标改变弹道");Snapshot("miss");
                    Recover();Press(Key.Escape);
                    Expect(world.Control!.TargetId==0,"清除查看对象，准备直接射击");
                    Aim(new(220,0));Press(Key.Key1);world.Advance(3);
                    Save("draw");savedState=Storage.Hash(world);Load("draw");break;
                case 7:
                    Expect(speed==0&&Storage.Hash(world)==savedState&&world.Control?.TargetId==0&&Shot().IsArrow,"蓄力读档保留无选人射击");
                    Aim(new(250,0));world.Advance(Shot().Release-world.Tick);
                    Expect(p.Encounter==null&&!world.HostileToControl(passer),"离弦但未接触，路人无仇恨");
                    var shot=Shot();
                    for(int i=0;i<20&&shot.Resolved==0;i++)world.Advance(1);
                    Expect(p.Encounter is {Motive:DuelMotive.Attack,Live.A.Cast.IsArrow:true}&&p.Encounter==passer.Encounter&&q.Encounter==null&&
                        world.HostileToControl(passer)&&!world.HostileToControl(q),"无选人，箭先碰到路人并产生仇恨");
                    break;
                case 8:
                    Snapshot("red-name");
                    var arrow=p.Encounter!.Live!.A.Cast!;
                    Expect(arrow.Power>0&&arrow.Victims.SequenceEqual([passer.Id])&&p.Encounter?.Live?.A.Casts==1,
                        "只命中第一个碰到的人，每次按键只射一箭");
                    Save("contact");savedState=Storage.Hash(world);Load("contact");break;
                case 9:
                    Expect(Storage.Hash(world)==savedState&&world.HostileToControl(passer)&&!world.HostileToControl(q),"读档保留命中与红名");
                    Snapshot("red-name-after-load");NameView(3.55f);break;
                case 10:
                    Snapshot("red-name-close");world.Advance(4);NameView(.82f);break;
                case 11:
                    Snapshot("red-name-middle");Select(passer.Id,focus:false);NameView(2.65f,640);break;
                case 12:{
                    Expect(Inspecting&&selected==passer.Id&&world.PossessedId==p.Id,"查看仇敌时仍附身本来修士");
                    Snapshot("red-name-inspect");CloseProfile();
                    if(p.Encounter is {} fight)world.StayDuel(fight);
                    Expect(p.Encounter==null&&world.HostileToControl(passer)&&!world.HostileToControl(q),"交战结束后旧怨仍标红，旁人没有仇恨");
                    var map=world.Maps[0];int side=map.Width;
                    int cell=Enumerable.Range(3*side,map.Cells.Length-6*side).First(i=>
                        i%side>3&&i%side<side-4&&map.Cells[i]==(byte)Ground.Grass&&map.OpenGround(i-1)&&
                        map.Cells[i-side-1]==(byte)Ground.Wood&&!map.SuppressedTrees.Contains(i-side-1));
                    void Stand(Actor a,int where){
                        var at=map.Point(where);
                        a.Site=world.Locate(0,where);a.X=a.FromX=a.ToX=at.X;a.Y=a.FromY=a.ToY=at.Y;
                    }
                    Stand(p,cell-1);Stand(passer,cell);
                    var edge=map.Point(cell);
                    camera=new V(edge.X,edge.Y-23);zoom=2.9f;
                    pointer=new(-500,-500);toastLife=0;
                    break;
                }
                case 13:
                    Expect(rendered.Any(r=>r.id==passer.Id),"仇敌在现行地形林缘出图");
                    Snapshot("red-name-forest");break;
                default:GD.Print("POSSESS AIM PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POSSESS AIM FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
