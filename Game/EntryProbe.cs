using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    const int EntrySide=96;
    long robeId;
    int heldSite;

    void EntryWorld(){
        var map=Region.Generate(315,0,EntrySide,EntrySide);
        world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["settle"]=0,["sectChance"]=0,["risk"]=0},[map]);
        EnterWorld();Speed(0);
    }
    Actor EntryPerson(string name,int offset=0,int stones=1500){
        var p=world.SpawnOnLand(offset,new BirthPlan{Name=name,Roots=1});
        world.PlanPath(p,Discipline.Body);world.Promote(p,true);
        p.Stones=stones;p.Until=World.Year*5;
        return p;
    }
    void EntryComplete(){
        GD.Print("PLAYER ENTRY UI PASS ",command);
        running=false;GetTree().Quit();
    }
    void EntryProbe(){
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            if(command=="entry-array")EntryArray(step);
            else if(command=="entry-cave")EntryCave(step);
            else if(command=="entry-gift"||command=="entry-intro")EntryCompany(step);
            else EntryWear(step);
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("PLAYER ENTRY UI FAILED ",command," ",ex);running=false;GetTree().Quit(1);}
    }
    void ConfirmEntry()=>Click(918,533);

    void EntryCave(int step){
        switch(step){
            case 1:
                EntryWorld();
                var owner=EntryPerson("柳长风");
                EntryPerson("沈云舒",1,200);
                Select(owner.Id,true);break;
            case 2:
                Press(Key.F);Expect(speed==1,"接管恢复一倍");
                Press(Key.Key0);Press(Key.H);break;
            case 3:Expect(view==Page.Possession&&sub==0,"H 打开行事");Click(945,546);break;
            case 4:Expect(sub==3,"行事 → 洞府");Click(750,492);break;
            case 5:Expect(view==Page.Confirm,"确认建府费用");ConfirmEntry();break;
            case 6:
                Expect(world.Get(1)!.BuildingUntil>0,"洞府开工");
                world.Advance(world.Get(1)!.BuildingUntil-world.Tick);
                heldSite=world.Get(1)!.Cave;
                Expect(heldSite>=0,"原工期结束后建成");
                break;
            case 7:Click(717,492);break;
            case 8:Expect(view==Page.Confirm,"确认扩建");ConfirmEntry();break;
            case 9:Expect(world.Caves[heldSite].Level==2,"扩建到二级");Click(720,617);break;
            case 10:
                Expect(world.Caves[heldSite].Heir==2,"指定选中的修士继承");
                Snapshot("洞府管理");
                Expect(world.SetCaveListing(world.Get(1)!,heldSite,175),"赠与前有挂牌");Click(908,617);break;
            case 11:Expect(view==Page.Confirm,"确认无偿赠与");ConfirmEntry();break;
            case 12:
                Expect(world.Caves[heldSite] is {Owner:2,Ask:0}&&world.Get(1)!.Cave<0,"赠与实物并撤下挂牌");
                EntryComplete();break;
        }
    }
    void EntryCompany(int step){
        bool intro=command=="entry-intro";
        switch(step){
            case 1:{
                EntryWorld();
                var host=EntryPerson("柳长风");
                if(intro)Expect(world.FoundSect(host),"引荐测试开宗");
                var guest=EntryPerson("沈云舒",stones:200);
                host.Links[guest.Id]=new(){Like=85,Trust=70};guest.Links[host.Id]=new(){Like=85,Trust=70};
                world.Attune(guest,Work.Keep,1);
                if(!intro){
                    host.Bag.Papers.Clear();guest.Bag.Papers.Clear();
                    guest.Type=8;guest.Values=[50,50,100,0,100,0,50,50];
                    host.Bag.AddPaper(Design.Ward,0,3,20);
                    world.RefreshOffers(host);world.RefreshOffers(guest);
                }
                world.Reindex();Select(host.Id,true);break;
            }
            case 2:
                Press(Key.F);Expect(speed==1,"接管恢复一倍");
                Press(Key.Key0);Press(Key.H);break;
            case 3:Click(1123,105);break;
            case 4:
                Expect(sub==2&&visitId==2,"同行页选中熟识修士");
                Click(intro?865:711,497);break;
            case 5:
                if(!intro){
                    Expect(giftRecipient==2&&world.ControlGiftOptions(world.Get(2)!).Length>0,"可选择要赠的余货");
                    Snapshot("当面赠礼");Click(1197,445);
                }
                break;
            case 6:{
                var host=world.Get(1)!;
                Expect(host.Party?.Kind==(intro?OutingKind.Sect:OutingKind.Gift),"邀约已发出 "+toast);
                savedState=Storage.Hash(world);Save("entry-invite");Load("entry-invite");
                Expect(Storage.Hash(world)==savedState,"邀约存读一致");
                Press(Key.F);Select(2,true);Press(Key.F);Press(Key.Key0);
                var pending=world.Get(1)!.Party!;
                world.Advance(pending.Deadline-world.Tick);
                Expect(pending.PendingGuest==2&&world.Get(2)!.Party==null,"来信交给附身者决定");
                break;
            }
            case 7:Click(1235,842);break;
            case 8:Expect(view==Page.Possession&&sub==2&&visitId==1,"底栏有来讯打开对应邀请");Click(728,550);break;
            case 9:{
                for(int i=0;i<World.Year&&world.Get(1)!.Party!=null;i++)world.Advance(1);
                var host=world.Get(1)!;var guest=world.Get(2)!;
                Expect(intro?world.MemberOf(guest)==world.MemberOf(host):
                    guest.Bag.Papers.Any(s=>s.Kind==Design.Ward&&s.Count==1),
                    intro?"会合后按原规则入宗":"会合后才交付所选符箓");
                EntryComplete();break;
            }
        }
    }
    void EntryWear(int step){
        switch(step){
            case 1:{
                EntryWorld();
                var seller=EntryPerson("柳长风");
                EntryPerson("沈云舒");
                var coat=Armory.Get(1,BodySlot.Robe,Affinity.Defense,8);
                Expect(world.AcquireWear(seller,coat,false),"备好常规法袍");
                var item=seller.Wearing(BodySlot.Robe)!;robeId=item.Id;
                item.Wear=10;
                Expect(world.ChangeWear(seller,item),"卸下法袍");
                Select(seller.Id,true);break;
            }
            case 2:Press(Key.F7);break;
            case 3:Click(870,75);break;
            case 4:Click(1160,694);break;
            case 5:
                Expect(carePiece?.Id==robeId,"从随身整备打开该件");
                Snapshot("衣冠挂牌");Click(978,727);break;
            case 6:
                Expect(carePiece is {Ask:>0,ListedBy:1},"常规法袍已挂牌 "+wearMessage);
                savedState=Storage.Hash(world);Save("entry-order");Load("entry-order");Speed(0);
                Expect(Storage.Hash(world)==savedState,"衣冠挂单存读一致");
                Select(2,true);Press(Key.F4);break;
            case 7:Click(726,91);break;
            case 8:
                Expect(marketTab==MarketTab.Garments&&garmentQuotes.Count==1&&garmentQuotes[0].Item==robeId,"当地买家看到同一件物品");
                Snapshot("交易行衣冠");Click(875,730);break;
            case 9:Expect(view==Page.Confirm,"购买前确认价格");ConfirmEntry();break;
            case 10:{
                var buyer=world.Get(2)!;
                var sold=buyer.Bag.AttireItems?.Find(w=>w.Id==robeId);
                Expect(sold is {Wear:10,Ask:0}&&world.Get(1)!.Bag.AttireItems!.Count==0&&
                    world.Trades.Count[World.GarmentTradeCode]==1,"按原编号、耐久交割且仅结算一次");
                buyer.Bag.AddSecret(SecretArt.Yin,2);
                Select(2,true);OpenPouch(5);break;
            }
            case 11:
                Expect(pouchRows.FirstOrDefault(r=>r.Manual==SecretArt.Yin).Decision.Count==2,"抄本页展示两卷天阶秘籍");
                Snapshot("秘籍行囊");ClickBagSlot(pouchRows.FindIndex(r=>r.Manual==SecretArt.Yin));break;
            case 12:
                Expect(part==PouchBookPart&&pouchBook.Manual==SecretArt.Yin,"从储物袋打开对应秘籍");Click(1045,827);break;
            case 13:
                Expect(view==Page.School&&sub==2,"从卷册详情跳转秘籍页");
                EntryComplete();break;
        }
    }
    void EntryArray(int step){
        const int corner=2;
        if(step==1){
            world=Storage.Decode(System.IO.File.ReadAllBytes(System.IO.Path.Combine(capture,"array-control.wxs")),rules);
            EnterWorld();Speed(0);Select(world.PossessedId,true);zoom=1.6f;
            return;
        }
        var court=world.CourtById(2)!;
        var array=court.Formation!;
        if(step==2){
            var point=CellScreen(world.Maps[0],array.Nodes[corner])-new Vector2(0,12*zoom);
            Expect(ArrayCornerAt(point) is {Corner:corner},"阵角拾取来自地图装置");
            Click(point.X,point.Y);return;
        }
        if(step==3){
            Expect(world.ArrayAimed(court,corner),"左击锁定阵角 "+toast);
            Snapshot("手动攻阵");
            int hp=array.Hp[corner];
            world.Advance(12);
            Expect(array.Hp[corner]<hp,"按宗战节拍结算阵角伤害");
            EntryComplete();
        }
    }
}
