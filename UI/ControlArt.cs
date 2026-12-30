using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    ulong orderUntil,moveUntil;
    int orderMap,pressedMove;
    V orderPoint;
    bool orderAttack;
    static readonly string[] skillGlyph=["hud-sword","识海","法器","符箓","hud-book"];
    static readonly Color commandShade=new("19342d"),commandPaper=new("fcf9f0"),commandJade=new("335f51");
    void SignalCommand(bool attack){
        orderPoint=camera+(pointer-new V(720,450))/zoom;
        orderMap=current;orderAttack=attack;orderUntil=Time.GetTicksMsec()+520;
    }
    void DrawCommandSignal(Actor p){
        if(current!=world.OnMap(p))return;
        var now=Time.GetTicksMsec();
        if(orderMap==current&&now<orderUntil){
            var at=Screen(orderPoint.X,orderPoint.Y);
            float t=(orderUntil-now)/520f;
            Color ring=new(orderAttack?red:commandJade,Mathf.Sqrt(t));
            for(int i=0;i<3;i++){
                V ray=V.Up.Rotated(Mathf.Tau*i/3),tip=at+ray*(4+t*t*16);
                var a=tip+ray.Rotated(-.6f)*10;var b=tip+ray.Rotated(.6f)*10;
                DrawLine(a,tip,new Color(white,t),5,true);DrawLine(b,tip,new Color(white,t),5,true);
                DrawLine(a,tip,ring,2.7f,true);DrawLine(b,tip,ring,2.7f,true);
            }
            DrawCircle(at,4,new Color(white,t));DrawCircle(at,2,ring);
        }
        if(p.Child||!ControlGround())return;
        var caster=p.Encounter is {Live:{} live} duel?p.Id==duel.First?live.A:live.B:world.OpeningBody(p);
        if(!steeringMouse&&(attackId!=0||caster?.Cast is not {} shot||!World.CanSteer(shot,world.Tick)))return;
        var foot=world.MotionAt(p);
        V start=p.Encounter is {Live:{} fight} d?BodyScreen(p,p.Id==d.First?fight.A:fight.B):Screen(foot.X,foot.Y);
        var dir=(pointer-start).Normalized();
        if(pointer.DistanceSquaredTo(start)<900)return;
        var end=pointer-dir*10;
        DrawDashedLine(start+dir*16,end,new Color(white,.85f),2,8,true);
        DrawLine(end,end-dir.Rotated(-.5f)*12,jade,3,true);
        DrawLine(end,end-dir.Rotated(.5f)*12,jade,3,true);
    }
    void CommandPlate(float x,float y,float w,float h,Color face){
        int curve=(int)(h/2);
        SoftBox(x,y+2,w,h,new Color(commandShade,.18f),curve);
        SoftBox(x,y,w,h,face,curve);
    }
    void CommandButton(int x,int y,int w,int h,string name,Action invoke,string tip="",bool active=false,int size=16,string icon=""){
        bool hot=Hit(x,y,w,h,invoke);
        Color fg=hot||active?commandPaper:commandShade;
        CommandPlate(x,y,w,h,hot?commandShade:active?commandJade:commandPaper);
        if(icon!="")Emblem(icon,x+22,y+h/2,21,fg);
        int pad=icon==""?0:24;
        T(x+(w+pad)/2,y+h/2+size*.34f,name,size,fg,w-9-pad,1,true);
        if(hot&&tip!="")Hint(name,tip);
    }
    void CommandSkills(Actor p,bool compact,string[] moves){
        ulong now=Time.GetTicksMsec();
        var body=p.Encounter is {Live:{} live} d?p.Id==d.First?live.A:live.B:world.OpeningBody(p);
        var winding=body?.Cast is {Resolved:0} cast&&world.Tick<cast.Release?cast:null;
        int windingSlot=winding==null?-1:world.ControlSlot(winding.Blow.Move)-1;
        if(!compact)CommandPlate(20,608,900,62,commandPaper);
        for(int i=0;i<5;i++){
            int n=i,dx=i-2;
            var name=MoveAt(p,n,moves);
            bool ready=name!=null&&moves.Contains(name);
            string key=(n+1).ToString();
            int x=compact?474+104*i:60+115*i;
            int y=compact?817+dx*dx*3:638;
            int r=compact?28:21;
            bool hot=compact?Hit(x-46,y-31,92,87,()=>StrikeSlot(p,n)):Hit(x-23,y-24,108,48,()=>StrikeSlot(p,n));
            bool queued=name!=null&&body?.Orders?.Strike==name;
            bool lit=hot||queued||moveUntil>now&&pressedMove==i||attackId!=0&&n==0;
            V at=new(x,y);
            var fg=ready?commandPaper:mute;
            DrawCircle(at+V.Down*2,r+3,new Color(commandShade,.35f),true,-1,true);
            DrawCircle(at,r+2,lit?gold:commandPaper,true,-1,true);
            DrawCircle(at,r,ready?lit?commandShade:commandJade:paperInset,true,-1,true);
            DrawArc(at,r-3,-2.85f,2.25f,46,new Color(ready?commandPaper:jade,.44f),1.2f,true);
            Emblem(skillGlyph[i],x,y,compact?28:22,fg);
            if(winding!=null&&i==windingSlot){
                float ratio=(world.Tick-winding.Start)/(float)Math.Max(1,winding.Release-winding.Start);
                if(ratio>0)DrawArc(at,r+4,-Mathf.Pi*.5f,Mathf.Tau*ratio-Mathf.Pi*.5f,44,gold,3.3f,true);
            }else if(lit)DrawArc(at,r+4,-2.6f,1.2f,36,gold,2,true);
            V keySpot=at+new V(r*.8f,-r*.65f);
            if(controlPicker!=1){
                DrawCircle(keySpot,compact?12:10,commandPaper,true,-1,true);
                T(keySpot.X,keySpot.Y+5,key,compact?15:14,commandShade,19,1);
            }
            string label=name==null?MoveKind(p,n):Short(name,compact?6:4);
            if(compact){
                float width=Math.Clamp(Measure(label,15)+22,54,98);
                CommandPlate(x-width/2,y+32,width,24,commandPaper);
                T(x,y+49,label,15,ready?commandShade:mute,width-8,1,true);
            }else T(x+28,y+5,label,14,ready?commandShade:mute,58,0,true);
            if(hot)Hint(name??MoveKind(p,n),(controlPicker==1?"点击出招":"键盘上排 "+key+" 或点击")+"  ·  "+(ready?"按鼠标方向或落点施放。实战可能伤及旁人。":"暂无可用招式，请检查装备、灵力与冷却。")+"X 换招。");
        }
        int xButton=compact?953:614;
        CommandButton(xButton,compact?826:619,compact?98:90,40,"换招  X",ToggleMovePicker,"选择各类招式。",controlPicker==2);
        if(!compact)CommandButton(715,619,185,40,"停步",()=>HaltControl(p),HaltHint);
        if(Marked(p) is {} mark&&controlPicker==0&&(compact||toastLife<=0)){
            string title=(attackId==mark.Id?approaching?"接近   ":"连击   ":"目标   ")+Short(mark.Name,6)+"   ×";
            CommandButton(compact?1186:685,compact?765:560,222,39,title,()=>ClearControlTarget(p),
                "点击或按 Esc 取消目标。"+(attackId==0?"":"右键地面、WASD 或退格键可停止连击。"),true);
        }
    }
    void CommandIdentity(Actor p){
        bool own=Hit(19,808,250,77,()=>FocusControl(p,true));
        CommandPlate(19,808,250,77,commandPaper);
        // Only crop the surrounding paper. The portrait uses one uniform scale.
        if(PortraitFor(p,false,out _) is {} portrait){
            var source=portrait.GetSize();
            DrawTextureRectRegion(portrait,new(39,812,63,68),new(0,0,source.X,source.X*68/63));
        }else Emblem("hud-person",71,847,35,commandJade);
        T(107,834,Short(p.Name,5),19,own?jade:ink,104,0,true);
        T(245,833,"F10",13,mute,39,2);
        double loss=p.Encounter is {} d?d.Unit?.Loss??(p.Id==d.First?d.Reply.Loss:d.Attack.Loss):world.WildCombat.GetValueOrDefault(p.Id)?.Loss??0;
        double spirit=p.Spirit/Math.Max(1,world.Stats(p).Spirit);
        void Gauge(int y,string label,double value,Color c){
            T(106,y+5,label,13,mute,36);
            DrawLine(new(143,y),new(245,y),line,5);
            if(value>0)DrawLine(new(143,y),new(143+102*(float)Math.Min(1,value),y),c,5);
        }
        Gauge(850,"气血",1-loss,new("ac5740"));Gauge(868,"灵力",spirit,commandJade);
        if(own)Hint(p.Name+"  ·  "+world.RealmName(p),$"气血 {1-loss:P0}   灵力 {p.Spirit:0.#}   体力 {1-p.Fatigue:P0}。F10 详情，L 回到本人。");
    }
}
