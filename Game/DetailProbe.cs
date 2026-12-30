using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Fixed sizes independent of the atlas density, so two builds can be compared directly.
    void DetailSheet(int sheet){
        floor.Visible=false;
        Fill(0,0,1440,900,dark);
        string title=sheet switch{4=>"山色草木",5=>"山门楼阁",7=>"灵狼",_=>"人间行旅"};
        T(44,57,"问仙   ·   "+title,36,gold,-1,0,true);
        T(1392,54,sheet==7?"随行灵狼    /    八方奔行":"地图近景    /    图鉴",19,silver,510,2);
        Fill(30,82,1380,788,page);
        if(sheet!=7)Fill(30,523,1380,347,new Color("dbe9dd"));
        batch.Begin(GetCanvasItem(),art.Atlas);
        void Put(PixelArt.Sprite s,int x,int y,float scale){
            batch.Draw(art.Detail(s,scale),new V(x,y),scale,Colors.White);
        }
        if(sheet==7){
            for(int i=0;i<8;i++){
                int x=202+345*(i%4),y=347+383*(i/4);
                if((i%4+i/4)%2==1)Fill(x-172,y-254,344,382,new Color("e4efe5"));
                T(x,y+88,Compass.At(i+1).Label,25,jade,150,1,true);
                var foot=new V(x,y);
                batch.Draw(art.Shade,foot,3.7f,new Color("22463c70"));
                Sky.Companion(batch,foot,6.6f,(Facing)i,i*.19,true);
            }
        }else if(sheet==4){
            Put(art.Peaks[8],224,492,3.2f);Put(art.Trees[5],555,484,5.2f);
            Put(art.Trees[12],882,484,5.2f);Put(art.Trees[14],1225,484,5.2f);
            for(int i=0;i<5;i++)Put(art.Grass[3+2*i],167+275*i,628,9);
            for(int i=0;i<5;i++)Sky.Companion(batch,new V(167+275*i,808),5.8f,(Facing)(4-i),i*.19,true);
        }else if(sheet==5){
            for(int i=0;i<3;i++)Put(art.Courts[10*i].Halls[0],258+462*i,483,2.5f);
            Put(art.Courts[2].Halls[(int)Hall.Dorm],153,825,3.5f);
            Put(art.Courts[0].Arch,474,813,3);
            Put(art.Courts[11].Halls[(int)Hall.Alchemy],877,812,3);
            Put(art.Courts[21].Right[(int)Hall.Forge],1177,812,3);
        }else{
            for(int i=0;i<7;i++){
                var look=new MapLook(i%2==1,i,i%4);
                V foot=new(130+196*i,465);
                batch.Draw(art.Shade,foot,3,new Color("22463c56"));
                DemonstrateBody(look,(YoungPose)(i%4),(Facing)(4-i%3),foot,6,2,i==6);
            }
            for(int i=0;i<3;i++){
                V foot=new(302+452*i,765);
                DemonstrateBody(new(i!=1,i+1,i+1),(YoungPose)((int)YoungPose.Sword+i),Facing.East,foot,4,0);
            }
        }
        batch.Flush();
    }
}
