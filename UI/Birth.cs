using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    BirthPlan birth=new();
    BirthPlan? pendingBirth;
    void CustomizePerson(){
        var b=birth;
        int adult=world.I("adult");
        Modal("定制一人",$"炼气    入世 {adult} 岁    随身 {world.I("purse")} 灵石    未指定的项目在落地时生成");
        T(257,233,"姓名",19,ink,-1,0,true);
        Entry("born-name",b.Name,320,207,239,v=>b.Name=v,8).PlaceholderText="留空随机，最多八字";
        T(612,233,"性别",19,ink,-1,0,true);
        Btn(680,207,90,38,"随机",()=>b.Woman=null,b.Woman==null?1:0);
        Btn(778,207,90,38,"男",()=>b.Woman=false,b.Woman==false?1:0);
        Btn(876,207,90,38,"女",()=>b.Woman=true,b.Woman==true?1:0);
        Btn(1060,207,125,38,"重置全部",()=>{birth=new();sub=0;ResetFields();});
        Line(256,263,929,line);
        T(257,310,"灵根",19,ink,-1,0,true);
        Btn(320,283,90,38,"随机",()=>b.Roots=0,b.Roots==0?1:0);
        for(int i=0;i<5;i++){
            int bit=1<<i,x=422+i*66;
            bool active=(b.Roots&bit)!=0;
            bool hot=Hit(x,282,55,42,()=>b.Roots^=bit);
            var hue=i switch{
                0=>new Color("886020"),1=>new Color("2c6b48"),2=>new Color("21637d"),3=>red,_=>new Color("765339")
            };
            DrawCircle(new(x+27,303),20,active?hue:new Color(hue,hot?.16f:.055f),true,-1,true);
            DrawArc(new(x+27,303),20,0,Mathf.Tau,48,new Color(hue,active||hot?1:.65f),hot?2:1,true);
            if(active)DrawArc(new(x+27,303),16.5f,0,Mathf.Tau,48,new Color(white,.42f),1,true);
            T(x+27,310,RootText(bit),20,active?white:hue,41,1,true);
        }
        int roots=System.Numerics.BitOperations.PopCount((uint)b.Roots);
        T(1185,309,roots==0?"可多选，留空时随机生成灵根":$"{RootText(b.Roots)}  ·  {roots} 灵根    服丹筑基需 {world.I("pills"+roots)} 颗",17,roots==0?mute:jade,415,2);
        T(257,368,"志向",19,ink,-1,0,true);
        Btn(320,337,90,31,"随本心",()=>b.Goal=-1,b.Goal<0?1:0);
        for(int i=0;i<AspirationChoices.Length;i++){
            int g=(int)AspirationChoices[i];
            bool original=i<OriginalAspirationCount;
            int x=original?420+i*155:320+(i-OriginalAspirationCount)*144;
            Btn(x,original?337:372,original?145:137,31,Goals[g],()=>b.Goal=g,b.Goal==g?1:0,17);
        }
        Line(256,408,929,line);
        string error=world.CheckPlan(b);
        if(sub==1)BirthNature(b);
        else error=BirthPersonality(b,error);
        Line(256,709,929,line);
        int count=b.NatureIds.Length;
        string identity=(b.Name.Trim()==""?"姓名随机":b.Name.Trim())+"  ·  "+(b.Type<0?"人格随机":Hearts[b.Type])+"  ·  "+(b.Goal<0?"依本心择志":Goals[b.Goal]);
        T(257,748,identity,19,ink,468,0,true);
        string detail=count==0?"入世时随机选取 1 至 3 种相容的心性。":
            $"心性  {count} / 3    "+string.Join("、",b.NatureIds.Select(i=>World.Natures[i].Name))+$"    ·    合计 {world.NatureWeight}%";
        T(257,781,error==""?detail:error,16,error==""?jade:red,468);
        Btn(741,734,191,51,sub==1?"‹   人格与八维":count==0?"心性  ·  随机   ›":"心性  ·  "+count+" 项   ›",()=>{sub=1-sub;ResetFields();},sub==1?0:3,18);
        Btn(951,734,234,51,"选点投放   ›",()=>{
            if(world.CheckPlan(b) is {Length:>0} warning){Notice(warning);return;}
            Open(Page.Game);TogglePlacement();dropSize=1;pendingBirth=b;
        },1,20);
        if(new Rect2(951,734,234,51).HasPoint(pointer))Hint("选点投放","在草地或林地单击落地，镜头会自动跟随这位修士。");
    }
    void BirthNature(BirthPlan b){
        T(257,437,"心性",21,jade,-1,0,true);
        int count=b.NatureIds.Length;
        Btn(320,412,90,34,"随机",()=>b.NatureIds=[],count==0?1:0);
        T(432,436,$"人格 {100-world.NatureWeight}%  ·  心性合计 {world.NatureWeight}%",16,mute,221);
        string hint=(count==3?"已选满三项":"可选 1 至 3 种")+"，再点可取消。入世后可随经历转变。";
        Color tone=jade;
        for(int row=0;row<World.NatureGroups.Length;row++)
            T(257,480+row*35,World.NatureGroups[row],17,jade,111,0,true);
        for(int i=0;i<World.Natures.Length;i++){
            int n=i,x=375+i%6/2*275+i%2*130,y=458+i/6*35;
            var nature=World.Natures[i];
            bool chosen=b.NatureIds.Contains(i);
            int other=chosen?-1:World.ConflictWith(b.NatureIds,i);
            bool hot=new Rect2(x,y,125,31).HasPoint(pointer);
            if(chosen)Btn(x,y,125,31,nature.Name,()=>b.NatureIds=b.NatureIds.Where(id=>id!=n).ToArray(),1,17);
            else if(other<0&&count<3)Btn(x,y,125,31,nature.Name,()=>b.NatureIds=[..b.NatureIds,n],0,17);
            else{
                SoftBox(x+2,y,121,31,new Color(other>=0?red:mute,hot?.15f:.055f));
                T(x+62,y+21,nature.Name,17,mute,98,1);
                if(other>=0)T(x+11,y+21,"×",16,red);
            }
            if(!hot)continue;
            if(other>=0){
                hint=$"「{nature.Name}」与已选的「{World.Natures[other].Name}」矛盾，不能同选。";tone=red;
            }else{
                hint=nature.Name+"  ·  "+nature.Description;
                if(!chosen&&count==3)Hint("已选满三项","先点一项已选心性取消，再选「"+nature.Name+"」。");
            }
        }
        T(1185,437,hint,17,tone,524,2);
    }
    string BirthPersonality(BirthPlan b,string error){
        Fill(692,421,1,269,line);
        T(257,445,"人格",21,jade,-1,0,true);
        Btn(320,419,90,36,"随机",()=>b.Type=-1,b.Type<0?1:0);
        string talent=b.Type<0?"按 MBTI 十六型生成人格八维":BirthTalent(b.Type);
        for(int i=0;i<16;i++){
            int t=i,x=257+i%4*106,y=467+i/4*55;
            bool active=b.Type==t;
            bool hot=Hit(x,y,98,46,()=>b.Type=t);
            SoftBox(x+2,y+1,94,44,active?jade:hot?celadon:new Color(line,.25f),12);
            T(x+49,y+21,Hearts[i],18,active?white:ink,96,1,true);
            T(x+49,y+39,Types[i],14,active?white:mute,96,1);
            if(hot)talent=Hearts[i]+"  ·  "+BirthTalent(i);
        }
        T(671,444,talent,16,mute,249,2);
        T(711,445,"先天属性",21,jade,-1,0,true);
        Fill(711,464,474,87,celadon);
        T(727,497,"天道诞生",21,red,-1,0,true);
        T(1168,496,$"每境寿限增加 {world.I("heavenLife")} 年",18,jade,307,2);
        T(727,531,"投放时确定增寿年数，突破时不重复累加。",17,ink,443);
        T(711,588,"人格八维",21,jade,-1,0,true);
        T(1185,587,"可填 0 至 100，留空随人格生成",16,mute,314,2);
        if(new Rect2(711,566,474,32).HasPoint(pointer))HeartAxesHint();
        for(int i=0;i<8;i++){
            int n=i,x=711+i%4*121,y=605+i/4*47;
            T(x,y+26,qualities[i],16,mute);
            Entry("born-"+n,b.Values[i]<0?"":b.Values[i].ToString(),x+37,y,74,v=>{
                b.Values[n]=v==""?-1:int.TryParse(v,out int value)&&value>=0?value:101;
            },3,16);
            if(b.Values[i]>100){
                error=qualities[i]+"请填写 0 至 100 的整数，或留空让修士自行生成。";
                Fill(x+37,y+38,74,2,red);
            }
        }
        return error;
    }
    static string BirthTalent(int type){
        string stack=Stacks[type];
        return $"偏重{qualities[stack[0]-'0']}与{qualities[stack[1]-'0']}";
    }
}
