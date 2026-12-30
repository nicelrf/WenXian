using WenXian.Sim;

internal static class SectFlagTests {
    public static void Run(Rules rules,Action<bool,string> check,string output){
        var all=SectFlags.All.ToArray();
        Console.WriteLine($"SECT FLAGS {all.Length}; emblems {all.Select(f=>f.Emblem).Distinct().Count()}; palettes {all.Select(f=>f.Palette).Distinct().Count()}");
        check(all.Length>=10_000,"usable cloth patterns after contrast and thumbnail checks");
        check(all.All(f=>SectFlags.Contains(f.Id)&&SectFlags.Decode(f.Id)==f),"catalogue IDs are valid and round-trip");
        var keys=new HashSet<string>();
        foreach(var f in all){
            string face=Face(f,false),mirrored=Face(f,true);
            if(!keys.Add(string.CompareOrdinal(face,mirrored)<=0?face:mirrored))
                throw new Exception("Duplicate visible face: "+f.Id);
        }
        check(keys.Count==all.Length,"independent pixel check, including reflected faces");
        File.WriteAllLines(Path.Combine(output,"旗式目录.csv"),
            new[]{"编号,主纹,旗底,配色,辅纹"}.Concat(all.Select(f=>
                $"{f.Id},{SectFlags.Emblems[f.Emblem].Name},{SectFlags.Grounds[f.Ground]},{SectFlags.Palettes[f.Palette].Name},{SectFlags.Borders[f.Trim]}")));

        var world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0});
        var a=world.SpawnOnLand(0,new BirthPlan{Name="沈照雪",Roots=1});
        var b=world.SpawnOnLand(1,new BirthPlan{Name="顾清河",Roots=1});
        a.Stones=b.Stones=1000;
        world.Promote(a,true);world.Promote(b,true);
        check(world.FoundSect(a)&&world.FoundSect(b),"two sects can found");
        var first=world.Sects[a.Site];var second=world.Sects[b.Site];
        check(first.FlagStyle!=second.FlagStyle&&SectFlags.Contains(first.FlagStyle)&&SectFlags.Contains(second.FlagStyle),
            "different valid flag styles assigned on founding");
        int custom=all.First(f=>f.Id!=first.FlagStyle&&f.Id!=second.FlagStyle).Id;
        check(!world.ChangeSectFlag(first,0)&&world.ChangeSectFlag(second,custom)&&second.FlagStyle==custom,
            "intervention validates styles and changes any existing sect");
        var loaded=Storage.Decode(Storage.Encode(world),rules);
        check(loaded.Sects[second.Site].FlagStyle==custom&&loaded.Sects[first.Site].FlagStyle==first.FlagStyle,
            "automatic and player-selected flags survive save and load");
        world.Advance(World.Month);loaded.Advance(World.Month);
        check(Storage.Hash(world)==Storage.Hash(loaded),"simulation continues identically after reload");
    }

    static string Face(SectFlags.Style flag,bool mirror){
        var pixels=new char[SectFlags.Width*SectFlags.Height];
        for(int y=0;y<SectFlags.Height;y++)
        for(int x=0;x<SectFlags.Width;x++)
            pixels[y*SectFlags.Width+x]=(char)(4*flag.Palette+SectFlags.Ink(flag,mirror?SectFlags.Width-1-x:x,y));
        return new string(pixels);
    }
}
