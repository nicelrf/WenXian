using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void SectGiftsProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                const int n=128,mid=64*n+64;
                var map=Region.Generate(315,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
                world=new World(761,0,rules,new(rules.Default){
                    ["visitors"]=0,["sectChance"]=0,["pace"]=10,["risk"]=0,["shopChance"]=0,["artisanRate"]=0
                },[map]);
                foreach(var (cell,name,envoy) in new[]{(mid-28,"沈长川","叶青云"),(mid+28,"陆明远","闻心月")}){
                    Actor Born(int k,string who){
                        var p=world.SpawnAt(0,k,new BirthPlan{Name=who,Roots=1,Type=6});
                        world.PlanPath(p,Discipline.Body);world.Promote(p,true);
                        p.Stones=5000;p.Until=World.Year*4;world.SetConsignment(p,false);return p;
                    }
                    var head=Born(cell,name);
                    Expect(world.FoundSect(head),"建立"+name+"的宗门");
                    var court=world.Leads(head)!;
                    Expect(world.MoveMaterial(court,head,5,true,3000),"灵石存入公库");
                    if(court.Id==1)court.Stock.Boats.Add(++world.BoatSeq);
                    var pupil=Born(cell+1,envoy);pupil.Friend=head.Id;
                    Expect(world.Admit(court,pupil),"招录门人");
                    var elder=Born(cell+2,"");elder.Friend=head.Id;
                    Expect(world.Admit(court,elder)&&world.EditOffice(court,elder,DivineOffice.Elder)=="","长老在位");
                }
                world.Reindex();seed=761;EnterWorld();Speed(0);toastLife=0;Press(Key.F8);return;
            }
            var a=world.CourtById(1)!;var b=world.CourtById(2)!;
            switch(probeStep){
                case 2:Expect(view==Page.Dynasty&&dynastyId==1,"F8 进入宗门风云");Click(698,103);break;
                case 3:Expect(sub==2,"外交");savedState=Storage.Hash(world);Snapshot("01-diplomacy");Click(1102,371);break;
                case 4:Expect(sub==6&&diplomaticPeer==2,"打开宗门送礼");Click(874,490);break;
                case 5:Expect(giftTier==1&&proposedTravel.StartsWith("公库借舟")&&Storage.Hash(world)==savedState,"厚礼借舟预览只读");Snapshot("02-gifts");Click(1189,775);break;
                case 6:Expect(view==Page.Confirm,"送礼确认");Snapshot("03-confirm");Press(Key.Escape);break;
                case 7:Expect(Storage.Hash(world)==savedState&&a.Gift==null,"取消不扣款");Click(1189,775);break;
                case 8:Click(920,541);break;
                case 9:
                    Expect(a.Gift is {Amount:60}&&a.Stones==2940&&b.Stones==3000,"仅出库");
                    Expect(a.Stock.Boats.Count==0&&world.Get(a.Gift!.Envoy) is {Mode:Way.Boat,Boat:0,GiftFlight:not null},"公库飞舟出借");
                    world.Advance(15);Click(1187,695);break;
                case 10:Expect(a.Gift?.Answer==-1&&b.Stones==3000,"可命对方辞礼");Click(867,693);break;
                case 11:
                    Expect(a.Gift?.Answer==1,"改命收礼");Snapshot("04-journey");
                    savedState=Storage.Hash(world);Click(1206,402);break;
                case 12:
                    Expect(view==Page.Game&&following==a.Gift!.Envoy,"地图跟随在途使者");
                    zoom=2;toastLife=0;break;
                case 13:Snapshot("05-envoy");Press(Key.F5);Load("quick");Speed(0);break;
                case 14:
                    Expect(savedState==Storage.Hash(world)&&a.Gift?.Answer==1,"在途快存读回");
                    while(a.Gift!=null&&world.Tick<World.Year*2)world.Advance(1);
                    Expect(a.Gift==null&&b.Accounts.Any(v=>v.Change==60&&v.Reason.Contains("赠礼"))&&
                        world.Treaty(a,b)?.Trust==6,"登门入账只加一次亲善");
                    Expect(a.Stock.Boats.SequenceEqual(new[]{1}),"原舟归还公库");
                    OpenDynasty(2,2);break;
                case 15:Click(1246,372);break;
                case 16:
                    Expect(sub==4&&courtTimeline?.Any(e=>e.Category=="收礼")==true,"受礼方查两宗往来");
                    Snapshot("06-history");Click(1235,334);break;
                case 17:
                    Expect(sub==6&&world.GiftBlock(b,a,0).Contains("再赠"),"反向同样有间隔");
                    Snapshot("07-interval");Click(1075,193);break;
                case 18:Click(1200,202);break;
                case 19:Expect(view==Page.Compound&&hallTab==6,"公账与岁俸");Snapshot("08-ledger");Press(Key.Escape);break;
                case 20:Press(Key.Escape);break;
                case 21:Press(Key.F3);break;
                case 22:{
                    if(!AtRuleEditor())break;
                    int field=fieldKeys.IndexOf("query");
                    Expect(view==Page.Settings&&field>=0,"开发者设置搜索");
                    fields[field].Text="宗门送礼";fields[field].EmitSignal(LineEdit.SignalName.TextChanged,"宗门送礼");break;
                }
                case 23:
                    Expect(VisibleRules().Count(r=>r.Id.StartsWith("sectGift"))==4,"四项送礼参数");
                    Snapshot("09-rules");Click(1186,307);break;
                case 24:Expect(Changes().Single().Id=="sectGiftValue","只修改薄礼金额");Click(1219,772);break;
                case 25:Expect(review&&world.I("sectGiftValue")==30,"核对前未改世界");Click(1221,772);break;
                case 26:
                    Expect(world.GiftQuote(a,b,1).Amount==62&&world.Treaty(a,b)?.Trust==6&&
                        Storage.Hash(world)==Storage.Hash(Storage.Decode(Storage.Encode(world),rules)),"应用送礼参数并读回，既往亲善不变");
                    GD.Print("SECT GIFTS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SECT GIFTS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
