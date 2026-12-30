using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class PixelArt
{
    void CheckDensity(Image atlas){
        var tested=new HashSet<Rect2>();
        void Check(Sprite s){
            if(s.Size.X<=0||s.Size.Y<=0||s.Texels!=2*s.Size)
                throw new InvalidDataException("Missing 2x image "+s);
            var mid=s.AtScale(1);
            if(s.Reduced!=default&&(mid.Texels!=s.Size||mid.Pivot!=s.Pivot||mid.Size!=s.Size||
                mid.Mirrored()!=s.Mirrored().AtScale(1)))throw new InvalidDataException("Bad mid view "+s);
            if(!tested.Add(s.Region))return;
            // Compare subpixels within the same design pixel, aligned to the
            // foot rather than the crop. A nearest-neighbour enlargement fails.
            var region=(Rect2I)s.Region;
            int x0=(1+(int)(s.Pivot.X*2))&1,y0=(1+(int)(s.Pivot.Y*2))&1;
            for(int y=y0;y+1<region.Size.Y;y+=2)for(int x=x0;x+1<region.Size.X;x+=2){
                int u=x+region.Position.X,v=y+region.Position.Y;
                var c=atlas.GetPixel(u,v);
                if(c!=atlas.GetPixel(u+1,v)||c!=atlas.GetPixel(u,v+1)||c!=atlas.GetPixel(u+1,v+1))return;
            }
            throw new InvalidDataException("No half-unit detail "+s);
        }
        void CheckSet(Array a){foreach(Sprite s in a)Check(s);}
        CheckSet(Trees);CheckSet(Peaks);CheckSet(Grass);
        CheckSet(Mines);CheckSet(Banks);CheckSet(Retreats);CheckSet(Stalls);CheckSet(Shelves);
        Check(Tailings);Check(Bridge);Check(Stair);Check(Rail);Check(CliffDoor);
        CheckSet(OrnamentTrees);CheckSet(ShoreRocks);
        Check(Jetty);Check(CanopyBoat);Check(Boundary);Check(CompassRose);Check(Cascade);
        Check(Marker);Check(Post);Check(Shade);Check(Glow);Check(shuttle);Check(words);Check(Foundation);
        foreach(var set in Courts){
            CheckSet(set.Halls);CheckSet(set.Right);CheckSet(set.Steps);CheckSet(set.Paving);
            CheckSet(set.Garden);Check(set.Landmark);Check(set.Arch);
        }
        foreach(var c in Courts)foreach(float scale in new[]{.9f,2f}){
            var gate=c.Arch.AtScale(scale);
            // The new four-post gate has a 40-unit central opening above the steps.
            if(Solid(gate,new V(0,-22))||!Solid(gate,new V(-23,-22))||!Solid(gate,new V(23,-22)))
                throw new InvalidDataException("Gate opening or pillars "+c.Caption);
        }
        GD.Print($"PASS {tested.Count} unique source images, 2x grid and non-replicated detail, mirror pivots, open gates and solid pillars");
    }

    internal void CheckMapArt(){
        using var atlas=Atlas.GetImage();
        CheckDensity(atlas);
    }
}

public partial class Main
{
    void DirectionTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    ResetFields();
                    art.CheckMapArt();
                    break;
                case 2:{
                    Expect(Sky.DetailCount==48&&batch.PeopleSubmitted==48,"eight headings for current ground and flight rigs");
                    Snapshot("directions");
                    int center=24*48+24;
                    var plain=new Region{Name="中州",Width=48,Height=48,Cells=Enumerable.Repeat((byte)1,48*48).ToArray(),Wild=true};
                    world=new World(418,0,rules,maps:[plain]);
                    EnterWorld();Speed(0);toastLife=0;zoom=1.55f;camera=new V(0,-12);labels=false;
                    for(int i=0;i<8;i++)world.SpawnAt(0,center+6*(plain.Adjacent(center,i)-center));
                    world.Advance(4);savedState=Storage.Hash(world);break;
                }
                case 3:
                    Snapshot("approach");
                    Expect(agents.Count==8&&agents.All(p=>p.a.Moving)&&agents.Select(p=>p.facing).Distinct().Count()==8,
                        "eight simultaneous walking directions reach the sprite batch");
                    Expect(savedState==Storage.Hash(world),"drawing leaves simulation untouched");
                    break;
                case 4:
                    Snapshot("faces");break;
                case 5:Expect(Sky.PackDraws==5,"five live companion models");Snapshot("mountain");break;
                case 6:Snapshot("courtyard");break;
                case 7:Snapshot("travellers");break;
                case 8:
                    Expect(Sky.PackDraws==8,"current wolf rig in all eight directions");
                    Snapshot("wolves");GD.Print("DIRECTIONS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DIRECTIONS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void FaceSheet(){
        floor.Visible=false;
        Fill(0,0,1440,900,dark);
        T(44,57,"问仙   ·   修士近景",36,gold,-1,0,true);
        T(1392,54,"地图人物    /    同尺度五面图",19,silver,400,2);
        Fill(30,82,1380,788,page);Fill(30,495,1380,375,new Color("e4efe5"));
        string[] names=["正面","斜前","侧面","斜后","背面"];
        Facing[] views=[Facing.South,Facing.SouthEast,Facing.East,Facing.NorthEast,Facing.North];
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int row=0;row<2;row++){
            var look=Enumerable.Range(1,500).Select(i=>MapLook.For(418,i,0))
                .First(k=>k.MapHair==row&&k.MapFabric==2+2*row&&k.Female==(row==1));
            for(int i=0;i<5;i++){
                int x=168+i*276;
                if(row==0)T(x,125,names[i],25,ink,180,1,true);
                V foot=new(x,460+row*365);
                batch.Draw(art.Shade,foot,3,new Color("22463c56"));
                DemonstrateBody(look,YoungPose.Stand,views[i],foot,6,2);
            }
        }
        batch.Flush();
    }
    void DirectionSheet(){
        Fill(0,0,1440,900,dark);
        T(44,57,"问仙   ·   八方行旅",36,gold,-1,0,true);
        T(1392,54,"修士与飞行法器    /    八方向模型图鉴",19,silver,400,2);
        Fill(30,82,1380,788,page);
        string[] names=["站立","迈步","换步","打坐","御剑","飞舟"];
        int[] fabrics=[2,4,1,3,5,2],styles=[0,1,3,2,0,0];
        for(int row=0;row<6;row++){
            int y=134+row*122;
            if(row>=4)Fill(30,y,1380,122,new Color(row==4?"a2d7cf":"c2e6e3"));
            else if((row&1)==1)Fill(30,y,1380,122,new Color("eeeeda"));
            Line(30,y,1380,new Color("c9cbb6"));
            T(94,y+70,names[row],24,jade,110,1,true);
        }
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int side=0;side<8;side++){
            int x=222+side*156;
            T(x,118,Compass.At(side+1).Label,23,ink,110,1,true);
            for(int row=0;row<6;row++){
                var look=Enumerable.Range(1,500).Select(i=>MapLook.For(418,i,0))
                    .First(k=>k.MapHair==styles[row]&&k.MapFabric==fabrics[row]&&k.Female==(row is 1 or 3));
                var foot=new V(x,249+row*122-(row>=4?33:0));
                if(row<4)batch.Draw(art.Shade,foot,1.35f,new Color("22463c56"));
                DemonstrateBody(look,(YoungPose)row,(Facing)side,foot,row>=4?1.65f:2.1f,2);
            }
        }
        batch.Flush();
    }
}
