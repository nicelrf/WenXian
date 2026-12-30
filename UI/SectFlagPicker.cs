using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    const int FlagsPerPage=15;
    static readonly Lazy<SectFlags.Style[]> flagPickerOrder=new(()=>SectFlags.All.ToArray()
        .OrderBy(static f=>World.IdentityRoll(0,f.Id,0x46504943)).ToArray());
    static readonly Lazy<int[]> flagPickerPalettes=new(()=>flagPickerOrder.Value.Select(f=>f.Palette).Distinct().Order().ToArray());
    static readonly Lazy<int[]> flagPickerEmblems=new(()=>flagPickerOrder.Value.Select(f=>f.Emblem).Distinct().Order().ToArray());
    static readonly Color[] flagSwatches=SectFlags.Palettes.Select(p=>new Color(
        (float)(p.Field>>16)/255,((p.Field>>8)&255)/255f,(p.Field&255)/255f)).ToArray();
    Sect? flagTarget;
    int flagEmblem,flagPalette,flagDraft,flagReturnIndex,flagReturnSub;
    Page flagOrigin;
    SectFlags.Style[] flagRows=[];

    void OpenSectFlags(Sect sect){
        flagTarget=sect;flagOrigin=view;flagReturnIndex=index;flagReturnSub=sub;
        flagDraft=world.SectFlag(sect);
        Open(Page.SectFlags);
        SetFlagFilters(-1,-1);
    }
    void CloseSectFlags(){
        flagTarget=null;flagRows=[];
        if(flagOrigin==Page.Compound&&!world.Sects.ContainsKey(compoundSite)){Open(Page.Sects);return;}
        Open(flagOrigin);index=flagReturnIndex;sub=flagReturnSub;
    }
    void SetFlagFilters(int emblem,int palette){
        flagEmblem=emblem;flagPalette=palette;
        flagRows=flagPickerOrder.Value.Where(f=>(emblem<0||emblem==f.Emblem)&&(palette<0||palette==f.Palette)).ToArray();
        index=0;
    }
    void SectFlagImage(int id,float center,float bottom,float scale){
        float width=flagSprite.Size.X*scale,height=flagSprite.Size.Y*scale;
        DrawTextureRect(SectFlagTexture(id),new(center-width/2,bottom-height,width,height),false);
    }
    void SectFlagPage(){
        var s=flagTarget;
        if(s==null||world.Sects.GetValueOrDefault(s.Site)!=s){
            Modal("更换宗旗","此宗门已不复存在",112,55,1216,790);
            return;
        }
        Modal("更换宗旗",s.Name,112,55,1216,790);
        T(151,186,"主纹",17,jade,70,0,true);
        var emblems=flagPickerEmblems.Value;
        for(int cell=0;cell<=emblems.Length;cell++){
            int choice=cell==0?-1:emblems[cell-1];
            float x=225+(cell%11)*96,y=171+(cell/11)*31;
            string label=choice<0?"全部主纹":SectFlags.Emblems[choice].Name;
            Btn(x,y,90,27,label,()=>SetFlagFilters(choice,flagPalette),flagEmblem==choice?1:0,15);
        }
        T(151,303,"配色",17,jade,70,0,true);
        Btn(225,284,90,31,"全部配色",()=>SetFlagFilters(flagEmblem,-1),flagPalette<0?1:0,15);
        int colourSlot=0;
        foreach(int i in flagPickerPalettes.Value){
            int choice=i;
            var palette=SectFlags.Palettes[i];
            float x=322+colourSlot++*86;
            Btn(x,284,81,31,palette.Name,()=>SetFlagFilters(flagEmblem,choice),flagPalette==choice?1:0,15);
            Fill(x+9,310,63,2,flagSwatches[i]);
        }
        Line(150,333,1138,line);

        int currentFlag=world.SectFlag(s);
        Pager(flagRows.Length,FlagsPerPage,566,754);
        int offset=index*FlagsPerPage;
        for(int slot=0;slot<FlagsPerPage&&offset+slot<flagRows.Length;slot++){
            var flag=flagRows[offset+slot];
            var palette=SectFlags.Palettes[flag.Palette];
            int id=flag.Id;
            float x=151+(slot%5)*169,y=354+(slot/5)*125;
            bool hot=Hit(x,y,155,113,()=>flagDraft=id);
            bool picked=id==flagDraft;
            Fill(x,y,155,113,new Color(jade,picked?.15f:hot?.10f:.047f));
            Border(x,y,155,113,picked?jade:line,picked?2:1);
            SectFlagImage(id,x+77,y+76,1.28f);
            string label=flagEmblem>=0&&flagPalette>=0?SectFlags.Grounds[flag.Ground]+" · "+SectFlags.Borders[flag.Trim]:
                palette.Name+" · "+SectFlags.Emblems[flag.Emblem].Name;
            T(x+77,y+98,label,15,ink,145,1);
            if(id==currentFlag)T(x+144,y+19,"现用",12,jade,42,2);
        }
        if(flagRows.Length==0)T(574,513,"这组筛选暂无旗式",19,mute,755,1);
        T(151,781,$"共 {flagRows.Length:N0} 款",16,mute,220);

        ArchiveNight(1011,354,276,437);
        SealText(1149,399,"旗面预览",23,jade,247,1);
        SectFlagImage(flagDraft,1149,613,3.48f);
        var draft=SectFlags.Decode(flagDraft);
        T(1149,647,SectFlags.Describe(draft),17,ink,250,1,true);
        T(1149,675,SectFlags.Borders[draft.Trim],15,mute,240,1);
        if(flagDraft!=currentFlag)Btn(1036,717,226,45,"确认更换",()=>{
            if(!world.ChangeSectFlag(s,flagDraft)){Notice("这面宗旗无法更换");return;}
            CloseSectFlags();Notice(s.Name+"已更换宗旗");
        },5,20);
        else T(1149,745,"当前宗旗",17,mute,230,1);
    }
}
