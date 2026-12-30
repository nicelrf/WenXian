using Godot;
using System.Buffers;
using System.Runtime.InteropServices;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    static string BankShader=>Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"Banks.gdshaderinc")+"\n";
    ImageTexture grain=null!;
    ColorRect floor=null!;
    ShaderMaterial surface=null!;
    // A map contains just one padded RGBA field. The small tiling art is shared by all worlds.
    void InitGround(){
        var shader="shader_type canvas_item;\nrender_mode unshaded, blend_disabled;\n"
            +BankShader+Godot.FileAccess.GetFileAsString(PixelArt.ArtRoot+"River.gdshaderinc");
        surface=new ShaderMaterial{Shader=new Shader{Code=shader}};
        // One repeatable RGBA noise tile, independent of simulation randomness.
        var noise=new byte[256*256*4];new Random(7621).NextBytes(noise);
        using var tile=Image.CreateFromData(256,256,false,Image.Format.Rgba8,noise);
        grain=ImageTexture.CreateFromImage(tile);
        surface.SetShaderParameter("grain",grain);
        floor=new ColorRect{Material=surface,Size=LayoutSize,ShowBehindParent=true,
            MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        AddChild(floor);
        void Bind(string name,string asset){
            bool high=asset is "Grass" or "Wood" or "Peak" or "Valley";
            using var image=PixelArt.ReadArt((high?"Alpine":"Yun")+asset);
            if(high){
                if(image.GetSize()!=new Vector2I(2048,1024))throw new InvalidDataException("山野底纹尺寸错误 "+asset);
                image.GenerateMipmaps();
            }
            surface.SetShaderParameter(name,ImageTexture.CreateFromImage(image));
        }
        Bind("lawn","Grass");Bind("woods","Wood");Bind("cliffs","Peak");Bind("valley","Valley");Bind("lake","Sea");
        Bind("soil","Silt");
    }
    const int FieldPadding=9;
    // The encoder runs on both the scene thread and a transition worker. Use
    // a shared bucket per size, with large one-off maps released after upload.
    static readonly ArrayPool<byte> fieldBuffers=ArrayPool<byte>.Create(16*1024*1024,1);
    static int FieldLength(Region m)=>FieldLength(m.Width,m.Height);
    static int FieldLength(int width,int height)=>4*(width+2*FieldPadding)*(height+2*FieldPadding);
    readonly record struct FieldSource(int Width,int Height,byte[] Cells);
    static FieldSource CaptureField(Region m)=>new(m.Width,m.Height,m.Cells);
    static void EncodeField(FieldSource m,Span<byte> data){
        // R land mask, G vegetation and peaks, B distance across water, A valley.
        // Pad past the eight-cell colour ramp so water reaches deep sea before
        // clamp-to-edge sampling starts, even on an imported border of land.
        const int pad=FieldPadding;
        int stride=m.Width+2*pad;
        MemoryMarshal.Cast<byte,uint>(data).Fill(BitConverter.IsLittleEndian?0x00ff0000u:0x0000ff00u);
        for(int y=0,k=0;y<m.Height;y++){
            int i=4*((y+pad)*stride+pad);
            for(int x=0;x<m.Width;x++,k++,i+=4){
                byte tile=m.Cells[k];
                if(tile==0)continue;
                data[i]=255;
                data[i+1]=tile switch{2=>210,3=>255,_=>0};
                data[i+2]=0;
                if(tile==(byte)Ground.Valley)data[i+3]=255;
            }
        }
        int row=4*stride;
        for(int i=row+6;i<data.Length-row;i+=4)
            data[i]=(byte)Math.Min(data[i],Math.Min(data[i-4],data[i-row])+32);
        for(int i=data.Length-row-6;i>=row;i-=4)
            data[i]=(byte)Math.Min(data[i],Math.Min(data[i+4],data[i+row])+32);
    }
    static Image PrepareField(FieldSource source,byte[]? brushBuffer=null){
        int length=FieldLength(source.Width,source.Height);
        byte[] buffer=brushBuffer??fieldBuffers.Rent(length);
        try{
            var data=buffer.AsSpan(0,length);
            EncodeField(source,data);
            // Image owns its native data. Only the main thread uploads a texture.
            return Image.CreateFromData(source.Width+2*FieldPadding,source.Height+2*FieldPadding,false,Image.Format.Rgba8,data);
        }finally{
            if(brushBuffer==null)fieldBuffers.Return(buffer);
        }
    }
    ImageTexture Field(Region m,ImageTexture? reuse=null){
        using var image=PrepareField(CaptureField(m),terrainBrush==null?null:brushPixels??=new byte[FieldLength(m)]);
        if(reuse==null)return ImageTexture.CreateFromImage(image);
        reuse.Update(image);
        return reuse;
    }
}
