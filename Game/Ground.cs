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
    // A map contains one padded RGBA field, tiled for partial uploads.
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
    static int FieldLength(int width,int height)=>4*(width+2*FieldPadding)*(height+2*FieldPadding);
    readonly record struct FieldSource(int Width,int Height,byte[] Cells);
    static FieldSource CaptureField(Region m)=>new(m.Width,m.Height,m.Cells);
    static void EncodeField(FieldSource m,Span<byte> data,int x0,int y0,int stride,int height){
        // R land mask, G vegetation and peaks, B distance across water, A valley.
        // Pad past the eight-cell colour ramp so water reaches deep sea before
        // clamp-to-edge sampling starts, even on an imported border of land.
        MemoryMarshal.Cast<byte,uint>(data).Fill(BitConverter.IsLittleEndian?0x00ff0000u:0x0000ff00u);
        int left=Math.Max(0,x0),right=Math.Min(m.Width,x0+stride);
        int bottom=Math.Min(m.Height,y0+height);
        for(int y=Math.Max(0,y0);y<bottom;y++){
            int i=4*((y-y0)*stride+left-x0),k=y*m.Width+left;
            for(int x=left;x<right;x++,k++,i+=4){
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
    static Image PrepareField(FieldSource source){
        int length=FieldLength(source.Width,source.Height);
        byte[] buffer=fieldBuffers.Rent(length);
        try{
            var data=buffer.AsSpan(0,length);
            EncodeField(source,data,-FieldPadding,-FieldPadding,source.Width+2*FieldPadding,source.Height+2*FieldPadding);
            // Image owns its native data. Only the main thread uploads a texture.
            return Image.CreateFromData(source.Width+2*FieldPadding,source.Height+2*FieldPadding,false,Image.Format.Rgba8,data);
        }finally{
            fieldBuffers.Return(buffer);
        }
    }
    // At most 16 x 16 layers on a 5000-square map. Each layer includes
    // one texel of its neighbours for filtering across internal boundaries.
    const int FieldSide=320,PageSize=FieldSide+2;
    static int PageCount(int pixels)=>(pixels+FieldSide-1)/FieldSide;
    static Texture2DArray UploadField(Image image){
        int width=image.GetWidth(),height=image.GetHeight();
        var pages=new Godot.Collections.Array<Image>();
        try{
            for(int y=0;y<height;y+=FieldSide)for(int x=0;x<width;x+=FieldSide){
                var page=Image.CreateEmpty(PageSize,PageSize,false,Image.Format.Rgba8);
                pages.Add(page);
                int left=Math.Max(0,x-1),top=Math.Max(0,y-1);
                page.BlitRect(image,new Rect2I(left,top,Math.Min(width,x+FieldSide+1)-left,
                    Math.Min(height,y+FieldSide+1)-top),new Vector2I(left-x+1,top-y+1));
            }
            var result=new Texture2DArray();
            var error=result.CreateFromImages(pages);
            if(error!=Error.Ok){result.Dispose();throw new InvalidDataException("地形纹理上传失败 "+error);}
            return result;
        }finally{
            foreach(var page in pages)page.Dispose();
            pages.Clear();
        }
    }
    readonly HashSet<int> pendingPages=[],editedPages=[];
    void MarkFieldPage(int x,int y,int side){
        var m=terrainBrush!.Draft;
        // One bilinear texel plus the entire 8-cell water ramp.
        int columns=PageCount(m.Width+2*FieldPadding);
        int right=Math.Min(columns-1,(x+side-1+2*FieldPadding)/FieldSide);
        int bottom=Math.Min(PageCount(m.Height+2*FieldPadding)-1,(y+side-1+2*FieldPadding)/FieldSide);
        for(int j=y/FieldSide;j<=bottom;j++)for(int i=x/FieldSide;i<=right;i++)
            pendingPages.Add(j*columns+i);
    }
    void UpdateFieldPages(Region m,HashSet<int> pages){
        if(pages.Count==0)return;
        const int halo=FieldPadding,width=PageSize+2*halo;
        int columns=PageCount(m.Width+2*FieldPadding);
        byte[] buffer=fieldBuffers.Rent(4*width*width);
        try{
            var data=buffer.AsSpan(0,4*width*width);
            foreach(int layer in pages){
                int x=layer%columns*FieldSide-1-FieldPadding,y=layer/columns*FieldSide-1-FieldPadding;
                EncodeField(CaptureField(m),data,x-halo,y-halo,width,width);
                for(int j=0;j<PageSize;j++)
                    data.Slice(4*((j+halo)*width+halo),4*PageSize).CopyTo(data[(4*j*PageSize)..]);
                using var page=Image.CreateFromData(PageSize,PageSize,false,Image.Format.Rgba8,data[..(4*PageSize*PageSize)]);
                fieldTexture!.UpdateLayer(page,layer);
            }
        }finally{fieldBuffers.Return(buffer);}
    }
}
