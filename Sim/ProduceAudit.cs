using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class World {
    // Optional observer for a single running world. No persistent counters,
    // history allocations or simulation draws. Data is in actual inventory units.
    // 0..4 use SupplyNames. The raw Medicine kinds (below Spring) follow.
    // Positive creates, negative consumes, zero is a failed attempt. A sale is
    // sent once as 交易 at transfer, and never counted as new production.
    [JsonIgnore] public Action<int,int,string>? ProduceAudit;
    internal void AuditSupply(int index,int delta,string source)=>ProduceAudit?.Invoke(index,delta,source);
    internal void AuditHerb(int kind,int delta,string source){
        if((uint)kind<Medicine.Spring)ProduceAudit?.Invoke(5+kind,delta,source);
    }
}
