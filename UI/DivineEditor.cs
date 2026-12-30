using System.Globalization;
using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;
public partial class Main {
    static readonly string[] divineTitles=["修为与寿元","人格与志向","心性","人际关系"];
    static readonly string[] divineIcons=["灵根","识海","近况","关系"];
    static readonly string[] divineAspirationNames=AspirationChoices.Select(goal=>Goals[(int)goal]).ToArray();
    readonly Dictionary<string,string> divineFields=[];
    string divineFilter="",divineMessage="";
    bool divineDirty,divineSuccess;
    int divinePage,divineId,divinePeer;
    int divineRank,divineRoots,divineType,divineGoal;
    Discipline divinePath;
    bool divineDisabled;
    int[] divineHearts=[];
    Actor DivineSubject=>world.Get(divineId)!;
    void OpenDivine(Actor p){
        Open(Page.Divine);
        divineId=p.Id;
        divinePeer=p.Links.Keys.FirstOrDefault(id=>p.KnowsPerson(id)&&world.Get(id)!=null&&id!=p.Id);
        if(divinePeer==0)divinePeer=world.People.FirstOrDefault(a=>a!=p)?.Id??0;
        DivineSection(0);
    }
    void DivineSection(int n){
        divinePage=n;divineFilter="";index=0;
        LoadDivineFields();
    }
    void LoadDivineFields(){
        ResetFields();divineChoices=null;divineFields.Clear();divineDirty=divineSuccess=false;divineMessage="";
        void Set(string key,object value)=>divineFields[key]=value.ToString()!;
        var p=DivineSubject;
        switch(divinePage){
            case 0:
                Set("姓名",p.Name);Set("余寿","");Set("修为",p.Xp.ToString("0.###"));Set("灵力","");Set("体力","");
                divineRank=p.Rank;divineRoots=p.Roots;divinePath=p.Path;divineDisabled=p.DisabledByWound;break;
            case 1:
                divineType=p.Type;divineGoal=p.Goal;
                Set("心情",p.Mood);Set("压力",p.Stress.ToString("0.###"));Set("心魔",p.Demon);
                for(int i=0;i<8;i++)Set(Dims[i],p.Values[i]);
                break;
            case 2:divineHearts=p.NatureIds;break;
            case 3:
                if(world.Get(divinePeer) is not {} peer)break;
                Set("好感",p.Affinity(peer.Id));Set("信任",p.Links.GetValueOrDefault(peer.Id)?.Trust??0);
                Set("对方好感",peer.Affinity(p.Id));Set("对方信任",peer.Links.GetValueOrDefault(p.Id)?.Trust??0);break;
        }
    }
    void DivineError(string text){divineMessage=text;divineSuccess=false;}
    void DivineChanged(){divineDirty=true;DivineError("");}
    void LeaveDivine(Action go){
        if(divineDirty)Ask("本页有尚未应用的修改。放弃这些改动并离开？",go);
        else go();
    }
    void DivineCommit(string question,Func<string> apply,bool separate=false){
        if(separate&&divineDirty){DivineError("请先应用本页修改，或点「重置本页」再执行这项操作。");return;}
        Ask(question,()=>{
            string error=apply();
            if(error!=""){DivineError(error);return;}
            LoadDivineFields();divineMessage="已应用。世界仍暂停，回到地图后可存档。";divineSuccess=true;
        });
    }
    void ApplyDivine(){
        string Raw(string key)=>divineFields[key].Trim();
        int Num(string key)=>int.TryParse(Raw(key),out int n)?n:throw new FormatException(key+"请输入整数");
        int? Maybe(string k)=>Raw(k)==""?null:Num(k);
        double Real(string k)=>double.TryParse(Raw(k),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:throw new FormatException(k+"请输入数字");
        double? Optional(string k)=>Raw(k)==""?null:Real(k);
        var p=DivineSubject;
        try{
            switch(divinePage){
                case 0:
                    var vital=new DivineVital(Raw("姓名"),divineRoots,divineRank,divinePath,
                        divineRank==p.Rank&&Raw("修为")==p.Xp.ToString("0.###")?p.Xp:Real("修为"),
                        Maybe("余寿"),Optional("灵力"),Optional("体力"),divineDisabled);
                    string life=vital.Years is {} years?$"余寿重设为 {years} 年。":vital.Rank>p.Rank?"按新境界重算寿元。":"";
                    DivineCommit($"改定{p.Name}的命数？将为{RootText(divineRoots)}灵根、{Ranks[divineRank]}{(divineRank>0?World.PathName(divinePath):"")}。"+life+
                        (p.Rank!=divineRank||p.Path!=divinePath?"不适用的功法和灵契暂时封存，装备收回行囊。与新境界或修途冲突的行动会结束。":""),
                        ()=>world.EditVital(p,vital));break;
                case 1:
                    var mind=new DivineMind(divineType,divineGoal,Num("心情"),Raw("压力")==p.Stress.ToString("0.###")?p.Stress:Real("压力"),Num("心魔"),Dims.Select(Num).ToArray());
                    DivineCommit($"将{p.Name}的人格改为 {Types[divineType]}，志向为{Goals[divineGoal]}，并应用八维和心境修改？",()=>world.EditMind(p,mind));break;
                case 2:DivineCommit($"将{p.Name}的心性改为「{string.Join("、",divineHearts.Select(id=>World.Natures[id].Name))}」？以往经历保留。",()=>world.EditNatures(p,divineHearts));break;
                case 3:
                    if(world.Get(divinePeer) is not {} q)return;
                    var bond=new DivineBond(Num("好感"),Num("信任"),Num("对方好感"),Num("对方信任"));
                    DivineCommit($"调整{p.Name}与{q.Name}的交情？双方须已当面交谈。将分别调整两人的好感与信任。",()=>world.EditBond(p,q,bond));break;
            }
        }catch(FormatException ex){DivineError(ex.Message);}
    }
    LineEdit DivineInput(string key,int x,int y,int w,int label=80,string empty="",int len=18){
        if(label>0)T(x,y+26,key,18,ink,label-4);
        var field=Entry("divine/"+key,divineFields[key],x+label,y,w-label,v=>{divineFields[key]=v;DivineChanged();},len,17);
        field.PlaceholderText=empty;
        return field;
    }
    void DivinePick(int x,int y,int width,string title,string[] names,int chosen,Action<int> select,int label=86,int columns=0,int height=41){
        if(title!="")T(x,y+27,title,18,ink,label-3);
        if(columns==0)columns=names.Length;
        int step=(width-label+8)/columns;
        for(int i=0;i<names.Length;i++){
            int id=i;
            Btn(x+label+i%columns*step,y+i/columns*(height+7),step-8,height,names[i],()=>{
                if(id==chosen)return;
                select(id);DivineChanged();
            },chosen==i?1:0,17);
        }
    }
    void DivineHeading(int x,int y,string title,string tip,int w=1140){
        T(x,y,title,24,jade,w,0,true);
        T(x,y+31,tip,16,mute,w);
    }
    void DrawDivine(){
        var p=DivineSubject;
        Modal("自定义信息",$"{p.Name}  ·  {world.RealmName(p)}  ·  {p.Age(world.Tick)} 岁  ·  {world.Place(p.Site)}     世界已暂停，确认后立即生效。",64,37,1312,826);
        for(int i=0;i<divineTitles.Length;i++){
            int slot=i;
            ArchiveTab(158+i*284,155,270,54,divineTitles[i],()=>{if(divinePage!=slot)LeaveDivine(()=>DivineSection(slot));},divinePage==i,20,divineIcons[i]);
        }
        bool ready=true;
        switch(divinePage){
            case 0:DrawDivineVital(p);break;
            case 1:DrawDivineMind(p);break;
            case 2:DrawDivineHearts(p);break;
            case 3:ready=DrawDivineBonds(p);break;
        }
        Line(104,770,1232,line);
        string note=divineMessage!=""?divineMessage:
            divineDirty?"本页有修改，应用后即时生效。":"只有确认后才会修改当前世界。";
        T(113,817,note,18,divineMessage!=""&&!divineSuccess?red:jade,832);
        if(ready){
            Btn(966,788,159,47,"重置本页",LoadDivineFields);
            Btn(1142,788,194,47,"应用本页修改",ApplyDivine,1,18);
        }
    }
    void DrawDivineVital(Actor p){
        DivineHeading(120,258,"姓名与根骨",$"现为{RootText(p.Roots)}灵根，余寿约 {p.Left(world.Tick):N0} 年。保留空白可沿用原有寿限，升境按新境界重算。");
        DivineInput("姓名",120,318,305,76,len:8);DivineInput("余寿",501,318,335,80,"年 · 可留空");
        DivinePick(909,317,394,"旧患",["完好",p.Disability?.Title??"经脉受损"],divineDisabled?1:0,i=>divineDisabled=i==1);
        T(120,409,"灵根",18,ink);
        for(int i=0;i<5;i++){
            int bit=1<<i;
            Btn(196+i*104,381,95,42,"金木水火土"[i].ToString(),()=>{divineRoots^=bit;DivineChanged();},(divineRoots&bit)!=0?1:0,18);
        }
        T(744,410,"可多选，至少保留一种灵根。",17,mute);
        Line(120,449,1184,line);
        DivineHeading(120,489,"境界与修途","改换境界或修途会封存不适用的功法与灵契。重新满足条件时恢复。灵力和行路体力按上限百分比填写。");
        DivinePick(120,548,630,"境界",Ranks,divineRank,id=>{
            divineRank=id;divineFields["修为"]="0";divinePath=id==0?Discipline.None:divinePath!=Discipline.None?divinePath:p.Path!=Discipline.None?p.Path:p.PlannedPath!=Discipline.None?p.PlannedPath:Discipline.Spell;
            ResetFields();
        },76);
        if(divineRank>0)DivinePick(802,548,500,"修途",["法修","灵修","体修"],(int)divinePath-1,i=>divinePath=(Discipline)(i+1));
        else T(820,576,"炼气尚未择道，筑基后可选修途。",17,mute);
        DivineInput("修为",120,617,319,76);DivineInput("灵力",521,617,313,78,"0 到 100 %");DivineInput("体力",929,617,370,78,"0 到 100 %");
        T(196,688,$"上限 {world.Need(new Actor{Rank=divineRank}):N0}",16,mute);
        T(599,688,$"当前 {p.Spirit:N1} / {world.Stats(p).Spirit:N1}",16,mute,310);
        T(1007,688,$"当前 {(1-p.Fatigue)*100:0.#} %",16,mute);
        T(120,732,"灵力留空时，改变境界或修途会补满灵力，其他情况保留当前值。",16,jade);
        Btn(1142,707,157,40,"令其寿尽",()=>{
            if(divineDirty){DivineError("请先应用修改或重置本页，再决定是否令其寿尽。");return;}
            Ask("令"+p.Name+"立即寿尽？"+(p.Star?"此人已收藏，身故后将收入传记。":"此人未收藏，身故后不会立传。"),()=>{
                world.Die(p,"天命既终");selected=following=0;Open(Page.Game);
                if(p.Star){storyId=p.Id;Open(Page.Story);}else Notice("已身故，未收藏者不另立传");
            });
        },2,17);
    }
    void DrawDivineMind(Actor p){
        DivineHeading(120,250,"人格与八维","选择人格会按此人的个体差异重填八维，可继续逐项调整。每一维可填 0 到 100。");
        DivinePick(120,302,1185,"人格",Types,divineType,id=>{
            divineType=id;int[] values=World.DivineAxes(world.Seed,p.Id,id);
            for(int i=0;i<8;i++)divineFields[Dims[i]]=values[i].ToString();
            ResetFields();
        },81,8,38);
        for(int i=0;i<8;i++)DivineInput(Dims[i],202+i*138,403,124,34);
        DivinePick(120,465,1185,"当前志向",divineAspirationNames,Array.IndexOf(AspirationChoices,(Aspiration)divineGoal),
            i=>divineGoal=(int)AspirationChoices[i],81,6,34);
        T(120,565,"先天属性",18,ink);
        T(220,565,InbornName(p),19,red,115,0,true);
        T(350,565,p.OriginEffect,18,ink,885);
        T(220,606,"先天属性随出身确定，更改人格或心性不会改变出身。",16,mute);
        DivineInput("心情",120,647,305,81);DivineInput("压力",513,647,306,81);DivineInput("心魔",902,647,309,81);
        T(201,717,"−100 到 100",16,mute);T(594,717,"0 到 100",16,mute);T(983,717,"0 到 10 层",16,mute);
    }
    void DrawDivineHearts(Actor p){
        DivineHeading(120,248,"心性取舍","可选一至三项。深绿为已选，浅红为相冲。悬停查看取舍影响。当前心性为"+p.Temper.Name+"。");
        for(int row=0;row<7;row++){
            int y=304+row*63;
            T(122,y+30,World.NatureGroups[row],18,ink);
            for(int col=0;col<6;col++){
                int n=row*6+col,x=247+col*178;
                var nature=World.Natures[n];int conflict=World.ConflictWith(divineHearts,n);
                bool active=divineHearts.Contains(n);
                Btn(x,y,165,44,nature.Name,()=>{
                    if(active)divineHearts=divineHearts.Except([n]).ToArray();
                    else if(conflict>=0){DivineError(nature.Name+"与"+World.Natures[conflict].Name+"相冲。");return;}
                    else if(divineHearts.Length==3){DivineError("已选三项，请先取消其中一项。");return;}
                    else divineHearts=[..divineHearts,n];
                    DivineChanged();
                },active?1:0,18);
                if(conflict>=0&&!active)SoftBox(x+4,y+2,157,40,new Color(red,.14f),19);
                if(new Rect2(x,y,165,44).HasPoint(pointer))Hint(nature.Name,nature.Description+(conflict>=0?"  与「"+World.Natures[conflict].Name+"」相冲。":""));
            }
        }
    }
}
