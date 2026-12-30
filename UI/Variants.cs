using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    readonly List<(Region map,ImageTexture image)> variants=new();
    int variantWidth,variantHeight;
    Task<Region>? pendingVariant;
    int variantBatch,pendingBatch;
    readonly Random variantSeeds=new();
    void ClearVariants(){
        variantBatch++;
        if(pendingVariant is {IsCompleted:true})pendingVariant=null;
        foreach(var choice in variants)choice.image.Dispose();
        variants.Clear();
    }
    void StartVariants(){
        if(!int.TryParse(widthText,out variantWidth)||!int.TryParse(heightText,out variantHeight)){
            Notice("请填写地图宽高");return;
        }
        try{Region.Dimensions(variantWidth,variantHeight);}
        catch(InvalidDataException e){Notice(e.Message);return;}
        ClearVariants();toastLife=0;
        Open(Page.Variants);
    }
    // Build at the final resolution, one at a time. A choice adopts the
    // exact preview, including its coasts and harbours, without re-rolling.
    void NextVariant(){
        if(pendingVariant!=null){
            if(!pendingVariant.IsCompleted)return;
            var finished=pendingVariant;pendingVariant=null;
            if(pendingBatch!=variantBatch)return;
            try{
                var ready=finished.GetAwaiter().GetResult();
                variants.Add((ready,TextureOf(ready)));QueueRedraw();
            }catch(Exception e){Back();Notice("生成失败 · "+e.Message);}
            return;
        }
        // Sample without replacement across the six broad relief families.
        int candidate;
        do candidate=variantSeeds.Next(1,99999999);
        while(variants.Any(v=>Geography.Shape(v.map.Seed)==Geography.Shape(candidate+104729*pageMap)));
        if(variantWidth*variantHeight>=BackgroundCells){
            int id=pageMap,w=variantWidth,h=variantHeight;
            pendingBatch=variantBatch;
            pendingVariant=Task.Run(()=>Region.Generate(candidate,id,w,h));
            return;
        }
        var m=Region.Generate(candidate,pageMap,variantWidth,variantHeight);
        variants.Add((m,TextureOf(m)));QueueRedraw();
    }
    void TakeVariant(Region picked){
        drafts[pageMap]=picked;climates[pageMap]=Geography.Roll(picked.Seed);paintedMaps.Remove(pageMap);
        ClearVariants();Open(Page.Create);PickDraft(pageMap);
    }
    void Variants(){
        Panel(53,24,1334,852);
        SealText(96,84,"六图任选",36,ink);
        T(283,80,$"{Draft.Name}  ·  {variantWidth} × {variantHeight}",20,jade,340,0,true);
        T(1034,80,"点选一幅替换本界，其余各界保持原貌。",17,mute,426,2);
        Btn(1060,48,166,49,"再换一批",StartVariants,1,19);
        Btn(1242,48,101,49,"返回",Back,0,18);
        for(int i=0;i<6;i++){
            float x=92+i%3*423,y=123+i/3*364;
            if(i>=variants.Count){
                Fill(x,y,409,348,new Color(celadon,.56f));
                Border(x,y,409,348,line);
                T(x+204,y+184,i==variants.Count?$"正在生成山河   {i+1} / 6":"等待生成",18,mute,260,1);
                continue;
            }
            var (m,im)=variants[i];
            bool hot=Hit(x,y,409,348,()=>TakeVariant(m));
            Fill(x,y,409,348,hot?celadon:paperInset);
            bool side=m.Width<=m.Height*1.15f;
            float scale=side?Math.Min(266f/m.Width,298f/m.Height):Math.Min(391f/m.Width,237f/m.Height);
            var size=new V(m.Width,m.Height)*scale;
            var origin=new V(x+(side?138:9),y+(side?153:175));
            var pos=origin-size*.5f;
            DrawTextureRect(im,new Rect2(pos,size),false);
            if(size.X>=10&&size.Y>=10)Border(pos.X-1,pos.Y-1,size.X+2,size.Y+2,new Color(jade,.55f));
            if(side){
                var climate=Geography.Roll(m.Seed);
                T(x+339,y+45,"第"+"一二三四五六"[i]+"图",15,mute,120,1);
                SealText(x+339,y+88,ReliefName(m),32,jade,120,1);
                Line(x+293,y+111,92,new Color(jade,.47f));
                T(x+339,y+145,"可居占比",16,mute,120,1);
                T(x+339,y+181,SuitableLand(m),25,ink,120,1,true);
                T(x+339,y+219,$"{m.Habitable:N0} 格",15,mute,136,1);
                T(x+339,y+271,$"海域 {climate.Sea}%",16,mute,120,1);
            }else{
                T(x+16,y+37,"第"+"一二三四五六"[i]+"图",15,mute);
                T(x+84,y+38,ReliefName(m),23,jade,96,0,true);
                T(x+393,y+37,$"可居 {SuitableLand(m)}  ·  {m.Habitable:N0} 格",16,ink,239,2);
            }
            Line(x+17,y+305,375,hot?jade:new Color(mute,.4f));
            T(x+18,y+333,$"种子  {m.Seed}",16,mute,211);
            T(x+390,y+333,hot?"点此选用  ›":"选用此图  ›",17,hot?jade:ink,159,2);
            if(hot)Border(x,y,409,348,jade,3);
        }
    }
}
