using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    static readonly string[] groundContactScenes=["meadow","riverbank","cave-door","woodland","rock-foot"];
    void GroundContactProbe(){
        if(++captureFrame%8!=0)return;
        try{
            int scene=probeStep/2;
            if(scene==groundContactScenes.Length){
                GD.Print("GROUND CONTACT COMPLETE");running=false;GetTree().Quit();return;
            }
            if(probeStep++%2==1){
                var region=world.Maps[0];
                string name=groundContactScenes[scene];
                Expect(agents.Count==3&&agents.All(item=>{
                    var contact=(item.v-new V(720,450))/zoom+camera;
                    return !item.flying&&region.Land(region.CellAt(contact.X,contact.Y));
                }),name+" has three visible dry ground contacts");
                Expect(agents.Any(item=>item.a.Moving||world.DirectWalking(item.a)),name+" has an active ground stride");
                foreach(var (foot,person,_,_) in agents){
                    var figure=Sky.Model(world.OutfitOf(person),RescueAge(person));
                    Expect(float.IsFinite(figure.SeatClearance)&&figure.SeatClearance is >=0 and <2,
                        $"{name} rig {figure.Rig} seat clearance {figure.SeatClearance:F3}");
                    GD.Print($"GROUND CONTACT {name} {person.Id} {person.Act} {foot.X:F2},{foot.Y:F2}");
                }
                Snapshot(name);return;
            }
            const int side=256;
            int seed=418;
            if(scene==1)while(Geography.Shape(seed)!=Relief.River)seed++;
            var map=Region.Generate(seed,0,side,side,forest:scene is 3 or 4?36:12,mountains:scene==4?15:0);
            world=new World(seed,0,rules,new(rules.Default){["risk"]=0,["sectChance"]=0},maps:[map]);
            bool Neighbor(int c,int d,Ground ground)=>map.Cells[map.Adjacent(c,d)]==(byte)ground;
            bool Patch(int c,int radius,Ground ground)=>Enumerable.Range(-radius,2*radius+1).All(dy=>
                Enumerable.Range(-radius,2*radius+1).All(dx=>map.Cells[c+dy*side+dx]==(byte)ground));
            int focus=Enumerable.Range(12*side,side*(side-24)).First(c=>c%side is >=12 and <side-12&&
                map.Cells[c]==(byte)Ground.Grass&&(scene switch{
                    1=>Neighbor(c,1,Ground.Sea)&&Neighbor(c,0,Ground.Grass)&&Neighbor(c,2,Ground.Grass),
                    3=>Neighbor(c,0,Ground.Wood)&&Neighbor(c,1,Ground.Grass)&&Neighbor(c,3,Ground.Grass),
                    4=>Neighbor(c,0,Ground.Peak)&&Neighbor(c,1,Ground.Grass)&&Neighbor(c,3,Ground.Grass),
                    _=>Patch(c,4,Ground.Grass)
                }));
            var (x,y)=map.Point(focus);
            EnterWorld();Speed(0);zoom=4;camera=new(x,y-16);labels=false;toastLife=0;
            Actor Place(double px,double py,int age,Work act){
                var a=Artisan(map.CellAt(px,py),age);
                a.X=px;a.Y=py;a.Act=act;a.Until=World.Year;
                return a;
            }
            if(scene==2){
                int cave=world.Locate(0,focus);
                var owner=Place(x,y,44,Work.Meditate);
                owner.Cave=owner.Home=cave;owner.Settled=owner.CaveHome=true;
                world.Caves[cave]=new(){Site=cave,Level=3,Owner=owner.Id};
                Place(x-9,y+7,32,Work.Meditate);
                Place(x+27,y+19,71,Work.Rest);
                var walker=Place(x-66,y+15,29,Work.Rest);
                Expect(world.Send(walker,world.Locate(0,map.CellAt(x+72,y+19)),true),"cave forecourt route");
                world.Advance(40);
            }else{
                var sitter=Place(scene==1?x+15:x,scene==1?y+7:y,33,Work.Meditate);
                var nearby=map.Point(map.Adjacent(focus,scene==1?2:1));
                var child=Place(nearby.X,nearby.Y,8,Work.Meditate);
                child.Pastime=Pastime.Breathe;
                var start=map.Point(map.Adjacent(focus,scene==1?0:3));
                var walker=Place(start.X,start.Y,28,Work.Rest);
                Expect(world.Possess(walker),"manual walker "+groundContactScenes[scene]);
                world.DirectX=scene==1?1:-1;
                world.DirectY=1;
                world.Advance(6);
                Expect(world.IndoorAt(sitter)==null,"outdoor meditation "+groundContactScenes[scene]);
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("GROUND CONTACT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
