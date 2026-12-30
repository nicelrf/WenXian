using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Opposite edges are paired as in Region.Adjacent. One deck per water
    // diamond, not one pre-fenced sprite per incoming and outgoing road.
    readonly record struct BridgeDeck(int Cell,V Center,int Water,int Shore,int Rails,bool AlongY,uint Grain,bool Apron);
    readonly List<BridgeDeck> bridgeDecks=[];
    static int BridgeShore(Region m,Sect s,int cell,out int span,out int water){
        span=water=0;int shore=0;
        for(int d=0;d<4;d++){
            int k=m.Adjacent(cell,d);
            if(k<0)continue;
            if(m.Bridges.Contains(k))span|=1<<d;
            else if(m.Cells[k]==0)water|=1<<d;
            else if(s.Trail.Contains(k))shore|=1<<d;
        }
        // A stone road passing beside the end is not a third ramp.
        if(span==0&&(shore&3)==3)shore=3;
        else if(span==0&&(shore&12)==12)shore=12;
        else if(span is 1 or 2 or 4 or 8){
            int straight=span switch{1=>2,2=>1,4=>8,_=>4};
            if((shore&straight)!=0)shore=straight;
        }
        return shore;
    }
    void AddBridgeDeck(Region m,Sect s,int cell){
        int shore=BridgeShore(m,s,cell,out int span,out int water);
        bool apron=span==0&&s.ApronStep(m,cell);
        if(apron)shore=0;
        // Neither a crossing nor a landing has a continuous drop at its
        // sides. Leave the full width clear, including the first/last bay.
        int rails=(span,water) switch{(3,12)=>12,(12,3)=>3,_=>0};
        if(rails!=0&&bankDecks.Contains(m.Center(s.Site))&&m.DistanceSquared(cell,m.Center(s.Site))<=4)rails=0;
        int links=span|shore;
        bool alongY=(links&12)==12&&(links&3)!=3||(links&3)==0;
        bridgeDecks.Add(new(cell,CellScreen(m,cell),water,shore,rails,alongY,Mix(cell,m.Seed),apron));
    }

    void DrawBridgeDecks(){
        if(bridgeDecks.Count==0)return;
        batch.Begin(GetCanvasItem(),art.Atlas);
        V u=new V(32,16)*zoom,v=new V(-32,16)*zoom,down=V.Down*zoom;
        void Face(V p,V a,V b,Color color)=>batch.SolidQuad(p,p+a,p+a+b,p+b,color);
        // Keep end stones low and narrow. The terrace and any paved paths
        // drawn over these thresholds have their own finished edges.
        foreach(var deck in bridgeDecks){
            for(int d=0;d<4;d++){
                if((deck.Shore&(1<<d))==0)continue;
                if(streetRamps.Contains((deck.Cell,world.Maps[current].Adjacent(deck.Cell,d))))continue;
                V away=(d<2?u:v)*((d&1)==0?-1:1),side=d<2?v:u;
                V start=deck.Center+away*.5f-side*.36f;
                Face(start,side*.72f,away*.48f,new(0x716b5fff));
                for(int j=0;j<4;j++){
                    V p=start+away*(j*.12f);
                    Face(p,side*.72f,away*.11f,j==1?new(0x99978bff):new(0xb0ad9eff));
                    Face(p,side*.72f,away*.018f,new(0xcac4adff));
                }
            }
        }
        foreach(var deck in bridgeDecks){
            V a=deck.AlongY?v:u,b=deck.AlongY?u:v;
            if(deck.Apron){
                // Continue the masonry underneath the terrace. No wooden
                // rails, planks or ramp at an internal foundation joint.
                V top=deck.Center-(u+v)*.5f;
                Face(top+u,v,down*5,new(0x485052ff));
                Face(top+v,u,down*5,new(0x626762ff));
                Face(top,u,v,new(0x787c75ff));
                for(int i=0;i<4;i++)Face(top+u*(i*.25f),u*.24f,v,new(0xaaa89cff));
                continue;
            }
            int along=deck.AlongY?2:0,across=along^2;
            // A walker can use the full tile when passing another traveller.
            V p=deck.Center-(a+b)*.5f,run=a,width=b;
            // Only exterior, camera-facing edges expose the stringers.
            void Fascia(V start,V edge){
                Face(start,edge,down*5,new(0x493026ff));
                Face(start,edge,down*2.4f,new(0x92512fff));
                Face(start+down*5,edge,down*2.8f,new(0x132a344f));
            }
            if((deck.Water&(2<<across))!=0)Fascia(p+width,run);
            if((deck.Water&(2<<along))!=0)Fascia(p+run,width);
            Face(p,run,width,new(0x895334ff));
            V board=run/8;
            for(int j=0;j<8;j++){
                uint hash=Mix(j,(int)deck.Grain);
                Color oak=new Color(0xa76b44ff).Lerp(new(0xd59a68ff),(hash&255)/255f);
                V start=p+board*j;
                Face(start,width,board*.93f,oak);
                if(zoom<.9f)continue;
                Face(start,width,board*.105f,new(0xf7c48b64));
                Face(start+board*.84f,width,board*.11f,new(0x793d224c));
                V grain=start+board*(.2f+(hash>>8&63)*.008f)+width*((hash>>14&63)*.008f);
                Face(grain,width*(.16f+(hash>>20&63)*.004f),board*.076f,new(0x753b252f));
                if(zoom>1.2f)for(int t=0;t<5;t++){
                    uint h=Mix(t,(int)hash);
                    V pt=start+board*(.1f+(h&255)*.003f)+width*((h>>8&255)*.0031f);
                    Face(pt,width*(.05f+(h>>16&255)*.00057f),board*.073f,
                        (h&1)==0?new(0x6c37292c):new(0xffce9e31));
                }
                for(int n=0;n<2;n++){
                    V nail=start+board*.46f+width*(n==0?.16f:.84f);
                    Face(nail-a*.014f-b*.014f,a*.028f,b*.028f,new(0x65422fff));
                    if(zoom>1.8f)Face(nail-b*.01f,a*.01f,b*.014f,new(0xb49c7eff));
                }
            }
            void Rim(V start,V edge,V inside){
                Face(start,edge,inside*.044f,new(0x814529ff));
                Face(start,edge,inside*.014f,new(0xc98c54ff));
            }
            if((deck.Water&(1<<across))!=0)Rim(p,run,b);
            if((deck.Water&(2<<across))!=0)Rim(p+width,run,-b);
            if((deck.Water&(1<<along))!=0)Rim(p,width,a);
            if((deck.Water&(2<<along))!=0)Rim(p+run,width,-a);
        }
        // Submit upright pieces after all planks so the next diamond cannot
        // paint over the post tops. A shared post is on the exact grid seam.
        if(zoom>.46f)foreach(var deck in bridgeDecks){
            if(deck.Rails==0)continue;
            V axis=deck.AlongY?v:u,side=deck.AlongY?u:v;
            for(int sign=-1;sign<=1;sign+=2){
                V p=deck.Center-axis*.5f+side*(sign*.477f);
                Face(p,axis,side*(-sign*.043f),new(0x5b2a2144));
                for(int j=0;j<2;j++){
                    V beam=p-down*(j==0?4.4f:8.5f);
                    Face(beam,axis,down*1.65f,new(0x613321ff));
                    Face(beam,axis,-down*.47f,new(0xb27042ff));
                }
                for(int j=0;j<=3;j++){
                    V top=p+axis*(j/3f)-down*10;
                    Face(top-V.Right*1.15f*zoom,V.Right*2.3f*zoom,down*11,new(0x562e21ff));
                    Face(top-V.Right*zoom,V.Right*.82f*zoom,down*10,new(0x9e5e37ff));
                    Face(top-V.Right*1.5f*zoom,V.Right*3*zoom,down*1.17f,new(0xc68642ff));
                    Face(top-(u+v)*.024f,u*.048f,v*.048f,new(0xffda80ff));
                }
            }
        }
        batch.Flush();
    }
}
