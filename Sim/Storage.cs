using System.Buffers.Binary;
using System.Text.Json;
using System.Security.Cryptography;
namespace WenXian.Sim;

public static class Storage
{
    public const int Version=45;
    public const int MaxPayloadBytes=256*1024*1024;
    const int Magic=0x57585331, HeaderBytes=44;
    internal static void CheckSize(long size){
        if(size>MaxPayloadBytes)throw new InvalidDataException("卷宗压缩后超过 256 MiB 上限，原档和备份未改动");
        if(size<=0)throw new InvalidDataException("卷宗长度不符");
    }
    // Separate the world envelope from the unrelated JSON settings presets.
    // No rename or backup rotation until encoding, size checks and flush succeed.
    static long Commit(string file,Action<Stream> write){
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            long length;
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)){
                write(stream);length=stream.Length;stream.Flush(true);
            }
            if(File.Exists(file))File.Replace(tmp,file,file+".bak",true);
            else File.Move(tmp,file);
            return length;
        }finally{
            try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public static void Replace(string file,byte[] data){
        using var input=new MemoryStream(data,false);
        Verify(input);
        Commit(file,stream=>stream.Write(data));
    }
    public static long Write(string file,World world)=>Commit(file,stream=>EncodeTo(stream,world));
    public static byte[] Encode(World world){
        using var data=new MemoryStream();
        EncodeTo(data,world);
        return data.ToArray();
    }
    // Validate before writing a slot, and before any restore pass enumerates these collections.
    static void CheckActorData(World world){
        if(world.People==null)throw new InvalidDataException("修士名册缺失");
        foreach(var p in world.People){
            if(p==null)throw new InvalidDataException("修士记录缺失");
            if(string.IsNullOrWhiteSpace(p.Name))throw new InvalidDataException($"修士 {p.Id} 姓名缺失");
            if(p.Stones<0||p.OreCredit<0)throw new InvalidDataException($"{p.Name}的灵石余额或待领矿款异常");
            if(p.Values is not {Length:8})throw new InvalidDataException($"{p.Name}的八维记录异常");
            if(p.History==null)throw new InvalidDataException($"{p.Name}的生平缺失");
            if(p.Links==null||p.Links.Values.Any(static bond=>bond==null))throw new InvalidDataException($"{p.Name}的人际关系记录缺失");
            if(p.Cargo==null||p.Cargo.Exists(static load=>load==null))throw new InvalidDataException($"{p.Name}的运矿清单缺失");
        }
    }
    static void EncodeTo(Stream output,World world){
        CheckActorData(world);
        output.Position=HeaderBytes;
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var body=new PayloadWriter(output,hash);
        SavedHistory.Write(body,world);
        CheckSize(body.Length);
        Span<byte> header=stackalloc byte[HeaderBytes];
        BinaryPrimitives.WriteInt32LittleEndian(header,Magic);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..],Version);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..],(int)body.Length);
        hash.GetHashAndReset(header[12..]);
        output.Position=0;
        output.Write(header);
    }
    // The compressor can also write on disposal. Enforce the limit here so
    // no path can even stage a payload that would fail the reader's limit.
    internal sealed class PayloadWriter(Stream output,IncrementalHash hash):Stream
    {
        long size;
        public override void Write(ReadOnlySpan<byte> data){
            if(data.IsEmpty)return;
            CheckSize(size+data.Length);
            output.Write(data);hash.AppendData(data);size+=data.Length;
        }
        public override void Write(byte[] data,int offset,int count)=>Write(data.AsSpan(offset,count));
        public override long Length=>size;
        public override bool CanRead=>false;
        public override bool CanSeek=>false;
        public override bool CanWrite=>true;
        public override long Position {get=>size;set=>throw new NotSupportedException();}
        public override void Flush()=>output.Flush();
        public override int Read(byte[] data,int offset,int count)=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
    }
    static void Verify(Stream input){
        CheckSize(input.Length-HeaderBytes);
        Span<byte> header=stackalloc byte[HeaderBytes];
        input.ReadExactly(header);
        if(BinaryPrimitives.ReadInt32LittleEndian(header)!=Magic||BinaryPrimitives.ReadInt32LittleEndian(header[4..])!=Version)
            throw new InvalidDataException("不支持的卷宗版本，保留原档");
        int len=BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        CheckSize(len);
        if(len!=input.Length-HeaderBytes)throw new InvalidDataException("卷宗长度不符");
        Span<byte> digest=stackalloc byte[32];
        SHA256.HashData(input,digest);
        if(!digest.SequenceEqual(header[12..]))throw new InvalidDataException("卷宗校验失败，可读取备份");
        input.Position=HeaderBytes;
    }
    public static World Read(string file,Rules rules){
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,65536);
        return DecodeFrom(input,rules);
    }
    public static World Decode(byte[] bytes,Rules rules){
        using var input=new MemoryStream(bytes,false);
        return DecodeFrom(input,rules);
    }
    static World DecodeFrom(Stream input,Rules rules){
        Verify(input);
        var w=SavedHistory.Read(input);
        CheckActorData(w);
        // A packaged world without dated disputes starts its first interval
        // now. Its entire age is not evidence of uninterrupted peace.
        if(!w.Config.ContainsKey("grudgeYears")&&w.Borders!=null)
            foreach(var r in w.Borders)if(r is {Disputes:>0})r.LastDispute=w.Tick;
        HeartDefaults(w.Config,rules);
        bool legacyInsight=!w.CenturyInsight;
        if(legacyInsight){
            if(w.Config.GetValueOrDefault("insight",-1)!=0)w.Config["insight"]=rules.Default["insight"];
            w.CenturyInsight=true;
        }
        rules.Validate(w.Config);
        w.skillSchema=rules;
        foreach(var law in w.Laws)SkillRules.Validate(law,law?.SkillValues,rules);
        w.ReadMindRules();w.ReadStageRules();
        w.BuildAtlas();
        if(w.Tick<0||w.State==0)throw new InvalidDataException("世界时间或随机状态异常");
        if(w.Rebirths<0||w.Rebirths>w.Past.Count/2||w.Sold<0||w.Visitors<0||w.Visitors>w.Seq||w.ChosenSex.Keys.Any(id=>id<=0||id>w.Seq))
            throw new InvalidDataException("入世或交易记录异常");
        if(w.BoatSeq<0||w.SwordSeq<0)throw new InvalidDataException("法器编号异常");
        var swords=new HashSet<int>();var boats=new HashSet<int>();
        double toolMax=Math.Max(rules.ById["swordRange"].Max,rules.ById["boatRange"].Max);
        double escapeMax=Math.Max(rules.ById["escape2"].Max,rules.ById["escape3"].Max);
        w.RestoreWearables();
        foreach(var p in w.People){
            if(p.GiftFlight is {} loan&&(!w.ValidGiftBoat(p,loan)||!boats.Add(loan.Number)))
                throw new InvalidDataException("送礼借舟编号重复或行程不符");
            if(p.NatureKeys.IsEmpty||p.LeanYears is <-1 or >19)throw new InvalidDataException("修士心性或拮据年限异常");
            if(!double.IsFinite(p.Fatigue)||p.Fatigue is <0 or >1||p.Leg is {Valid:false})
                throw new InvalidDataException("行路体力或脚程异常");
            if(!double.IsFinite(p.ToolSpent+p.EscapeSpent)||p.ToolSpent<0||p.EscapeSpent<0||
               p.ToolSpent>toolMax+1e-6||p.EscapeSpent>escapeMax+1e-6||p.Leg is {FlightCapacity:<0})
                throw new InvalidDataException("飞行余程异常");
            if(p.Step!=null&&!p.Step.Valid(w.Tick))throw new InvalidDataException("行路落脚点异常");
            if(p.IdleFoot is {} idle&&(idle.From<0||idle.From>w.Tick||(uint)idle.Map>=w.Maps.Length||
               !double.IsFinite(idle.X+idle.Y))||p.FailedRoad is {} road&&(!w.ValidSite(road.Site)||road.Retry<0))
                throw new InvalidDataException("停步时间或受阻去处异常");
            if(!w.ValidClothes(p))throw new InvalidDataException("出生衣装、衣橱或霓裳挂单异常");
            if(!w.ValidSite(p.Site))throw new InvalidDataException("修士地点异常");
            if(p.CrossingGoal is {} trip&&((uint)trip.Map>=w.Maps.Length||
                (uint)trip.Origin>=w.Maps[trip.Map].Cells.Length||(uint)trip.Cell>=w.Maps[trip.Map].Cells.Length||
                trip.Price< -1||trip.Review<0||trip.Review>w.Tick+World.Month)||
                p.Stranded&&(p.Child||p.Moving||p.Trapped||p.Water!=null)||
                p.IslandCalls!=null&&(!p.Stranded||p.IslandCalls.Any(c=>c.Person<=0||c.Person>w.Seq||
                    !w.ValidSite(c.Bank)||w.Area[c.Bank]!=w.Area[p.Site])))
                throw new InvalidDataException("渡海计划或孤岛接应记录异常");
            if(!Enum.IsDefined(p.Mode)||p.Mode==Way.RetiredShip||p.Boat<0||p.Boat>w.BoatSeq||p.Boat>0&&!boats.Add(p.Boat)||
                p.Sword<0||p.Sword>w.SwordSeq||p.Sword>0&&!swords.Add(p.Sword))
                throw new InvalidDataException("行程或法器归属异常");
            if(!Enum.IsDefined(p.Origin)||p.Roots is <1 or >31||p.Origin==Origin.Visitor&&!p.DivineRoots&&p.RootCount>3+p.MendedRoots||
               p.ExtraLife is <0 or >1000||p.Origin!=Origin.Heaven&&p.ExtraLife!=0||
               p.Refining&&(p.Child||p.Act!=Work.Retreat||p.Rank!=0||p.Until<=w.Tick||p.Mind?.Interrupted!=false)||
               p.Demon is <0 or >10||p.HauntedMonths is <0 or >120||p.QuietMonths is <0 or >120||p.FourWayLeg)
                throw new InvalidDataException("出身、炼化或心魔层数异常");
            w.RestoreAspirations(p);
            if(p.Id<=0||p.Id>w.Seq||w.Past.ContainsKey(p.Id)||p.Rank is <0 or >4||!Lore.ValidAspiration(p.Goal)||p.Type is <0 or >15||
                !w.ValidSite(p.Birthplace)||!w.ValidSite(p.Home)||!w.ValidJourney(p)||
                p.End<=w.Tick||p.Arts==null||p.Arts.Distinct().Count()!=p.Arts.Count||p.Arts.Any(x=>x<0||x>=w.Laws.Count)||!w.ValidProgression(p))
                throw new InvalidDataException("修士身份或传承异常");
            w.RestoreKindness(p);
            if(p.DailyAfter<0||p.QuietAfter<0||p.DailyAfter>w.Tick+5*World.Year||p.QuietAfter>w.Tick+2*World.Year||
               p.Voice is {} v&&(v.Tick<0||v.Tick>w.Tick||!Enum.IsDefined(v.Kind)||!Enum.IsDefined(v.Topic)||string.IsNullOrWhiteSpace(v.Text)))
                throw new InvalidDataException("心声记录异常");
            if(p.Mind==null||!p.Mind.Valid(w.Tick)||!Enum.IsDefined(p.Act))
                throw new InvalidDataException("识海记录异常");
            if(!World.ValidHeart(p,w.Tick)||!World.ValidGoalHistory(p,w.Tick))
                throw new InvalidDataException("修士心性记录异常");
        }
        static bool InvalidDead(Dead d)=>!Attire.ValidMemory(d.LastDress)||d.BorrowedBody<0||d.BorrowedBody>=d.Id||
            d.Rank is <0 or >4||d.Stage<1||d.Stage>World.StageCount(d.Rank)||
            !Enum.IsDefined(d.Path)||(d.Rank==0)!=(d.Path==Discipline.None);
        if(w.Past.Any(kv=>kv.Key!=kv.Value.Id||InvalidDead(kv.Value)))throw new InvalidDataException("故人身份或境界异常");
        var volumes=new HashSet<int>();
        foreach(var b in w.Books)
            if(!volumes.Add(b.Id)||!w.Past.ContainsKey(b.Id)||string.IsNullOrWhiteSpace(b.Story))
                throw new InvalidDataException("传记与生死记录不符");
        w.ValidateBags(swords,boats);
        // Outstanding book payments resolve their creditor through World.Get.
        w.Reindex();w.ValidateArrays();w.ValidateForgeBooks();w.ValidateNotices();w.ValidateDuels();w.ValidateTestimony();
        if(w.Crossings.Any(c=>c.End<0&&w.Get(c.Person)?.CrossingId!=c.Id)||w.Crossings.Select(c=>c.Id).Distinct().Count()!=w.Crossings.Count)
            throw new InvalidDataException("在途身份不符");
        w.RestoreLineage();foreach(var p in w.People)w.ValidateBooks(p);w.RestoreTreasury();w.RestoreSects();
        if(legacyInsight)w.RestoreArtCirculation();
        if(w.Wild)w.RestoreField();w.RestoreMarket();
        w.RestoreRealm();w.RestoreDynasty();w.CheckLeagues();
        w.RetireGates();
        w.ValidatePossession();w.ValidateMountainLife();w.ValidateWilds();
        w.RetireFairs();
        w.ValidateLifeRecords();
        w.CondenseRecords();
        w.RestoreMeets();
        w.RestoreWolfGods();
        foreach(var p in w.People)if(p.PursuitWolves is {} pack&&(p.Encounter?.Chase==null||p.Wolves==null||
            pack.Count>p.Wolves.Count||pack.Select(pet=>pet?.Number).Distinct().Count()!=pack.Count||
            pack.Any(pet=>pet==null||!pet.Valid(w.Tick,28)||!p.Wolves.Exists(wolf=>wolf.Number==pet.Number))))
            throw new InvalidDataException("追逃灵狼落脚记录异常");
        if(w.Wild)w.PruneFairs();
        w.PrepareLoadedTraffic();
        return w;
    }
    public static string Hash(World w){
        using var sha=SHA256.Create();
        using var output=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write);
        JsonSerializer.Serialize(output,w,Rules.Json);
        output.FlushFinalBlock();
        return Convert.ToHexString(sha.Hash!);
    }
    static void HeartDefaults(Dictionary<string,double> config,Rules rules){
        foreach(string key in new[]{"socialWalk","meetAgain","dateGrace","familyReturn"})config.TryAdd(key,rules.Default[key]);
        foreach(string key in new[]{"sectSpacing","sectSupport","sectReach"})config.TryAdd(key,rules.Default[key]);
        config.TryAdd("grudgeWar",rules.Default["grudgeWar"]);
        config.TryAdd("waterMana",rules.Default["waterMana"]);
        config.TryAdd("grudgeYears",rules.Default["grudgeYears"]);
        config.TryAdd("outingSize",rules.Default["outingSize"]);
        config.TryAdd("buildWage",rules.Default["buildWage"]);
        config.TryAdd("caveBuildMonths",config.GetValueOrDefault("buildMonths",rules.Default["caveBuildMonths"]));
        config.TryAdd("plunder",rules.Default["plunder"]);
        MountainDefaults(config,rules);
        config.TryAdd("heartYears",rules.Default["heartYears"]);
        config.TryAdd("heartMajorYears",rules.Default["heartMajorYears"]);
        config.TryAdd("heartThreshold",rules.Default["heartThreshold"]);
        config.TryAdd("heartPoverty",rules.Default["heartPoverty"]);
        config.TryAdd("heartWindfall",rules.Default["heartWindfall"]);
        config.TryAdd("heartFeeling",rules.Default["heartFeeling"]);
        config.TryAdd("heartResolve",rules.Default["heartResolve"]);
    }
    static void MountainDefaults(Dictionary<string,double> config,Rules rules){
        // Embedded worlds and saved rule presets can still contain the retired grant.
        config.Remove("stipend");
        config.TryAdd("passageRadius",rules.Default["passageRadius"]);
        config.TryAdd("idleYears",rules.Default["idleYears"]);
        config.TryAdd("mineWill",rules.Default["mineWill"]);
        config.TryAdd("stoneFloor",rules.Default["stoneFloor"]);
        config.Remove("wildsRoam");
        foreach(string key in World.ArtStudyKeys)config.TryAdd(key,rules.Default[key]);
        config.TryAdd("combatFlightGap",rules.Default["combatFlightGap"]);
        config.TryAdd("airChaseGap",rules.Default["airChaseGap"]);
        foreach(string key in World.FlightRecoveryKeys)config.TryAdd(key,rules.Default[key]);
        foreach(string key in new[]{"stagePressure","rankPressure"})config.TryAdd(key,rules.Default[key]);
        foreach(var f in rules.Fields)if(f.Group=="宗门大阵")config.TryAdd(f.Id,f.Value);
        foreach(string key in World.MeetPrizeKeys)config.TryAdd(key,rules.Default[key]);
        foreach(string key in new[]{"mountainBroodMonths","mountainBroodSize","mountainStoneChance","mountainChiefChance","produceGrowth","produceDuration","produceEffort"})
            config.TryAdd(key,rules.Default[key]);
    }
    public static void WritePreset(string file,Dictionary<string,double> config)=>Commit(file,stream=>JsonSerializer.Serialize(stream,config,new JsonSerializerOptions{WriteIndented=true}));
    public static Dictionary<string,double> ReadPreset(string file,Rules rules){
        using var stream=File.OpenRead(file);
        if(stream.Length>4*1024*1024)throw new InvalidDataException("预设文件过大");
        try{
            var d=JsonSerializer.Deserialize<Dictionary<string,double>>(stream,new JsonSerializerOptions{AllowDuplicateProperties=false})
                ??throw new InvalidDataException("预设为空");
            if(d.TryGetValue("insight",out double oldInsight)&&oldInsight>0&&oldInsight<=20&&
                oldInsight!=Math.Truncate(oldInsight)&&Math.Abs(oldInsight*100-Math.Round(oldInsight*100))<1e-7)
                d["insight"]=rules.Default["insight"];
            MountainDefaults(d,rules);
            rules.Validate(d);return d;
        }catch(JsonException e){throw new InvalidDataException("预设格式错误，请检查重复项及数值",e);}
    }
}
