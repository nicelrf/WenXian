using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    readonly ProfileArt profileArt=new();
    public override void _ExitTree(){
        DisposePaving();DisposeWildArt();
        foreach(var preview in slotPreviews.Values)preview.Image.Dispose();
        profileArt.Dispose();
    }

    // Frame-indexed reference sheets need deterministic pictures. Navigation
    // and long-running play tests exercise the same path as normal gameplay.
    bool BackgroundPortraits=>capture.Length==0||command is "map-visit" or "play" or "century";
    Texture2D? PortraitFor(Actor p,bool large,out bool loading)=>
        profileArt.Resolve(ProfileLook.For(world,p),large,BackgroundPortraits,out loading);
    Texture2D? RelationPortrait(int id,bool large=false){
        if(world.Get(id) is {} living)return PortraitFor(living,large,out _);
        return world.Past.TryGetValue(id,out var dead)&&ProfileLook.Memorial(world,dead) is {} look?
            profileArt.Resolve(look,large,BackgroundPortraits,out _):null;
    }
    // Crop only the lower edge to fit the row. Portrait visibility never grants access to a biography.
    void RelationFace(int id,int x,int y,int w,int h){
        if(RelationPortrait(id,w>150) is not {} image)return;
        float width=image.GetWidth();
        DrawTextureRectRegion(image,new(x,y,w,h),new(0,0,width,width*h/w));
    }
    void DrawProfilePicture(Texture2D? image,int x,int y,int w,bool hot=false){
        int h=w*4/3;
        Fill(x,y,w,h,paperInset);
        if(image!=null)DrawTextureRect(image,new Rect2(x,y,w,h),false);
        if(hot)Border(x-1,y-1,w+2,h+2,jade);
    }
    // Preserve the full portrait’s proportions and clip the lower robe at the divider.
    void IllustratedIdentity(Actor p,Texture2D? image,bool missing){
        const int x=966;
        bool portraitHot=!missing&&Hit(1196,72,208,208,()=>{view=Page.Picture;toastLife=0;});
        if(image!=null){
            var size=image.GetSize();
            const float w=208,h=207;
            DrawTextureRectRegion(image,new(1196,72,w,h),new(0,0,size.X,h*size.X/w));
        }else if(missing)T(1298,161,"暂无立绘",16,mute,174,1);
        if(portraitHot)Hint("查看全幅",p.Name+"  ·  点击放大立绘");
        CloseMark(1353,36,53,44,CloseProfile);
        int fs=p.Name.Length<=6?32:27;
        T(x,73,p.Name,fs,ink,266,0,true);
        string path=p.Child?"幼年":p.Rank>0?World.PathName(p.Path):world.MemberOf(p)==null?"散修":"门人";
        if(ProfileHover(x,39,239,43))ProfileNote(p.Name+" · "+(world.Woman(p.Id)?"女":"男"),world.RealmName(p),world.MemberOf(p) is {} sect?sect.Name+"  ·  "+world.PositionInSect(p):p.OriginTrait==""?"生于此界":p.OriginTrait);
        T(x,104,world.RealmName(p)+"  ·  "+path,19,ink,229,0,true);
        T(x,133,RootText(p.Roots)+"灵根",16,jade,225,0,true);
        if(ProfileHover(x,80,230,31))ProfileNote("境界 · "+world.RealmName(p),p.Child?"成年后才可冲关。":CultivationGoal(p));
        if(ProfileHover(x,112,230,28))ProfileNote(RootText(p.Roots)+"灵根",$"灵根修行倍率  × {world.Apt(p):0.###}");
        T(x,164,$"{p.Age(world.Tick)} 岁     余寿 {p.Left(world.Tick)} 年",17,p.LifeShare(world.Tick)>=.7?red:ink,224,0,true);
        if(ProfileHover(x,142,218,34))ProfileNote("寿元","寿限至"+Date(p.End)+"。","晋境后重新计算余寿。");
        bool heart=Hit(x,184,208,42,SeeTraits);
        T(x,198,"MBTI  "+Types[p.Type]+"  ·  "+Hearts[p.Type],15,heart?jade:mute,208);
        T(x,219,"心性  "+p.Temper.Name+"  ›",16,heart?jade:ink,208);
        if(heart)ProfileNote("人格  ·  "+Hearts[p.Type]+"  "+Types[p.Type],
            $"偏好  人格{100-world.NatureWeight}% · 心性{world.NatureWeight}%\n心性    "+p.Temper.Name+"\n"+
            "先天属性    "+InbornName(p)+"\n"+p.OriginEffect,
            "点击查看人格八维与心性变迁");
        bool tracked=following==p.Id;
        JadeAction(966,77,"全景",tracked?"跟随中":"跟随",()=>ToggleFollow(p),tracked);
        JadeAction(1043,76,"收藏",p.Star?"已收藏":"收藏",()=>{world.Star(p);Notice(p.Star?"已收藏，身故时将为其立传":"已取消收藏");},p.Star);
        JadeAction(1119,77,"识海","识海",SeeMind,false);
        JadeXP(p);
    }
    void JadeAction(int x,int width,string icon,string text,Action run,bool on){
        bool hot=Hit(x,228,width,39,run);
        if(hot)Fill(x,228,width,39,celadon);
        if(on)Fill(x+9,265,width-18,2,jade);
        Emblem(icon,x+12,247,18,jade);
        T(x+width/2+10,253,text,16,hot||on?jade:ink,width-21,1,true);
    }
    void JadeXP(Actor p){
        Line(966,280,430,line);
        string coins=p.Stones>=100000000?$"{p.Stones/1e8:0.#}亿":p.Stones>=100000?$"{p.Stones/1e4:0.#}万":$"{p.Stones:N0}";
        Emblem("灵石",974,297,18,jade);T(987,304,coins,16,ink,74,0,true);
        if(ProfileHover(955,283,106,30))ProfileNote("灵石",$"共 {p.Stones:N0} 枚，可用 {p.Available:N0} 枚。");
        if(!p.Child){
            bool stats=Hit(1062,283,83,30,()=>{part=part==7?0:7;index=0;});
            Rhombus(1062,298,2.7f,jade);
            T(1105,304,part==7?"近况":p.Rank==0?"属性择道":"属性",15,stats||part==7?jade:ink,82,1);
            Rhombus(1147,298,2.7f,jade);
            string amount=p.Rank>=4?"已至顶境":$"{p.Xp:#,0.#} / {world.Need(p):N0}";
            if(Measure(amount,15)>196)amount=$"{p.Xp/Math.Max(1,world.Need(p)):0.###%}";
            T(1164,304,"修为",15,mute);T(1391,304,amount,15,jade,193,2);
            if(ProfileHover(1153,283,249,32))ProfileNote("修为 · "+world.RealmName(p),$"当前 {p.Xp:N1} 点修为。"+CultivationGoal(p),"每个刻度对应一个小境界。");
            Fill(1153,311,249,3,line);
            float progress=p.Rank>=4?1:Math.Clamp((float)(p.Xp/Math.Max(1,world.Need(p))),0,1);
            if(progress>0)Fill(1153,311,249*progress,3,jade);
            int steps=World.StageCount(p.Rank);
            for(int i=1;i<steps;i++)Fill(1153+249*i/steps,310,2,5,page);
        }else T(1231,304,world.ChildhoodDetail(p),15,mute,330,1);
    }
    void PicturePage(){
        Hit(ViewLeft,ViewTop,displayBounds.Size.X,displayBounds.Size.Y,Back);
        if(world.Get(selected) is not {} p)return;
        var image=PortraitFor(p,true,out bool loading);
        Panel(432,46,576,808,true);
        T(450,91,p.Name,p.Name.Length>6?21:26,ink,172,0,true);
        T(746,89,$"{p.Age(world.Tick)} 岁 · {world.RealmName(p)}",15,mute,120,2);
        Btn(756,62,92,36,"衣橱",()=>OpenWardrobe(p),4);
        Btn(864,62,125,36,"返回  ·  Esc",Back,5);
        DrawProfilePicture(image,449,111,543);
        if(image==null&&!loading)T(720,470,"暂无立绘",20,ink,320,1);
    }
}
