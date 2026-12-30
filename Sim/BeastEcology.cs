namespace WenXian.Sim;

public sealed partial class World {
    // Addresses are sparse. Every legal mine entrance is one of the eight
    // cells around its own peak, even after the player reshapes that map.
    bool AtMineMouth(int map,int cell){
        var m=Maps[map];
        if(Mines.Count==0||!m.Addresses.TryGetValue(cell,out int site))return false;
        for(int i=0;i<8;i++){
            int k=m.Adjacent(cell,i);
            if(k>=0&&m.Cells[k]==3&&MineAt(map,k)?.Mouth==site)return true;
        }
        return false;
    }
    static int HabitatOrigin(Region m,int cell)=>
        cell/m.Width/HabitatSize*HabitatSize*m.Width+cell%m.Width/HabitatSize*HabitatSize;
    int NearbyHabitatBlock(int map,int cell,int[] foothills){
        var m=Maps[map];
        int origin=HabitatOrigin(m,cell),start=MountainLife!.Roll(25);
        // Stay local even on very large maps. The blocks are sorted by cell.
        for(int j=0;j<25;j++){
            int p=(start+j*7)%25;
            int x=origin%m.Width+(p%5-2)*HabitatSize,y=origin/m.Width+(p/5-2)*HabitatSize;
            if((uint)x>=m.Width||(uint)y>=m.Height)continue;
            int block=y*m.Width+x;
            if(Array.BinarySearch(foothills,block)>=0)return block;
        }
        return -1;
    }

    // Only natural land counts as an edge. Bridges over the sea and passages
    // through a cliff do not make a fishing pond or a grassland.
    readonly record struct Habitat(bool Water,bool Peak,bool Wood,bool Grass,bool Clearing);
    static Habitat BeastHabitat(Region m,int cell){
        bool water=false,peak=false,wood=m.Cells[cell]==2,grass=m.Cells[cell]==1;
        int open=0;
        for(int i=0;i<8;i++){
            int k=m.Adjacent(cell,i);
            if(k<0)continue;
            switch(m.Cells[k]){
                case 0:water=true;break;
                case 1:grass=true;open++;break;
                case 2:wood=true;break;
                case 3:peak=true;break;
                case 4:open++;break;
            }
        }
        return new(water,peak,wood,grass,open>=3);
    }
    // One candidate per species, weighted by habitat, not by the number of
    // grass tiles in the block. This keeps a narrow reed bank competitive.
    static int HabitatWeight(int kind,Habitat h,bool reed)=>kind switch{
        8=>h.Grass?h.Wood?5:3:0,                      // 草坡、林缘
        9=>h.Peak?6:0,                                // 岩脚
        10=>h.Water?reed?16:h.Wood?5:3:0,             // 苇岸、林塘
        11=>h.Wood?h.Grass?6:3:0,                     // 楮林边缘
        12=>h.Grass?h.Wood?4:2:0,                     // 草地、疏林
        13=>h.Wood||h.Peak?3:0,                       // 林间、山路
        14=>h.Peak&&h.Wood?4:0,                       // 山林交界
        15=>h.Peak?5:0,                               // 裸岩碎坡
        16=>h.Water?6:0,                              // 水畔
        17=>h.Clearing&&(h.Peak||h.Water)?6:0,        // 开阔山口或岸坡
        _=>0
    };
    static bool HeldReeds(Region m,int cell,List<ProduceSpot> plots,long tick){
        foreach(var plot in plots)
            if(plot.Kind==ProduceKind.Reed&&plot.Ripe+Month<=tick&&
               m.DistanceSquared(cell,plot.Cell)<=9&&m.ClearPatch(cell,plot.Cell))return true;
        return false;
    }
    readonly List<ProduceSpot> broodPlants=[];
    bool SpawnAtHabitat(int map,int block,int approach){
        if(!IsGreatWild(map))return false;
        var life=MountainLife!;var m=Maps[map];
        int x=block%m.Width,y=block/m.Width,w=Math.Min(HabitatSize,m.Width-x),h=Math.Min(HabitatSize,m.Height-y);
        int first=life.Roll(w*h),total=0;
        Span<int> weights=stackalloc int[Scouts.Length],places=stackalloc int[Scouts.Length];
        weights.Clear();
        bool queried=false;
        for(int i=0;i<w*h;i++){
            int n=(first+i)%(w*h),cell=block+n%w+n/w*m.Width;
            if(!WildlifeSpawnGround(map,cell)||approach>=0&&m.DistanceSquared(approach,cell)>55*55)continue;
            var local=BeastHabitat(m,cell);
            if(local.Water&&!queried){
                queried=true;
                NearbyProduce(map,block+w/2+h/2*m.Width,15,broodPlants,sorted:false,readyOnly:true);
            }
            bool reed=local.Water&&HeldReeds(m,cell,broodPlants,Tick);
            bool checkedCell=false;
            for(int j=0;j<Scouts.Length;j++){
                int weight=HabitatWeight(j+8,local,reed);
                if(weight<=weights[j]||!MountainBeastGround(map,j+8,Scouts[j].Rank,cell))continue;
                if(!checkedCell){
                    if(AtMineMouth(map,cell)||!MountainGround(map,cell)||approach>=0&&!m.Connected(approach,cell))break;
                    bool taken=false;
                    foreach(var other in life.Beasts)
                        if(other.Map==map&&other.Dead<0&&m.DistanceSquared(other.Cell,cell)<5){taken=true;break;}
                    if(taken)break;
                    checkedCell=true;
                }
                total+=weight-weights[j];weights[j]=weight;places[j]=cell;
            }
        }
        if(total==0)return false;
        int draw=life.Roll(total),slot=0;
        while(draw>=weights[slot])draw-=weights[slot++];
        int home=places[slot];
        life.Beasts.Add(new(){
            Id=checked(MountainIdStart+(++life.Serial)),Mountain=true,Map=map,Kind=slot+8,Size=85+life.Roll(31),
            Cell=home,MountainHome=home,From=home,Scout=new(){Team=-1},Grade=Scouts[slot].Rank,
            Born=Tick,Stepped=Tick,NextStep=Tick+4+life.Roll(10),End=Tick+Year+Month*(3+life.Roll(33)),
            Title="山野",Dir=life.Roll(8)
        });
        return true;
    }

    public static string BeastYield(WildBeast b){
        if(b is {Boss:true,Mountain:true})return "百年首领 · "+BeastSupplies(b)+"，按战功分配";
        string origin=b.Mountain?"山野":b.Boss?"原生首领":b.Scout is {Team:>=0}?"巡山":"独行";
        string loot=b.Boss?SupplyNames[NativeSpecialty(b.Kind)]:BeastSupplies(b);
        int extra=b.Boss?-1:beastSupplies[b.Kind-8].Secondary;
        if(extra>=0)loot+="，偶得"+SupplyNames[extra];
        if(!b.Mountain)loot+=" · 皮骨、精血，或得妖丹";
        return origin+" · "+loot+(b.Boss?"":" · 或得灵石");
    }
    public string BeastClue(WildBeast b)=>BeastClue(b,out _,out _);
    void LearnBeastTrack(Actor p,WildBeast b){
        if(b.Boss||OnMap(p)!=b.Map)return;
        int from=ActualCell(p),reach=Sense(p);
        var m=Maps[b.Map];
        if(from<0||m.DistanceSquared(from,b.Cell)>reach*reach)return;
        string clue=BeastClue(b,out var spot,out var herb);
        int next=spot?.Cell??herb?.Cell??-1;
        if(next<0||m.DistanceSquared(from,next)>reach*reach||!m.Connected(from,next))return;
        if(spot is {} h)RememberProduce(p,new(h.Map,h.Cell,h.Kind,h.Ripe,Tick));
        if(herb is {} plant)RememberHerb(p,plant);
        p.Shop.Note(Tick,"循"+b.Name+"踪迹，"+clue);
    }
    public string BeastClue(WildBeast b,out ProduceSpot? spot,out HerbSpot? herb){
        spot=null;herb=null;
        string track=b.Kind switch{
            1=>"赤鬃厚皮，可裁作甲衬",4=>"铜脊夹铁，拆甲可取玄铁",6=>"虺囊凝墨，可供制符",
            8=>"草坡林缘，错开的爪印",9=>"山脚岩畔，两道磨痕",10=>"林塘苇岸，鼓囊鸣响",
            11=>"林边老树，根须横生",12=>"高草疏林，叶尖齐断",13=>"林间山道，夜有灯影",
            14=>"山林交界，赭色掌印",15=>"碎石坡上，镐声可闻",16=>"水畔浅湾，残荷漂浮",
            17=>"山口岸坡，树梢挂线。拆翼抄纸，制笔仍须玄铁、兽皮",_=>""
        };
        // Looking up a trail never interns a site or consumes a simulation draw.
        var m=Maps[b.Map];
        string At(string what,int cell)=>track+$" · {what} ({cell%m.Width},{cell/m.Width})";
        if(b.Kind==15){
            List<HerbSpot> herbs=[];
            NearbyHerbs(b.Map,b.Cell,14,herbs,readyOnly:true);
            foreach(var h in herbs)if(h.Kind==Medicine.Stone&&m.Connected(b.Cell,h.Cell)){
                herb=h;return At("循白屑见石髓花",h.Cell);
            }
        }
        var goal=b.Kind switch{
            8=>ProduceKind.Trail,9 or 15=>ProduceKind.Iron,10 or 16=>ProduceKind.Reed,11=>ProduceKind.Bark,
            13=>ProduceKind.Pine,_=>(ProduceKind?)null
        };
        if(goal==null)return track;
        List<ProduceSpot> plots=[];
        NearbyProduce(b.Map,b.Cell,14,plots,readyOnly:true);
        foreach(var plot in plots)if(plot.Kind==goal&&m.Connected(b.Cell,plot.Cell)){
            spot=plot;return At(plot.Habitat,plot.Cell);
        }
        return track;
    }
}
