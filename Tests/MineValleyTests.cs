namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckMineValleys(Rules rules,Action<bool,string> check,int wide){
        // Verify the finished terrain independently of the generator. Removing
        // any one cell on a path (including its exit) must leave another way.
        static int Verify(World w,Mine mine){
            int map=w.Area[mine.Site],peak=w.Cell(mine.Site),door=w.Cell(mine.Mouth);
            var m=w.Maps[map];
            int[] Walk(int blocked){
                var prev=new Dictionary<int,int>{{door,-1}};
                var queue=new Queue<int>();queue.Enqueue(door);
                while(queue.TryDequeue(out int c)){
                    if(m.DistanceSquared(door,c)>=16&&Enumerable.Range(0,8).All(d=>m.OpenGround(m.Adjacent(c,d)))){
                        List<int> path=[];
                        for(int k=c;k!=door;k=prev[k])path.Add(k);
                        return path.ToArray();
                    }
                    var a=m.Point(c);
                    for(int d=0;d<4;d++){
                        int k=m.Adjacent(c,d);
                        if(k<0||k==blocked||prev.ContainsKey(k)||m.Cells[k]!=(byte)Ground.Valley)continue;
                        var b=m.Point(k);
                        if(!m.LandSegment(a.X,a.Y,b.X,b.Y)||!w.GroundClear(map,a.X,a.Y,b.X,b.Y))continue;
                        prev.Add(k,c);queue.Enqueue(k);
                    }
                }
                return [];
            }
            var path=Walk(-1);
            if(m.Cells[peak]!=(byte)Ground.Peak||m.DistanceSquared(peak,door)>2||
               m.Cells[door]!=(byte)Ground.Valley||path.Length==0||path.Any(k=>Walk(k).Length==0))
                throw new Exception($"单点堵塞或矿路不通 seed={m.Seed} peak={peak} mouth={door}");
            return path[0];
        }

        int maps=0,mines=0,target=0;
        void Inspect(Region draft){
            var w=new World(draft.Seed,0,rules,maps:[draft]);
            var m=w.Maps[0];maps++;
            for(int k=0;k<m.Cells.Length;k++)if(m.Cells[k]!=draft.Cells[k]&&
                (!draft.OpenGround(k)||m.Cells[k]!=(byte)Ground.Valley))throw new Exception("谷路改了水面或山峰");
            int wanted=(int)Math.Round(draft.Habitable/w.C("mineDensity"),MidpointRounding.AwayFromZero);
            target+=wanted;mines+=w.Mines.Count;
            if(w.Mines.Count>wanted||m.Habitable!=draft.Habitable||w.Mines.Values.Select(v=>v.Mouth).Distinct().Count()!=w.Mines.Count)
                throw new Exception("矿量、矿口或陆地面积异常");
            var peaks=new List<int>();
            var hills=new Region.Foothills(draft);
            int interior=0;
            foreach(var v in w.Mines.Values){
                int peak=w.Cell(v.Site);
                if(peaks.Any(k=>m.DistanceSquared(k,peak)<900))throw new Exception("矿距不足");
                if(!hills.Edge(peak)){
                    interior++;
                    if(v.Grade<2)throw new Exception("山腹生成了普通矿");
                }
                if(!HasTwoLaneExit(m,w.Cell(v.Mouth),hills))throw new Exception("谷路未通往山外");
                peaks.Add(peak);Verify(w,v);
            }
            if(interior>(peaks.Count-interior+39)/40)throw new Exception("山腹矿过密");
            if(m.Width>=512||peaks.Count<wanted){
                var near=new System.Collections.BitArray(m.Cells.Length);
                foreach(int p in peaks)foreach(var (l,r) in TerrainBrush.Rows(m,p,30))
                    for(int c=l;c<=r;c++)if(m.DistanceSquared(c,p)<900)near[c]=true;
                int all=0,available=0,edge=0;
                for(int c=0;c<m.Cells.Length;c++)if(m.Cells[c]==(byte)Ground.Peak){
                    all++;
                    if(near[c])continue;
                    available++;
                    for(int d=0;d<8;d++)if(m.OpenGround(m.Adjacent(c,d))){edge++;break;}
                }
                Console.WriteLine($"seed={m.Seed} {m.Width}×{m.Height} 天然矿={peaks.Count}/{wanted} 总峰格={all} 满足矿距的剩余峰格={available} 其中邻接旱地={edge}");
            }
            if(maps%16==0&&Storage.Hash(w)!=Storage.Hash(Storage.Decode(Storage.Encode(w),rules)))
                throw new Exception("读档重绘矿路");
        }
        for(int seed=1;seed<=64;seed++)
            Inspect(Region.Generate(seed,0,127,113,mountains:seed%2==0?35:-1,forest:seed%3==0?100:-1));
        Inspect(Region.Generate(418,0,512,512));
        Inspect(Region.Generate(831,0,1000,1000));
        if(wide>0)Inspect(Region.Generate(418,0,wide,wide));
        check(mines>100,$"{maps} 张山野，天然矿 {mines} 座，密度目标 {target} 座，逐矿阻断任一路格仍可经谷地步行到开阔地，峰、水、间距均正常");

        var land=Region.Generate(381907,0,128,128,sea:35,mountains:22);
        World Fresh()=>new(381907,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["mineWill"]=0},[land]);
        var scene=Fresh();var ore=scene.Mines.Values.First();
        check(Storage.Hash(scene)==Storage.Hash(Fresh()),"同种子矿口、谷路及整个开局一致");
        int mouth=scene.Cell(ore.Mouth),end=Verify(scene,ore);
        var outgoing=scene.SpawnAt(0,mouth);
        check(scene.QueueShift(outgoing,ore,true),"矿工入洞");
        scene.Advance(1);
        var incoming=scene.SpawnAt(0,mouth);
        scene.FinishShift(outgoing,ore);
        check(scene.QueueShift(incoming,ore,true),"另一名修士在同一洞口申请入洞");
        scene.Advance(1);
        check(outgoing.MineExitedAt==scene.Tick&&outgoing.InMine<0&&incoming.InMine==ore.Site&&ore.Workers.SequenceEqual([incoming.Id]),
            "一人出洞、一人入洞在同一刻完成");
        var next=scene.SpawnAt(0,end);next.TaskMine=ore.Site;
        check(scene.Go(outgoing,next.Site,"离山")&&scene.HandleMineIntent(next)&&next.Moving,"出洞者下山，另一人沿同一谷路进山");
        scene.Advance(1);
        var loaded=Storage.Decode(Storage.Encode(scene),rules);
        bool waited=false,met=false;
        for(int i=0;i<Month*2&&(outgoing.Moving||next.InMine<0);i++){
            waited|=outgoing.Step?.Wait==true||next.Step?.Wait==true;
            var a=scene.MotionAt(outgoing);var b=scene.MotionAt(next);
            met|=outgoing.Moving&&next.Moving&&!a.Airborne&&!b.Airborne&&CellsApart(a.X-b.X,a.Y-b.Y)<1.5;
            scene.Advance(1);loaded.Advance(1);
        }
        check(met&&!waited&&next.InMine==ore.Site&&scene.Cell(outgoing.Site)==end,
            $"炼气修士迎面步行，双方均未停等，进山者入洞，出山者抵达谷外，tick={scene.Tick}");
        check(Storage.Hash(scene)==Storage.Hash(loaded),"双向途中保存、读回和续推一致");

        // Paint on the current wilderness and re-import it. Only the local
        // hillside is edited, leaving the rest of the island untouched.
        var edit=new TerrainBrush(Fresh(),0);
        int center=64*land.Width+64;
        edit.Stroke(center,11,Ground.Peak);edit.End();
        edit.Stroke(center+1,0,Ground.Grass);edit.Stroke(center+6,0,Ground.Grass);edit.End();
        edit.Stroke(center+8,3,Ground.Wood);edit.End();
        check(edit.Prospect(center,2,1)==null,"只留单格窄缝时拒绝放矿");
        edit.Stroke(center+land.Width+1,0,Ground.Wood);edit.Stroke(center+land.Width+6,0,Ground.Wood);edit.End();
        var draft=Region.Generate(381907,0,land.Width,land.Height,pixels:edit.Draft.Cells);
        var manual=draft.SurveyMine(center,2,1)!;draft.Manual.Add(manual);
        var imported=new World(381907,0,rules,maps:[draft]);
        var placed=imported.MineAt(0,center)!;
        check(placed.Placed&&imported.Cell(placed.Mouth)==manual.Entrance&&Verify(imported,placed)>0,"导入地形手放矿沿双格通道出谷，入口与预览相同");
        var game=Fresh();
        check(edit.PlaceOre(center,2,1),"局内画笔可以沿双格通道放矿");edit.End();
        game.PrepareReshape(0,edit.Draft.Cells,edit.Additions)();
        check(Verify(game,game.MineAt(0,center)!)>0&&Storage.Hash(game)==Storage.Hash(Storage.Decode(Storage.Encode(game),rules)),
            "局内放矿重勘地名，双向矿路可存读");

        // The inner clearing is large enough to end a local path. Its only
        // connection to the outer shore narrows to a single cell farther on.
        var pass=new TerrainBrush(Fresh(),0);
        void Stroke(int from,int to,Ground tile,int radius=0){
            pass.Stroke(center+from,radius,tile);
            pass.Stroke(center+to,radius,tile);
            pass.End();
        }
        int width=land.Width;
        Stroke(0,0,Ground.Peak,22);
        Stroke(1,17,Ground.Valley);
        Stroke(width+1,width+17,Ground.Valley);
        Stroke(8,8,Ground.Grass,3);
        Stroke(19,19,Ground.Grass,4);
        Stroke(23-width,23+width,Ground.Sea);
        Stroke(width+13,width+13,Ground.Peak);
        var edited=pass.Draft;
        var rim=new Region.Foothills(edited);
        check(!rim.Edge(center)&&edited.Entrance(center,[])>=0&&edited.MineValley(center,[],false,foothills:rim)<0,
            "谷内已有开阔空地，通往山外仅一格宽时仍拒绝天然矿");
        Stroke(width+13,width+13,Ground.Valley);
        int door=edited.MineValley(center,[],true,foothills:rim);
        check(door>=0&&HasTwoLaneExit(edited,door,rim),"补齐第二条通道后，山腹矿可沿谷路直达山外");
    }
}
