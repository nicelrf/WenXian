using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    static readonly Color QiGreen=new("98ffe8"),QiPearl=new("ffefac"),CloudShadow=new("203d53");
    float airWidth;
    void LifeAir(){
        if(!lifeVisible||lifeSheet==null||agents.Count>=1200||Arena||terrainBrush!=null)return;
        // No gameplay shader changes or per-bird nodes. Two ordered batches at
        // most, regardless of the number of creatures in a group.
        lifeBatch.Begin(GetCanvasItem(),lifeSheet.Texture);
        FlyOver();
        if(zoom>=.55f&&agents.Count<400){
            CloudBanks();
            if(zoom>=.82f){
                GardenLife();
                WildAura();
            }
            Startled();
        }
        lifeBatch.Flush();
    }
    void FlyOver(){
        int season=(int)(lifeClock/26);
        float t=(float)(lifeClock-season*26);
        if(flightSeason!=season||camera.DistanceSquaredTo(airOrigin)>3*airWidth*airWidth){
            airOrigin=camera;flightSeason=season;airWidth=Math.Max(510,1440/zoom);
        }
        var center=screenMiddle+(airOrigin-camera)*zoom;
        uint h=Mix(season,textured!.Seed+current*717);
        float direction=(h&1)==0?1:-1,span=airWidth*zoom;
        float y=(Portion(h)-.5f)*.20f*span;
        float z=zoom*MapFigureScale;
        if(t<16&&zoom>=.37f){
            int count=zoom<.62f?2:3;
            for(int i=0;i<count;i++){
                float u=(t+.85f)/12.3f-.065f*i;
                float x=(u-.5f)*span*1.38f;
                var at=center+new V(x*direction,y-.206f*x+zoom*((i switch{1=>-48,2=>36,_=>0})+
                    7*MathF.Sin(t*.67f+i*.28f)));
                float wing=Loop(t*(.193f+.006f*i)+.34f*i+Portion(h)) *6;
                at.Y-=z*3.5f*MathF.Sin(wing*Mathf.Tau)*Envelope(wing/3);
                int k=wing<3?(int)(wing*24):0;
                float w=(i switch{1=>73,2=>76,_=>85})*z;
                WildDraw(WildArt.Shade,at+new V(22,65)*zoom,w*.95f,.26f,tint:CloudShadow);
                WildDraw(WildArt.Crane,at,w,.98f,k,direction<0);
            }
        }
        if(zoom>.53f&&t>16){
            for(int i=0;i<5;i++){
                float x=((t-16)/8.2f-.53f)*span*1.36f-i*17*zoom;
                var at=center+new V(-direction*x,x*.18f-y+zoom*(i%2==0?i*8:-i*6)+3*MathF.Sin(t*3+i));
                WildDraw(WildArt.Swallow,at,32*z,frame:12+(int)(12*Loop(t*3.5f+i*.47f)),flip:direction>0);
            }
        }
        // Drifting light and shade share the same wind as the petal trails.
        float drift=(t/26-.5f)*span*1.68f;
        float width=Math.Clamp(410*z,234,602);
        float strength=Envelope(t/26);
        var driftAt=center+new V(drift,y+span*.08f+drift*.08f);
        WildDraw(WildArt.Cloud,driftAt+new V(36,48),width,strength*.14f,tint:CloudShadow);
        WildDraw(WildArt.Cloud,driftAt,width,strength*.23f);
        if(season%4==2&&t is >=18 and <19.4f){
            float u=(t-18)/1.4f;
            WildDraw(WildArt.Star,center+new V((u-.5f)*span,(u-.5f)*span*.18f-132),164*z,Envelope(u));
        }
    }
    void CloudBanks(){
        float z=zoom*MapFigureScale;
        for(int i=0;i<ridges.Count;i++){
            var a=ridges.Items[i];
            float f=Portion(a.Seed);
            for(int k=0;k<2;k++){
                float p=Loop(lifeTime*.047f+f+k*.5f);
                V pos=a.At+new V((p-.5f)*126+2*breeze,7*MathF.Sin(f*8+6*p))*zoom;
                if(focusFoot is {} eye&&eye.DistanceSquaredTo(pos)<95*95*zoom*zoom)continue;
                WildDraw(WildArt.Mist,pos,(198+87*f)*z,.74f*Envelope(p),flip:i%2==1);
            }
        }
        for(int i=0;i<fallsSites.Count;i++){
            var site=fallsSites.Items[i];
            float p=Loop(lifeTime*1.6f+Portion(site.Seed));
            var at=site.At+new V(9,3)*zoom;
            WildDraw(WildArt.Mist,at+new V(breeze*5,-2-6*p)*zoom,116*z,.6f);
            Ripples(at,76*z,p);Spray(at,p,z);
        }
    }
    void GardenLife(){
        float z=zoom*MapFigureScale;
        int butterflies=0;
        for(int i=0;i<branches.Count;i++){
            var tree=branches.Items[i];
            bool peach=tree.Type==0;
            float start=Portion(tree.Seed);
            for(int j=0;j<(peach?4:3);j++){
                float p=Loop(lifeTime*(.183f+j*.012f)+j*.31f+start);
                float roll=p*12+start*25+j*3;
                var at=tree.At+new V(17*MathF.Sin(start*30+j*4)+p*(26+8*breeze)+6*MathF.Sin(roll),
                    -38+46*p+2*MathF.Sin(roll*2))*tree.Size;
                WildDraw(WildArt.Leaf,at,z*(peach?7:10),Envelope(p),16*tree.Type+(int)(Loop(roll*.13f)*16));
            }
            if(peach&&butterflies<4)Flutter(tree.At-V.Down*10*tree.Size,start,butterflies++);
        }
        for(int i=0;i<flowers.Count&&butterflies<5;i++){
            var flower=flowers.Items[i];
            Flutter(flower.At,Portion(flower.Seed),butterflies++);
        }
        for(int i=0;i<canopy.Count;i++){
            var root=canopy.Items[i];
            for(int j=0;j<3;j++){
                float p=Loop(lifeTime*.20f+Portion(root.Seed)+j*.312f);
                var v=root.At+new V(19*MathF.Sin(j*2+i)+8*MathF.Sin(6*p+j),6-25*p)*zoom;
                WildDraw(WildArt.Spark,v,8*z,Envelope(p)*(.45f+.4f*MathF.Cos(15*p)),tint:QiPearl);
            }
        }
    }
    void Flutter(V center,float phase,int index){
        float p=phase*6.28f+lifeTime*(.76f+index*.054f);
        float s=MathF.Sin(p),c=MathF.Cos(p);
        float z=zoom*MapFigureScale;
        var at=center+new V(c*35+3*MathF.Sin(p*3),s*15-14+4*MathF.Sin(7*p))*zoom;
        float yaw=MathF.Atan2(-30*c-7*MathF.Cos(p*3),-35*s+9*MathF.Cos(p*3));
        int facing=((int)MathF.Round(yaw*16/Mathf.Tau)+16)%16;
        float cycle=Loop(lifeTime*(3.27f+index*.2f)+phase+.19f*MathF.Sin(4*p));
        WildDraw(WildArt.Glow,at,20*z,.23f,tint:QiGreen);
        WildDraw(WildArt.Butterfly,at,(index==0?16.6f:13.8f)*z,frame:facing*12+(int)(cycle*12));
    }
    void WildAura(){
        float z=zoom*MapFigureScale;
        if(textured!.Wild){
            int sources=0;
            for(int i=0;i<auraSites.Count&&sources<3;i++){
                var site=auraSites.Items[i];
                if(textured.Qi(site.Type,world.Tick)<5.5)continue;
                sources++;
                float phase=Portion(site.Seed);
                for(int j=0;j<5;j++){
                    float p=Loop(lifeTime*.18f+j*.263f+phase);
                    var at=site.At+new V(37*MathF.Sin(j*8+phase*12)+4*breeze,-p*53)*zoom;
                    WildDraw(WildArt.Spark,at,z*10,Envelope(p)*.88f,tint:QiGreen);
                }
            }
        }
        int painted=0;
        for(int i=0;i<Math.Min(96,agents.Count)&&painted<4;i++){
            var (at,a,_,fly)=agents[i];
            if(fly||a.InMine>=0||a.Water!=null||a.Encounter!=null)continue;
            for(int j=a.History.Count-1;j>=Math.Max(0,a.History.Count-5);j--){
                var f=a.History[j];
                float age=(float)((FieldTime-f.Tick)/(World.TickRate*2.4));
                if(age>=1)break;
                if(f.Type!=Deed.Win||age<0)continue;
                WildDraw(WildArt.Glow,at-V.Down*PersonSize*17,z*(73+age*63),.65f*Envelope(age),tint:QiPearl);
                Ripples(at,z*135,age);break;
            }
            if(!Sitting(a)||a.Moving||BehindWall(at,at-V.Down*(13*PersonSize)))continue;
            painted++;
            for(int j=0;j<4;j++){
                float p=Loop(lifeTime*.42f+a.Id*.37f+j*.25f),theta=3*p+j*1.57f;
                var loc=at+new V(MathF.Cos(theta)*37*(1-p),MathF.Sin(theta)*16*(1-p)-9-7*p)*PersonSize;
                WildDraw(WildArt.Spark,loc,10*z,Envelope(p),tint:QiGreen);
            }
        }
    }
    void Startled(){
        if(lifeClock-lastFlight>8&&canopy.Count>0&&formation.Count>0){
            foreach(var post in formation.Values){
                if(post.Body?.Cast==null)continue;
                for(int i=0;i<canopy.Count;i++){
                    var branch=canopy.Items[i].At;
                    if(post.Foot.DistanceSquaredTo(branch)>210*210*zoom*zoom)continue;
                    frightAt=LifeWorld(branch);lastFlight=lifeClock;break;
                }
                if(lastFlight==lifeClock)break;
            }
        }
        float age=(float)(lifeClock-lastFlight);
        if(age>=3.8f)return;
        V root=Screen(frightAt.X,frightAt.Y);
        for(int j=0;j<7;j++){
            float t=age-j*.054f;
            if(t<0)continue;
            var p=root+new V((j%2==1?1:-1)*t*(58+j*11),-25-t*(88+j*6)-5*MathF.Sin(t*3+j))*zoom;
            WildDraw(WildArt.Swallow,p,30*zoom*MapFigureScale,Envelope(t/3.3f),(int)(Loop(t*4+j*.3f)*12),j%2==0);
        }
    }
}
