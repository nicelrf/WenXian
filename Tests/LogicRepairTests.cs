using System.Buffers.Binary;
using System.Security.Cryptography;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckLogicRepair(Rules rules,Action<bool,string> check,string output){
        World New()=>new(418,0,rules,greatWild:true);
        World Round(World world)=>Storage.Decode(Storage.Encode(world),rules);
        static int Mouth(World world)=>world.Cell(world.Mines.Values.First(x=>x.Mouth>=0&&world.Area[x.Mouth]==0&&x.Remaining>200).Mouth);

        foreach(int space in new[]{0,9,10,100000}){
            var w=New();var p=w.SpawnAt(0,Mouth(w));
            check(w.Possess(p)&&w.GiveStones(p,int.MaxValue-space-p.Stones)&&w.ControlLivelihood("采矿")=="",
                $"附身采矿前行囊预留 {space} 枚");
            w.Advance(120);
            var twin=Round(w);w.Advance(31);twin.Advance(31);
            check(p.Stones==int.MaxValue-Math.Max(0,space-10)&&p.OreCredit==Math.Max(0,10-space)&&
                Storage.Hash(twin)==Storage.Hash(w)&&Storage.Hash(Round(w))==Storage.Hash(w),
                $"采得十枚后行囊和待领款合计无损，交割前后存读一致，原余量 {space}");
            p.Stones-=20;w.Advance(Year/12);
            check(p.OreCredit==0&&p.Stones==int.MaxValue-space-10,"花费后二十枚的空位足够领取全部矿款");
        }
        {
            var w=New();var p=w.SpawnOnLand();
            string path=Path.Combine(output,"repair-slot-"+Guid.NewGuid().ToString("N")+".wxs");
            Storage.Write(path,w);p.Stones++;Storage.Write(path,w);
            byte[] saved=File.ReadAllBytes(path),backup=File.ReadAllBytes(path+".bak");
            // Use a valid envelope so malformed fields reach the reader's semantic checks.
            byte[] WithBadActor(World bad){
                using var stream=new MemoryStream();
                stream.Write(saved,0,44);SavedHistory.Write(stream,bad);
                var bytes=stream.ToArray();
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8),bytes.Length-44);
                SHA256.HashData(bytes.AsSpan(44),bytes.AsSpan(12,32));
                return bytes;
            }
            void Reject(Action<Actor> damage,string name){
                var bad=Storage.Decode(saved,rules);damage(bad.Get(p.Id)!);
                try{Storage.Write(path,bad);throw new Exception("异常字段被接受 "+name);}
                catch(InvalidDataException ex){
                    check(ex.Message.Contains(p.Name)&&saved.SequenceEqual(File.ReadAllBytes(path))&&
                        backup.SequenceEqual(File.ReadAllBytes(path+".bak")),name+" 异常时定位角色且主档和备份均未改动");
                }
                // History is a separate binary table, which cannot represent a null list.
                if(bad.Get(p.Id)!.History==null)return;
                var data=WithBadActor(bad);
                try{Storage.Decode(data,rules);throw new Exception("读档接受了异常字段 "+name);}
                catch(InvalidDataException ex){check(ex.Message.Contains(p.Name),name+" 异常在读档时定位到角色");}
            }
            Reject(a=>a.Values=null!,"八维");Reject(a=>a.Links=null!,"关系");
            Reject(a=>a.Links[9]=null!,"空关系");Reject(a=>a.Cargo=null!,"运矿清单");
            Reject(a=>a.Cargo.Add(null!),"空货单");Reject(a=>a.History=null!,"生平");
            Reject(a=>a.Stones=-1,"余额");Reject(a=>a.OreCredit=-1,"待领款");
        }
        {
            var w=New();var listener=w.SpawnOnLand();var source=w.SpawnOnLand();listener.PreviouslyMet(source);
            var people=Enumerable.Range(0,5).Select(_=>w.SpawnOnLand()).ToArray();
            foreach(var p in people.Take(4))w.HearOf(listener,p.Id,source.Id,ReportKind.Warning);
            w.PlaceAt(listener,listener.Site);w.PlaceAt(people[1],listener.Site);
            check(w.Converse(listener,people[1])&&!listener.Heard!.ContainsKey(people[1].Id),"当面交谈取代中间一条传闻");
            var twin=Round(w);
            foreach(var s in new[]{w,twin})s.HearOf(s.Get(listener.Id)!,people[4].Id,source.Id,ReportKind.Witness);
            check(Storage.Hash(w)==Storage.Hash(twin),"传闻中途删除、读回后再添加不改变序列化顺序");
        }
        foreach(bool passage in new[]{true,false}){
            var w=New();var m=w.Maps[0];
            int cell=passage?Mouth(w):Enumerable.Range(0,m.Cells.Length).First(i=>m.OpenGround(i)&&
                m.LandSize(i)>100&&!w.InPassage(0,m.Point(i).X,m.Point(i).Y));
            var a=w.SpawnAt(0,cell,new BirthPlan{Woman=false});
            var b=w.SpawnAt(0,cell,new BirthPlan{Woman=true});
            foreach(var p in new[]{a,b})check(w.EditVital(p,new(p.Name,p.Roots,1,Discipline.Body,0,null,null,null,false))=="","同地成年筑基体修");
            int law=a.Arts[0];string hash=Storage.Hash(w);
            if(passage){
                check(w.LessonBlock(a,b,law).Contains("通道")&&!w.GuideLesson(a,b,law)&&b.Teacher==0&&
                    a.Pupils.Count==0&&Storage.Hash(w)==hash&&Storage.Hash(Round(w))==hash,"矿口传法拒绝且不写入师承、信任或生平");
                check(w.GuideLesson(a,b,-1)&&b.Teacher==a.Id,"只收徒不占用通道授业");
                continue;
            }
            var copy=Round(w);
            check(copy.GuideLesson(copy.Get(a.Id)!,copy.Get(b.Id)!,law)&&copy.Get(b.Id)!.Act==Work.Learn,"非通道可当面收徒并授业");
            check(w.GuideLesson(a,b,-1)&&w.EditTie(a,b,DivineTie.Unbind)==""&&w.EditTie(a,b,DivineTie.Pair)=="","解除师承后结为道侣");
            hash=Storage.Hash(w);
            check(w.EditTie(a,b,DivineTie.Teach)!=""&&w.LessonBlock(a,b,-1)!=""&&!w.GuideLesson(a,b,-1)&&
                !w.Apprentice(a,b,true)&&!w.Apprentice(b,a,false)&&Storage.Hash(w)==hash,"道侣不能通过择徒、指定关系或自主拜师取得师徒身份");
            check(w.EditTie(a,b,DivineTie.Unpair)==""&&w.EditTie(a,b,DivineTie.Admire)==""&&a.Beloved==b.Id,"解缘后可另行倾慕");
            copy=Round(w);
            check(w.EditTie(a,b,DivineTie.Teach)==""&&a.Beloved==0&&b.Teacher==a.Id&&Round(w).Get(a.Id)!.Beloved==0&&
                copy.GuideLesson(copy.Get(a.Id)!,copy.Get(b.Id)!,-1)&&copy.Get(a.Id)!.Beloved==0,"两个收徒入口都清理倾慕，读回不再出现");
        }
        {
            var w=new World(418,0,rules,new(rules.Default){["growth"]=0,["visitors"]=0},greatWild:true);
            var m=w.Maps[0];
            int tree=Enumerable.Range(0,m.Cells.Length).First(k=>w.LoggingTree(0,k,out _)&&m.LandSize(k)>100);
            var p=w.SpawnAt(0,tree);
            check(w.Possess(p)&&w.CutTree(p,0,tree)=="","生长设为零仍可采伐已有林木");
            w.Advance(2*Month);
            long due=m.FelledTrees![tree];w.PlaceAt(p,w.LandSpot());w.Groups();
            w.Advance(due-w.Tick);
            check(m.Harvest==0&&m.FelledTrees?[tree]==due+Month&&!w.LoggingTree(0,tree,out _),"林木成熟时无山林存量，保留树桩并顺延");
            var twin=Round(w);
            foreach(var s in new[]{w,twin}){s.Apply(rules,new(s.Config){["growth"]=1});s.Advance(Month);}
            check(w.LoggingTree(0,tree,out _)&&m.Harvest==(m.Habitable+999)/1000-1&&Storage.Hash(w)==Storage.Hash(twin),
                "恢复增长后消耗一份存量，读档后同刻补生");
        }
    }
}
