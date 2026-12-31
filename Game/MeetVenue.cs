using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void OpenLocalMeet()=>OpenMeet(current);
    V? meetClearing;
    bool OverMeetRidge(int x,int y,float height)=>meetClearing is {} v&&
        Math.Abs(x-v.X)<=meetSpan&&y-v.Y>=-meetSpan*.48f&&y-v.Y<height+meetSpan*.49f;
    float meetSpan;
    bool MeetInView(out V origin){
        origin=default;
        if(world.MeetAt(current) is not {Site:>=0} m)return false;
        var t=world.Sites[m.Site];
        origin=Screen(t.X,t.Y);
        float extent=m.Announced?m.OuterRadius+84:220;
        return origin.X>=ViewLeft-extent*zoom&&origin.X<=ViewRight+extent*zoom&&
               origin.Y>=ViewTop-extent*.55f*zoom&&origin.Y<=ViewBottom+Math.Max(245,extent*.3f+60)*zoom;
    }
    bool OverMeetGround(V at){
        if(!MeetInView(out var pos))return false;
        V v=(at-pos)*new V(1,2);
        return v.LengthSquared()<MathF.Pow(Math.Max(7,145*zoom),2);
    }
    static bool MeetPropHit(Prop p,V at){
        V v=(at-p.Foot)/p.Scale;
        if(p.MeetProp==3)return v.Y is >=-103 and <=10&&Math.Abs(v.X)<(v.Y< -52?89:100);
        if(p.MeetProp==1)return v.Y is >=-84 and <=6&&Math.Abs(v.X)<(v.Y is <-59 or >-14?26:17);
        float x=Math.Sign(p.MeetProp)*v.X;
        return v.Y is >=-70 and <=4&&(Math.Abs(x)<=4||v.Y< -20&&x>=0&&x<=23);
    }
    readonly List<(V Foot,int Direction)> meetSeats=[];
    readonly HashSet<int> meetPairs=[];
    readonly HashSet<(int Row,int Column)> meetPlanks=[];
    readonly List<V> meetDeckFeet=[];
    void AddMeetDecks(MeetWorld meet,V origin){
        var here=world.Sites[meet.Site];
        V Plane((int X,int Y) pos)=>new(pos.X-here.X,2*(pos.Y-here.Y));
        void Strip(V a,V b,V tangent,float start,float end){
            int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/8));
            for(int j=0;j<=n;j++){
                float t=(float)j/n,width=Mathf.Lerp(start,end,t);
                V p=a.Lerp(b,t);
                int steps=Mathf.CeilToInt(width/8);
                for(int i=-steps;i<=steps;i++){
                    var q=p+tangent*(i*width/steps);
                    meetPlanks.Add((Mathf.RoundToInt(q.Y/32),Mathf.FloorToInt(q.X/32)));
                }
            }
        }
        foreach(var deck in meet.Platforms){
            V a=Plane(deck.Path[0]),b=Plane(deck.Path[1]),c=Plane(deck.Path[2]),d=Plane(deck.Path[3]);
            V axis=a.Normalized(),tangent=axis.Orthogonal();
            Strip(a+axis*32,a-axis*37,tangent,66,55);
            Strip(a,b,tangent,46,46);
            Strip(b,c,tangent,46,14);
            Strip(c,d,c.Normalized().Orthogonal(),15,15);
        }
        foreach(var (row,column) in meetPlanks.Order())meetDeckFeet.Add(origin+new V(column*32+16,row*16)*zoom);
    }
    readonly List<V> tentFeet=[];
    readonly MeetRender foundingTent=new("FoundingTent",224,144,46),foundingMat=new("FoundingMat",224,144,46);
    void AddFoundingProps(){
        tentFeet.Clear();
        foreach(var fund in world.Funds){
            if(fund.Assembly is not {Open:true} a||world.Area[a.Site]!=current)continue;
            var site=world.Sites[a.Site];
            var v=Screen(site.X,site.Y-13);
            if(v.X<ViewLeft-116*zoom||v.X>ViewRight+116*zoom||v.Y<ViewTop-30*zoom||v.Y>ViewBottom+124*zoom)continue;
            tentFeet.Add(v);
            scenery.Add(new(default,v,zoom,0,MeetProp:3,AssemblySite:a.Site));
        }
    }
    void AddMeetProps(){
        meetSeats.Clear();meetPairs.Clear();meetDeckFeet.Clear();meetPlanks.Clear();
        if(zoom<.085f||!MeetInView(out var p))return;
        scenery.Add(new(default,p+new V(0,World.MeetSteleOffset)*zoom,zoom,0,MeetProp:1));
        if(world.MeetAt(current) is not {Announced:true} meet)return;
        if(meet.Platforms.Count>0)AddMeetDecks(meet,p);
        for(int side=-1;side<=1;side+=2){
            scenery.Add(new(default,p+new V(side*49,-87)*zoom,.87f*zoom,0,MeetProp:(sbyte)(side*2)));
        }
        V Place(int pair){
            var a=world.MeetCushion(meet.Site,pair);var b=world.MeetCushion(meet.Site,pair+1);
            return (Screen(a.X,a.Y)+Screen(b.X,b.Y))*.5f;
        }
        for(int k=0;k<meet.SeatPairs;k++)meetSeats.Add((Place(2*k),k%World.MeetRingCourts));
        foreach(var e in meet.Entries){
            if(e.Out||!world.MeetTrips.TryGetValue(e.Person,out var trip)||trip.Back||trip.Berth<0)continue;
            int pair=trip.Berth&~1;
            if(!meetPairs.Add(pair))continue;
            var (center,direction)=meetSeats[pair/2];
            if(world.CourtById(e.Sect) is not {} sect)continue;
            // Fly the cloth away from the people. On the front pair the
            // pole belongs at the outside end or it masks the tea table.
            int side=Math.Sign(center.X-p.X);
            V foot=direction>=4?new(side*66,-5):new(side*38,direction<2?-8:8);
            scenery.Add(new(FlagFacing(side<0),center+foot*zoom,zoom*.78f,.24f,Site:sect.Site,FlagCourt:sect.Site));
        }
    }
    // Blender orthographic renders share the gate and court lighting. Keep the
    // paving below feet and submit the stele and flags in the depth stream.
    sealed class MeetRender(string resource,int w,int h,int rise){
        readonly ImageTexture?[] textures=new ImageTexture?[3];
        public void Draw(SpriteBatch batch,V point,float scale){
            int level=scale>=1.35f?0:scale>=.4f?1:2;
            if(textures[level]==null){
                using var image=PixelArt.ReadArt(resource);
                if(level>0){
                    int divisor=level==1?1:4;
                    image.Resize(w/divisor,h/divisor,Image.Interpolation.Trilinear);
                }
                textures[level]=ImageTexture.CreateFromImage(image);
            }
            var size=new V(w,h);
            var corner=point-new V(w*.5f,h*.5f+rise)*scale;
            batch.SceneTexture(textures[level]!.GetRid(),new Rect2(corner,size*scale),false,Colors.White);
        }
    }
    readonly MeetRender meetStone=new("MeetCourt",368,214,0),meetStele=new("MeetStele",96,120,42),
        meetDeck=new("MeetDeck",36,32,0),
        meetScarlet=new("MeetScarlet",64,96,34),meetTeal=new("MeetTeal",64,96,34);
    readonly MeetRender[] meetFans=Enumerable.Range(0,World.MeetRingCourts)
        .Select(i=>new MeetRender($"MeetFan{i}",160,100,0)).ToArray();
    void DrawMeetGround(){
        if(!MeetInView(out var pos))return;
        foreach(var foot in meetDeckFeet)meetDeck.Draw(batch,foot,zoom);
        meetStone.Draw(batch,pos,Math.Max(.035f,zoom));
        foreach(var (foot,direction) in meetSeats)meetFans[direction].Draw(batch,foot,zoom);
    }
    void DrawMeetProp(Prop p){
        MarkProp(p);
        (p.MeetProp==3?foundingTent:p.MeetProp==1?meetStele:p.MeetProp<0?meetScarlet:meetTeal).Draw(batch,p.Foot,p.Scale);
    }
}
