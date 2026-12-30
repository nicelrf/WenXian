using WenXian.Sim;
using Godot;
using System.Text.Json;
namespace WenXian.Game;

internal sealed partial class PixelArt {
    // Packed once into the world atlas. Draw calls take the set belonging to their own sect.
    internal sealed class CourtSet(int id){
        public readonly int Style=id/Sect.Tones;
        public readonly bool Recoloured=id%Sect.Tones!=0;
        public readonly Palette Paint=Book[id];
        public string Caption=>Family[Style]+" · "+Paint.Name+"  "+Paint.Code;
        public readonly Sprite[] Halls=new Sprite[10],Right=new Sprite[10],SmallHalls=new Sprite[10],SmallRight=new Sprite[10];
        public readonly Sprite[] Paving=new Sprite[3],Steps=new Sprite[3],Garden=new Sprite[6];
        public Sprite Arch,Landmark;
        public readonly Sprite[,] Stages=new Sprite[10,6];
        static int Variant(Building b){
            // Pairs share an elevation across the court. The next row has its
            // own entrance and roof, including on irregular expansion plots.
            int row=Math.Max(0,b.Number-1)/2;
            return b.Kind switch{
                Hall.Dorm when row%3!=0=>6+row%3,
                Hall.Elder when row%2!=0=>9,
                _=>(int)b.Kind
            };
        }
        public Sprite Site(Construction job){
            var sprite=Stages[Variant(job.Plot),job.Stage];
            return job.Plot.Anchor.x>0&&job.Plot.Kind!=Hall.Main?sprite.Mirrored():sprite;
        }
        public Sprite House(Building b,bool right,bool far){
            int i=Variant(b);
            return far?(right?SmallRight[i]:SmallHalls[i]):(right?Right[i]:Halls[i]);
        }
    }
    public readonly CourtSet[] Courts=new CourtSet[Sect.Looks];
    public Sprite Foundation;
    void LoadConstruction(){
        using var src=ReadArt("Construction");
        using var index=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ArtRoot+"Construction.json"));
        byte[] pixels=src.GetData();
        var frames=new Dictionary<string,Sprite>();
        foreach(var pair in index.RootElement.EnumerateObject()){
            var v=pair.Value;
            var area=new Rect2I(v[0].GetInt32(),v[1].GetInt32(),v[2].GetInt32(),v[3].GetInt32());
            frames.Add(pair.Name,Stamp(pixels,src.GetWidth(),area,new(v[4].GetSingle(),v[5].GetSingle()),false));
        }
        foreach(var (key,picture) in frames.OrderByDescending(kv=>kv.Value.Size.Y))
            frames[key]=picture with{Reduced=Mini(picture,1).Uv};
        for(int look=0;look<Courts.Length;look++)
        for(int i=0;i<10;i++)for(int step=0;step<6;step++){
            var court=Courts[look];
            int family=i==0||step>=4?court.Style:0;
            court.Stages[i,step]=frames[$"{family}{i}{step}"] with{Dye=look+1};
        }
        GD.Print($"CONSTRUCTION · {frames.Count} models · 6 stages · {Courts.Length} palettes");
    }
    static readonly string[] Family=["江南书院","青玉仙宫","朱金天阙"];
}
