using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Isolated --capture only. Sample the same poses, mesh and shader as combat.
    static readonly string[] SpellNames=["凝霜指","挑月诀","弹星诀","托灯式","合炉印","引霆诀","合峰印","分云式","覆鼎印","斜落式"];
    bool spellFilm;
    void SpellSealProbe(){
        try{
            int f=captureFrame++;
            if(f==0){
                FieldStage(418);ResetFields();Engine.MaxFps=0;
                spellFilm=OS.GetCmdlineUserArgs().Contains("--film");
                for(int r=8;r<16;r++)for(int i=1;i<=Actor.SpellForms;i++)for(int ticks=3;ticks<=8;ticks++){
                    var s=new SkillCast{Start=1,Release=1+ticks};
                    int start=((r-8)*Actor.SpellForms+i-1)*24;
                    if(SpellSeals.Pose(r,i,CastPose(s,1),0,false).X!=start||
                       SpellSeals.Pose(r,i,CastPose(s,s.Release),0,false).X!=start+15||
                       SpellSeals.Pose(r,i,CastPose(s,s.Release+3),0,false).X!=start+23)
                        throw new Exception("法诀衔接时序错误");
                }
            }else{
                if(batch.PeopleSubmitted!=10)throw new Exception("法修人数 "+batch.PeopleSubmitted);
                Snapshot($"seal-{f-1:000}");
                if(f==(spellFilm?144:5)){
                    GD.Print("SPELL SEALS COMPLETE ",f);running=false;GetTree().Quit();return;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SPELL SEALS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawSpellSeals(){
        floor.Visible=false;EnsureWardrobe();
        int f=captureFrame-1;
        float t=spellFilm?f%72/71f:f switch{0=>.30f,1=>7f/15,2=>.38f,_=>7f/15};
        bool old=spellFilm?f>=72:f>=2,grouped=!spellFilm&&f==4;
        Fill(0,0,1440,900,new Color("112b2e"));
        T(42,62,"问仙　／　法修十诀",34,gold,-1,0,true);
        T(1390,60,grouped?"远景合批":old?"暮年修士":"成年修士",24,white,440,2);
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<10;i++){
            int x=30+277*(i%5),y=100+388*(i/5);
            V foot=new(x+136,y+279);
            bool lady=(i%2==1)^old;
            var look=lady?new Attire('D',68,i%5,'D'):new Attire('C',27,i%5,'C');
            batch.Flush();
            Fill(x,y,269,374,new Color(i%2==0?"e5e5d7":"d1ddd0"));
            T(x+134,y+337,$"{i+1:00}　{SpellNames[i]}",25,ink,247,1,true);
            batch.Draw(art.Shade,foot,grouped?.52f:2.18f,new Color("192e2e55"));batch.Flush();
            float angle=Mathf.Pi-(i is 6 or 7 or 9?.19f:.8f);
            if(spellFilm)angle+=(t-.45f)*.39f;
            if(grouped){Sky.CastSpell(look,3,i+1,foot,1.2f,angle,false,t,batch,1);continue;}
            Sky.CastSpell(look,old?3:2,i+1,foot,6.55f,angle,false,t);
            Sky.Submit(batch);
        }
        if(grouped)Sky.FinishGroups();
        batch.Flush();
    }
}