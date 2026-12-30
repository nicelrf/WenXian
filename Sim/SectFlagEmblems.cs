namespace WenXian.Sim;

internal static partial class SectFlags {
    public readonly record struct Emblem(string Name,bool[] Mask);

    public static readonly Emblem[] Emblems=[
        Draw("孤峰",(x,y)=>Peak(x,y,0,0,6,10)),
        Draw("叠嶂",(x,y)=>Peak(x,y,-3,1,3.5f,7)||Peak(x,y,2,0,4,10)),
        Draw("山门",(x,y)=>Box(x,y,0,-3.5f,6,1.2f)||Box(Math.Abs(x),y,3.7f,.5f,1.2f,4)),
        Draw("日轮",(x,y)=>Ring(x,y,0,0,5.5f,2.9f)),
        Draw("晓日",(x,y)=>Disc(x,y,0,-1,3)||Box(x,y,0,3.5f,6,1.1f)),
        Draw("弦月",(x,y)=>Disc(x,y,-.7f,0,5.5f)&&!Disc(x,y,2.5f,-2.2f,4.7f)),
        Draw("三星",(x,y)=>Disc(x,y,-4,2.7f,2)||Disc(x,y,4,2.7f,2)||Disc(x,y,0,-2.7f,2.3f)),
        Draw("四芒",(x,y)=>Diamond(x,y,0,0,6.5f,5.8f)&&
            (Math.Abs(x)<=1.7f||Math.Abs(y)<=1.7f||Math.Abs(x)+Math.Abs(y)<3.6f)),
        Draw("飞剑",(x,y)=>Line(x,y,-4.8f,4.2f,4.5f,-4.3f,1.45f)||Line(x,y,-5,-.4f,-.5f,4.5f,1.1f)),
        Draw("立剑",(x,y)=>Box(x,y,0,0,1.25f,5.6f)||Box(x,y,0,2.1f,4.7f,1.1f)),
        Draw("交剑",(x,y)=>Line(x,y,-4.4f,-4.4f,4.4f,4.4f,1.35f)||
            Line(x,y,4.4f,-4.4f,-4.4f,4.4f,1.35f)),
        Draw("灵矢",(x,y)=>Box(x,y,0,1,1.15f,4.5f)||Peak(x,y,0,-2.8f,5,5)||
            Box(Math.Abs(x),y,2.3f,3.6f,.85f,1.7f)),
        Draw("长云",(x,y)=>Box(x,y,0,1.6f,5.8f,1.65f)||Disc(x,y,-2,0,2.75f)||Disc(x,y,1.8f,-.6f,3.2f)),
        Draw("卷云",(x,y)=>Ring(x,y,0,-1,4.3f,2.1f)&&!(x>1&&y>-.2f)||
            Box(x,y,-1.3f,3,4.8f,1.25f)),
        Draw("双浪",(x,y)=>Math.Abs(y-2.8f-1.55f*MathF.Sin(x*.65f))<1.05f||
            Math.Abs(y+2.8f-1.55f*MathF.Sin(x*.65f))<1.05f),
        Draw("三川",(x,y)=>Box(x,y,0,-3,5.7f,.8f)||Box(x,y,-1.2f,0,5.3f,.8f)||Box(x,y,1,3,5.1f,.8f)),
        Draw("流瀑",(x,y)=>Box(x,y,0,-3.8f,5.6f,1)||Line(x,y,2.5f,-3,1,4.5f,1.25f)||
            Line(x,y,-1.2f,-3,-3,4.5f,1.15f)),
        Draw("水滴",(x,y)=>Disc(x,y,0,1.7f,3.9f)||Peak(x,y,0,-1.5f,3.6f,7.7f)),
        Draw("火纹",(x,y)=>Disc(x,y,0,2.1f,3.8f)||Peak(x,y,1.1f,-1.4f,2.4f,8.4f)||
            Peak(x,y,-2.65f,-.15f,2.1f,5.7f)),
        Draw("惊雷",(x,y)=>Line(x,y,2,-4.8f,-3.7f,.8f,1.45f)||
            Line(x,y,-3,.8f,3,.8f,1.25f)||Line(x,y,2.9f,1,-1.1f,4.8f,1.45f)),
        Draw("莲心",(x,y)=>Diamond(x,y,0,-1.5f,2.6f,4.2f)||
            Line(x,y,-5,-.7f,-1,3,1.55f)||Line(x,y,5,-.7f,1,3,1.55f)||Box(x,y,0,3.9f,3.9f,1)),
        Draw("松针",(x,y)=>Peak(x,y,0,-2.7f,3.4f,5.5f)||Peak(x,y,0,.6f,5.8f,6.4f)||
            Box(x,y,0,3.6f,1.1f,1.9f)),
        Draw("竹节",(x,y)=>Box(x,y,0,0,.95f,5.6f)||Line(x,y,-.1f,-1.4f,-5,-3.8f,1.2f)||
            Line(x,y,.1f,2.9f,5,0,1.2f)),
        Draw("双叶",(x,y)=>Diamond(x+y*.5f,y,-3,-1,3.2f,3.6f)||
            Diamond(x-y*.5f,y,3,.7f,3.2f,3.6f)||Line(x,y,-3,4.5f,0,1,1.1f)),
        Draw("重明",(x,y)=>Diamond(x,y,0,0,6.4f,5.7f)&&!Diamond(x,y,0,0,2.9f,2.1f)),
        Draw("玉璧",(x,y)=>Ring(x,y,0,0,5.1f,2.7f)&&Math.Abs(y)>.6f||
            Diamond(x,y,0,0,1.9f,1.9f)),
        Draw("方印",(x,y)=>Box(x,y,0,0,5.4f,4.9f)&&
            (!Box(x,y,0,0,3.1f,2.7f)||Box(x,y,0,0,1.15f,3))),
        Draw("勾玉",(x,y)=>Disc(x,y,-1.4f,-1.3f,3.5f)&&!Disc(x,y,-2.1f,-1.9f,1.3f)||
            Line(x,y,.4f,-.1f,4.6f,3.9f,1.6f)),
        Draw("飞羽",(x,y)=>Line(x,y,-4.9f,3.9f,5,-3.8f,1.05f)||Line(x,y,-2.5f,2,-3.5f,-1.5f,1.35f)||
            Line(x,y,.7f,-.6f,-.35f,-4.3f,1.35f)||Line(x,y,2.9f,-2,5.7f,-.6f,1.15f)),
        Draw("双翼",(x,y)=>Line(Math.Abs(x),y,0,2.6f,5.4f,-2.5f,1.55f)||
            Line(Math.Abs(x),y,2,3.9f,5.5f,1.3f,.9f)),
        Draw("鼎足",(x,y)=>Box(x,y,0,.9f,4.4f,2.05f)||Box(Math.Abs(x),y,3.1f,3.55f,.85f,1.95f)||
            Box(Math.Abs(x),y,5,-1,1.1f,1.8f)),
        Draw("铜钟",(x,y)=>Box(x,y,0,3.6f,5.4f,1.15f)||Disc(x,y,0,.5f,3.7f)&&y<3||
            Box(x,y,0,-4.1f,1,1.3f))
    ];

    static Emblem Draw(string name,Func<float,float,bool> stencil){
        var mask=new bool[14*12];
        for(int y=0;y<12;y++)
        for(int x=0;x<14;x++)mask[y*14+x]=stencil(x-6.5f,y-5.5f);
        return new(name,mask);
    }
    static bool Box(float x,float y,float u,float v,float w,float h)=>Math.Abs(x-u)<=w&&Math.Abs(y-v)<=h;
    static bool Disc(float x,float y,float u,float v,float r)=>(x-u)*(x-u)+(y-v)*(y-v)<=r*r;
    static bool Ring(float x,float y,float u,float v,float outer,float inner)=>Disc(x,y,u,v,outer)&&!Disc(x,y,u,v,inner);
    static bool Diamond(float x,float y,float u,float v,float w,float h)=>Math.Abs(x-u)/w+Math.Abs(y-v)/h<=1;
    static bool Peak(float x,float y,float u,float v,float w,float h){
        float height=(y-v)/h+.5f;
        return height>=0&&height<=1&&Math.Abs(x-u)<=height*w;
    }
    static bool Line(float x,float y,float u,float v,float a,float b,float radius){
        float dx=a-u,dy=b-v;
        float t=Math.Clamp(((x-u)*dx+(y-v)*dy)/(dx*dx+dy*dy),0,1);
        return Disc(x,y,u+t*dx,v+t*dy,radius);
    }
}
