using Godot;
using System.Security.Cryptography;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    int probeFlagSect,probeFlagRival,probeFlagTaker,probeFlagMine,probeNewFlag;
    void SectFlagProbe(){
        if(++captureFrame%7!=0)return;
        try{
            var s=world.CourtById(probeFlagSect);
            var rival=world.CourtById(probeFlagRival);
            var mine=world.Mines.GetValueOrDefault(probeFlagMine);
            switch(++probeStep){
                case 1:{
                    FieldStage(111);
                    Sect Found(int cell,string name){
                        var a=Artisan(cell,36);a.Name=name;
                        world.Promote(a,true);
                        Expect(world.FoundSect(a),"开宗并自动分配旗式 "+name);
                        return world.Leads(a)!;
                    }
                    var first=Found(Crop-6+96*4,"顾清河");
                    var second=Found(Crop+6-96*6,"沈照川");
                    var third=Found(Crop+6+96*6,"陆知秋");
                    probeFlagSect=first.Id;probeFlagRival=second.Id;probeFlagTaker=third.Id;
                    Expect(first.FlagStyle!=second.FlagStyle&&second.FlagStyle!=third.FlagStyle,"同界开宗不撞旗");
                    var vein=SetVein(Crop,1,1);
                    probeFlagMine=vein.Site;
                    Expect(world.RaiseFlag(AtFlagMine(first,vein),vein),"先立首宗旗");
                    vein.Replies.Add(new(second.Site,first.Site,first.Leader,true,world.Tick+World.Year));
                    Expect(world.RaiseFlag(AtFlagMine(second,vein),vein),"两宗议定共采");
                    ShowCompound(first);toastLife=0;break;
                }
                case 2:
                    Expect(painted.Count(p=>p.Item.FlagCourt==s!.Site&&p.Item.Site==s.Site)>=1,"山门实体宗旗已绘制");
                    Snapshot("山门");
                    var banner=painted.First(p=>p.Item.FlagCourt==s!.Site&&p.Item.Site==s.Site).Item;
                    var centre=banner.Foot+(new V(12,18)-banner.Sprite.Pivot)*banner.Scale;
                    DoubleClick(centre.X,centre.Y);break;
                case 3:
                    Expect(view==Page.Compound&&compoundSite==s!.Site,"双击山门旗打开宗门详情");
                    Snapshot("宗门详情");Click(640,98);break;
                case 4:
                    Expect(view==Page.SectFlags&&flagRows.Length==SectFlags.All.Length,"宗旗选择页提供全部合格旗式");
                    Snapshot("旗式总览");
                    Click(365,183);break;
                case 5:
                    Expect(flagEmblem==flagPickerEmblems.Value[0]&&flagRows.All(f=>f.Emblem==flagEmblem),"可按主纹筛选");
                    Click(354,300);break;
                case 6:
                    Expect(flagPalette==flagPickerPalettes.Value[0]&&flagRows.Length>0&&flagRows.All(f=>f.Palette==flagPalette),"可再按配色筛选");
                    int choice=Array.FindIndex(flagRows,0,Math.Min(FlagsPerPage,flagRows.Length),f=>f.Id!=s!.FlagStyle&&f.Id!=rival!.FlagStyle);
                    Expect(choice>=0,"找到与两宗现用旗式不同的候选");
                    probeNewFlag=flagRows[choice].Id;Click(228+choice%5*169,408+choice/5*125);break;
                case 7:
                    Expect(probeNewFlag==flagDraft,"点击旗卡更新预览");
                    Snapshot("更换宗旗");Click(1144,735);break;
                case 8:
                    Expect(view==Page.Compound&&s!.FlagStyle==probeNewFlag&&rival!.FlagStyle!=probeNewFlag,"确认换旗只更改所选宗门");
                    Expect(world.PossessedId==0,"无需附身宗主");
                    Press(Key.Escape);
                    Locate(mine!.Mouth);zoom=2.40f;labels=false;toastLife=0;
                    var mouth=world.Sites[mine.Mouth];camera=new(mouth.X,mouth.Y-20);
                    break;
                case 9:
                    CheckMineStandards(mine!,2);
                    Snapshot("两宗共采");
                    zoom=4;
                    break;
                case 10:
                    CheckMineStandards(mine!,2);
                    Snapshot("共采近景");
                    Expect(world.RaiseFlag(AtFlagMine(world.CourtById(probeFlagTaker)!,mine!),mine!,true),"第三宗夺矿换旗");
                    break;
                case 11:
                    CheckMineStandards(mine!,1);
                    Snapshot("单宗近景");
                    zoom=2.4f;
                    break;
                case 12:
                    CheckMineStandards(mine!,1);
                    Snapshot("矿权易手");
                    var restored=Storage.Decode(Storage.Encode(world),rules);
                    restored.Advance(1);
                    Expect(restored.CourtById(probeFlagSect)!.FlagStyle==probeNewFlag,"存读保留玩家所选旗式");
                    Expect(restored.Mines[probeFlagMine].Flags.SequenceEqual(mine!.Flags),"存读保留矿口当前持旗宗门");
                    FieldStage(111);
                    var leader=Artisan(Crop,36);world.Promote(leader,true);
                    Expect(world.FoundSect(leader),"开阔地营造完整山门");
                    var court=world.Leads(leader)!;probeFlagSect=court.Id;
                    var region=world.Maps[0];
                    foreach(var kind in new[]{Hall.Alchemy,Hall.Forge,Hall.Library,Hall.Elder,Hall.Dorm}){
                        if(world.HasGate(court))break;
                        var plot=court.Survey(region,kind)??throw new InvalidOperationException("山门营建用地不足");
                        court.Buildings.Add(plot);
                        region.OccupiedPlots.Add(plot.Cell(region,court.Site));
                    }
                    Expect(world.HasGate(court),"完整山门的门楼落成");
                    world.ConstructionRevision++;world.RebuildPaths(0);
                    ShowCompound(court);zoom=1.96f;
                    var home=world.Sites[court.Site];camera=new V(home.X,home.Y+121);
                    break;
                case 13:
                    var gate=scenery.Single(p=>p.Site==s!.Site&&p.Gate);
                    var standards=painted.Where(p=>p.Item.FlagCourt==s!.Site).Select(p=>p.Item).OrderBy(p=>p.Foot.X).ToArray();
                    Expect(standards.Length==2&&standards.All(FlagOnDryGround),"完整山门的两杆旗均落在门楼外侧地面");
                    Expect(standards[0].Foot.X<gate.Foot.X&&standards[1].Foot.X>gate.Foot.X&&
                        Mathf.IsEqualApprox((standards[1].Foot.Y-standards[0].Foot.Y)/(standards[1].Foot.X-standards[0].Foot.X),
                            .5f*Mathf.Tan(Mathf.DegToRad(8))),"两杆旗随门楼石脚的地面轴线排列");
                    Snapshot("完整门楼");
                    StageMineStandards(0);
                    break;
                case >=14 and <=21:
                    CheckMineStandards(mine!,2);
                    Snapshot("洞口朝"+HeadingNames[probeStep-14]);
                    if(probeStep<21){StageMineStandards(probeStep-13);break;}
                    StageMineStandards(3);
                    var bank=world.Maps[0];
                    bank.Cells[Crop+97]=bank.Cells[Crop-95]=0;
                    break;
                case 22:
                    CheckMineStandards(mine!,2,narrow:true);
                    Snapshot("临水矿口");
                    GD.Print("SECT FLAGS COMPLETE ",SectFlags.All.Length);running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SECT FLAGS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void StageMineStandards(int facing){
        FieldStage(111);
        ReadOnlySpan<int> sides=[4,2,7,1,5,3,6,0];
        var vein=SetVein(Crop,sides[facing],1);
        probeFlagMine=vein.Site;
        foreach(int at in new[]{Crop-11,Crop+11}){
            var owner=Artisan(at,36);world.Promote(owner,true);
            if(!world.FoundSect(owner))throw new Exception("矿口八向场景建宗失败");
            vein.Flags.Add(owner.Site);
        }
        zoom=3.8f;toastLife=0;pointer=new(10,200);
        var p=world.Sites[vein.Site];camera=new(p.X,p.Y-36);
    }
    void CheckMineStandards(Mine vein,int count,bool narrow=false){
        var flags=painted.Where(p=>p.Item.FlagCourt>=0&&p.Item.Ore==vein).Select(p=>p.Item).ToArray();
        Expect(flags.Length==count&&flags.Select(f=>f.FlagCourt).Order().SequenceEqual(vein.Flags.Order()),
            $"矿口绘制当前持矿宗门的 {count} 面旗");
        var peak=scenery.Single(p=>p.Ore==vein&&!p.Entrance);
        var mouth=scenery.Single(p=>p.Ore==vein&&p.Entrance&&p.FlagCourt<0);
        var axis=Flat(mouth.Foot-peak.Foot).Normalized();
        int banks=0;
        foreach(var flag in flags){
            var v=Flat(flag.Foot-peak.Foot)/peak.Scale;
            float offset=axis.Cross(v),depth=axis.Dot(v);
            float distance=Math.Abs(offset);
            Expect(FlagOnDryGround(flag)&&depth is >=42 and <=57&&
                (narrow?distance is >=17 and <20:distance is >=20 and <=28),
                $"旗脚紧靠洞口岩壁并留出通道，纵深 {depth:F1}，横距 {offset:F1}");
            if(axis.Y>=0){
                var center=flag.Foot+(new V(12,18)-flag.Sprite.Pivot)*flag.Scale;
                Expect(MapPropAt(center)==flag,"旗面中心可点选到对应矿脉");
            }
            banks|=offset>0?1:2;
        }
        if(count==2)Expect(banks==3,"共采时洞口两侧各一面");
        if(count==2&&axis.Y==0)Expect(Math.Abs(flags[0].Foot.X-flags[1].Foot.X)>4*zoom,"侧向两杆错开");
    }
    Actor AtFlagMine(Sect sect,Mine mine){
        var p=world.Get(sect.Leader)!;
        p.Site=mine.Mouth;var v=world.Sites[p.Site];
        p.X=v.X;p.Y=v.Y;
        world.RefreshOffers(p);
        return p;
    }
    bool FlagOnDryGround(Prop flag){
        var at=camera+(flag.Foot-new V(720,450))/zoom;
        var m=world.Maps[current];
        return m.OpenGround(m.CellAt(at.X,at.Y));
    }

    const int FlagBatchSize=96;
    readonly List<long> plainFlagTimes=new(),patternFlagTimes=new();
    ImageTexture[] probeFlagTextures=[];
    void SectFlagBatchProbe(){
        if(probeStep==0){
            ++probeStep;
            EnsureWardrobe();
            var styles=SectFlags.All;
            var faces=new HashSet<string>();
            Span<byte> digest=stackalloc byte[32];
            foreach(var style in styles){
                SHA256.HashData(PaintSectCloth(style),digest);
                faces.Add(Convert.ToBase64String(digest));
            }
            Expect(faces.Count==styles.Length,"立式布旗成图逐款去重");
            GD.Print("SECT FLAG CLOTH ",faces.Count," unique rendered patterns");
            probeFlagTextures=new ImageTexture[FlagBatchSize];
            for(int i=0;i<FlagBatchSize;i++)probeFlagTextures[i]=SectFlagTexture(styles[i*styles.Length/FlagBatchSize].Id);
        }
        if(plainFlagTimes.Count>=120&&patternFlagTimes.Count>=120){
            GD.Print("SECT FLAG BATCH 96 · submission CPU in µs · ",
                "previous ",FlagBatchTimes(plainFlagTimes)," · composed ",FlagBatchTimes(patternFlagTimes));
            running=false;GetTree().Quit();return;
        }
        if(captureFrame==23)Snapshot("新旗同屏");
        if(captureFrame==24)Snapshot("旧旗同屏");
        QueueRedraw();
    }
    static string FlagBatchTimes(List<long> samples){
        samples.Sort();return $"median {samples[samples.Count/2]}, P95 {samples[samples.Count*95/100]}";
    }
    void DrawSectFlagBatch(){
        Fill(0,0,1440,900,new Color("1e3536"));
        // Alternate warmed draws at fixed locations. The stopwatch covers
        // canvas submission only. World updates and capture stay outside it.
        int frame=captureFrame++;
        bool composed=frame%2==0;
        ulong from=Time.GetTicksUsec();
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<FlagBatchSize;i++){
            V anchor=new(96+i%12*113,115+i/12*95);
            if(composed){
                var rect=new Rect2(anchor-flagSprite.Pivot*1.45f,flagSprite.Size*1.45f);
                batch.SceneTexture(probeFlagTextures[i].GetRid(),rect,false,Colors.White);
            }else batch.Draw(art.Courts[i%art.Courts.Length].Garden[4],anchor,1.45f,Colors.White);
        }
        batch.Flush();
        long elapsed=(long)(Time.GetTicksUsec()-from);
        if(frame>=24)(composed?patternFlagTimes:plainFlagTimes).Add(elapsed);
    }
}
