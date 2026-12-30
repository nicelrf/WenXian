using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Replay the same real walking route, first unselected and then inspected.
    // Only the landscape composition is staged, as in the still comparisons.
    void CanopyWalk(){
        try{
            if(captureFrame++==0){
                FieldStage(23);lifeEnabled=false;zoom=4;
                var m=world.Maps[0];
                var walker=Artisan(m.CellAt(-192,16),26,66);
                Expect(world.GuideWalk(walker,0,m.CellAt(192,16))=="","canopy walking route");
                while(world.Where(walker).X< -99&&world.Tick<300)world.Advance(1);
                if(probeStep==1)Select(walker.Id,false);
                camera=new(250/zoom,16);carry=0;
                QueueRedraw();return;
            }
            if(captureFrame==2){
                scenery.Clear();treeLight.Clear();
                void Place(int species,int x,int y,float scale=1)=>Plant(species,Screen(x,y+16),zoom*scale);
                Place(3,-114,-24);Place(6,-82,-51,1.18f);Place(8,-27,-67);
                Place(5,12,-71);Place(7,78,-48);Place(3,108,-12);
                Place(0,-50,27);Place(art.Trees.Length+4,47,26);
                Place(9,-121,69);Place(4,121,87);Place(2,-79,108);
                SortScenery();QueueRedraw();return;
            }
            int frame=captureFrame-3;
            var a=world.Get(1)!;
            var p=world.Where(a,carry);
            if(rendered.Count!=1||rendered[0].v.DistanceTo(Screen(p.X,p.Y))>.1f)
                throw new Exception($"walk position at frame {frame}");
            if(frame%24==0)GD.Print($"WALK {probeStep} {frame} ({p.X:F1},{p.Y:F1})");
            if(frame%24==0||OS.GetCmdlineUserArgs().Contains("--film")){
                using var raw=GetViewport().GetTexture().GetImage();
                using var shot=raw.GetRegion(new(20,156,900,512));
                if(shot.SavePng(System.IO.Path.Combine(capture,$"walk-{probeStep}-{frame:D3}.png"))!=Error.Ok)
                    throw new IOException("walking capture");
            }
            if(p.X>100){
                if(probeStep==0){
                    savedState=Storage.Hash(world);probeStep++;captureFrame=0;
                }else{
                    Expect(Storage.Hash(world)==savedState,"same world after both walks");
                    GD.Print($"CANOPY WALK COMPLETE {frame+1}");running=false;GetTree().Quit();
                }
                return;
            }
            if(frame>=600)throw new Exception("route did not cross both props");
            if(frame%3==2)world.Advance(1);
            carry=((frame+1)%3)/3.0;
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("CANOPY WALK FAILED ",e);running=false;GetTree().Quit(2);}
    }

    // Compare the very same map pixels with no actor, no cover, ordinary
    // cover, selection and follow. The fixture never writes into player slots.
    void CanopyTest(){
        if(++captureFrame%4!=0)return;
        try{
            int step=probeStep++,group=step/8;
            if(step>=48){CheckCanopyDepth(step-48);return;}
            string name=group switch{0=>"peak",1=>"tree",2=>"grove",3=>"stack",4=>"atlas",_=>"pine"};
            bool hill=group is 0 or 3;
            V Foot()=>rendered.First(q=>q.id==1).v;
            void Cover(V foot){
                scenery.Clear();treeLight.Clear();
                int species=hill?art.Trees.Length+4:group==5?0:6;
                Plant(species,foot+V.Down*zoom*(hill?24:group==5?27:30),zoom,hill?-1:Crop);
                if(group==3){
                    Plant(species,foot+V.Down*zoom*24,zoom);
                    Plant(species,foot+V.Down*zoom*24,zoom);
                }
                SortScenery();
            }
            switch(step%8){
                case 0:
                    FieldStage(23);lifeEnabled=false;
                    zoom=group switch{2=>1.25f,4=>.46f,_=>4f};
                    var person=Artisan(Crop,26,66);
                    if(group==0){
                        var neighbour=Artisan(Crop,35,80);
                        neighbour.X=person.X+23;neighbour.Y=person.Y;
                    }
                    Track(person);savedState=Storage.Hash(world);break;
                case 1:
                    scenery.Clear();treeLight.Clear();break;
                case 2:
                    Snapshot(name+"-open");Cover(Foot());break;
                case 3:{
                    Snapshot(name+"-ordinary");
                    var aim=Foot()-V.Down*19*PersonSize;
                    var prop=scenery.First();
                    Expect(prop.Canopy&&prop.Foot.Y>Foot().Y&&Covers(prop,aim),name+" covers chest");
                    Expect(ActorAt(aim)==1,name+" pick through foreground");
                    DoubleClick(aim.X,aim.Y);break;
                }
                case 4:
                    Expect(selected==1&&following==0,name+" inspect without follow");
                    Snapshot(name+"-selected");Click(1006,248);
                    // Follow normally zooms in. Restore the same framing to
                    // compare the distant sprite with its selected version.
                    if(group==4){zoom=.46f;Track(world.Get(1)!);}
                    break;
                case 5:
                    Expect(selected==1&&following==1,name+" followed");
                    Snapshot(name+"-follow");Click(1372,67);break;
                case 6:
                    Expect(selected==0&&following==0&&Storage.Hash(world)==savedState,name+" view unchanged world");
                    Snapshot(name+"-closed");
                    foreach(var a in world.People)a.X+=2200/zoom;
                    break;
                case 7:
                    Expect(rendered.Count==0,name+" actor gone");Snapshot(name+"-clear");
                    CheckCanopyPixels(name,group==0);
                    break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("CANOPY FAILED ",e);running=false;GetTree().Quit(2);}
    }
    // The comparison rectangle stays fixed. Only an unrelated figure, a
    // distant prop, or the effect behind an opaque building changes.
    FigureMask? pausedCanopy;
    void CheckCanopyDepth(int step){
        int scene=step/4;
        string tag=scene switch{0=>"front",1=>"remote",_=>"roof"};
        switch(step%4){
            case 0:{
                FieldStage(23);lifeEnabled=false;zoom=scene==2?3:4;
                var a=Artisan(Crop,26,66);Track(a);pointer=new(990,45);
                void Place(Actor person,int x,int y){person.X=a.X+x;person.Y=a.Y+y;}
                if(scene==0)Place(Artisan(Crop,38,80),-80,-24);
                if(scene==1){Place(Artisan(Crop,36,80),23,3);Place(Artisan(Crop,24,27),84,-12);}
                break;
            }
            case 1:{
                scenery.Clear();treeLight.Clear();
                int peak=art.Trees.Length+4;
                if(scene==0)Plant(peak,new(470,438),4);
                if(scene==1){
                    Plant(peak,new(486,570),4);
                    var aim=rendered.First(p=>p.id==1).v-V.Down*19*PersonSize;
                    DoubleClick(aim.X,aim.Y);
                }
                if(scene==2){
                    AddProp(art.Courts[0].Halls[(int)Hall.Dorm],new(470,498),3,1);
                    Plant(peak,new(470,522),3);Plant(6,new(482,543),3,Crop);
                    pausedCanopy=figureMask;figureMask=null;
                }
                SortScenery();break;
            }
            case 2:
                Snapshot(tag+"-base");
                if(scene==0)world.Get(2)!.X=world.Get(1)!.X-57;
                if(scene==1){Plant(6,new(806,454),zoom*.77f,Crop);SortScenery();}
                if(scene==2){figureMask=pausedCanopy;pausedCanopy=null;}
                break;
            case 3:{
                var aim=rendered.First(p=>p.id==1).v-V.Down*19*PersonSize;
                Expect(ActorAt(aim)==(scene==2?0:1)&&selected==(scene==1?1:0),tag+" pick and selection");
                Snapshot(tag+"-changed");
                using var a=Image.LoadFromFile(System.IO.Path.Combine(capture,tag+"-base.png"));
                using var b=Image.LoadFromFile(System.IO.Path.Combine(capture,tag+"-changed.png"));
                Rect2I area=scene switch{0=>new(415,313,110,150),1=>new(383,302,219,171),_=>new(384,313,174,180)};
                var size=(V)a.GetSize();float s=Math.Min(size.X/1440,size.Y/900);
                var offset=(size-new V(1440,900)*s)*.5f;
                var from=(Vector2I)(offset+(V)area.Position*s).Round();
                var to=(Vector2I)(offset+(V)area.End*s).Round();
                int peak=0;
                for(int y=from.Y;y<to.Y;y++)for(int x=from.X;x<to.X;x++){
                    Color p=a.GetPixel(x,y),q=b.GetPixel(x,y);
                    peak=Math.Max(peak,Math.Max(Math.Abs(p.R8-q.R8),Math.Max(Math.Abs(p.G8-q.G8),Math.Abs(p.B8-q.B8))));
                }
                Expect(peak<=2,$"{tag} unaffected pixels max RGB delta {peak}");
                if(scene==1)Click(1372,67);
                if(scene==2){GD.Print("CANOPY COMPLETE");running=false;GetTree().Quit();return;}
                break;
            }
        }
        QueueRedraw();
    }
    void CheckCanopyPixels(string name,bool pair){
        Image Read(string part)=>Image.LoadFromFile(System.IO.Path.Combine(capture,name+"-"+part+".png"));
        using var open=Read("open");using var cover=Read("clear");
        using var normal=Read("ordinary");using var selectedView=Read("selected");
        using var follow=Read("follow");using var closed=Read("closed");
        var scale=(V)open.GetSize()/new V(1440,900);
        static Vector3 Rgb(Color c)=>new(c.R,c.G,c.B);
        void Measure(float cx,bool focus){
            // Project the mixed pixel onto the line from the landscape to the
            // uncovered figure. Use high-contrast interior samples only.
            List<float> alpha=[];
            int changed=0,restored=0,tracked=0;
            for(int y=(int)((450-27*PersonSize)*scale.Y);y<(450-10*PersonSize)*scale.Y;y++)
            for(int x=(int)((cx-6*PersonSize)*scale.X);x<(cx+6*PersonSize)*scale.X;x++){
                var ground=Rgb(cover.GetPixel(x,y));
                var body=Rgb(open.GetPixel(x,y))-ground;
                float length=body.LengthSquared();
                if(length<.12f)continue;
                float Alpha(Image view)=>1-(Rgb(view.GetPixel(x,y))-ground).Dot(body)/length;
                float a=Alpha(normal);
                if(a<.06f||a>.96f)continue;
                alpha.Add(a);
                if(Math.Abs(Alpha(selectedView)-(focus?.25f:.60f))<.04f)changed++;
                if(Math.Abs(Alpha(follow)-(focus?.25f:.60f))<.04f)tracked++;
                if(Math.Abs(Alpha(closed)-a)<.02f)restored++;
            }
            alpha.Sort();
            int n=alpha.Count;
            Expect(n>0&&Math.Abs(alpha[n/2]-.60f)<.035f&&Math.Min(changed,tracked)>n*.5f&&restored>n*.8f,
                $"{name} x={cx} samples={n}, ordinary={(n==0?0:alpha[n/2]):P2}, selected={changed}, follow={tracked}, restored={restored}");
        }
        Measure(470,true);
        if(pair)Measure(470+23*zoom,false);
        if(name is not ("stack" or "pine"))return;
        // Sample beyond the model. A mountain must fade progressively to its
        // untouched surface. Only the crown may change beyond the ellipse.
        float Reveal(Image view,int left,int top,int w,int h){
            List<float> values=[];
            for(int y=top;y<top+h;y++)for(int x=left;x<left+w;x++){
                int u=(int)(x*scale.X),v=(int)(y*scale.Y);
                var c=Rgb(cover.GetPixel(u,v));
                var diff=Rgb(open.GetPixel(u,v))-c;
                float square=diff.LengthSquared();
                if(square>.05f)values.Add((Rgb(view.GetPixel(u,v))-c).Dot(diff)/square);
            }
            values.Sort();
            return values[values.Count/2];
        }
        if(name=="stack"){
            float edge=Reveal(normal,431,394,5,10),outer=Reveal(normal,407,394,5,10);
            float wide=Reveal(selectedView,407,394,5,10),rock=Reveal(selectedView,350,375,28,50);
            Expect(edge is >.1f and <.33f&&outer<.01f&&wide is >.14f and <.59f&&rock<.01f,
                $"feather ordinary {edge:P1}/{outer:P1}, inspected {wide:P1}, outer rock {rock:P1}");
        }else{
            float leaves=Reveal(normal,320,360,58,67),wide=Reveal(selectedView,320,360,58,67);
            float trunk=Reveal(selectedView,444,507,60,48);
            Expect(leaves is >.055f and <.1f&&wide is >.12f and <.17f&&trunk<.01f,
                $"outer leaves {leaves:P1}/{wide:P1}, trunk base {trunk:P1}");
        }
    }
}
