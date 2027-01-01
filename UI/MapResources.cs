using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Positions are projected from the real cells. A pooled hit target lives
    // for the same draw as its sign, never retaining a mine or a past world.
    sealed class MapPin(Main game){
        public int Cell,Id,Count;
        public V Center;
        public Rect2 Bounds;
        public MapSign Sign;
        public HerbSpot Herb;
        public ProduceSpot Supply;
        public Action Click=>click??=Inspect;
        Action? click;
        void Inspect(){
            if(Sign is MapSign.Paw or MapSign.BarePaw){
                game.OpenGreatWild();game.wildPick=Id;game.wildDepth=Id/6;
            }else if(Sign==MapSign.Lotus)game.GoToHerb(Herb);
            else if(Sign==MapSign.Produce)game.GoToProduce(Supply);
            else if(Sign==MapSign.Pine||Count>1){
                game.following=0;
                game.zoom=Sign==MapSign.Pine?1.35f:Math.Min(.8f,game.zoom*4);
                game.camera=MapPoint(game.world.Maps[game.current],Cell)+V.Right*(game.Inspecting?TrackOffset/game.zoom:0);
            }else game.OpenField(2,Id);
        }
    }
    readonly List<MapPin> resourcePins=[];
    int pinCount;
    bool overPin;
    bool MineIcons(Region m)=>zoom<=Math.Max(.18f,Fit(m))||showResources&&zoom<.55f;
    MapPin AddPin(MapSign sign,int cell,V center,int id=-1){
        if(pinCount==resourcePins.Count)resourcePins.Add(new(this));
        var pin=resourcePins[pinCount++];
        pin.Sign=sign;pin.Cell=cell;pin.Id=id;pin.Center=center;pin.Count=1;pin.Herb=default;pin.Supply=default;pin.Bounds=default;
        return pin;
    }
    void CollectMines(Region m){
        // At full extent a ridge may contain hundreds of mines. Keep one
        // real anchor per group, carry its best available grade and exact count.
        // Preserve enough space on both axes for the count, even if the
        // next mine makes a single sign into a group later in this pass.
        float spacing=Math.Clamp(1.25f/zoom,39,55);
        foreach(var ore in world.Mines.Values){
            if(world.Area[ore.Site]!=current)continue;
            int cell=world.Cell(ore.Site);
            if(m.Cells[cell]!=(byte)Ground.Peak)continue;
            V pos=CellScreen(m,cell)-V.Down*Math.Min(15,67*zoom);
            if(pos.X< -64||pos.X>1504||pos.Y<24||pos.Y>870)continue;
            MapSign sign=ore.Remaining>0&&ore.Mouth>=0?(MapSign)ore.Grade:MapSign.Spent;
            MapPin? group=null;
            float best=spacing;
            for(int i=0;i<pinCount;i++){
                var other=resourcePins[i];
                var delta=(other.Center-pos).Abs();
                float distance=Math.Max(delta.X,delta.Y);
                if(distance>=best)continue;
                best=distance;group=other;
            }
            if(group==null){AddPin(sign,cell,pos,ore.Site);continue;}
            group.Count++;
            if(group.Sign==MapSign.Spent||sign!=MapSign.Spent&&sign>group.Sign)group.Sign=sign;
        }
    }
    static readonly string[] gradeKey=["次品","中品","上品","极品"];
    void PinTip(MapPin pin,Region m){
        if(pin.Count>1){
            string grade=pin.Sign==MapSign.Spent?"暂无可采矿脉":"最高可采品级为"+gradeKey[(int)pin.Sign];
            Hint("灵石矿群  ·  "+pin.Count+" 座",grade+"\n双击放大查看分布");
        }else if(pin.Sign is MapSign.Paw or MapSign.BarePaw){
            var d=world.Mountains!.Dens[pin.Id];
            Hint($"兽巢 ({d.Cell%m.Width},{d.Cell/m.Width}) · {World.WildDepth[d.Depth]}",
                "常见"+World.WildKinds[d.Kind].Name+(d.Fresh<=world.Tick?"，巢中有遗材。":"，遗材尚未再生。")+"\n双击查看兽巢");
        }else if(pin.Sign==MapSign.Lotus){
            var h=pin.Herb;
            Hint(Medicine.Names[h.Kind],$"{h.Habitat} · 可采 {h.Yield} 份"+
                (h.Find<0?"":"\n伴生 "+Medicine.Names[h.Find]+" 一份")+"\n双击近看灵植");
        }else if(pin.Sign==MapSign.Produce)ProduceHint(pin.Supply,true);
        else if(pin.Sign==MapSign.Pine)Hint("山林","双击近看林地");
        else{
            var ore=world.Mines[pin.Id];
            string state=ore.Mouth<0?"封洞停采":ore.Remaining<=0?"采空休养":$"剩余 {ore.Remaining/(double)ore.Full:P0}";
            Hint(ore.Name,state+"  ·  双击查看矿脉");
        }
    }
    void DrawPin(MapPin pin,Region m,List<Rect2> taken,int side){
        V center=pin.Center.Round();
        int half=side/2;
        var box=new Rect2(center-V.One*half,V.One*side);
        if(pin.Count>1)box.Size+=new V(9,5);
        if(box.Position.X<0||box.End.X>1440||box.Position.Y<90||box.End.Y>801)return;
        if(OverlapsLabel(taken,box)){
            if(pin.Sign is not (MapSign.Paw or MapSign.BarePaw))return;
            // Try a short nudge first, then clear a marker right at the den.
            foreach(var dir in PawOffsets){
                var moved=new Rect2(box.Position+dir,box.Size);
                if(moved.Position.X<0||moved.End.X>1440||moved.Position.Y<90||moved.End.Y>801||OverlapsLabel(taken,moved))continue;
                box=moved;center+=dir;break;
            }
            if(OverlapsLabel(taken,box))return;
        }
        pin.Bounds=box;taken.Add(box);
        bool hot=Hit(box.Position.X,box.Position.Y,box.Size.X,box.Size.Y,pin.Click);
        if(hot){overPin=true;PinTip(pin,m);}
        if(pin.Sign==MapSign.Produce)ProducePlate(pin.Supply.Kind,center,hot?side+4:side);
        else Pictograph(pin.Sign,center,hot?side+4:side);
        if(pin.Count>1){
            string count=pin.Count.ToString();
            var origin=center+new V(-12,17);
            DrawStringOutline(serif,origin,count,HorizontalAlignment.Right,35,15,4,new Color("102429ef"));
            DrawString(serif,origin,count,HorizontalAlignment.Right,35,15,hot?gold:white);
        }
    }
    static readonly V[] PawOffsets=(from y in Enumerable.Range(-7,15) from x in Enumerable.Range(-7,15)
        let distance=x*x+y*y where distance is >0 and <=49 orderby distance select new V(x*6,y*6)).ToArray();
    void ResourcePins(Region m,List<Rect2> taken){
        bool mountain=world.IsGreatWild(current);
        if(mountain&&zoom<.57f){
            var dens=world.Mountains!.Dens;
            for(int i=0;i<dens.Count;i++){
                var d=dens[i];
                AddPin(d.Fresh<=world.Tick?MapSign.Paw:MapSign.BarePaw,d.Cell,CellScreen(m,d.Cell),i);
            }
        }else if(!mountain&&MineIcons(m))CollectMines(m);
        if((pinCount>0||showResources)&&zoom<.57f&&(showResources||zoom<=Fit(m)*1.02f)
            &&!Inspecting&&!compassOpen&&toastLife<=0&&world.PossessedId==0)
            ResourceKey(mountain,taken);
        for(int i=0;i<pinCount;i++)DrawPin(resourcePins[i],m,taken,mountain?26:30);
    }
    readonly List<HerbSpot> pinHerbs=[];
    void WoodlandPins(Region m,List<Rect2> taken){
        if(!showResources||zoom>=.55f)return;
        // Probe a sparse, land-anchored lattice inside the visible diamond.
        // The cost stays bounded even for a 5000 x 5000 world. A flower is
        // always an actual, ripe plant returned by the same query as the herb panel.
        float span=Mathf.Lerp(world.IsGreatWild(current)?2.05f:1.72f,3.85f,Math.Clamp((zoom/Fit(m)-1)/1.65f,0,1));
        int stride=Math.Max(5,Mathf.RoundToInt(span/zoom));
        int radius=(int)Math.Ceiling(26/zoom)+stride;
        int cx=(int)(camera.X/64+camera.Y/32+m.Width*.5f);
        int cy=(int)(camera.Y/32-camera.X/64+m.Height*.5f);
        int startX=Math.Max(0,cx-radius)/stride*stride+stride/2;
        int startY=Math.Max(0,cy-radius)/stride*stride+stride/2;
        for(int y=startY;y<Math.Min(m.Height,cy+radius);y+=stride)
        for(int x=startX;x<Math.Min(m.Width,cx+radius);x+=stride){
            uint hash=Mix(x+y*m.Width,m.Seed);
            int u=x+(int)(hash%stride)/3-stride/6,v=y+(int)((hash>>16)%stride)/3-stride/6;
            if((uint)u>=m.Width||(uint)v>=m.Height)continue;
            int cell=u+v*m.Width;
            V pos=CellScreen(m,cell);
            if(pos.X<0||pos.X>1440||pos.Y<88||pos.Y>812||!m.OpenGround(cell))continue;
            bool forest=m.Cells[cell]==(byte)Ground.Wood&&!m.SuppressedTrees.Contains(cell)&&m.FelledTrees?.ContainsKey(cell)!=true;
            if(OverlapsLabel(taken,new Rect2(pos-V.One*28,V.One*56)))continue;
            if((hash&3)==0&&SupplyPin(m,cell,stride,taken))continue;
            if(forest)DrawPin(AddPin(MapSign.Pine,cell,pos),m,taken,28);
            else{
                world.NearbyHerbs(current,cell,Math.Min(9,stride/2),pinHerbs,false,true);
                if(pinHerbs.Count==0)continue;
                var herb=pinHerbs[0];
                foreach(var candidate in pinHerbs)if(candidate.Distance2<herb.Distance2)herb=candidate;
                pos=CellScreen(m,herb.Cell);
                if(OverlapsLabel(taken,new Rect2(pos-V.One*23,V.One*46)))continue;
                var pin=AddPin(MapSign.Lotus,herb.Cell,pos);
                pin.Herb=herb;DrawPin(pin,m,taken,26);
            }
        }
    }
    bool? pendingLegend;
    void ResourceKey(bool mountain,List<Rect2>? taken){
        bool markers=mountain&&zoom<.34f;
        int width=(mountain?218:392)+(markers?224:0)+(showResources?282:0);
        int x=720-width/2;
        const int y=775;
        var box=new Rect2(x,y-21,width,42);
        if(taken!=null){
            if(OverlapsLabel(taken,box))return;
            taken.Add(box);
            // Reserve the label space now. The key itself stays fixed when
            // the camera moves between two completed simulation ticks.
            if(drawingLayer==mapLayer){pendingLegend=mountain;return;}
        }
        JadeFrame(x,y-21,width,42);
        x+=16;
        void KeyItem(MapSign sign,string name,int step){
            Pictograph(sign,new V(x+13,y),26);
            T(x+30,y+6,name,16,BarWhite,-1,0,true);x+=step;
        }
        if(mountain){
            if(markers){
                batch.Begin(GetCanvasItem(),art.Atlas);
                batch.Draw(art.Marker,new V(x+10,y),MountainMarkerScale,Colors.White);
                DrawBeastMarker(new V(x+80,y),false);
                DrawBeastMarker(new V(x+150,y),true);
                batch.Flush();
                T(x+24,y+6,"修士",16,BarWhite,-1,0,true);
                T(x+94,y+6,"妖兽",16,BarWhite,-1,0,true);
                T(x+164,y+6,"首领",16,BarWhite,-1,0,true);
                BarRule(x+210,y);x+=224;
            }
            KeyItem(MapSign.Paw,"有遗材",96);KeyItem(MapSign.BarePaw,"已拾取",96);
        }else{
            T(x,y+6,"灵石矿",16,BarGold,-1,0,true);x+=62;
            for(int i=0;i<4;i++)KeyItem((MapSign)i,gradeKey[i],76);
        }
        if(showResources){
            BarRule(x,y);x+=14;
            KeyItem(MapSign.Pine,"山林",76);KeyItem(MapSign.Lotus,"灵植",76);
            ProducePlate(ProduceKind.Reed,new V(x+13,y),28);
            T(x+31,y+6,"百工产地",16,BarWhite,-1,0,true);
        }
    }
}
