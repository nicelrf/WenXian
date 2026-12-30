using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    static readonly Color midnight=new("f6f3ec"),seaInk=new("edeae2"),seaEdge=new("cdcac0"),
        seaLight=new("252b29"),seaMuted=new("56605c"),seaGold=new("805222"),seaBrass=new("8d815e"),
        seaBlue=new("355f83"),seaJade=new("206550"),seaRed=new("a44431");
    void Diamond(V p,float size,Color c){
        DrawColoredPolygon([p+V.Up*size,p+V.Right*size,p+V.Down*size,p+V.Left*size],c);
    }
    void SeaButton(int x,int y,int w,int h,string title,Action click,bool on=false,int size=17,bool warning=false){
        bool hot=Hit(x,y,w,h,click);
        if(hot||on)SoftBox(x+3,y+2,w-6,h-4,warning?new Color(red,.08f):celadon,15);
        if(on)Fill(x+w*.24f,y+h-2,w*.52f,2,warning?red:jade);
        T(x+w*.5f,y+h*.5f+size*.36f,title,size,warning?red:on||hot?jade:ink,w-6,1,true);
    }
    void SeaHeader(Actor a,MindFrame f,bool now){
        FillDisplay(page);
        Emblem("识海",86,79,51,jade);
        T(135,95,"识海",41,ink,127,0,true);
        Fill(267,53,1,55,seaEdge);
        string name=Short(a.Name,8);
        T(293,74,name,name.Length==8?26:30,seaLight,216,0,true);
        string nature=now||f.Contextual?(now?"  ·  心性 ":"  ·  当时心性 ")+f.Profile(a).Name:"";
        T(294,107,$"人格 {Hearts[a.Type]}  {Types[a.Type]}{nature}  ·  {(a.Child?"幼年":World.RealmName(f.Rank,f.Stage))}  ·  {(a.Child?"尚未立志":Goals[f.Goal])}",17,seaMuted,560);
        var history=a.Mind.Recent;
        int first=925-history.Count*107;
        if(history.Count>0)T(first-16,73,"回看决断",16,seaMuted,90,2);
        for(int j=history.Count-1;j>=0;j--){
            int n=j;
            SeaButton(first+(history.Count-1-j)*107,47,99,41,(j==0?"上次":j==1?"前次":"更早")+"·"+Actions[(int)history[j].Choice],()=>{
                seaRunning=false;seaPast=n;seaPick=Rest;
            },seaPast==j,16);
        }
        SeaButton(925,47,80,41,"此刻",()=>{seaPast=-1;seaPick=Rest;},now);
        SeaButton(1033,47,124,41,seaRunning?"暂停推演":"推演  ×"+resume,RunSea,seaRunning,17,true);
        SeaButton(1299,47,93,41,"返回",Back);
        string state=now?seaRunning?"随世界推演":"世界暂停":seaPast==0?"上次决断":seaPast==1?"前次决断":"更早的决断";
        T(1390,118,state+"     /     "+Date(f.Tick),16,now?seaMuted:seaGold,680,2);
    }
    void SeaLegend(){
        Fill(48,696,896,48,seaInk);
        Border(48,140,896,604,seaEdge);
        DrawArc(new(77,720),8,0,Mathf.Tau,32,seaGold,1.5f,true);DrawCircle(new(77,720),4,seaGold);
        T(95,726,"决意",16,seaLight);
        DrawCircle(new(166,720),6,seaJade,true,-1,true);T(182,726,"可选",16,seaLight);
        DrawArc(new(252,720),7,-1.57f,3,24,seaBlue,2,true);T(269,726,"冷却",16,seaLight);
        Line(336,720,23,seaJade);LinkMark(new(357,720),V.Right,false,seaJade);
        T(371,726,"促成",16,seaLight);
        DrawDashedLine(new(440,720),new(465,720),seaRed,1.5f,5);LinkMark(new(465,720),V.Right,true,seaRed);
        T(478,726,"牵制",16,seaLight);
        T(920,726,seaPick==Rest?"悬停看数值    ·    点击看缘由    ·    空格推演":"查看「"+Actions[(int)seaPick]+"」    ·    点击空白处恢复跟随",16,seaMuted,391,2);
    }
    static Rect2 SeaBounds(V v)=>new(v-new V(39,27),new V(78,79));
    void SeaInput(MindFrame f){
        seaHover=Rest;
        Hit(seaCorner.X,seaCorner.Y,MindWeave.Width,MindWeave.Height,()=>seaPick=Rest);
        foreach(var k in Mind.Nodes){
            if(k==Malice&&f.Demon==0)continue;
            var r=SeaBounds(seaCorner+weave.Spot[(int)k]);
            if(Hit(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y,()=>seaPick=k))seaHover=k;
        }
    }
    void LinkMark(V p,V u,bool brake,Color c){
        V normal=u.Orthogonal();
        if(brake)DrawLine(p-normal*5,p+normal*5,c,2.3f,true);
        else{
            DrawLine(p-u*7+normal*4,p,c,1.8f,true);
            DrawLine(p-u*7-normal*4,p,c,1.8f,true);
        }
    }
    void Pulse(int n,int signal,bool bright,bool quiet,float t){
        var path=weave.Paths[n];
        Color c=signal>0?seaJade:seaRed;
        float power=Math.Min(1,Math.Abs(signal)/18f);
        if(!quiet&&!bright)DrawPolyline(path,new Color(c,.078f),4,true);
        if(bright){
            DrawPolyline(path,new Color(c,.09f),8,true);
            DrawPolyline(path,new Color(c,.15f),4,true);
        }
        var stroke=new Color(c,bright?1:quiet?.115f:.48f+power*.28f);
        float width=bright?2:1.25f;
        if(signal<0)DrawMultiline(weave.Dashes[n],stroke,width,true);
        else DrawPolyline(path,stroke,width,true);
        if(quiet)return;
        int at=Math.Clamp((int)((path.Length-1)*.68f),2,path.Length-3);
        var direction=(path[at+2]-path[at-2]).Normalized();
        LinkMark(path[at],direction,signal<0,c);
        float fraction=(t*(.17f+power*.19f)+n*.38196f)%1;
        float glow=(bright?1:.76f)*Math.Min(1,Math.Min(fraction,1-fraction)*9);
        for(int j=4;j>=0;j--){
            float z=(fraction-.01f*j)*(path.Length-1);
            if(z<0)continue;
            int k=Math.Min(path.Length-2,(int)z);
            var spot=path[k].Lerp(path[k+1],z-k);
            if(j==0){
                DrawCircle(spot,9,new Color(c,glow*.12f),true,-1,true);
                DrawCircle(spot,5,new Color(c,glow*.34f),true,-1,true);
            }
            DrawCircle(spot,2.45f-j*.38f,new Color(j==0?white:c,glow*(1-.17f*j)),true,-1,true);
        }
    }
    void DrawNerves(MindFrame f,Work focus,int rowHover){
        float t=Time.GetTicksMsec()%3600000*.001f;
        Work target=seaHover!=Rest?seaHover:focus;
        bool isolate=seaHover!=Rest||seaPick!=Rest||rowHover>=0;
        Span<int> sources=stackalloc int[Mind.Size];sources.Clear();
        DrawSetTransform(seaCorner);
        // Keep the network visible when no decision is applying a weight.
        for(int n=0;n<Mind.Links.Length;n++)
            if(f.Signal(n)==0&&weave.Paths[n].Length>1)
                DrawPolyline(weave.Paths[n],new Color(mute,isolate?.09f:.22f),1,true);
        // Paint incoming paths last, so an intersection cannot interrupt the highlighted line.
        for(int pass=0;pass<2;pass++)
        for(int n=0;n<Mind.Links.Length;n++){
            int signal=f.Signal(n);if(signal==0)continue;
            var e=Mind.Links[n];if(e.To==Malice&&f.Demon==0)continue;
            bool bright=rowHover>=0?rowHover==n:e.To==target;
            if(bright!=(pass==1))continue;
            if(bright)sources[(int)e.From]=signal;
            Pulse(n,signal,bright,isolate&&!bright,t);
        }
        foreach(var k in Mind.Nodes){
            if(k==Malice&&f.Demon==0)continue;
            int i=(int)k;V v=weave.Spot[i];
            bool chosen=f.Choice==k,hot=k==seaHover||rowHover>=0&&Mind.Links[rowHover].From==k;
            bool seen=k==focus;
            int source=sources[i];
            var tint=source>0?seaJade:seaRed;
            var c=chosen?ochre:k==Malice?red:f.Available(k)?jade:mute;
            float r=weave.Size[i],wave=.5f+.5f*Mathf.Sin(t*2.2f+i);
            DrawCircle(v,r+1.7f,chosen?new Color("7f4719"):midnight,true,-1,true);
            DrawArc(v,r,0,Mathf.Tau,42,chosen?seaGold:c,1.6f,true);
            DrawCircle(v,r*(.6f+.09f*wave),c,true,-1,true);
            DrawCircle(v-new V(.6f,.6f),r*.31f,new Color(white,.63f+.35f*wave),true,-1,true);
            if(chosen){
                float q=t*.46f%1;
                DrawArc(v,r+9+q*19,0,Mathf.Tau,68,new Color(seaGold,.62f*(1-q)),1.4f,true);
                for(int arc=0;arc<4;arc++){
                    float start=arc*Mathf.Pi*.5f+t*.46f;
                    DrawArc(v,r+6,start,start+1.22f,22,seaGold,1.6f,true);
                    Diamond(v+V.FromAngle(start)*(r+6),3.1f,white);
                }
            }else if(k==Keep&&f.Plan!=null||k==Plea&&f.Request!=null&&f.Choice==Heal){
                float arc=t*1.7f;
                DrawArc(v,r+7,arc,arc+Mathf.Pi*1.65f,42,seaBlue,1.8f,true);
                DrawCircle(v+V.FromAngle(arc)*(r+7),2.8f,white,true,-1,true);
            }
            bool cooling=f.Block(k) is Inhibit.Cooling or Inhibit.Delayed;
            if(cooling){
                float remain=Math.Min(1,f.Wait[i]/(float)Math.Max(1,(int)f.Cooldown[i]));
                DrawArc(v,r+6,-Mathf.Pi/2,remain*Mathf.Tau-Mathf.Pi/2,40,seaBlue,2.5f,true);
            }
            if(source!=0)DrawArc(v,r+10,0,Mathf.Tau,52,new Color(tint,.82f),1.4f,true);
            if(hot||seen&&!chosen)DrawArc(v,r+13,0,Mathf.Tau,56,hot?ink:seaJade,1.7f,true);
            int sy=(int)v.Y+(chosen?46:38);
            var color=chosen?ochre:hot||seen?ink:source!=0?tint:cooling?seaBlue:
                f.Available(k)?jade:mute;
            // A soft halo behind the type protects it where fibres converge.
            V label=new(v.X,sy-8);
            DrawRect(new Rect2(label-new V(31,13),new V(62,26)),new Color(page,.87f));
            string name=k==Malice?$"心魔{f.Demon}":k==Retreat&&f.Pill?"炼化":Actions[i];
            if(k==Malice&&!chosen)color=seaRed;
            int font=k==Malice&&f.Demon==10?19:chosen?22:20;
            T(v.X,sy+1,name,font,midnight,82,1);
            T(v.X,sy,name,font,color,82,1);
            if(chosen||hot||seen){
                int offset=k==Malice?38:32;
                Diamond(label+V.Left*offset,3.5f,color);Diamond(label+V.Right*offset,3.5f,color);
            }
            if(f.Bias[i]!=0)T(v.X+26,v.Y-13,f.Bias[i]==1?"↑":"禁",17,f.Bias[i]==1?seaGold:seaRed,27,1);
        }
        DrawSetTransform(V.Zero);
    }
}
