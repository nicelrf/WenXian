using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using static System.MathF;

namespace WenXian.Game;

public partial class Main {
    AttackEffects? attackEffects;
    void DrawAttackEffects(Pattern weapon,V grip,V tip,V origin,V target,bool east,float phase,float size,ExchangeBlow blow,bool effects){
        var fx=attackEffects??=new();
        fx.Build(weapon,grip,tip,origin,target,east,phase,size,blow,effects);
        fx.Submit(GetCanvasItem());
    }
}

internal sealed partial class AttackEffects {
    readonly record struct Ink(Color Shade,Color Body,Color Light,Color Edge);
    static readonly Ink[] Inks=[
        new(new("471f26"),new("c35737"),new("ffae61"),new("fff4cb")),
        new(new("102336"),new("417493"),new("a6e1f1"),new("f7ffff")),
        new(new("113139"),new("318e90"),new("93efe0"),new("f1ffed")),
        new(new("29392c"),new("81a463"),new("e1e9a2"),new("fffbd5")),
        new(new("0b2c39"),new("198e84"),new("70f9d8"),new("ffffd3")),
        new(new("0c1931"),new("305882"),new("9bdcf4"),new("f0ffff")),
        new(new("5c1716"),new("ed571d"),new("ffb735"),new("fffdda")),
        new(new("0e2039"),new("3b80aa"),new("82eaff"),new("efffff")),
        new(new("271b29"),new("834327"),new("ffc356"),new("ffface")),
        new(new("1b283e"),new("67798b"),new("b4defb"),new("f4ffff")),
        new(new("662124"),new("d93d1a"),new("ff9432"),new("fff7b0")),
        new(new("43292a"),new("b67045"),new("ffca76"),new("ffefd3"))
    ];
    static readonly Color Gold=new("ffd17d"),Pearl=new("fffdf0"),Soot=new("172029"),Sand=new("e6c699");
    Ink ink;
    V basePoint,scale,grip,tip,end,head;
    int rank,style;
    bool myth,imbued,close,small;
    float beat,flight,after,swell,travel,reach;
    // The live projectile pass supplies a local axis and clears both
    // sockets. Its transform may rotate through 180 degrees. Only ground
    // contact, or a posed pair with a known floor, can carry a dust shadow.
    bool HasSockets=>grip!=V.Zero||tip!=V.Zero;
    static float Sat(float f)=>Math.Clamp(f,0,1);
    static float Ease(float f)=>f*f*(3-2*f);
    static float Out(float f)=>1-(1-f)*(1-f);
    static V Dir(float angle)=>new(Cos(angle),Sin(angle));
    static V Across(V dir)=>new(-dir.Y,dir.X);
    static V Unit(V d)=>d.LengthSquared()<.0001f?V.Right:d.Normalized();
    static float Ramp(float f,float low,float high)=>Ease(Sat((f-low)/(high-low)));
    float Window(float a,float b,float c,float d)=>Ramp(beat,a,b)*(1-Ramp(beat,c,d));

    internal void Build(Pattern weapon,V hand,V point,V origin,V target,bool east,float phase,float size,ExchangeBlow blow,bool effects=true){
        rank=weapon.Rank;style=weapon.Style==Armory.Gloves?12:weapon.Style;myth=weapon.Myth;
        ink=Inks[myth?4+rank:(int)weapon.Focus];
        Paint(hand,point,origin,target,east,phase,size,blow,effects);
    }
    void Paint(V hand,V point,V origin,V target,bool east,float phase,float size,ExchangeBlow blow,bool effects=true){
        vertices=indices=0;
        crowd=0;
        if(phase<=0||phase>=1||size<=0||blow.Move=="未出招")return;
        basePoint=origin;scale=new(east?size:-size,size);
        grip=(hand-origin)/scale;tip=(point-origin)/scale;end=(target-origin)/scale;
        beat=phase*15;
        flight=Sat((beat-7)/3);
        after=Sat((beat-10)/5);
        small=size<1.25f;
        imbued=blow.Move.EndsWith("·注灵",StringComparison.Ordinal);
        swell=(myth?1.24f:.86f+.075f*rank)*(imbued?1.09f:1);
        close=end.X<=3;
        bool escape=blow.Escaped,block=!escape&&blow.Loss<=0;
        if(escape||block)end.X-=Math.Clamp(end.X-3,0,6);
        reach=Sat(end.X/28);
        head=Path(flight);
        if(style is 10 or 11)ArtifactInHand(effects);
        if(!effects){
            if(style==10&&beat>=7)FlyingNeedle(false);
            // Hiding the trail still leaves a physical arrow to inspect.
            if(style==Armory.Bow&&beat>=7)Arrow(0,false);
            return;
        }
        if(style<10&&beat<9.6f)Gather();
        if(beat<7)return;
        travel=Ramp(flight,0,.24f)*(1-Ramp(beat,9.88f,escape||block?10.87f:11.86f));
        if(close){
            if(beat<10){
                if(style==10)FlyingNeedle(false);
                V p=style==11?grip-V.Down*3.6f:tip;
                Glint(p,Unit(p-grip),3,ink.Light,.83f);
                if(style is 1 or 3 or 4 or 5 or 6)Sweep(p,style is 3 or 6?-1:1,7,travel*.63f);
            }
        }else if(beat<11.86f){
            if(style>=10)ArtifactFlight();
            else if(myth)Legend();
            else WeaponFlight();
            if(!small&&travel>.02f)Debris();
        }
        if(beat>=10)Impact(blow,block,escape);
    }
    V Path(float t){
        float bend=style switch{1=>-3,3=>5,4=>-5,5=>8,6=>-2,9=>2,12=>1,_=>0};
        return end*t+new V(0,bend*reach*4*t*(1-t)+(style==11?-3.6f*(1-t):0));
    }

    void Gather(){
        float a=Window(2.9f,6.64f,7,8.37f);
        V d=Unit(tip-grip);
        if(a>0){
            var baseEdge=grip.Lerp(tip,style is 2 or 3 or 7?.67f:.24f);
            if(style<6){
                Stamp(tip.Lerp(baseEdge,.46f),d,tip.DistanceTo(baseEdge),4.3f,ink.Light,a*.48f,Haze);
                V mid=baseEdge.Lerp(tip,.5f)+(style==1?Across(d)*1.47f:V.Zero);
                Stroke(baseEdge,mid,tip,1.44f,ink.Light,a*.9f,Dry,.35f);
                Brush(baseEdge,mid,tip,.42f,Pearl,a);
            }
            float r=(style is 7 or 8?4.5f:2.7f)*swell;
            Glint(tip,d,r*a,ink.Light,a);
            if(imbued||myth||style==7){
                for(int i=0;i<(small?4:12);i++){
                    V ray=Dir(R(i+81)*Tau);
                    float t=Sat((beat-2-R(i+46)*2)/3.1f);
                    V p=tip+ray*((1-t)*(7+R(i+78)*8));
                    Spark(p,ray,.41f+.7f*t,.39f,Gold,Sin(t*PI)*.92f);
                }
            }
        }
        if(beat<5||style is 0 or 2 or 7 or 8)return;
        Span<V> history=stackalloc V[2];
        if(BladePath is {} blade){history[0]=blade.Older;history[1]=blade.Previous;}
        else{history[0]=tip-new V(5,6);history[1]=tip-new V(1,3);}
        V start=history[0],prev=history[1];
        if(start.DistanceSquaredTo(tip)<5)return;
        float fade=Window(5,6.7f,8.21f,9.6f);
        V c=prev*2-(start+tip)*.5f;
        float w=style==4?3.6f:style==6?4.6f:2.46f;
        Stroke(start,c,tip,w*1.95f,ink.Body,fade*.64f,Smoke,.28f);
        Stroke(start,c,tip,w,ink.Light,fade*.91f,Dry,.38f);
        Brush(start,c,tip,.58f,ink.Edge,fade);
    }

    // Individual grains stay where the cutting edge shed them, rather than
    // travelling as a fixed pattern attached to the projectile.
    void Debris(float opacity=1){
        int count=(int)((myth?29:11+rank*2)*(1-.69f*crowd));
        bool ash=style is 4 or 5 or 11 or 12||myth&&style==8;
        for(int i=0;i<count;i++){
            int k=17*i+style*379;
            float birth=R(k)*.93f,t=flight-birth+after*1.55f;
            if(t<=0||t>1.09f)continue;
            float a=Ramp(t,0,.095f)*(1-Ramp(t,.18f,1.09f))*opacity;
            float side=R(k+1)*2-1,scatter=2+R(k+3)*12;
            V drift=new V(2+8*R(k+4),side*scatter-(ash?5:0))*t;
            V p=Path(birth)+drift+new V(0,t*t*4+side*1.45f);
            float r=.14f+.58f*R(k+2);
            if(i%3==0){
                Stamp(p,Dir(i),r*1.07f,r*.49f,ink.Shade,a*.61f,Fleck);
            }else{
                var c=i%4==1?Gold:ink.Light;
                Spark(p,Unit(drift),r*(1.3f+2*(1-t)),r*.62f,c,a);
                Glow(p,new(2.8f,2.8f),c,a*.6f);
            }
        }
    }
}
