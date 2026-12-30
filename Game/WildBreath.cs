using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;
using Sprite=WenXian.Game.PixelArt.Sprite;

namespace WenXian.Game;

// Only visible scenery is sampled. These anchors and the display clock never
// enter the world, the actor collection, the hit list, or the saved game.
public partial class Main {
    enum WildArt { Crane,Koi,Butterfly,Swallow,Egret,Jump,Lotus,Leaf,Glow,Shade,Ring,Spark,Glint,Star,Cloud,Mist }
    sealed class WildSheet {
        public readonly ImageTexture Texture;
        readonly Sprite[][] frames=new Sprite[32][];
        public WildSheet(){
            using var image=PixelArt.ReadArt("WildBreath");
            var span=(V)image.GetSize();
            Texture=ImageTexture.CreateFromImage(image);
            using var manifest=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"WildBreath.json"));
            int[] required=[72,576,192,24,20,24,3,64,1,1,1,1,1,1,1,1];
            foreach(var kind in Enum.GetValues<WildArt>()){
                var page=manifest.RootElement.GetProperty(kind.ToString().ToLowerInvariant());
                for(int level=0;level<2;level++){
                    int index=2*(int)kind+level;
                    var cells=page[level];
                    if(level==1&&cells.GetArrayLength()==0){frames[index]=frames[index-1];continue;}
                    if(cells.GetArrayLength()!=required[(int)kind])throw new InvalidDataException("天地生机帧数 "+kind);
                    var array=frames[index]=new Sprite[cells.GetArrayLength()];
                    int i=0;
                    foreach(var cell in cells.EnumerateArray()){
                        V at=new(cell[0].GetInt32(),cell[1].GetInt32());
                        V sz=new(cell[2].GetInt32(),cell[3].GetInt32());
                        if(at.X<0||at.Y<0||sz.X<1||sz.Y<1||at.X+sz.X>span.X||at.Y+sz.Y>span.Y)
                            throw new InvalidDataException("天地生机图集越界 "+kind);
                        array[i++]=new(at/span,(at+sz)/span,sz*.5f,sz);
                    }
                }
            }
        }
        public Sprite Frame(WildArt kind,int i,float pixels){
            int slot=2*(int)kind;
            return frames[pixels<frames[slot][i].Size.X*.69f?slot+1:slot][i];
        }
    }
    readonly record struct WildSite(V At,uint Seed,int Type,float Size);
    // Keep the lowest hashes, not the first several rows of the screen.
    sealed class SitesInView(int limit){
        public readonly WildSite[] Items=new WildSite[limit];
        public int Count;
        int worst;
        public void Reset(){Count=worst=0;}
        public bool Accept(uint key)=>Count<limit||Items[worst].Seed>key;
        public void Keep(V at,uint key,int type=0,float size=1){
            if(!Accept(key)||at.X< -42||at.X>1482||at.Y< -64||at.Y>982)return;
            var entry=new WildSite(at,key,type,size);
            if(Count<limit){
                Items[Count]=entry;if(key>Items[worst].Seed)worst=Count;
                Count++;return;
            }
            Items[worst]=entry;
            for(int i=0;i<limit;i++)if(Items[i].Seed>Items[worst].Seed)worst=i;
        }
    }
    WildSheet? lifeSheet;
    const int MaxLifeSprites=155;
    readonly SpriteBatch lifeBatch=new(MaxLifeSprites);
    readonly SitesInView branches=new(7),canopy=new(3),ridges=new(5),shoals=new(3),banks=new(5),fallsSites=new(3),flowers=new(4),auraSites=new(8);
    static readonly Color FishShade=new("092e44"),BankShade=new("143e51");
    bool lifeEnabled=true,lifeVisible;
    double lifeClock;
    float breeze,lifeTime;
    int lifeCount,lifeLimit;
    uint lifeKinds;
    V airOrigin,frightAt;
    double lastFlight=-100;
    int flightSeason=int.MinValue;
    void BeginLifeSites(Region m,bool active){
        if(textured!=m){flightSeason=int.MinValue;lastFlight=-100;}
        lifeVisible=active;
        branches.Reset();canopy.Reset();ridges.Reset();shoals.Reset();banks.Reset();fallsSites.Reset();flowers.Reset();auraSites.Reset();
    }
    static float Portion(uint key)=>((key>>5)&65535)/65536f;
    static float Loop(float t)=>t-MathF.Floor(t);
    static float Envelope(float phase)=>Mathf.SmoothStep(0,.15f,phase)*Mathf.SmoothStep(0,.17f,1-phase);
    static readonly V screenMiddle=new(720,450);
    V LifeWorld(V at)=>camera+(at-screenMiddle)/zoom;
    static int GardenSpecies(int index)=>index switch{0=>2,1=>5,_=>9};
    void LifePlant(int n,V foot,float scale){
        var pos=LifeWorld(foot);
        uint key=Mix((int)MathF.Round(pos.X)+7919*(int)MathF.Round(pos.Y),world.Maps[current].Seed);
        if(n>=art.Trees.Length){
            ridges.Keep(foot-V.Down*38*scale,key);return;
        }
        canopy.Keep(foot,key,n,scale);
        if(n is 5 or 10 or 16 or 25 or 33)branches.Keep(foot,key>>2,0,scale);
        else if(n is 9 or 19 or 28)branches.Keep(foot,key,1,scale);
        else if(n is 12 or 17 or 24)branches.Keep(foot,key,2,scale);
        else if(n==35)branches.Keep(foot,key,3,scale);
    }
    static bool PoolCell(Region m,int c)=>m.Cells[c]==0&&!m.Bridges.Contains(c)&&!m.Steps.Contains(c);
    void LifeBank(Region m,int c,int x){
        int w=m.Width;
        if(x<1||x>=w-1||c<w||c>=m.Cells.Length-w)return;
        uint key=Mix(c,m.Seed^37183);
        bool edge=m.Cells[c-1]!=0||m.Cells[c+1]!=0||m.Cells[c-w]!=0||m.Cells[c+w]!=0;
        if(edge){
            if(!banks.Accept(key)||!PoolCell(m,c)||roadCells.Contains(c))return;
            int land=m.Cells[c-1]!=0?c-1:m.Cells[c+1]!=0?c+1:m.Cells[c-w]!=0?c-w:c+w;
            if(m.Cells[land]!=3)banks.Keep(CellScreen(m,c),key,land);
            return;
        }
        // A 3x3 or 5x5 all-water diamond contains the whole ellipse,
        // including the tail sweep and the short jump above its centre.
        if(!shoals.Accept(key)||x<2||x>=w-2||c<w*2||c>=m.Cells.Length-w*2)return;
        if((key&3)!=0)return;
        var at=CellScreen(m,c);
        for(int i=0;i<shoals.Count;i++)
            if(at.DistanceSquaredTo(shoals.Items[i].At)<155*155*zoom*zoom)return;
        int depth=2;
        for(int y=-2;y<=2;y++)for(int dx=-2;dx<=2;dx++){
            int k=c+y*w+dx;
            if(PoolCell(m,k)&&!roadCells.Contains(k))continue;
            if(Math.Abs(y)<2&&Math.Abs(dx)<2)return;
            depth=1;
        }
        // Keep the far sea quiet.
        if(depth==2){
            bool coast=false;
            for(int j=3;j<=7&&!coast;j++)
                coast=x>=j&&m.Cells[c-j]!=0||x+j<w&&m.Cells[c+j]!=0||
                    c>=j*w&&m.Cells[c-j*w]!=0||c+j*w<m.Cells.Length&&m.Cells[c+j*w]!=0;
            if(!coast)return;
        }
        shoals.Keep(at,key,c,depth);
    }
    void WildDraw(WildArt kind,V at,float width,float alpha=1,int frame=0,bool flip=false,Color? tint=null){
        if(lifeCount>=lifeLimit||alpha<=.018f||width<.95f)return;
        float r=width*.5f;
        if(!displayBounds.Grow(r).HasPoint(at))return;
        var s=lifeSheet!.Frame(kind,frame,width);
        lifeBatch.Draw(MountainSprite(flip?s.Mirrored():s,width/s.Size.X),at,width/s.Size.X,new Color(tint??Colors.White,Math.Min(1,alpha)));
        lifeKinds|=1u<<(int)kind;lifeCount++;
    }
    void LifeWater(){
        lifeCount=0;lifeKinds=0;
        if(!lifeVisible||agents.Count>=1200||Arena||terrainBrush!=null)return;
        lifeSheet??=new WildSheet();
        lifeLimit=agents.Count>=400?44:zoom<.77f?22:MaxLifeSprites;
        lifeTime=(float)(lifeClock%86400);
        breeze=MathF.Sin(lifeTime*.84f)+.38f*MathF.Sin(lifeTime*1.71f);
        lifeBatch.Begin(GetCanvasItem(),lifeSheet.Texture);
        if(zoom>=.78f&&agents.Count<400){
            int main=0;
            for(int i=1;i<shoals.Count;i++)if(shoals.Items[i].Size>shoals.Items[main].Size)main=i;
            for(int i=0;i<shoals.Count;i++)Pool(shoals.Items[i],i==main);
            for(int i=0;i<banks.Count;i++)Bank(banks.Items[i],i);
        }
        lifeBatch.Flush();
    }
    void Ripples(V at,float span,float age){
        if(age<0||age>=1)return;
        WildDraw(WildArt.Ring,at,span*(.12f+age*(2-age)),.72f*(1-age));
        if(age>.24f)WildDraw(WildArt.Ring,at,span*(age-.18f),.48f*(1-age),flip:true);
    }
    void Pool(WildSite site,bool main){
        float z=zoom*MapFigureScale;
        float seed=Portion(site.Seed),time=lifeTime+seed*37;
        float range=site.Size==2?54:29;
        float speed=site.Size==2?.59f:.94f;
        // Leap on the far leg every second lap, while the fish is moving right.
        float leap=Loop((time*speed-1.5f*Mathf.Pi+.365f*speed)/(2*Mathf.Tau))*(2*Mathf.Tau/speed);
        for(int i=0;i<(main?4:2);i++){
            float p=time*speed+i*1.55f,angle=p+.13f*MathF.Sin(1.8f*p);
            float radius=range*(1-i*.115f);
            var at=site.At+new V(MathF.Cos(angle),.45f*MathF.Sin(angle))*radius*zoom;
            float w=(i==0?39:34-i*2.4f)*z;
            float buoy=Loop(time*.18f+i*.41f);
            float light=.5f+.5f*MathF.Cos(buoy*Mathf.Tau);
            int facing=(int)MathF.Round(MathF.Atan2(-.9f*MathF.Cos(angle),-MathF.Sin(angle))*36/Mathf.Tau);
            int beat=(int)(Loop(time*(1.55f+i*.09f)+.13f*MathF.Sin(p))*16);
            bool lead=main&&i==0;
            WildDraw(WildArt.Shade,at+new V(3,4)*z,w*1.1f,.42f,tint:FishShade);
            if(lead&&leap<.73f){
                float t=leap/.73f;
                float lift=site.Size==2?32:21;
                WildDraw(WildArt.Jump,at-V.Down*(lift*z*4*t*(1-t)),w,frame:Math.Min(23,(int)(24*t)));
            }else WildDraw(WildArt.Koi,at,w,.40f+.53f*light,(facing+36)%36*16+beat);
            bool splash=lead&&leap is >=.73f and <2;
            if(buoy<.25f||splash){
                float ago=splash?leap-.73f:buoy/.18f;
                float a=p-ago*speed;a+=.13f*MathF.Sin(a*1.8f);
                V center=site.At+new V(MathF.Cos(a),.45f*MathF.Sin(a))*radius*zoom;
                Ripples(center,w*1.54f,ago*.8f);
                if(splash&&ago<.42f)Spray(center,ago/.42f,z);
            }
        }
        for(int i=0;i<6;i++){
            float q=Loop(time*(.56f+i*.04f)+i*.44f);
            var at=site.At+new V(MathF.Sin(i*4.17f)*range+q*6,MathF.Cos(i*9.2f)*range*.43f)*zoom;
            WildDraw(WildArt.Glint,at,(4+9*q)*z,Envelope(q)*.81f);
        }
    }
    void Spray(V at,float t,float z){
        for(int i=-2;i<=2;i++){
            V v=new V(i*7*t,-(10+i%2*2)*4*t*(1-t));
            WildDraw(WildArt.Spark,at+v*z,6*z,1-t);
        }
    }
    void Bank(WildSite site,int i){
        float z=zoom*MapFigureScale;
        float t=lifeTime+Portion(site.Seed)*18;
        if(i==0&&zoom>=1){
            var beach=site.At.Lerp(CellScreen(textured!,site.Type),.36f);
            WildDraw(WildArt.Shade,beach,22*z,.42f,tint:BankShade);
            WildDraw(WildArt.Egret,beach-new V(0,11.8f*z),33*z,frame:(int)(Loop(t*.17f)*20),flip:(site.Seed&1)==1);
            Ripples(beach,26*z,Loop(t*.28f));
        }else{
            var at=site.At+new V(2*breeze,.67f*MathF.Sin(t*2))*z;
            WildDraw(WildArt.Lotus,at,34*z,frame:(int)(site.Seed%3));
            Ripples(at,42*z,Loop(t*.19f));
        }
    }
}
