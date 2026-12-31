using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    Fund? probedFounding;
    World? foundingComparison;
    void PublicFoundingProbe(){
        if(++captureFrame%3!=0)return;
        if(command=="founding-film"&&probeStep>0){
            Snapshot($"invite-{world.Tick:D3}");
            if(world.Tick==42){running=false;GetTree().Quit();return;}
            world.Advance(1);QueueRedraw();return;
        }
        void FillFee(string value){
            int slot=fieldKeys.IndexOf("foundingFee");
            Expect(slot>=0&&fields[slot].Visible,"棚前可填写金额");
            fields[slot].Text=value;
            fields[slot].EmitSignal(LineEdit.SignalName.TextChanged,value);
        }
        try{
            switch(++probeStep){
                case 1:{
                    const int size=144,seed=207;
                    var m=Region.Generate(seed,0,size,size,sea:24,forest:22);
                    world=new World(seed,0,rules,new(rules.Default){["sectChance"]=0,["visitors"]=0,["risk"]=0},
                        [m,Region.Generate(seed,1,size,size)],greatWild:true);
                    int center=size/2*(size+1);
                    int spot=Enumerable.Range(0,m.Cells.Length).Where(c=>c%size>14&&c%size<size-14&&c/size>14&&c/size<size-14)
                        .OrderBy(c=>m.DistanceSquared(c,center)).First(c=>Enumerable.Range(-3,7).All(i=>Enumerable.Range(-3,7)
                        .All(j=>m.Cells[c+i+size*j]==(byte)Ground.Grass)));
                    var h=world.SpawnAt(0,spot,new(){Name="沈照川",Goal=3,Roots=1});
                    world.Promote(h,true);h.Stones=1450;
                    probedFounding=world.ArrangeFounding(h);
                    Expect(probedFounding is {PublicCall:true}&&h.Reserved==0,"有千枚灵石仍在空地公开募捐");
                    var a=probedFounding!.Assembly!;
                    int k=world.Cell(a.Site);
                    foreach(int offset in new[]{1+size,3,3*size,3-size,2*size+2}){
                        var person=world.SpawnAt(0,k+offset);
                        person.Stones=850;
                    }
                    EnterWorld();Speed(0);Locate(a.Site);zoom=3.85f;camera.Y-=13;labels=false;toastLife=0;
                    pointer=new(87,384);
                    if(command!="founding-film")foundingComparison=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(1);break;
                }
                case 2:
                    Snapshot("01-welcome");world.Advance(10);break;
                case 3:
                    Expect(socialParts.TryGetValue(1,out var pose)&&pose.Verb=="拱手相邀","发起人转向来客拱手相邀");
                    Snapshot("02-salute");world.Advance(8);break;
                case 4:
                    Snapshot("03-bow");world.Advance(15);break;
                case 5:
                    Snapshot("04-return");zoom=.87f;break;
                case 6:
                    Snapshot("05-distance");SwitchMap(1);world.Advance(4);break;
                case 7:{
                    foundingComparison!.Advance(38);
                    Expect(Storage.Hash(world)==Storage.Hash(foundingComparison),"近景、远景、切图与画面外同刻推演一致");
                    foundingComparison=null;
                    var visitor=world.Get(2)!;
                    Expect(world.Possess(visitor),"附身到场来客");
                    SwitchMap(0);Locate(probedFounding!.Assembly!.Site);zoom=2f;toastLife=0;break;
                }
                case 8:{
                    var site=world.Sites[probedFounding!.Assembly!.Site];
                    var roof=Screen(site.X,site.Y-87);
                    Click(roof.X,roof.Y);break;
                }
                case 9:
                    Expect(foundingDetail==probedFounding&&view==Page.Field,"直接点棚查看专款和合资");
                    FillFee("175");Click(784,744);break;
                case 10:{
                    var visitor=world.Get(world.PossessedId)!;
                    Expect(probedFounding!.Received==175&&visitor.Reserved==0,"无偿捐款当场交付");
                    toastLife=0;FillFee("300");break;
                }
                case 11:
                    Snapshot("06-ledger");Click(999,747);break;
                case 12:{
                    var visitor=world.Get(world.PossessedId)!;
                    Expect(probedFounding is {Short:525,PartnerCount:1}&&visitor.Reserved==300,"认缴不重复扣除先前的专款");
                    toastLife=0;break;
                }
                case 13:
                    Snapshot("07-pledged");Click(1075,744);break;
                case 14:{
                    var visitor=world.Get(world.PossessedId)!;
                    var f=probedFounding!;
                    Expect(f.Short==825&&visitor.Reserved==0&&f.Received==175,"撤回仅释放认缴");
                    var h=world.Get(f.Organizer)!;
                    Expect(world.PackAssembly(f,h)&&h.Reserved==825&&world.CompleteFund(f)&&h.Stones==625,"原发起人补足，山门落成");
                    Open(Page.Game);selected=0;Locate(h.Site);zoom=1.35f;toastLife=0;break;
                }
                case 15:
                    Snapshot("08-established");GD.Print("PUBLIC FOUNDING COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception error){GD.PrintErr("PUBLIC FOUNDING FAILED ",error);running=false;GetTree().Quit(2);}
    }
}
