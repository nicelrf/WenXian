using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using WenXian.Sim;

static class StorageTests
{
    public static void Run(Rules rules,Action<bool,string> check,string output){
        var w=new World(418,0,rules);
        var teacher=w.SpawnOnLand();var pupil=w.SpawnOnLand();var ordinary=w.SpawnOnLand();var ascended=w.SpawnOnLand();
        var removed=w.SpawnOnLand();
        w.Apprentice(teacher,pupil,true);
        w.Star(teacher);
        for(int i=0;i<3;i++){w.Promote(ascended,true);w.Promote(removed,true);}
        check(ascended.Auto&&ascended.Star&&removed.Star,"both cultivators auto-favorited on ascent");
        w.Star(removed);
        // An encounter ignored by the biographer must not survive as a hidden list.
        const string omitted="私记仅本人知晓";
        foreach(var p in new[]{teacher,ordinary,ascended,removed}){
            p.History.Add(new(++w.Serial,w.Tick,Deed.Meet,0,pupil.Id,-1,omitted));
            _=World.PastOf(p);
        }
        pupil.History.Add(new(++w.Serial,w.Tick,Deed.Meet,0,teacher.Id,-1,"弟子自记与师相见",FactTag.Visit));
        var own=pupil.History.ToArray();
        var records=teacher.History;
        foreach(var p in new[]{teacher,ordinary,ascended,removed}){
            w.Die(p,"寿元已尽");w.Die(p,"重复");
            check(w.Get(p.Id)==null&&p.History.Count==0&&p.History.Capacity==0&&p.Recalled==null&&
                w.Past[p.Id].Name==p.Name,"released all personal facts and derived recall for #"+p.Id);
        }
        check(records.Count==0&&w.Books.Select(b=>b.Id).SequenceEqual([teacher.Id,ascended.Id])&&
            w.Books.All(b=>b.Story.Contains("寿元已尽，卒于")&&!b.Story.Contains("重复"))&&
            w.Books[1].Story.Contains("晋入元婴"),"manual and automatic books include the last event once, unstarred have none");
        using(var doc=JsonDocument.Parse(JsonSerializer.Serialize(w.Books,Rules.Json))){
            check(doc.RootElement.EnumerateArray().All(b=>b.EnumerateObject().Select(p=>p.Name).Order().SequenceEqual(["id","story"]))&&
                !doc.RootElement.GetRawText().Contains(JsonSerializer.Serialize(omitted).Trim('"')),"books contain only the identity key and prose");
        }
        check(pupil.History.Take(own.Length).SequenceEqual(own)&&pupil.History.Count(f=>f.Type==Deed.Grief&&f.Other==teacher.Id)==1&&
            pupil.Teacher==teacher.Id&&w.Chronicle().Any(e=>e.Person==ascended.Id&&e.Category=="坐化"),
            "survivor retains personal account, teacher, grief and independent world event");
        var hash=Storage.Hash(w);var data=Storage.Encode(w);
        var restored=Storage.Decode(data,rules);
        check(hash==Storage.Hash(restored)&&w.Books.SequenceEqual(restored.Books)&&
            pupil.History.SequenceEqual(restored.Get(pupil.Id)!.History),"biographies and surviving contacts round-trip");
        w.Advance(World.Year);restored.Advance(World.Year);
        check(Storage.Hash(restored)==Storage.Hash(w),"death and survivor continuation for a year");

        // Exercise table recycling, non-monotone crossing ids, same-tick
        // repeats, Unicode, and the complete, nested heart trace.
        var pair=new World(418,2,rules);var first=pair.People[0];var second=pair.People[1];
        first.Links[second.Id]=new Bond{Like=93,Trust=70};
        second.Links[first.Id]=new Bond{Like=91,Trust=55};
        for(int i=0;i<18000;i++){
            string text="与故交重逢 #"+i+" \t ☯ 𠀀 \n";
            first.History.Add(new(++pair.Serial,0,Deed.Meet,first.Site,second.Id,-1,text,FactTag.Visit));
            second.History.Add(new(++pair.Serial,0,Deed.Meet,second.Site,first.Id,-1,text,FactTag.Visit));
        }
        first.History.Add(first.History[7] with{Art=4567});
        first.History.Add(new(++pair.Serial,0,Deed.Tempered,first.Site,second.Id,-1,"同刻重遇",FactTag.None,
            new HeartChange(1,2,"重逢",new HeartTrace(200,200,1,[new HeartMoment(0,Experience.Bond,2,200,"旧友相助")]))));
        string file=Path.Combine(output,"storage.wxs");
        Storage.Write(file,pair);
        var loaded=Storage.Read(file,rules);
        check(Storage.Hash(pair)==Storage.Hash(loaded)&&second.History.SequenceEqual(loaded.People[1].History)&&
            first.History[^1].Change!.Trace!.Moments.SequenceEqual(loaded.People[0].History[^1].Change!.Trace!.Moments),
            "both sides, 36000 notes, text table rollover, duplicate ids, tags and heart trace");
        Storage.Write(file,w);
        check(Storage.Hash(Storage.Read(file+".bak",rules))==Storage.Hash(pair)&&Storage.Hash(Storage.Read(file,rules))==Storage.Hash(w),
            "streaming writer and backup keep separate complete worlds");
        byte[] main=File.ReadAllBytes(file),backup=File.ReadAllBytes(file+".bak");
        bool Refused(Action f,string match){
            try{f();return false;}catch(InvalidDataException e){return e.Message.Contains(match);}
        }
        const int limit=256*1024*1024;
        Storage.CheckSize(limit-1);Storage.CheckSize(limit);
        check(Storage.MaxPayloadBytes==limit&&Refused(()=>Storage.CheckSize(limit+1),"256 MiB")&&
            Refused(()=>Storage.CheckSize(0),"长度"),"compressed payload boundary is 1 through 268435456 inclusive");
        var malformed=data.ToArray();BinaryPrimitives.WriteInt32LittleEndian(malformed.AsSpan(8),limit+1);
        check(Refused(()=>Storage.Decode(malformed,rules),"256 MiB")&&Refused(()=>Storage.Replace(file,malformed),"256 MiB"),
            "declared oversize cannot replace an existing slot");
        malformed=data.ToArray();malformed[^1]^=1;
        check(Refused(()=>Storage.Decode(malformed,rules),"校验")&&Refused(()=>Storage.Replace(file,malformed),"校验")&&
            Refused(()=>Storage.Decode(data[..^1],rules),"长度")&&Refused(()=>Storage.Decode([],rules),"长度"),
            "checksum failure, truncated payload and empty files rejected");
        check(main.SequenceEqual(File.ReadAllBytes(file))&&backup.SequenceEqual(File.ReadAllBytes(file+".bak")),
            "rejected byte replacements preserve both files byte for byte");
        string oversize=Path.Combine(output,"oversize.wxs.bak");
        using(var stream=File.Create(oversize))stream.SetLength(44L+limit+1);
        try{
            long start=GC.GetAllocatedBytesForCurrentThread();
            check(Refused(()=>Storage.Read(oversize,rules),"256 MiB")&&GC.GetAllocatedBytesForCurrentThread()-start<1024*1024,
                "oversized backup refused before allocating a file buffer");
        }finally{File.Delete(oversize);}
        var duplicate=Storage.Decode(data,rules);duplicate.Books.Add(duplicate.Books[0]);
        check(Refused(()=>Storage.Decode(Storage.Encode(duplicate),rules),"传记"),"duplicate biography rejected");
        duplicate.Books[^1]=new Book(int.MaxValue,"无此人");
        check(Refused(()=>Storage.Decode(Storage.Encode(duplicate),rules),"传记"),"orphan biography rejected");
    }
}