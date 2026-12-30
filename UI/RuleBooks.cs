using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void RuleBookDirectory(){
        Pager(ruleBooks.Count,SettingsPerPage,846,677);
        int top=194;
        foreach(var book in ruleBooks.Skip(index*SettingsPerPage).Take(SettingsPerPage)){
            bool changed=editedLawFields.Any(id=>lawFields[id].Book==book);
            bool hot=Hit(356,top,385,76,()=>FocusLawRules(book,null));
            if(hot||changed)Fill(356,top,970,75,hot?new Color(celadon,.68f):new Color("f4e9cc"));
            if(changed)Fill(356,top+3,4,69,new Color("ba8742"));
            T(372,top+31,"《"+book.Name+"》",21,hot?jade:ink,240,0,true);
            T(734,top+30,book.Category,16,jade,118,2);
            T(380,top+59,$"第{book.Id+1}卷  ·  {book.Lineage[0].Name}所创  ·  在世 {book.Holders} 人",16,mute,365);
            int x=763;
            foreach(var skill in book.Skills){
                string name=World.SkillName(skill);
                if(SkillRules.For(skill).All.Length>0)
                    Btn(x,top+20,94,38,name,()=>FocusLawRules(book,skill),0,16);
                else T(x+47,top+46,name,16,mute,92,1);
                x+=101;
            }
            Btn(1186,top+20,135,38,"本门数值",()=>FocusLawRules(book,null),1,16);
            Line(357,top+75,966,line);top+=76;
        }
    }
}
