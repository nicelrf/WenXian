namespace WenXian.Sim;

// One entry for each actual weapon pattern. Times are integral simulation
// ticks, distances use the same unprojected steps as FightGap and warContact.
public readonly record struct BowSpec(int Range,int PowerPercent,int FlightTicks){
    public int DrawTicks=>8;
    // At 10 Hz the final bearing must be visible for three full ticks.
    public const int LockTicks=3;
    public const double LockSeconds=LockTicks/(double)World.TickRate;
    public double Seconds=>DrawTicks/(double)World.TickRate;
    public double Speed=>Range/(double)FlightTicks;
    public double Power(double attack)=>attack*PowerPercent/100d;

    public static BowSpec For(Pattern item){
        if(item.Slot!=BodySlot.Weapon||item.Style!=Armory.Bow)
            throw new ArgumentException("须为弓类兵器",nameof(item));
        return (item.Rank,item.Focus) switch{
            (1,Affinity.Attack) =>new(185,137,7), // 挽弦
            (1,Affinity.Defense)=>new(174,135,6), // 盘石
            (1,Affinity.Mana)   =>new(190,120,5), // 灵台
            (1,Affinity.Life)   =>new(204,147,8), // 南山
            (2,Affinity.Attack) =>new(222,138,8), // 落日
            (2,Affinity.Defense)=>new(192,143,7), // 紫阙
            (2,Affinity.Mana)   =>new(186,127,5), // 丹池
            (2,Affinity.Life)   =>new(228,142,8), // 延年
            (2,Affinity.Myth)   =>new(288,126,8), // 金乌逐日弓
            (3,Affinity.Attack) =>new(240,132,8), // 斩魂
            (3,Affinity.Defense)=>new(216,128,6), // 无隙
            (3,Affinity.Mana)   =>new(198,162,8), // 玄牝
            (3,Affinity.Life)   =>new(252,140,8), // 万春
            (4,Affinity.Attack) =>new(264,136,9), // 绝尘
            (4,Affinity.Defense)=>new(246,139,8), // 鸿蒙
            (4,Affinity.Mana)   =>new(210,134,6), // 太虚
            (4,Affinity.Life)   =>new(276,133,8), // 同寿
            _=>throw new InvalidOperationException("未配置弓箭 "+item.Name)
        };
    }
}
