using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // --scenario=mine-flags --capture=... . Only the test fixture moves
    // the flag bearers. Claims, approvals, seizures and removals use World.
    IEnumerator<int>? mineFlagSamples;
    void MineFlagSampleProbe(){
        if(++captureFrame%2!=0)return;
        try{
            mineFlagSamples??=SampleMineFlags().GetEnumerator();
            if(mineFlagSamples.MoveNext()){QueueRedraw();return;}
            running=false;GetTree().Quit();
        }catch(Exception e){
            GD.PrintErr("MINE FLAGS FAILED ",e);
            running=false;GetTree().Quit(2);
        }
    }
    IEnumerable<int> SampleMineFlags(){
        using var csv=new StreamWriter(System.IO.Path.Combine(capture,"落点.csv"),false,System.Text.Encoding.UTF8);
        csv.WriteLine("编号,场景,种子,山格,洞口格,山型,朝向,负侧纵深,负侧横距,正侧纵深,正侧横距,负侧可点数,正侧可点数,负侧无遮挡点,正侧无遮挡点,两杆最大漂移,异常");
        int errors=0,number=0;
        using var sheet=Image.CreateEmpty(4*396,4*304,false,Image.Format.Rgb8);
        sheet.Fill(new Color("122523"));
        for(int group=0;group<24;group++){
            bool natural=group<12;
            int seed=9001+group;
            var m=natural?Region.Generate(seed,0,384,384):FlagViewMap(seed,group-12);
            world=new World(seed,0,rules,maps:[m]);
            EnterWorld();Speed(0);labels=false;pointer=new(10,200);
            var mines=(natural?world.Mines.Values.Where(v=>!v.Placed).Take(8):
                m.Manual.Select(d=>world.MineAt(0,d.Peak)!)).ToArray();
            if(mines.Length!=8)throw new Exception($"种子 {seed} 矿样不足");
            var random=new Random(seed);
            for(int i=0;i<500&&world.Sects.Count<3;i++){
                int cell=random.Next(m.Cells.Length);
                if(!m.OpenGround(cell)||mines.Any(v=>m.DistanceSquared(cell,world.Cell(v.Site))<400))continue;
                var p=Artisan(cell,36);world.Promote(p,true);world.FoundSect(p);
            }
            if(world.Sects.Count!=3)throw new Exception($"种子 {seed} 建宗失败");
            var courts=world.Sects.Values.ToArray();
            foreach(var mine in mines){
                number++;
                var problems=new HashSet<string>();
                var peak=world.Sites[mine.Site];var lip=world.Sites[mine.Mouth];
                var axis=Flat(new V(lip.X-peak.X,lip.Y-peak.Y)).Normalized();
                int direction=(int)Motion.Direction(lip.X-peak.X,lip.Y-peak.Y);
                int type=(int)((Mix(world.Cell(mine.Site),m.Seed)>>13)%12);
                float size=.94f+.04f*(type/3);
                void Raise(int index){
                    var s=courts[index];
                    var actor=world.Get(s.Leader)!;
                    var original=(actor.Site,actor.X,actor.Y);
                    if(index==1)mine.Replies.Add(new(s.Site,courts[0].Site,courts[0].Leader,true,world.Tick+World.Year));
                    if(!world.RaiseFlag(AtFlagMine(s,mine),mine,index==2))problems.Add("立旗失败"+index);
                    (actor.Site,actor.X,actor.Y)=original;
                    world.RefreshOffers(actor);
                }
                Prop[] Standards(params int[] owners){
                    var flags=painted.Where(p=>p.Item.Ore==mine&&p.Item.FlagCourt>=0)
                        .Select(p=>p.Item).OrderBy(p=>mine.Flags.IndexOf(p.FlagCourt)).ToArray();
                    if(!owners.Select(i=>courts[i].Site).SequenceEqual(mine.Flags)||
                       !flags.Select(f=>f.FlagCourt).SequenceEqual(mine.Flags))problems.Add("数量或归属");
                    if(!flags.All(FlagOnDryGround))problems.Add("非干地");
                    return flags;
                }
                V Offset(Prop flag)=>Flat((flag.Foot-Screen(peak.X,peak.Y))/zoom);
                zoom=2.6f;camera=new(peak.X,peak.Y-22);toastLife=0;
                Raise(0);yield return 0;
                var single=Standards(0);
                var first=single.Length==1?Offset(single[0]):V.Zero;
                Raise(1);yield return 0;
                var joint=Standards(0,1);
                CaptureMineTile(sheet,number);
                var offsets=joint.Select(Offset).ToArray();
                var depths=new float[2];var widths=new float[2];var hits=new int[2];var clear=new int[2];
                float drift=offsets.Length>0?first.DistanceTo(offsets[0]):0;
                for(int j=0;j<Math.Min(2,joint.Length);j++){
                    var f=joint[j];var v=offsets[j];
                    float width=axis.Cross(v),depth=axis.Dot(v);
                    int side=width<0?0:1;
                    depths[side]=depth;widths[side]=width;
                    if(depth/size is <42 or >63||Math.Abs(width)<18.9f||Math.Abs(width)>27)problems.Add("离开岩壁");
                    if(axis.Y!=0&&(v.X-axis.X*depth<0)!=(f.Sprite.Uv.X>f.Sprite.End.X))problems.Add("旗面朝内");
                    // Sample the woven part only, excluding poles and tassels.
                    for(int x=6;x<=18;x+=3)for(int y=10;y<=26;y+=4){
                        var at=f.Foot+(new V(x,y)-f.Sprite.Pivot)*f.Scale;
                        if(MapPropAt(at)==f)hits[side]++;
                        // MapPropAt deliberately lets clicks pass through foliage.
                        // Separately check the opaque props drawn in front.
                        for(int k=painted.Count-1;k>=0;k--){
                            var above=painted[k].Item;
                            if(above==f){clear[side]++;break;}
                            if(SolidProp(above,at))break;
                        }
                    }
                }
                if(widths[0]>=0||widths[1]<=0)problems.Add("未分两侧");
                if(Math.Abs(widths[0]+widths[1])>.01f)problems.Add("左右不等距");
                float gap=Math.Abs(depths[0]-depths[1]);
                if(axis.Y==0?gap is <5 or >8:gap>.01f)problems.Add("纵深偏差");
                if(axis.Y>=0&&hits.Min()<13)problems.Add("旗面难点选");
                zoom=.44f;camera+=new V(19,12);yield return 0;
                var far=Standards(0,1);
                for(int j=0;j<Math.Min(far.Length,offsets.Length);j++)
                    drift=Math.Max(drift,Offset(far[j]).DistanceTo(offsets[j]));
                zoom=3.8f;camera-=new V(19,12);Raise(2);yield return 0;
                var taken=Standards(2);
                if(taken.Length==1)drift=Math.Max(drift,Offset(taken[0]).DistanceTo(first));
                if(drift>.01f)problems.Add("缩放或易手漂移");
                world.RemoveFlag(courts[2],mine);yield return 0;
                Standards();
                if(problems.Count>0)errors++;
                csv.WriteLine(FormattableString.Invariant($"{number},{(natural?"天然":"定向")},{seed},{world.Cell(mine.Site)},{world.Cell(mine.Mouth)},{type},{HeadingNames[direction]},{depths[0]:F2},{widths[0]:F2},{depths[1]:F2},{widths[1]:F2},{hits[0]},{hits[1]},{clear[0]},{clear[1]},{drift:F5},{string.Join('|',problems)}"));
            }
            csv.Flush();
            GD.Print($"MINE FLAGS {number} seed={seed} errors={errors}");
        }
        if(errors>0)throw new Exception($"{errors}/{number} 个场景异常");
        GD.Print("MINE FLAGS COMPLETE ",number);
    }
    // One instance of every orientation for each of the 12 ridge/scale variants.
    static Region FlagViewMap(int seed,int type){
        const int w=192;
        var m=Region.Generate(seed,0,w,w,pixels:Enumerable.Repeat((byte)1,w*w).ToArray());
        ReadOnlySpan<int> sides=[4,2,7,1,5,3,6,0];
        for(int i=0;i<sides.Length;i++){
            int start=(35+i/4*90)*w+12+i%4*45;
            int cell=Enumerable.Range(0,400).Select(j=>start+j%20+j/20*w)
                .First(p=>(Mix(p,seed)>>13)%12==type);
            m.Cells[cell]=3;
            m.Manual.Add(new(cell,m.Adjacent(cell,sides[i]),i%4,i%3));
        }
        return m;
    }
    void CaptureMineTile(Image sheet,int number){
        using var frame=GetViewport().GetTexture().GetImage();
        if(frame.GetFormat()!=sheet.GetFormat())frame.Convert(sheet.GetFormat());
        int i=(number-1)%16;
        sheet.BlitRect(frame,new Rect2I(frame.GetWidth()/2-196,frame.GetHeight()/2-150,392,300),
            new Vector2I(i%4*396+2,i/4*304+2));
        if(i==15&&sheet.SavePng(System.IO.Path.Combine(capture,$"共采{number-15:000}-{number:000}.png"))!=Error.Ok)
            throw new IOException("矿口取样失败");
    }
}
