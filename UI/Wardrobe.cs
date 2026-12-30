using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    Page robeOrigin;
    int robePage,robeChoice,robeTint;
    (int Actor,int Number,int Price) robeDraft;
    string robeAsk="";
    void OpenWardrobe(Actor p){
        robeOrigin=view;view=Page.Wardrobe;toastLife=0;
        robeDraft=default;robeChoice=p.WornRobe;
        robeTint=p.RobeDye;robePage=robeChoice>0?(p.Robes!.IndexOf(robeChoice)+
            (world.OutfitOf(p,-1,0)==world.OutfitOf(p,0,0)?1:2))/10:0;ResetFields();
    }
    void WardrobePage(Actor p){
        var birth=world.OutfitOf(p,-1,0);
        var ordinary=world.OutfitOf(p,0,0);
        int tint=robeTint;
        int Shade(int n)=>world.CanFitRobe(p,n,tint)?tint:0;
        var items=new List<int>{0};
        if(ordinary!=birth)items.Add(-1);
        if(p.Robes!=null)items.AddRange(p.Robes);
        int pages=(items.Count+9)/10;
        robePage=Math.Clamp(robePage,0,pages-1);
        int chosenIndex=items.IndexOf(robeChoice);
        if(chosenIndex<0||chosenIndex/10!=robePage)robeChoice=items[robePage*10];
        int current=robeChoice,shade=Shade(current);
        var chosen=world.OutfitOf(p,current,shade);
        var worn=world.OutfitOf(p);
        bool on=worn==chosen;
        Panel(82,32,1276,836,true);
        T(122,94,"衣橱",36,jade,120,0,true);
        T(245,91,p.Name,23,ink,250,0,true);
        T(602,91,$"霓裳  {p.Robes?.Count??0} 款",21,jade,200,0,true);
        T(930,89,world.TreasuryClosed?"宝阁已关闭，可在交易行购置":world.ClosedShelves.Contains("霓裳")?"宝阁已停售霓裳，可在交易行购置":"可在交易行或天道宝阁购置",17,mute,371,1);
        Btn(1190,59,125,44,"返回  ·  Esc",Back,5);
        Line(123,118,1191,line);

        var preview=ProfileLook.Wearing(world,p,chosen);
        var large=profileArt.Get(preview,true);
        if(large!=null)DrawProfilePicture(large,123,140,432);
        else T(340,425,"暂无试穿图",18,mute,390,1);
        string name=chosen.Fancy?profileArt.RobeName(preview.Robe):chosen.Title;
        T(123,762,Short(name,17),23,ink,399,0,true);
        T(123,795,chosen.Fancy?chosen.Title+"    "+(on?"穿着中":"已拥有"):on?"穿着中":"可免费换穿",17,jade,420);
        T(123,832,"出生自带    "+birth.Title,16,mute,432);

        // Warm the visible row over successive frames so the controls stay responsive.
        int start=robePage*10,cold=0;
        for(int i=0;i<10&&i+start<items.Count;i++){
            int n=items[i+start],x=602+i%5*145,y=140+i/5*209;
            var dress=world.OutfitOf(p,n,Shade(n));
            var cloth=ProfileLook.Wearing(world,p,dress);
            bool hot=Hit(x-4,y-4,138,203,()=>robeChoice=n);
            bool selectedItem=n==current;
            if(selectedItem||hot)Border(x-4,y-4,138,203,selectedItem?jade:ink,selectedItem?2:1);
            if((profileArt.Cached(cloth)||cold++<3)&&profileArt.Get(cloth,true) is {} image)
                DrawProfilePicture(image,x+2,y,126);
            else{
                Fill(x+2,y,126,168,paperInset);
                T(x+65,y+92,cloth.Robe,17,mute,115,1);
            }
            string label=n<=0?n==-1?"出生衣":ordinary.Series=='M'?"校服":"散修服":cloth.Robe;
            string status=n==p.WornRobe?"身着":n<=0?"自带":p.RobeAsks?.ContainsKey(n)==true?"寄售":"";
            T(x+65,y+190,label+"  "+status,15,selectedItem||status!=""?jade:mute,128,1);
        }
        if(p.Robes==null)
            T(items.Count==1?788:917,229,"获得霓裳后，可在这里换穿。",17,mute);
        if(robePage>0)Btn(602,565,101,35,"上一页",()=>robePage--,5);
        T(955,589,$"第 {robePage+1} / {pages} 页",17,mute,200,1);
        if(robePage+1<pages)Btn(1209,565,101,35,"下一页",()=>robePage++,5);
        Line(602,619,708,line);
        T(602,665,"衣色",17,ink);
        if(current>0){
            for(int i=0;i<5;i++){
                int d=i,x=684+i*127;
                if(world.CanFitRobe(p,current,d))Btn(x,636,117,44,Attire.Silks[d],()=>robeTint=d,shade==d?4:5,17);
                else T(x+58,664,"暂缺",16,mute,100,1);
            }
        }else T(684,665,chosen.Title,18,jade);
        T(602,722,"现穿    "+worn.Title,17,mute,707);
        Line(602,746,708,line);
        bool sell=current>0&&current!=p.WornRobe&&!p.Child;
        int listed=p.RobeAsks?.GetValueOrDefault(current)??0;
        if(sell){
            if(robeDraft!=(p.Id,current,listed)){
                robeDraft=(p.Id,current,listed);
                robeAsk=(listed>0?listed:Math.Max(1,world.ShelfOffer(world.Catalogue()[World.RobeKey(current)]).Price)).ToString();
            }
            void Post(string raw){
                if(!int.TryParse(raw,out int ask)||ask<1){Notice("请输入大于零的整数售价");return;}
                string reason=world.SetRobeListing(p,current,ask);
                Notice(reason==""?$"已在交易行寄售，售价 {ask:N0} 灵石":reason);
            }
            T(602,790,"售价",17,ink);
            Entry($"robe-{p.Id}-{current}-{listed}",robeAsk,658,764,120,v=>robeAsk=v,10,17,Post);
            Btn(790,764,111,39,listed>0?"改价":"寄售",()=>Post(robeAsk),5,17);
            if(listed>0)Btn(908,764,111,39,"撤单",()=>Notice(world.SetRobeListing(p,current,0)==""?"已撤单":"撤单未成功"),5,17);
            T(602,830,listed>0?"换穿会自动撤下此件挂单。":"按灵石标价，成交后转入买家衣橱。",16,mute,450);
        }else T(602,797,current>0?"换色免费。换下后可在这里寄售。":"自带衣装可免费换穿。",17,mute,442);
        if(on||large==null)T(1188,803,on?"穿着中":"暂无试穿图",19,mute,235,1);
        else Btn(1067,765,243,62,listed>0?"撤单并换上":"换上这件",()=>
            Notice(world.WearRobe(p,current,shade)?"已换上 "+chosen.Title:"换装未成功"),4,19);
    }
}
