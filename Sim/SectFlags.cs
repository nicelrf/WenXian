using System.Numerics;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

internal static partial class SectFlags {
    public const int Width=24, Height=18, Layouts=10, Trims=8;
    public readonly record struct Style(int Emblem,int Ground,int Palette,int Trim){
        // Keep slot widths stable when more designs are added to the catalogue.
        public int Id=>1+((Emblem<<12)|(Ground<<8)|(Palette<<4)|Trim);
    }
    public readonly record struct Palette(string Name,uint Field,uint Band,uint Emblem,uint Trim){
        public uint this[int i]=>i switch{0=>Field,1=>Band,2=>Emblem,_=>Trim};
    }
    public static readonly Palette[] Palettes=[
        new("松青",0x144a3c,0x32806b,0xffecc3,0x86bd9e),
        new("海蓝",0x1e4670,0x3b79aa,0xffefd2,0x9fc2ee),
        new("朱砂",0x82282b,0xbc5041,0xffe3a1,0xf2a177),
        new("赭黄",0x754719,0xae792c,0xfff1bf,0xe5ad59),
        new("青黛",0x3c306b,0x6c5daa,0xffedcf,0xad9fdd),
        new("墨黑",0x222a33,0x51606b,0xffecd8,0xa6b5ba),
        new("胭脂",0x832d56,0xb85d79,0xffeee4,0xeaa6b8),
        new("石绿",0x3e592b,0x6c8b42,0xfff0b8,0xc2cf79),
        new("月白",0xe9e7cd,0xbdbba1,0x263a3a,0x617b75),
        new("杏黄",0xffd291,0xe4a661,0x532723,0x97592b),
        new("浅绛",0xe8adbc,0xc68a9f,0x512339,0x89506d),
        new("雾蓝",0xb4dbec,0x80afc9,0x193359,0x477599)
    ];
    public static readonly string[] Grounds=["素地","上下","左右","斜分","上横带","下横带","竖幅","山形","斜带","两翼"];
    public static readonly string[] Borders=["素边","天边","地边","上下边","竖边","四角","双翼","外框"];
    static int Capacity=>Emblems.Length<<12;
    static readonly Lazy<(Style[] Styles,bool[] Valid)> catalog=new(Build);
    public static ReadOnlySpan<Style> All=>catalog.Value.Styles;
    public static bool Contains(int id)=>id>0&&id<=Capacity&&catalog.Value.Valid[id];
    public static Style Decode(int id){
        int n=id-1;
        return new(n>>12,(n>>8)&15,(n>>4)&15,n&15);
    }
    public static string Describe(Style s)=>$"{Palettes[s.Palette].Name} · {Emblems[s.Emblem].Name} · {Grounds[s.Ground]}";

    // Two ink planes encode the 12 by 9 thumbnail. Mirror the cloth
    // without counting the staff or a change in which way the flag hangs.
    readonly record struct Thumbnail(UInt128 Low,UInt128 High){
        public Thumbnail Add(int i,int value)=>new(
            Low|((UInt128)(value&1)<<i),High|((UInt128)(value>>1)<<i));
        public bool Near(Thumbnail other)=>UInt128.PopCount((Low^other.Low)|(High^other.High))<6;
    }
    static (Style[],bool[]) Build(){
        var styles=new List<Style>(Emblems.Length*Layouts*Palettes.Length*Trims);
        var valid=new bool[Capacity+1];
        for(int palette=0;palette<Palettes.Length;palette++){
            var p=Palettes[palette];
            if(Contrast(p.Field,p.Emblem)<3.4||Contrast(p.Band,p.Emblem)<3.4)continue;
            // The layout and trim use the same colour roles in every
            // palette. Colourways are curated as large, distinct swatches.
            var prior=new List<Thumbnail>();
            for(int trim=0;trim<Trims;trim++)
            for(int emblem=0;emblem<Emblems.Length;emblem++)
            for(int ground=0;ground<Layouts;ground++){
                var style=new Style(emblem,ground,palette,trim);
                Thumbnail normal=default,mirror=default;
                int size=0;
                for(int y=0;y<Height/2;y++)
                for(int x=0;x<Width/2;x++){
                    int ink=ThumbnailInk(style,x*2,y*2);
                    normal=normal.Add(y*(Width/2)+x,ink);
                    mirror=mirror.Add(y*(Width/2)+Width/2-1-x,ink);
                    if(ink==2)size++;
                }
                if(size<7||NearAny(prior,normal,mirror))continue;
                valid[style.Id]=true;styles.Add(style);prior.Add(normal);
            }
        }
        styles.Sort(static (a,b)=>a.Id.CompareTo(b.Id));
        return (styles.ToArray(),valid);
    }
    static bool NearAny(List<Thumbnail> prior,Thumbnail normal,Thumbnail mirror){
        foreach(var other in prior)
            if(normal.Near(other)||mirror.Near(other))return true;
        return false;
    }
    static int ThumbnailInk(Style style,int x,int y){
        const int vote=1;
        // One four-bit counter per pigment. Break ties in favour of the
        // darker trim/ink roles regardless of which way the cloth faces.
        int tally=(vote<<(4*Ink(style,x,y)))+(vote<<(4*Ink(style,x+1,y)))+
            (vote<<(4*Ink(style,x,y+1)))+(vote<<(4*Ink(style,x+1,y+1)));
        int best=0,ink=0;
        for(int i=0;i<4;i++){
            int count=(tally>>(4*i))&15;
            if(count<best)continue;
            best=count;ink=i;
        }
        return ink;
    }
    static double Contrast(uint a,uint b){
        static double Luminance(uint rgb){
            static double Linear(uint c){
                double s=(c&255)/255d;
                return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);
            }
            return .2126*Linear(rgb>>16)+.7152*Linear(rgb>>8)+.0722*Linear(rgb);
        }
        double x=Luminance(a)+.05,y=Luminance(b)+.05;
        return Math.Max(x,y)/Math.Min(x,y);
    }
    public static bool Symbol(int emblem,int x,int y)=>(uint)x<14&&(uint)y<12&&Emblems[emblem].Mask[y*14+x];
    public static int Ink(Style s,int x,int y)=>Symbol(s.Emblem,x-5,y-3)?2:FieldInk(s,x,y);
    public static int FieldInk(Style s,int x,int y){
        bool edge=s.Trim switch{
            1=>y<2,
            2=>y>=Height-2,
            3=>y<2||y>=Height-2,
            4=>x<3,
            5=>(x<5||x>=Width-5)&&(y<4||y>=Height-4),
            6=>x<3||x>=Width-3,
            7=>x<2||x>=Width-2||y<2||y>=Height-2,
            _=>false
        };
        if(edge)return 3;
        bool divided=s.Ground switch{
            1=>y>=Height/2,
            2=>x<Width/2,
            3=>x+y>=20,
            4=>y is >=3 and <8,
            5=>y is >=11 and <16,
            6=>x is >=7 and <17,
            7=>y>=8+Math.Abs(x-Width/2)/2,
            8=>Math.Abs(x+y-20)<4,
            9=>x<6||x>=Width-6,
            _=>false
        };
        return divided?1:0;
    }
}

public sealed partial class Sect {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int FlagStyle;
}

public sealed partial class World {
    int FlagRoll(Sect s,int channel)=>unchecked((int)(IdentityRoll(Seed,s.Id,channel)%(uint)SectFlags.All.Length));

    internal int SectFlag(Sect s)=>s.FlagStyle!=0?s.FlagStyle:SectFlags.All[FlagRoll(s,0x464c4147)].Id;

    void AssignSectFlag(Sect s){
        var all=SectFlags.All;
        int start=FlagRoll(s,0x464c4147);
        int map=Area[s.Site];
        var used=new HashSet<int>();
        var motifs=new int[SectFlags.Emblems.Length];
        var colours=new int[SectFlags.Palettes.Length];
        var here=Sites[s.Site];
        foreach(var other in Sects.Values){
            if(Area[other.Site]!=map)continue;
            int id=SectFlag(other);
            used.Add(id);
            var there=Sites[other.Site];
            if(Math.Abs(here.X-there.X)>950||Math.Abs(here.Y-there.Y)>950)continue;
            var flag=SectFlags.Decode(id);
            motifs[flag.Emblem]++;
            colours[flag.Palette]++;
        }
        int best=all[start].Id,bestCost=int.MaxValue;
        int stride=all.Length%1091==0?1:1091;
        for(int i=0;i<all.Length;i++){
            // Stepping through the sorted catalog would initially vary
            // little besides the border around the same motif.
            var flag=all[(int)((start+(long)stride*i)%all.Length)];
            int cost=(used.Contains(flag.Id)?1_000_000:0)+motifs[flag.Emblem]+colours[flag.Palette];
            if(cost>=bestCost)continue;
            best=flag.Id;bestCost=cost;
            if(cost==0)break;
        }
        s.FlagStyle=best;
    }

    internal bool ChangeSectFlag(Sect s,int flag){
        if(!Exists(s)||!SectFlags.Contains(flag))return false;
        s.FlagStyle=flag;
        return true;
    }
}
