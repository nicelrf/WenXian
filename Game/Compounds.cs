using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    int drawnRevision=-1;
    readonly HashSet<int> clearedYards=new();
    readonly List<(PixelArt.Sprite sprite,V pos,float scale)> gardenBase=new();
    static float HallScale(Hall kind)=>HouseBase.Scale(kind);
    float CourtLabelHeight(Sect s){
        if(s.Buildings.Count==0)return 76;
        var court=art.Courts[s.Appearance];
        float height=0;
        foreach(var b in s.Footprints){
            var (x,y)=b.Anchor;
            if(y<=0&&Math.Abs(x)<85)
                height=Math.Max(height,court.Halls[(int)b.Kind].Pivot.Y*HallScale(b.Kind)-y);
        }
        return height;
    }
    void Compound(Region m,Sect s){
        var t=world.Sites[s.Site];var center=Screen(t.X,t.Y);
        if(zoom<.095f)return;
        float extent=zoom*(590+Math.Max(0,s.Buildings.Count-15)*25);
        if(!displayBounds.Grow(extent).HasPoint(center))return;
        var court=art.Courts[s.Appearance];
        int mode=court.Style;
        int mid=m.Center(s.Site);
        bool Local(int x,int y)=>s.InYard(m,m.CellAt(t.X+x,t.Y+y));
        bool Extra(Building b)=>b.Kind==Hall.Dorm&&b.Number>6||(b.X,b.Y)!=Sect.Plot(b.Kind,b.Number);
        var shifted=zoom>=.2f?s.Footprints.Where(Extra).ToArray():Array.Empty<Building>();
        bool Open(int x,int y,int width=34,int height=44){
            if(!Local(x,y))return false;
            foreach(var b in shifted){
                var (bx,by)=b.Anchor;
                if(Math.Abs(bx-x)<width&&Math.Abs(by-y)<height)return false;
            }
            return true;
        }
        V At(int x,int y)=>center+zoom*new V(x,y);
        // Test the actual tree against the door rather than assuming that
        // the canopy stops at its trunk. Leave all occupied plots at full size.
        bool GardenSpace(PixelArt.Sprite tile,int x,int y,float scale){
            foreach(var b in s.Footprints){
                var (u,v)=b.Anchor;
                int dx=u-x,dy=v-y;
                if(Math.Abs(dx)>130||dy>0||dy< -135)continue;
                float ht=(b.Kind==Hall.Main?32:16)*HallScale(b.Kind);
                var sprite=tile.AtScale(scale*zoom);
                for(int side=-1;side<=1;side++)
                    if(art.Solid(sprite,new V(dx+side*11,dy-ht)/scale))return false;
            }
            foreach(var pos in counterSites)
                if(Math.Abs(pos.X-t.X-x)<38&&Math.Abs(pos.Y-t.Y-y)<37)return false;
            return true;
        }
        bool DrySoil(int x,int y,int halfWidth,int halfDepth){
            V root=new(t.X+x,t.Y+y);
            if(OnPaving(root,halfWidth,halfDepth))return false;
            int k=m.CellAt(root.X,root.Y);
            return m.OpenGround(k)&&!m.Steps.Contains(k)&&!m.Bridges.Contains(k);
        }
        void Add(PixelArt.Sprite tile,int x,int y,float scale=1,float shadow=1,int species=-1){
            if(m.Wild&&species>=0||zoom<.38f||!Open(x,y)||!GardenSpace(tile,x,y,scale))return;
            if(tile==court.Garden[5]){
                int radius=Mathf.CeilToInt(tile.Size.X*scale*.5f);
                if(!DrySoil(x,y,radius,Mathf.CeilToInt(tile.Size.Y*scale)))return;
            }else if(species>=0&&!DrySoil(x,y,5,3))return;
            AddProp(tile,At(x,y),scale*zoom,shadow,cover:species>=0?CoverKind.Tree:CoverKind.None);
            if(species>=0&&lifeVisible&&zoom>=.55f)LifePlant(species,At(x,y),scale*zoom);
        }
        void Pine(int type,int x,int y,float size){
            if(m.Wild||zoom<.38f||!Open(x,y)||!DrySoil(x,y,5,3))return;
            var pines=Groves[type%3];
            int k=pines[Mix(x*397+y,s.Site)%pines.Length];
            if(GardenSpace(art.Trees[k],x,y,size))Plant(k,At(x,y),size*zoom);
        }
        void Banner(V at,bool flip,float size){
            int x=Mathf.RoundToInt(at.X),y=Mathf.RoundToInt(at.Y);
            if(zoom<.32f||!Open(x,y,15,24)||!m.OpenGround(m.CellAt(t.X+at.X,t.Y+at.Y)))return;
            scenery.Add(new(FlagFacing(flip),center+at*zoom,zoom*size,.37f,Site:s.Site,FlagCourt:s.Site));
        }
        void DoorBanners(V centre,V across,float width,float setback,float size){
            V outward=new(-across.Y,across.X);
            for(int side=-1;side<=1;side+=2)
                Banner(centre+Iso(across*(width*side)+outward*setback),side<0,size);
        }
        if(s.Buildings.Count==0&&s.SiteWork==null){
            if(s.WildCourt)return;
            clearedYards.Add(mid);
            if(zoom>=.2f)SetStone(m,s,$"{CourtFinish(mode)}p",center,mid);
            AddProp(art.Foundation,center,1.35f*zoom,1.1f,false,s.Site);
            Banner(new V(34,13),false,.72f);
            return;
        }
        if(zoom>=.2f)PlanSills(m,s);
        foreach(var b in s.Footprints){
            if(m.Wild&&m.Cells[b.Cell(m,s.Site)]==0)continue;
            var (x,y)=b.Anchor;
            float scale=HallScale(b.Kind)*zoom;
            bool far=zoom<.32f;
            if(s.SiteWork is {} job&&job.Plot==b)
                AddProp(court.Site(job),At(x,y),scale,(b.Kind==Hall.Main?2.5f:1.68f)*(.35f+.12f*job.Stage),false,s.Site,b);
            else AddProp(court.House(b,x>0,far),At(x,y),far?scale*3:scale,far?.38f:b.Kind==Hall.Main?2.5f:1.68f,false,s.Site,b);
            {
                int spot=b.Cell(m,s.Site);
                if(zoom>=.2f)SupportBank(m,s,b);
                clearedYards.Add(spot);
                for(int k=0;k<8;k++)clearedYards.Add(m.Adjacent(spot,k));
                if(m.Wild)ClearForecourt(m,spot,b.Kind==Hall.Main?102:54,12,112);
                if(Extra(b))for(int dx=-48;dx<=48;dx+=32)for(int dy=16;dy<=144;dy+=16){
                    int cell=m.CellAt(t.X+x+dx,t.Y+y+dy);
                    if(cell>=0&&(dy<=64||m.Cells[cell]==3))clearedYards.Add(cell);
                }
            }
        }
        if(zoom<.2f)return;
        bool sky=mode==1,palace=mode==2;
        bool books=s.Has(Hall.Library),fire=s.Has(Hall.Forge),alchemy=s.Has(Hall.Alchemy);
        int beds=s.Count(Hall.Dorm),elders=s.Count(Hall.Elder);
        bool garden=books&&alchemy&&fire&&Open(0,74,115,62)&&Local(-56,74)&&Local(56,74)&&Local(0,110);
        bool entrance=m.Wild?world.HasGate(s):garden&&beds>=2&&Open(0,179,93,56)&&Local(-38,179)&&Local(38,179);
        if(m.Wild&&entrance)ClearForecourt(m,m.CellAt(t.X,t.Y+179),80,28,134);
        PaveCourt(m,s,center,garden,entrance);
        if(zoom>=.32f){
            int before=scenery.Count;
            if(entrance){
                float scale=sky?1.10f:1.07f;
                var gate=new HouseBase(0,179,80*scale,15*scale,-8);
                DoorBanners(new V(0,179),WallAxis(gate),51*scale,13,scale);
            }
            if(scenery.Count==before&&s.Footprints.FirstOrDefault(b=>b.Kind==Hall.Main) is {} hall){
                var wall=new HouseBase(s.Appearance,hall,0,0);
                DoorBanners(new V((float)wall.X,(float)wall.Y),WallAxis(wall),57,
                    bankDecks.Contains(hall.Cell(m,s.Site))?68:87,.91f);
            }
        }
        if(m.Wild)TreeBeds(m);
        // Keep the little planted courtyards between successive dorm rows.
        void ExtendDorm(Building room){
            var (x,y)=room.Anchor;
            int inward=x>0?-1:1;
            int species=Groves[6][room.Number%Groves[6].Length];
            Add(art.Trees[species],x-inward*56,y-30,.97f,.65f,species);
            Add(court.Garden[3],x+inward*40,y+19,.76f,.36f);
            Add(court.Garden[5],x-inward*38,y+18,1,.3f);
            for(int xStep=-3;xStep<=3;xStep++)for(int yStep=-2;yStep<=6;yStep++){
                var cell=m.CellAt(t.X+x+xStep*32,t.Y+y+yStep*16);
                if(m.Land(cell)&&s.InYard(m,cell))clearedYards.Add(cell);
            }
        }
        foreach(var b in shifted){
            if(b.Kind==Hall.Dorm&&b.Number>6&&(b.X,b.Y)==Sect.Plot(b.Kind,b.Number)){
                var prior=s.Buildings.FirstOrDefault(a=>a.Kind==Hall.Dorm&&a.Number==b.Number-6);
                if(prior!=null&&(prior.X,prior.Y)==Sect.Plot(prior.Kind,prior.Number)&&
                    (m.ClearPatch(prior.Cell(m,s.Site),b.Cell(m,s.Site)))){
                    ExtendDorm(b);continue;
                }
            }
        }
        if(zoom<.32f)return;
        // Keep foliage clear of the stoops, paths and inhabited plots.
        for(int x=-14;x<=14;x++)for(int y=-14;y<=14;y++){
            int a=(x-y)*32,b=(x+y)*16;
            if(Math.Abs(a)>384||b< -125||b>218)continue;
            int cell=mid+x+m.Width*y;
            if(((uint)(mid%m.Width+x)>=m.Width||!s.InYard(m,cell)))continue;
            int ab=Math.Abs(a);
            bool onLeft=a<0;
            int side=onLeft?1:2;
            bool hasRear=onLeft?books:true,hasWorkshop=onLeft?fire:alchemy;
            bool colony=(beds>=side&&ab>=76&&ab<=166&&b>=138&&b<=185)||
                (beds>=side+2&&ab>=185&&ab<=254&&b>=112&&b<=158)||
                (beds>=side+4&&ab>=270&&ab<=342&&b>=66&&b<=108);
            bool quiet=(elders>=side&&ab>=225&&ab<=291&&b>=-66&&b<=-34)||
                (elders>=side+2&&ab>=230&&ab<=310&&b>=0&&b<=40);
            if(ab<=122&&b<=65||ab<=217&&b<=25&&hasRear||hasWorkshop&&ab<=220&&b<=115
                ||beds>0&&b>=0&&ab<=194||elders>=side&&ab<358&&b<58
                ||beds>=side+2&&b>=40||colony||quiet)clearedYards.Add(cell);
        }
        if(fire)foreach(int x in new[]{-185,-197,-211})Add(court.Garden[5],x,54,.73f,.21f);
        if(!garden&&beds>0){
            for(int i=0;i<2;i++){
                Add(court.Garden[1-i],i>0?-73:18,i>0?94:101,1.02f,.54f,GardenSpecies(1-i));
                Add(court.Garden[5],i>0?-58:33,i>0?93:99,1,.42f);
            }
        }
        // Lay out the lamps in the actual wall frame, before the 2:1
        // projection. The stairs, paving and inlay share this centreline.
        if(s.Buildings.Find(b=>b.Kind==Hall.Main) is {} main){
            var wall=new HouseBase(s.Appearance,main,0,0);
            var across=WallAxis(wall);
            var origin=new V(main.Anchor.x,main.Anchor.y-27);
            void ByStairs(int piece,float x,float y,float scale,float shade){
                var point=origin+Iso(across*x+new V(-across.Y,across.X)*y);
                Add(court.Garden[piece],Mathf.RoundToInt(point.X),Mathf.RoundToInt(point.Y),scale,shade);
            }
            for(int side=-1;side<=1;side+=2){
                bool shortStep=bankDecks.Contains(mid);
                ByStairs(3,side*48,shortStep?68:115,.86f,.36f);
            }
        }
        foreach(int dir in new[]{-1,1}){
            int first=dir<0?1:2;
            bool rear=dir>0||books,work=dir<0?fire:alchemy;
            void Leaf(int x,int y,float scale=1)=>Add(court.Garden[5],dir*x,y,scale,.23f);
            void Tree(int i,int x,int y,float scale=1){
                var trees=Groves[i switch{0=>0,1=>6,_=>4}];
                int n=trees[Mix(x+97*y,s.Site+s.Appearance)%trees.Length];
                Add(art.Trees[n],dir*x,y,scale,.63f,n);
            }
            if(rear){
                Tree(0,103,-58,1.25f);Tree(1,193,-64,1.24f);
                Leaf(113,-31);Leaf(135,-36);
                if(elders<first){Tree(1,240,-22,1.04f);Pine(3,dir*244,-54,1.5f);}
            }else{
                Tree(2,121,-28,1.31f);Tree(0,162,-3,1.04f);
                Pine(3,-173,-56,1.61f);
                Pine(4,-207,-12,1.32f);
                Leaf(152,4,.86f);Leaf(166,1,.71f);
            }
            Pine(4,dir*71,-87,1.4f);
            Leaf(126,30,.86f);Leaf(139,26,.68f);
            if(work){
                Tree(1,209,17,.83f);
                for(int j=0;j<4;j++)Leaf(168+j*13,12-j*3,.92f);
            }else if(rear){
                Tree(2,213,34,1f);Leaf(170,28);Leaf(183,24);
            }
            if(elders>=first){
                Tree(2,337,-64,1.06f);
                Pine(4,dir*261,-97,1.43f);Pine(1,dir*222,-90,1.5f);
                Leaf(308,-49);Leaf(285,-61);
                if(elders>=first+2){
                    Tree(0,352,10,1.05f);
                    Leaf(314,12);Leaf(322,18);Leaf(303,14);
                    Pine(3,dir*340,-19,1.3f);
                }else Tree(1,286,22);
            }
            if(beds>=first){
                if(garden)Tree(1,69,128,.81f);Leaf(71,131);
                Leaf(97,183);Leaf(78,178);
                if(beds>=first+2){
                    Tree(2,165,110,.84f);
                    Leaf(181,145);Leaf(195,155);Leaf(207,162);
                    Pine(3,dir*292,182,1.10f);
                    if(beds>=first+4){
                        Tree(2,361,68,1.02f);Tree(0,240,67,.91f);
                        Leaf(269,108);Leaf(308,111);Leaf(325,110);
                    }
                }else{
                    Tree(0,187,153,1.19f);
                    Pine(4,dir*189,174,1.1f);
                }
            }
            if(garden){
                for(int j=0;j<3;j++)Leaf(90+j*12,92+j*3,.86f);
                if(entrance){
                    Add(court.Garden[3],dir*53,182+dir*4,.91f,.37f);
                    Leaf(51,178);Leaf(66,171);
                }
            }
        }
        if(entrance&&zoom>=.38f)scenery.Add(new(court.Arch,At(0,179),zoom*(sky?1.10f:1.07f),1.6f,Site:s.Site,Gate:true));
    }
    void ShowCompound(Sect s){
        Open(Page.Game);selected=following=0;
        Locate(s.Site);zoom=1.58f;
        if(s.Buildings.Count>1){
            var bounds=new Rect2(-90,-130,180,182);
            var court=art.Courts[s.Appearance];
            foreach(var b in s.Footprints){
                var (x,y)=b.Anchor;
                var sprite=court.House(b,x>0,false);
                float scale=HallScale(b.Kind);
                V start=new V(x,y)-sprite.Pivot*scale;
                bounds=bounds.Expand(start-new V(15,16)).Expand(start+sprite.Size*scale+new V(15,20));
            }
            if(s.Count(Hall.Dorm)>=2)bounds=bounds.Expand(new V(0,221));
            foreach(var street in world.Trees(current).Streets)if(street.Site==s.Site){
                var home=world.Sites[s.Site];
                var end=MapPoint(world.Maps[current],street.Shore)-new V(home.X,home.Y);
                bounds=bounds.Expand(end+new V(0,street.Offset+26));
            }
            zoom=Math.Clamp(Math.Min(1310/bounds.Size.X,626/bounds.Size.Y),.12f,2.38f);
            camera=new V(world.Sites[s.Site].X,world.Sites[s.Site].Y)+bounds.GetCenter()-new V(0,32/zoom);
        }
    }
}
