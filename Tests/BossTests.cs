namespace WenXian.Sim;
public sealed partial class World {
    static void BossChecks(Rules rules,Action<bool,string> check){
        World Make(int seed,int cap=48)=>new(seed,0,rules,new(rules.Default){
            ["wildsRenew"]=1,["wildsRoam"]=100,["visitors"]=0,["wildsLimit"]=cap,["escape2"]=400,["risk"]=0},
            [Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray())],greatWild:true);
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Unique(World w){
            var pack=w.Mountains!;
            return pack.Dens.Count==24&&new[]{1,4,6}.All(k=>pack.Dens.Count(d=>d.Kind==k)==1&&
                pack.Beasts.Count(b=>b.Kind==k)==1&&pack.Beasts.All(b=>b.Kind!=k||b.Size==b.Bulk*3&&b.Map==1&&
                b.RoamUntil==0&&b.Title=="小首领"&&pack.Dens[b.Den].Kind==k));
        }
        int sweeps=0,walks=0,stops=0,walls=0;
        foreach(int seed in Enumerable.Range(0,24).Select(i=>i*959+129)){
            var w=Make(seed,(seed%3) switch{0=>8,1=>48,_=>120});
            var pack=w.Mountains!;var m=w.Maps[1];
            if(!Unique(w)||pack.Beasts.Count!=w.I("wildsLimit"))throw new Exception("据点或兽群上限异常");
            foreach(var b in pack.Beasts.Where(b=>b.Boss)){
                var d=pack.Dens[b.Den];var center=m.Point(d.Cell);
                foreach(var part in BossGround.Walls(b.Kind)){
                    double x=center.X+part.X,y=center.Y+part.Y*.5;
                    if(w.HouseClear(1,x,y,x,y))throw new Exception("领地障碍未进入地面碰撞");
                    walls++;
                }
                if(!w.BossTerrain(b.Den,345,d.Cell,d.Cell))throw new Exception("最大体型出生受阻");
            }
            var prior=new Dictionary<int,int>();
            for(int t=0;t<Year;t+=3){
                w.Advance(3);
                foreach(var b in pack.Beasts.Where(b=>b.Boss)){
                    if(!w.BossTerrain(b.Den,b.Size,b.From,b.Cell))throw new Exception($"穿越障碍 {seed}/{b.Kind}/{t}");
                    if(prior.TryGetValue(b.Id,out int c)&&c!=b.Cell)walks++;
                    prior[b.Id]=b.Cell;sweeps++;
                }
            }
            if(!Unique(w)||w.People.Count!=0)throw new Exception("小首领离山或出现外来修士");
            if(seed%4==1&&!Unique(Read(w)))throw new Exception("重开丢失守兽");
        }
        check(walks>300,"24 种子 · 独巢独兽、三倍、离山限制与八至一百二十只生态上限");
        check(sweeps>0&&walls==3600,$"实走 {walks} 步，复核 {sweeps} 个整段扫掠与 {walls} 个场景碰撞块");
        var fresh=Make(418);var w0=fresh.Mountains!;
        var dead=w0.Beasts.Where(b=>b.Boss).ToArray();
        foreach(var b in dead)b.End=1;
        fresh.Advance(17);
        check(w0.Beasts.All(b=>!b.Boss),"小首领死亡动作结束后腾出据点");
        fresh=Read(fresh);fresh.Advance(4*Month);
        check(Unique(fresh)&&fresh.Mountains!.Beasts.Where(b=>b.Boss).All(b=>dead.All(a=>a.Id!=b.Id)),"按补生时钟回到原据点，各补一只");
        foreach(int kind in new[]{1,4,6}){
            var w=Make(418);var pack=w.Mountains!;var m=w.Maps[1];
            var b=pack.Beasts.Single(o=>o.Kind==kind);var d=pack.Dens[b.Den];var pos=m.Point(d.Cell);
            int obstruction=d.Cell+2;
            byte original=m.Cells[obstruction];
            foreach(byte block in new byte[]{0,3}){
                m.Cells[obstruction]=block;
                if(w.BossTerrain(b.Den,345,d.Cell,d.Cell+1))throw new Exception("未识别山壁或深水");
            }
            m.Cells[obstruction]=original;
            int root=-1;
            for(int j=-1;j<=1&&root<0;j++)for(int h=-1;h<=1;h++){
                int tile=d.Cell+j*m.Width+h;
                m.SuppressedTrees.Remove(tile);m.Cells[tile]=2;
                if(w.Trees(1).TryGet(tile,out _)){root=tile;break;}
            }
            check(root>=0&&!w.BossTerrain(b.Den,345,d.Cell,d.Cell),b.Name+" · 山壁、深水、树干实物阻挡");
            w=Make(418);pack=w.Mountains!;m=w.Maps[1];b=pack.Beasts.Single(o=>o.Kind==kind);
            var p=w.SpawnAt(0,32*64+32,new BirthPlan{Name="山客",Roots=1});
            if(w.EditVital(p,new(p.Name,p.Roots,3,Discipline.Spell,0,200,100,100,false))!=""||!w.Possess(p))throw new Exception("无法准备入山者");
            foreach(var o in pack.Beasts)o.NextStep=2000;
            if(w.ControlMove(1,d.Cell)!="")throw new Exception("无法遁至据点");
            w.Advance(p.Until-w.Tick);
            var foot=w.MotionAt(p);
            check(w.OnMap(p)==1&&w.BossPassage(foot.X,foot.Y,foot.X,foot.Y)&&w.GroundClear(1,foot.X,foot.Y,foot.X,foot.Y),
                b.Name+" · 直接落在守兽脚下时改落空地");
            int step=w.ActualCell(p)-d.Cell;
            if(step==0)throw new Exception("落点未移出兽体");
            var across=d.Cell-step;
            if(w.ControlMove(1,across)!="")throw new Exception("未进入穿越测试");
            for(int j=0;j<38;j++){
                var a=w.MotionAt(p);var q=w.MotionAt(p,1);
                if(!a.Airborne&&!q.Airborne){
                    if(!w.BossPassage(a.X,a.Y,q.X,q.Y))throw new Exception($"修士穿过{b.Name} {j}");
                    if(p.Step is {Wait:true})stops++;
                }
                w.Advance(1);
            }
            check(Storage.Hash(Read(w))==Storage.Hash(w),b.Name+" · 贴身走位和存读");
            if(kind==6){
                double x=pos.X-6.9*BossUnit(6,b.Size);
                check(BossTouches(b,m,d.Cell,d.Cell+1-m.Width,true,x,pos.Y,x,pos.Y,5)&&
                    !BossTouches(b,m,d.Cell,d.Cell,false,x,pos.Y,x,pos.Y,5),"虺尾展开时挡路，收盘后让出原位置");
            }
        }
        check(stops>0,$"修士向兽体另一侧行走被物理阻挡 {stops} 刻");
        bool Reject(World w){try{Read(w);return false;}catch(InvalidDataException){return true;}}
        var corrupt=Make(418);var a0=corrupt.Mountains!;
        a0.Dens[0].Kind=1;check(Reject(corrupt),"拒绝重复的首领领地");
        corrupt=Make(418);a0=corrupt.Mountains!;var first=a0.Beasts.Single(b=>b.Kind==1);
        a0.Beasts.Add(Read(corrupt).Mountains!.Beasts.Single(b=>b.Kind==1));a0.Beasts[^1].Id=++a0.Serial;
        check(Reject(corrupt),"拒绝同巢两个首领");
        a0.Beasts.RemoveAt(a0.Beasts.Count-1);first.Size=100;
        check(Reject(corrupt),"拒绝还原成普通大小的首领");
    }
}
