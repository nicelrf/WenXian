using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;
public partial class Main {
    (int id,string name)[]? divineChoices;
    // Only the eight visible rows get buttons. Names need not be unique.
    void DivineList(string title,IEnumerable<(int id,string name)> source,int selectedId,Action<int> change){
        const int per=8;
        Fill(102,229,325,519,celadon);
        T(121,266,title,21,jade,288,0,true);
        var search=Entry("divineSearch",divineFilter,118,281,293,v=>{divineFilter=v;divineChoices=null;index=0;},22,16);
        search.PlaceholderText="搜名称或编号";
        string query=divineFilter.Trim();
        var choices=divineChoices??=source.Where(c=>query.Length==0||c.name.Contains(query,StringComparison.OrdinalIgnoreCase)||c.id.ToString()==query).ToArray();
        index=Math.Clamp(index,0,Math.Max(0,(choices.Length-1)/per));
        int y=333;
        foreach(var c in choices.Skip(index*per).Take(per)){
            Btn(118,y,293,38,c.name,()=>{
                if(selectedId!=c.id)LeaveDivine(()=>{change(c.id);LoadDivineFields();});
            },selectedId==c.id?1:0,16);y+=44;
        }
        if(choices.Length==0)T(129,370,"没有符合条件的对象",16,mute);
        if(index>0)Btn(118,690,74,36,"上页",()=>index--);
        T(264,716,$"{(choices.Length==0?0:index+1)} / {(choices.Length+per-1)/per}",16,jade,113,1);
        if((index+1)*per<choices.Length)Btn(337,690,74,36,"下页",()=>index++);
    }
    bool DrawDivineBonds(Actor p){
        if(world.People.Count<2){DivineHeading(125,268,"尚无他人","与另一位修士当面交谈相识后，可调整双向关系。");return false;}
        DivineList("选择另一位修士",world.People.Where(a=>a!=p).Select(a=>(a.Id,$"{a.Name}  ·  {Ranks[a.Rank]}  ·  {a.Id}")),divinePeer,id=>divinePeer=id);
        if(world.Get(divinePeer) is not {} q)return false;
        var kind=p.Teacher==q.Id?"师父":q.Teacher==p.Id?"弟子":p.Family?.Mate==q.Id?"道侣":world.Related(p.Id,q.Id)?"亲族":
            world.IsCloseFriend(p,q.Id)?"挚友":p.Beloved==q.Id?"倾慕之人":p.KnowsPerson(q.Id)?"相识":p.Heard?.ContainsKey(q.Id)==true?"听说过":"尚未相识";
        if(!p.KnowsPerson(q.Id)||!q.KnowsPerson(p.Id)){
            DivineHeading(468,260,p.Name+" 与 "+q.Name+"    ·    "+kind,
                $"{world.RealmName(q)}  ·  {q.Age(world.Tick)} 岁  ·  {world.Place(q.Site)}",850);
            DivineHeading(468,360,"尚未当面相识","两人当面交谈后，才能调整好感、信任，或指定师承与姻缘。",842);
            T(470,445,"可附身其中一人，走近对方后按 J 交往。",17,mute,820);
            if(p.Teacher==q.Id||q.Teacher==p.Id)Tie(469,518,"解除师承",DivineTie.Unbind);
            if(p.Beloved==q.Id)Tie(683,518,"放下倾慕",DivineTie.ClearAdmiration);
            if(p.Family?.Mate==q.Id)Tie(897,518,"解除姻缘",DivineTie.Unpair);
            return false;
        }
        DivineHeading(468,260,p.Name+" 与 "+q.Name+"    ·    "+kind,$"{world.RealmName(q)}  ·  {q.Age(world.Tick)} 岁  ·  {world.Place(q.Site)}  ·  好感、信任可各自填写 −100 至 100。",850);
        T(470,349,p.Name+" → "+q.Name,18,ink,315);
        DivineInput("好感",803,323,227,92);DivineInput("信任",1065,323,233,92);
        T(470,417,q.Name+" → "+p.Name,18,ink,315);
        DivineInput("对方好感",803,391,227,92);DivineInput("对方信任",1065,391,233,92);
        Line(468,475,852,line);
        DivineHeading(468,518,"指定关系","下列操作单独确认。维持亲缘约束，已有子嗣的道侣保留双亲关系。",842);
        void Tie(int x,int y,string verb,DivineTie action){
            Btn(x,y,198,44,verb,()=>DivineCommit($"{p.Name}对{q.Name}执行「{verb}」？本次干预将记入生平。",()=>world.EditTie(p,q,action),true));
        }
        Tie(469,584,"拜对方为师",DivineTie.Study);Tie(683,584,"收对方为徒",DivineTie.Teach);Tie(897,584,"解除师承",DivineTie.Unbind);
        Tie(469,648,"倾慕对方",DivineTie.Admire);Tie(683,648,"放下倾慕",DivineTie.ClearAdmiration);
        Tie(897,648,"结为道侣",DivineTie.Pair);Tie(1111,648,"解除姻缘",DivineTie.Unpair);
        T(470,735,"单独调整好感或信任，不会自动缔结婚约，也不会抹去原有恩怨。",16,mute);
        return true;
    }
}
