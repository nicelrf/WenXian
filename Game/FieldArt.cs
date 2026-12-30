using Godot;
using System.Text.Json;
using V=Godot.Vector2;

namespace WenXian.Game;

// Blender renders share the same atlas, picking bits and draw batch as travellers.
// Every pin and ore highlight is in map units, independent of the source crop.
internal sealed partial class PixelArt {
    public Sprite Tailings,CliffDoor,Bridge,Stair,Rail,Timber,Offerings,Scrolls,Anvil,Desk;
    public readonly Sprite[] Shelves=new Sprite[4],Stalls=new Sprite[3],Banks=new Sprite[6],Retreats=new Sprite[4];
    public readonly Sprite[] Mines=new Sprite[24],FarMines=new Sprite[24];
    public readonly V[] MineCrystals=new V[24];
    public ImageTexture Alpine {get;private set;}=null!;
    internal byte[] ClothFlag {get;private set;}=[];
    public V CascadeOrigin {get;private set;}
    readonly Dictionary<V,Sprite> alpineFrames=[];
    public bool Grounded(Sprite s)=>alpineFrames.ContainsKey(s.Uv);
    int LoadYun(){
        using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ArtRoot+"Yun.json"));
        var manifest=doc.RootElement;
        var frames=new Dictionary<string,Sprite>();
        using var flora=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ArtRoot+"Riparian.json"));
        using var mountains=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ArtRoot+"Alpine.json"));
        using var alpine=ReadArt("Alpine");
        V dims=alpine.GetSize();
        alpine.PremultiplyAlpha();
        alpine.GenerateMipmaps();
        Alpine=ImageTexture.CreateFromImage(alpine);
        alpine.ClearMipmaps();
        var pixels=HalfSizePixels(alpine);
        for(int i=0;i<manifest.GetProperty("pages").GetInt32();i++){
            using var src=ReadArt("YunSet"+i);
            byte[] data=src.GetData();
            foreach(var entry in manifest.GetProperty("frames").EnumerateObject()){
                var f=entry.Value;
                if(f[0].GetInt32()!=i||flora.RootElement.TryGetProperty(entry.Name,out _))continue;
                var rect=new Rect2I(f[1].GetInt32(),f[2].GetInt32(),f[3].GetInt32(),f[4].GetInt32());
                V pin=new(f[5].GetSingle(),f[6].GetSingle());
                if(mountains.RootElement.TryGetProperty(entry.Name,out var cut)){
                    // Preserve the logical frame for distant views, sorting and
                    // picking. Only extend the painted area onto the slope.
                    var full=new Rect2I(cut[0].GetInt32(),cut[1].GetInt32(),cut[2].GetInt32(),cut[3].GetInt32());
                    var inset=new Vector2I(cut[4].GetInt32(),cut[5].GetInt32());
                    if(!full.Encloses(new(full.Position+inset,rect.Size*2)))
                        throw new InvalidDataException("山体图集尺寸错误 "+entry.Name);
                    var pick=Stamp(pixels,alpine.GetWidth(),new((full.Position+inset)/2,rect.Size),pin,false);
                    frames.Add(entry.Name,pick);
                    V uv=(V)full.Position/dims;
                    if(entry.Name=="Cascade")CascadeOrigin=uv;
                    else{
                        var hd=new Sprite(uv,(V)full.End/dims,pin+(V)inset/4,(V)full.Size/4);
                        alpineFrames.Add(pick.Uv,hd);
                        if(entry.Name=="Tailings")alpineFrames.Add(pick.Mirrored().Uv,hd.Mirrored());
                    }
                }else{
                    frames.Add(entry.Name,Stamp(data,src.GetWidth(),rect,pin,false));
                    if(entry.Name=="Flag"){
                        using var flag=src.GetRegion(rect);
                        ClothFlag=flag.GetData();
                    }
                }
            }
        }
        if(alpineFrames.Count!=Peaks.Length+Mines.Length+2||CascadeOrigin==default)
            throw new InvalidDataException("山体或矿山视角缺失");
        GD.Print($"ALPINE · {Peaks.Length+Mines.Length} mountains + tailings + waterfall · {dims}");
        LoadRiparian(frames,flora.RootElement);
        // Pack native frames first in the manifest's height order. Interleaving
        // their half-size copies leaves unusable gaps in the skyline.
        foreach(var (key,s) in frames.OrderByDescending(e=>e.Value.Size.Y)){
            if(key!="Cascade")frames[key]=s with{Reduced=Mini(s,1).Uv};
        }
        TravelArt();
        void Set(string name,Sprite[] full,Sprite[]? distant=null){
            for(int i=0;i<full.Length;i++){
                var s=full[i]=frames[name+i];
                if(distant!=null)distant[i]=Mini(s,3);
            }
        }
        Set("Tree",Trees,FarTrees);Set("Peak",Peaks,FarPeaks);Set("Mine",Mines,FarMines);
        Set("Grass",Grass);Set("Rock",ShoreRocks);Set("Shore",Banks);
        Set("Rim",Margins);
        Set("Stall",Stalls);Set("Retreat",Retreats);
        for(int i=0;i<Mines.Length;i++){
            var pt=manifest.GetProperty("ledges")[i];
            MineCrystals[i]=new(pt[0].GetSingle(),pt[1].GetSingle());
        }
        for(int i=0;i<Shelves.Length;i++)Shelves[i]=frames["Shelf"] with{Dye=Book.Length+i+1};
        Tailings=frames["Tailings"];
        Cascade=frames["Cascade"];Jetty=frames["PierUp"];JettyDown=frames["PierDown"];
        CanopyBoat=frames["SampanUp"];CanopyDown=frames["SampanDown"];Post=frames["Post"];Boundary=frames["Boundary"];
        CliffDoor=frames["CliffDoor"];Bridge=frames["Bridge"];Stair=frames["Stair"];Rail=frames["Rail"];
        Timber=frames["Timber"];Offerings=frames["Offerings"];Scrolls=frames["Scrolls"];
        Anvil=frames["Anvil"];Desk=frames["Desk"];Foundation=frames["Foundation"];
        OrnamentTrees[0]=Trees[2];OrnamentTrees[1]=Trees[5];OrnamentTrees[2]=Trees[9];
        LoadCourts(frames);
        GD.Print($"YUN · {frames.Count} frames · {Peaks.Length} peaks · {Mines.Length} ore views · {Trees.Length} trees");
        return frames.Count;
    }
}
