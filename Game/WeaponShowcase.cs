using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // The catalogue uses the same 3D meshes, weapon sockets and
    // hit logic as the map. It never equips an item or challenges a real NPC.
    Pattern? demonstration;
    double demonstrationTime;
    float poseRate=1;
    bool posePaused,poseWest,posePlain;
    int poseAngle;
    float orbitAngle;
    float PracticeAngle=>poseAngle switch{1=>0,2=>-.62f,3=>.82f,4=>orbitAngle,_=>.33f};
    int trialTool=-1;
    // At the practice camera's scale the two centres are 60 steps apart.
    const double BowTrialSteps=60;
    const double TrialReady=.14;
    // The buttons address authored keys. Playback converts to real seconds
    // and back so a pause, single-step or rate change cannot move the weapon.
    static double PracticeClock(int style,double t,bool seconds,Pattern? item){
        if(style==Armory.Bow){
            var bow=BowSpec.For(item!);
            double release=TrialReady+bow.Seconds;
            double impact=release+BowTrialSteps/(bow.Speed*World.TickRate);
            ReadOnlySpan<double> poses=[0,.22,.50,.62,.82,1.25];
            ReadOnlySpan<double> times=[0,TrialReady,release,impact,impact+.19,impact+.36];
            t%=seconds?poses[^1]:times[^1];
            if(seconds&&t>=.22&&t<=.50)return TrialReady+bow.Seconds*BowDrawClock((t-.22)*25,true);
            if(!seconds&&t>=TrialReady&&t<=release)return .22+.04*BowDrawClock((t-TrialReady)/bow.Seconds,false);
            return RetimedKey(poses,times,t,seconds);
        }
        ReadOnlySpan<double> wind=[.30,.35,.40,.45,.58,.60,.32,.52,0,.39,.27,.46,.32];
        ReadOnlySpan<double> recover=[.27,.37,.32,.36,.46,.51,.29,.34,.32,.38,.28,.34,.36];
        double w=wind[style],r=recover[style],cut=.14+w;
        double ready=style switch{4 or 5=>.72,7=>.68,2 or 3=>.63,_=>.57};
        ReadOnlySpan<double> keys=[0,.22,.38,.46,.50,.62,.82,1.25];
        ReadOnlySpan<double> real=[0,.14,.14+w*ready,cut-w*.115,cut,cut+.13,cut+r,cut+r+.17];
        return RetimedKey(keys,real,t%(seconds?keys[^1]:real[^1]),seconds);
    }
    static double RetimedKey(ReadOnlySpan<double> keys,ReadOnlySpan<double> real,double t,bool seconds){
        var from=seconds?keys:real;
        var to=seconds?real:keys;
        int k=1;
        while(k<from.Length-1&&t>from[k])k++;
        return to[k-1]+(t-from[k-1])/(from[k]-from[k-1])*(to[k]-to[k-1]);
    }
    void AdvancePractice(double dt){
        int style=trialTool<0?demonstration!.Style:trialTool;
        double elapsed=PracticeClock(style,demonstrationTime,true,demonstration);
        demonstrationTime=PracticeClock(style,elapsed+dt,false,demonstration);
    }
    static readonly string[] FormsOfWar=["穿云刺","断水斩","回龙扎","挑月式","劈山势","撼地击","崩山拳","引星诀","望月射","掐诀施法","弹指飞针","离火照影","崩山拳"];
    static readonly string[] ArmNames=["剑","刀","枪","戟","战斧","金锤","拳套","法杖","长弓"];
    static readonly string[] FormNotes=[
        "沉肩藏锋，后足蹬地，一线直取中门。","提刀过肩，随转腰斜斩，余势落向膝外。",
        "前手定向，后手送枪，枪身沿中线平进。","压戟探地，挺身上挑，用月牙钩住来势。",
        "双手举斧过顶，借腰背之力下劈。","先沉身再摆锤，触地后顺着回劲提起。",
        "双拳护身，踏步转腰，前拳直击。","举杖聚气，压腕前点，另一手收在胸前。",
        $"离弦前 {BowSpec.LockSeconds:0.0} 秒固定射向，松弦后直飞。","两手收合结印，随诀送出术法。",
        "藏针于掌，抬肘弹指，针随指向飞出。","双手托镜，抬至眉前，再送向对手。",
        "虚手引开防守，前脚踏实，转胯出拳。"];
    void StartDemonstration(Pattern item,int tool=-1){
        demonstration=item;trialTool=tool;posePaused=false;toastLife=0;
        demonstrationTime=tool<0&&item.Style==Armory.Bow?.22:0;
        ResetFields();
    }
    static Pattern PracticeWeapon(int style,int rank,Affinity focus){
        if(focus==Affinity.Myth)focus=Affinity.Attack;
        return Armory.Weapon(Math.Max(1,rank),style,focus);
    }
    void PracticeLandscape(){
        const int horizon=461;
        var sky=new Color("173b43");var haze=new Color("afc8a7");
        for(int i=0;i<84;i++)Fill(62,112+4.2f*i,1316,4.6f,sky.Lerp(haze,Mathf.Pow(i/83f,1.4f)));
        V moon=new(883,221);
        for(int n=30;n>0;n--)DrawCircle(moon,46+n*2.4f,new Color("ffd9a603"));
        DrawCircle(moon,46,new Color("f9e6b6"));
        for(int i=0;i<47;i++){
            int x=105+(i*223+i*i*17)%1194,y=138+(i*97+i*i*11)%149;
            if(x<500&&y<223)continue;
            DrawCircle(new(x,y),i%4==0?1.45f:.84f,new Color("fff8dc74"));
        }
        for(int i=0;i<2;i++){
            for(int k=0;k<15;k++){
                var peak=art.Peaks[(k*7+i)%18];
                float h=(i==0?106:63)+(k*57+i*27)%65+Math.Abs(k-7)*6;
                batch.Draw(peak,new(161+k*80+i*9,horizon-33+i*52),h/peak.Size.Y,
                    i==0?new Color("8fa9a275"):new Color("65858960"));
            }
            batch.Flush();
            for(int k=0;k<48;k++)Fill(62,horizon-144+k*3,1316,3.1f,new Color(haze,k*.015f));
        }
        for(int n=0;n<3;n++){
            for(int side=-1;side<=1;side+=2){
                var tree=art.Trees[(n*7+(side==1?1:0))%36];
                batch.Draw(tree,new(720+side*(512-n*42),horizon+31+n*8),(170-n*37)/tree.Size.Y,new Color("375956e3"));
            }
        }
        batch.Flush();
        for(int j=0;j<12;j++)Fill(62,425+j*3,1316,3.1f,new Color(haze,j*.062f));
        Fill(62,horizon,1316,124,new Color("597a6d"));
        for(int i=0;i<62;i++){
            float x=69+(i*71%1230);
            Line(x,470+i*43%111,17+i%4*13,new Color("e1eab242"));
        }
        // Symmetric stone practice terrace. The lower edge stays clear of the controls.
        for(int h=0;h<3;h++){
            int y=494+h*24;
            Fill(90,y,1260,24,new Color(h%2==0?"859887":"90a28e"));
            for(int i=0;i<11;i++)Line(96+114*i,y,112,new Color("41574f8f"));
            for(int i=1;i<11;i++){
                float x=90+i*114+(h%2)*57;
                DrawLine(new(x,y),new(x+(x-720)*.019f,y+24),new Color("3b574f75"));
            }
        }
        Fill(90,566,1260,7,new Color("4e675e"));
        Line(90,565,1260,new Color("e0d5ac"));
        Border(62,112,1316,473,new Color("b3aa7d"));
    }
    void DrawPracticePair(Actor p,Pattern item,int action,float phase){
        const float size=7.45f;
        V from=new(poseWest?1042:398,526),to=new(poseWest?398:1042,526);
        batch.Draw(art.Shade,from,3.5f,new Color("162f30ae"));
        batch.Draw(art.Shade,to,3.5f,new Color("162f30ae"));
        var attire=world.OutfitOf(p);
        Attire opponent=attire.Body is 'P' or 'C'?new('D',68,3,'D'):new('P',66,2,'P');
        int age=MapWardrobe.Stage(p.Age(world.Tick),p.AppearanceShare(world.Tick)>=.7);
        DrawArmedPose(opponent,2,to,size,poseWest,false,true,13,null,phase,null,null);
        bool artifact=action>=10;
        string name=artifact?Formula.All[(int)ArtifactMoves[action-10]].Name:item.Name;
        var move=new ExchangeBlow(name,"",.24,false);
        DrawArmedPose(attire,age,from,size,!poseWest,p.Devil,true,action,artifact?null:item,phase,
            to-V.Down*19*size,move,!posePlain);
        batch.Flush();
    }
    void ShowDemonstration(Actor p,Pattern item){
        int action=trialTool<0?item.Style:trialTool;
        string name=trialTool<0?item.Name:Formula.All[(int)ArtifactMoves[action-10]].Name;
        float phase=Math.Clamp((float)((demonstrationTime%1.25-.22)/.60),0,1);
        int frame=GripFrame(phase);
        FillDisplay(new Color("0c2425"));
        Panel(38,28,1364,844,true);
        batch.Begin(GetCanvasItem(),art.Atlas);
        PracticeLandscape();
        DrawPracticePair(p,item,action,phase);
        // Mask cropped trees at the boundary of the painted window.
        Fill(40,104,22,490,jade);Fill(1378,104,22,490,jade);
        T(70,83,"试招",33,jade,96,0,true);
        T(174,81,name,25,ink,222,0,true);
        T(373,79,trialTool>=0?"攻击法器":Lore.Ranks[item.Rank]+"   ·   "+(item.Myth?Armory.Sets[item.Rank]:"主"+Armory.Focuses[(int)item.Focus]),17,mute,310);
        T(1186,78,p.Name+"   ·   仅作演示，不改变穿戴",16,mute,421,2);
        Btn(1210,49,162,43,"返回图鉴  ·  Esc",Back,5,17);
        Btn(1176,133,168,39,poseAngle switch{1=>"视角  ·  正侧",2=>"视角  ·  侧后",3=>"视角  ·  斜前",4=>"视角  ·  环绕",_=>"视角  ·  斜侧"},
            ()=>{poseAngle=(poseAngle+1)%5;if(poseAngle==4)orbitAngle=.82f;},5,17);
        if(poseAngle==4)T(1344,202,$"← → 逐度转向   {Mathf.PosMod(Mathf.RoundToInt(Mathf.RadToDeg(orbitAngle)+(poseWest?-90:90)),360)}°",17,white,270,2,true);
        T(96,174,FormsOfWar[action],34,new Color("fff3cf"),214,0,true);
        if(action==Armory.Bow){
            var bow=BowSpec.For(item);
            T(255,172,FormNotes[action],17,white,438);
            T(96,209,$"蓄力 {bow.Seconds:0.0} 秒    射程 {bow.Range} 步    单箭威力 = 实战攻击 × {bow.PowerPercent}%",18,white,600);
            double elapsed=PracticeClock(action,demonstrationTime,true,item)-TrialReady;
            string stage=elapsed<0?"搭箭":elapsed<bow.Seconds-BowSpec.LockSeconds?"拉弓蓄力":
                phase<7f/15?"射向已定":phase<8f/15?"松弦":phase<10f/15?"箭矢在途":phase<1?"命中":"收弓";
            float draw=(float)Math.Clamp(elapsed/bow.Seconds,0,1);
            Fill(504,526,432,42,new Color("183233db"));
            T(526,553,$"试射 {BowTrialSteps} 步",16,silver,102);
            T(634,553,stage,17,gold,90);
            Fill(729,544,114,5,new Color("52766e"));
            if(draw>0)Fill(729,544,114*draw,5,gold);
            T(917,553,$"{draw:0%}",16,white,66,2);
        }else T(96,209,FormNotes[action],17,white,520);
        Btn(75,610,96,39,posePaused?"继续":"暂停",()=>posePaused=!posePaused,4);
        Btn(182,610,103,39,poseRate==1?"半速":"恢复原速",()=>poseRate=poseRate==1?.5f:1,5);
        Btn(296,610,103,39,"换向",()=>poseWest=!poseWest,5);
        Btn(410,610,110,39,posePlain?"显示特效":"隐藏特效",()=>posePlain=!posePlain,5);
        T(590,636,"逐帧",16,mute);
        for(int i=0;i<16;i++){
            int j=i;
            Btn(648+i*45,610,39,39,(i+1).ToString(),()=>{
                posePaused=true;demonstrationTime=.22+.6*j/15;
            },frame==i?4:5,15);
        }
        for(int i=0;i<Armory.WeaponCount;i++){
            int x=85+144*i;
            var weapon=PracticeWeapon(i,item.Rank,item.Focus);
            bool hot=Hit(x,675,119,75,()=>StartDemonstration(weapon));
            bool chosen=trialTool<0&&!item.Myth&&item.Style==i;
            Fill(x,675,119,75,chosen?celadon:paperInset);
            Border(x,675,119,75,chosen||hot?jade:line);
            PieceIcon(BodySlot.Weapon,weapon,x+30,712,55);
            T(x+58,719,ArmNames[i],19,chosen?jade:ink,58,0,true);
        }
        for(int i=0;i<4;i++){
            var myth=Armory.Get(i+1,BodySlot.Weapon,Affinity.Myth);
            bool active=trialTool<0&&myth==item;int left=75+i*176;
            Btn(left,773,148,50,"",()=>StartDemonstration(myth),active?4:5,17);
            PieceIcon(BodySlot.Weapon,myth,left+28,798,39);
            T(left+50,804,myth.Name,16,active?jade:ink,93);
        }
        for(int i=0;i<2;i++){
            int id=i+10;
            string tool=Formula.All[(int)ArtifactMoves[i]].Name;int left=910+i*180;
            Btn(left,773,151,50,"",()=>StartDemonstration(item,id),id==trialTool?4:5,17);
            ItemIcon(tool,left+36,798,41);
            T(left+64,804,tool,17,id==trialTool?jade:ink,82);
        }
    }
}
