using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace WenXian.Sim;

public sealed partial class Actor {
    // Only called on a newly decoded actor, before any reference from
    // another actor, encounter or runtime index can exist.
    internal Actor PackForLoad()=>(Actor)MemberwiseClone();
}

// World payload: the living actors' histories in People order, then the rest of
// the world as UTF-8 JSON. Both parts share one compressor. Rules.Json stays
// independent so diagnostics can still compare the entire logical state.
internal static class SavedHistory
{
    static readonly JsonSerializerOptions Body=BodyOptions();
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    const int TableSize=16384;
    static JsonSerializerOptions BodyOptions(){
        var resolver=new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info=>{
            if(info.Type==typeof(Actor))
                info.Properties.Remove(info.Properties.Single(p=>p.Name=="history"));
        });
        return new(Rules.Json){TypeInfoResolver=resolver,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    }
    internal static void Write(Stream output,World world){
        using var compressed=new BrotliStream(output,new BrotliCompressionOptions{Quality=2},leaveOpen:true);
        using var buffer=new BufferedStream(compressed,65536);
        using var writer=new BinaryWriter(buffer,Utf8,leaveOpen:true);
        WriteFacts(writer,world.People);
        JsonSerializer.Serialize(buffer,world,Body);
    }
    // The table is local to a single save. Slot zero introduces literal text.
    // Reset on the next literal after filling the table, never on a reference.
    internal static void WriteFacts(BinaryWriter writer,List<Actor> people){
        var texts=new Dictionary<string,int>(StringComparer.Ordinal);
        writer.Write7BitEncodedInt(people.Count);
        foreach(var p in people){
            writer.Write7BitEncodedInt(p.Id);
            writer.Write7BitEncodedInt(p.History.Count);
            long id=0,tick=0;
            foreach(var f in p.History){
                // Crossing ids may be out of order. The signed difference
                // round-trips even in that case, without sorting the events.
                writer.Write7BitEncodedInt64(f.Id-id);id=f.Id;
                writer.Write7BitEncodedInt64(f.Tick-tick);tick=f.Tick;
                writer.Write7BitEncodedInt((int)f.Type);
                writer.Write7BitEncodedInt(f.Where);
                writer.Write7BitEncodedInt(f.Other);
                writer.Write7BitEncodedInt(f.Art+1);
                writer.Write((byte)f.Tag);
                if(!texts.TryGetValue(f.Text,out int key)){
                    if(texts.Count==TableSize)texts.Clear();
                    texts.Add(f.Text,texts.Count+1);
                }
                writer.Write7BitEncodedInt((key<<1)|(f.Change==null?0:1));
                if(key==0)writer.Write(f.Text);
                if(f.Change!=null)writer.Write(JsonSerializer.Serialize(f.Change,Body));
            }
        }
    }
    internal static World Read(Stream input){
        using var compressed=new BrotliStream(input,CompressionMode.Decompress,leaveOpen:true);
        using var buffer=new BufferedStream(compressed,65536);
        using var reader=new BinaryReader(buffer,Utf8,leaveOpen:true);
        var histories=ReadFacts(reader);
        var world=JsonSerializer.Deserialize<World>(buffer,Body)??throw new InvalidDataException("卷宗为空");
        if(world.People==null||histories.Count!=world.People.Count)throw new InvalidDataException("生平人数不符");
        for(int i=0;i<histories.Count;i++){
            var p=world.People[i];
            if(p==null||histories[i].Id!=p.Id)throw new InvalidDataException("生平归属不符");
            p.History=histories[i].Facts;
            // The decoder interleaves feet with the entire inventory of
            // each person. Place the live segments together for dense scans.
            if(histories.Count>=1000&&p.Step is {} step)p.Step=step.Copy();
        }
        // Keep population scans from jumping past a different amount of
        // inventory and relationship data between every two actors.
        if(histories.Count>=2048)
            for(int i=0;i<histories.Count;i++)world.People[i]=world.People[i].PackForLoad();
        return world;
    }
    internal static List<(int Id,List<Fact> Facts)> ReadFacts(BinaryReader reader){
        int count=reader.Read7BitEncodedInt();
        if(count<0)throw new InvalidDataException("生平人数异常");
        var histories=new List<(int Id,List<Fact> Facts)>(Math.Min(count,10000));
        var texts=new List<string>();
        for(int i=0;i<count;i++){
            int owner=reader.Read7BitEncodedInt(),n=reader.Read7BitEncodedInt();
            if(owner<=0||n<0)throw new InvalidDataException("生平篇目异常");
            // A small append window avoids doubling a long biography on
            // the ninth new event. Keep the file-supplied count bounded.
            var facts=new List<Fact>(Math.Min(n,4096)+Math.Clamp(n/8,8,40));
            histories.Add((owner,facts));
            long id=0,tick=0;
            for(int j=0;j<n;j++){
                id+=reader.Read7BitEncodedInt64();
                tick+=reader.Read7BitEncodedInt64();
                int action=reader.Read7BitEncodedInt();
                if((uint)action>byte.MaxValue)throw new InvalidDataException("生平条目异常");
                var type=(Deed)action;
                int where=reader.Read7BitEncodedInt(),other=reader.Read7BitEncodedInt(),art=reader.Read7BitEncodedInt()-1;
                var tag=(FactTag)reader.ReadByte();
                int code=reader.Read7BitEncodedInt(),key=code>>1;
                if((uint)key>texts.Count||!Enum.IsDefined(type)||!Enum.IsDefined(tag))
                    throw new InvalidDataException("生平条目异常");
                string text;
                if(key==0){
                    if(texts.Count==TableSize)texts.Clear();
                    text=reader.ReadString();texts.Add(text);
                }else text=texts[key-1];
                var change=(code&1)==0?null:JsonSerializer.Deserialize<HeartChange>(reader.ReadString(),Body)
                    ??throw new InvalidDataException("心性变迁记录为空");
                facts.Add(new Fact(id,tick,type,where,other,art,text,tag,change));
            }
        }
        return histories;
    }
}
