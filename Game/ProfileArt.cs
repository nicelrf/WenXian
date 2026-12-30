using Godot;
using System.Text.Json;
using WenXian.Sim;
using GFile=Godot.FileAccess;

namespace WenXian.Game;

// The same colours and outfit survive both birthdays and a reload.
// Never consume the world's simulation random stream for an illustration.
internal readonly record struct ProfileLook(int Model,string Robe,int Dye,int Hair,int Eyes,int Style=0,bool Elder=false,int Daily=-1,bool Monochrome=false)
{
    public bool Adult=>Model>=20;
    public static ProfileLook For(World w,Actor p)=>Wearing(w,p,w.OutfitOf(p));
    public static ProfileLook Wearing(World w,Actor p,Attire dress)=>
        Dressed(w,p.Id,p.BodyIdentity,p.Age(w.Tick),p.AppearanceShare(w.Tick)>=.70,dress);
    public static ProfileLook? Memorial(World w,Dead d)=>d.LastDress==0?null:
        Dressed(w,d.Id,d.BorrowedBody>0?d.BorrowedBody:d.Id,d.Age,(d.LastDress&Attire.ElderFlag)!=0,null,d.LastDress);
    static ProfileLook Dressed(World w,int id,int body,int age,bool elder,Attire? live,ushort memory=0){
        var identity=Attire.Identity(w.Seed,body,w.Woman(id));
        var dress=live??Attire.Recall(memory,identity.Body);
        int number=dress.Fancy?dress.Number:0;
        var look=Assemble(identity.Face,dress.Body,number,dress.Dye,identity.Hair,identity.Eyes,identity.Style,age);
        return look with {Elder=look.Adult&&elder,Monochrome=memory!=0,
            Daily=dress.Fancy?-1:dress.Number-1+(dress.Series=='S'?4:0)};
    }
    // The full design catalogue is still available to the offline art probes.
    public static ProfileLook Choose(int seed,int id,bool female,int age){
        var r=Attire.Identity(seed,id,female);
        return Assemble(r.Face,r.Body,r.Favourite,r.Dye,r.Hair,r.Eyes,r.Style,age);
    }
    static ProfileLook Assemble(int face,char series,int number,int dye,int hair,int eyes,int style,int age){
        int model=age>=16?20+"BDCP".IndexOf(series):face+(series is 'B' or 'D'?5:0)+(age>=10?10:0);
        return new(model,$"{series}{number:000}",dye,hair,eyes,age>=16?CompatibleStyle(series,number,hair,style):0);
    }
    // Keep the dye and use an intact pair of layers when a hairline or braid has
    // visible gaps. D072 is usable where the robe covers the lower braid.
    public static int CompatibleStyle(char type,int robe,int hair,int style){
        if(type=='D'&&style==72&&robe is not (5 or 12 or 20 or 48 or 49 or 55 or 63 or 78 or 80 or 83))return 68;
        if(hair==0)return style;
        return (type,style) switch{
            ('B',23 or 72)=>15, ('B',25 or 71)=>28,
            ('D',6 or 19)=>7, ('D',61 or 73)=>84,
            ('B',1 or 11 or 14) when hair==4=>13,
            ('B',17 or 97) when hair==4=>47,
            ('D',31 or 33 or 35) when hair==4=>37,
            ('D',36 or 40 or 44 or 70) when hair==4=>48,
            ('C',4 or 15 or 23) when hair==4=>28,
            ('C',25 or 34 or 35) when hair==4=>77,
            ('C',22 or 27 or 32) when hair==4=>29,
            ('C',31 or 40 or 79) when hair==4=>21,
            ('C',88 or 90 or 91) when hair==4=>87,
            ('C',24 or 43) when hair==4=>26,
            ('P',8 or 20 or 32) when hair==4=>7,
            ('P',49 or 74 or 86 or 95) when hair==4=>37,
            ('P',28 or 29 or 38 or 39) when hair==4=>30,
            ('P',45 or 51 or 53) when hair==4=>54,
            ('P',57 or 58 or 62) when hair==4=>64,
            ('P',82 or 83 or 97) when hair==4=>84,
            _=>style
        };
    }
}

internal sealed class ProfileArt : IDisposable
{
    const int Width=543,Height=724;
    static readonly Rect2I Frame=new(0,0,Width,Height);
    sealed record Index(Dictionary<string,int[]> files,Dictionary<string,int[]> fits,Dictionary<string,string>? names=null);
    sealed class Album(string path,uint magic){
        public readonly string Path=path;
        public readonly uint Magic=magic;
        public Index? Catalog;
        public ulong Start;
        public bool Unavailable;
    }
    readonly Album youth=new("res://Data/Youth.wxa",0x31595857), adult=new("res://Data/Adult.wxa",0x31415857);
    readonly Album daily=new("res://Data/Daily.wxa",0x31445857);
    sealed class Entry(CanvasTexture large){
        public readonly CanvasTexture Large=large;
        public CanvasTexture? Icon;
        public long Use;
    }
    readonly Dictionary<ProfileLook,Entry> cache=new();
    long lastUse;
    public bool Cached(ProfileLook look)=>cache.ContainsKey(look);
    sealed record Portrait(Image Full,Image? Icon) : IDisposable {
        public void Dispose(){Icon?.Dispose();Full.Dispose();}
    }
    Task<Portrait>? decoding;
    ProfileLook decodingLook;

    // Horizontal centres on the half-size canvas, following the poses of the twenty
    // young models, then adult B, D, C and P. Keep the entire original for inspection.
    static readonly int[] centres=[278,299,279,274,286,316,298,299,319,285,
                                    276,302,267,315,284,311,296,300,316,295,310,310,275,294];
    static Image UpperBody(Image image,ProfileLook look){
        // Measure only the upper silhouette, so raised arms and broad sleeves cannot
        // shift the face. Ignore nearly transparent flyaways when framing a bun.
        int first=180,minX=Width,maxX=0;
        using(var crown=image.GetRegion(new Rect2I(0,0,Width,180))){
            var rgba=crown.GetData();
            for(int y=0;y<180;y++)for(int x=0;x<Width;x++){
                if(rgba[(y*Width+x)*4+3]<48)continue;
                first=Math.Min(first,y);minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);
            }
        }
        int w=look.Model<10?333:315;
        int centre=centres[look.Model];
        if(look.Model is 20 or 21){
            // Leave space on the right for the raised hand in both Yulan poses.
            centre=332;
            w=Math.Clamp(516-minX+8,366,405);
        }
        w=Math.Max(w,maxX-minX+17);
        w=(w+2)/3*3;
        int left=Math.Clamp(centre-w/2,maxX+9-w,minX-8);
        int top=first-14,h=w*4/3;
        var icon=Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
        icon.BlitRect(image,new Rect2I(left,Math.Max(0,top),w,h),new(0,Math.Max(0,-top)));
        icon.Resize(150,200,Image.Interpolation.Lanczos);
        return icon;
    }

    static GFile OpenAlbum(Album album){
        var file=GFile.Open(album.Path,GFile.ModeFlags.Read)??throw new IOException(album.Path);
        try{
            if(album.Catalog==null){
                if(file.Get32()!=album.Magic)throw new InvalidDataException("立绘图录版本不符");
                uint size=file.Get32();
                if(size>2_000_000)throw new InvalidDataException("立绘图录索引异常");
                album.Catalog=JsonSerializer.Deserialize<Index>(file.GetBuffer(size))??throw new InvalidDataException(album.Path);
                album.Start=file.GetPosition();
            }
            return file;
        }catch{file.Dispose();throw;}
    }
    public string RobeName(string id){
        Finish(null,true);
        if(daily.Catalog==null&&!daily.Unavailable){
            try{using var file=OpenAlbum(daily);}
            catch(IOException){return id;}
        }
        return daily.Catalog?.names?.GetValueOrDefault(id)??id;
    }
    // The only worker owns its streams, local CPU images and album indexes
    // until it hands them back. It never accesses the world, scene or GPU.
    Portrait Decode(ProfileLook look,bool icon){
        var album=look.Adult?adult:youth;
        using var file=OpenAlbum(album);
        var image=Compose(file,album.Catalog!,album.Start,look);
        Image? small=null;
        try{
            if(icon)small=UpperBody(image,look);
            if(look.Monochrome){
                Grayscale(image);
                if(small!=null)Grayscale(small);
            }
            return new(image,small);
        }catch{small?.Dispose();image.Dispose();throw;}
    }
    // Work only on this decode's own composited images. Keep alpha intact, including wisps of hair.
    static void Grayscale(Image image){
        var rgba=image.GetData();
        for(int i=0;i<rgba.Length;i+=4){
            byte value=(byte)((54*rgba[i]+183*rgba[i+1]+19*rgba[i+2]+128)>>8);
            rgba[i]=rgba[i+1]=rgba[i+2]=value;
        }
        image.SetData(image.GetWidth(),image.GetHeight(),false,Image.Format.Rgba8,rgba);
    }
    Entry Upload(ProfileLook look,Portrait pixels){
        static CanvasTexture Texture(Image src)=>new(){DiffuseTexture=ImageTexture.CreateFromImage(src),
            TextureFilter=CanvasItem.TextureFilterEnum.Linear};
        if(!cache.TryGetValue(look,out var pair)){
            if(cache.Count>=24)Evict();
            cache.Add(look,pair=new Entry(Texture(pixels.Full)));
        }
        if(pixels.Icon!=null)pair.Icon??=Texture(pixels.Icon);
        pair.Use=++lastUse;
        return pair;
    }
    void Failed(ProfileLook look,Exception error){
        var album=look.Daily>=0?daily:look.Adult?adult:youth;
        album.Unavailable=true;
        GD.PushWarning("立绘读取失败，保留文字信息页。",album.Path," ",error.Message);
    }
    // The inspector polls on redraw. The wardrobe, synchronous probes and
    // shutdown join the single decoder before touching the album indexes.
    void Finish(ProfileLook? requested,bool wait){
        if(decoding==null||!wait&&!decoding.IsCompleted)return;
        var job=decoding;decoding=null;
        try{
            using var pixels=job.GetAwaiter().GetResult();
            // Any visible row can poll first. Cache the finished row under its own key only.
            if(requested.HasValue)Upload(decodingLook,pixels);
        }catch(Exception e){Failed(decodingLook,e);}
    }
    public CanvasTexture? Get(ProfileLook look,bool large=false)=>Resolve(look,large,false,out _);
    public CanvasTexture? Resolve(ProfileLook look,bool large,bool background,out bool loading){
        loading=false;
        Finish(look,!background);
        if(cache.TryGetValue(look,out var pair)){
            pair.Use=++lastUse;
            if(large)return pair.Large;
            if(pair.Icon!=null)return pair.Icon;
        }
        var album=look.Adult?adult:youth;
        if(album.Unavailable||look.Daily>=0&&daily.Unavailable)return null;
        if(background){
            // No queue of abandoned faces when the player clicks through
            // the roster. Only the current look can be posted to the UI.
            if(decoding==null){
                decodingLook=look;
                decoding=Task.Run(()=>Decode(look,true));
            }
            loading=true;return null;
        }
        try{
            using var pixels=Decode(look,!large);
            pair=Upload(look,pixels);
            return large?pair.Large:pair.Icon;
        }catch(Exception e){Failed(look,e);return null;}
    }

    Image Compose(GFile file,Index index,ulong start,ProfileLook look){
        Image Read(string key,bool mask=false){
            var loc=index.files[key];
            file.Seek(start+(ulong)loc[0]);
            var bytes=file.GetBuffer(loc[1]);
            Image img=new();
            if((mask?img.LoadPngFromBuffer(bytes):img.LoadWebpFromBuffer(bytes))!=Error.Ok){
                img.Dispose();throw new InvalidDataException(key);
            }
            img.Convert(Image.Format.Rgba8);
            return img;
        }
        if(look.Daily>=0){
            using var stream=OpenAlbum(daily);
            int model=look.Adult?look.Model-20:4+look.Model/5;
            string key=$"{model}/{look.Daily}/{look.Dye}";
            var loc=daily.Catalog!.files[key];
            stream.Seek(daily.Start+(ulong)loc[0]);
            using var outfit=new Image();
            if(outfit.LoadWebpFromBuffer(stream.GetBuffer(loc[1]))!=Error.Ok)throw new InvalidDataException(key);
            outfit.Convert(Image.Format.Rgba8);
            string body=look.Adult?look.Robe[0]+"/":look.Model+"/";
            string styleId=look.Adult?$"{look.Robe[0]}{look.Style:000}/":body;
            using var portraitHead=Read(body+(look.Elder?"elder":"head")+look.Eyes);
            using var bangs=Read(styleId+"front"+look.Hair);
            Vector2I pos=Vector2I.Zero;
            if(!look.Adult){
                var at=daily.Catalog.fits[$"{look.Model}/{look.Daily}"];
                pos=new(at[0],at[1]);
                if(at[2]<0)outfit.FlipX();
                int w=Math.Abs(at[2]);
                if(w!=Width)outfit.Resize(w,(int)Math.Round(w*4d/3),Image.Interpolation.Lanczos);
                // The painted collar already includes the lower neck. Feather only
                // the overlap below the jaw, leaving the head and features intact.
                int jaw=at[3]+1;
                var rect=new Rect2I(0,jaw,Width,Math.Max(1,350-jaw));
                using var band=portraitHead.GetRegion(rect);
                var data=band.GetData();
                for(int i=3;i<data.Length;i+=4){
                    int row=i/(Width*4);
                    data[i]=(byte)(data[i]*Math.Max(0,18-row)/18);
                }
                band.SetData(Width,rect.Size.Y,false,Image.Format.Rgba8,data);
                portraitHead.BlitRect(band,new Rect2I(Vector2I.Zero,rect.Size),rect.Position);
            }
            var picture=Read(styleId+"rear"+look.Hair);
            picture.BlendRect(outfit,new Rect2I(Vector2I.Zero,outfit.GetSize()),pos);
            picture.BlendRect(portraitHead,Frame,Vector2I.Zero);
            picture.BlendRect(bangs,Frame,Vector2I.Zero);
            return picture;
        }
        if(look.Adult){
            char type=look.Robe[0];
            string style=$"{type}{look.Style:000}";
            using var face=Read(type+(look.Elder?"/elder":"/head")+look.Eyes);
            string elderRobe=look.Robe+"/elderRobe"+look.Dye;
            using var robe=Read(look.Elder&&index.files.ContainsKey(elderRobe)?elderRobe:look.Robe+"/robe"+look.Dye);
            using var fringe=Read(style+"/front"+look.Hair);
            var back=Read(style+"/rear"+look.Hair);
            back.BlendRect(face,Frame,Vector2I.Zero);
            back.BlendRect(robe,Frame,Vector2I.Zero);
            back.BlendRect(fringe,Frame,Vector2I.Zero);
            return back;
        }
        string id=look.Model+"/",fit=id+look.Robe;
        var place=index.fits[fit];
        using var head=Read(id+"head"+look.Eyes);
        using var coat=Read(look.Robe+"/"+look.Dye);
        using var front=Read(id+"front"+look.Hair);
        using var clips=Read(fit,true);
        using var dress=Image.CreateEmpty(Width,Height,false,Image.Format.Rgba8);
        int width=Math.Abs(place[2]);
        if(place[2]<0)coat.FlipX();
        coat.Resize(width,(int)Math.Round((double)width*coat.GetHeight()/coat.GetWidth()),Image.Interpolation.Lanczos);
        dress.BlitRect(coat,new Rect2I(Vector2I.Zero,coat.GetSize()),new(place[0],place[1]));

        // Reproduce fit.cjs draw order. Only layer opacity is masked. No retouching or deformation.
        var strip=new Rect2I(0,place[3],Width,clips.GetHeight());
        var masks=clips.GetData();
        void Overlay(string key){
            using var layer=Read(id+key);
            using var band=layer.GetRegion(strip);
            var pixels=band.GetData();
            for(int i=0;i<pixels.Length;i+=4)
                pixels[i+3]=(byte)((pixels[i+3]*masks[i+1]+127)/255);
            band.SetData(Width,strip.Size.Y,false,Image.Format.Rgba8,pixels);
            dress.BlendRect(band,new Rect2I(Vector2I.Zero,strip.Size),strip.Position);
        }
        if(place[4]==0)Overlay("lining");
        using(var chin=head.GetRegion(strip))
        using(var band=dress.GetRegion(strip)){
            var face=chin.GetData();var pixels=band.GetData();
            for(int i=0;i<pixels.Length;i+=4){
                int cover=(face[i+3]*masks[i]+127)/255;
                pixels[i+3]=(byte)((pixels[i+3]*(255-cover)+127)/255);
            }
            band.SetData(Width,strip.Size.Y,false,Image.Format.Rgba8,pixels);
            dress.BlitRect(band,new Rect2I(Vector2I.Zero,strip.Size),strip.Position);
        }
        if(place[4]!=0)Overlay("lining");
        else if(index.files.ContainsKey(id+"lapel"))Overlay("lapel");

        var portrait=Read(id+"rear"+look.Hair);
        portrait.BlendRect(head,Frame,Vector2I.Zero);
        portrait.BlendRect(dress,Frame,Vector2I.Zero);
        portrait.BlendRect(front,Frame,Vector2I.Zero);
        return portrait;
    }
    void Evict(){
        if(cache.Remove(cache.MinBy(e=>e.Value.Use).Key,out var pair)){
            pair.Icon?.DiffuseTexture.Dispose();pair.Icon?.Dispose();
            pair.Large.DiffuseTexture.Dispose();pair.Large.Dispose();
        }
    }
    public void Dispose(){Finish(null,true);while(cache.Count>0)Evict();}
}
