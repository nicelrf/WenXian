namespace WenXian.Game;

// Keep existing worlds' sprite colours stable using only the map's palette indices.
internal readonly record struct MapLook(bool Female,int MapFabric,int MapHair)
{
    static readonly byte[][] women=[[4,3,1],[0,0,0],[2,5,3],[5,5,1],[3,4,2],[0,0,0]];
    static readonly byte[][] men=[[4,3,1],[0,0,0],[5,2,5],[1,4,1],[4,3,1],[5,5,1]];
    static readonly byte[][] travel=[[0,0,0],[3,2,4],[5,2,5],[4,3,1],[1,5,1],[2,5,3]];

    public static MapLook For(int seed,int id,double lifeShare,bool? woman=null){
        int Pick(int channel,int count)=>(int)(Sim.World.IdentityRoll(seed,id,channel)%(uint)count);
        bool female=woman??Sim.World.Female(seed,id);
        int style=Pick(3,12), palette=Pick(4,12);
        if(!female){
            // The original sprite colour roll used a different pool for each style.
            ReadOnlySpan<byte> pool=style switch{
                0 or 6=>[0,1,2,3,5,6,7,8,10],
                2 or 4=>[0,1,2,3,4,5],
                3 or 10=>[0],
                7=>[0,1,2,3,4,5,6,7,8,9,10],
                8=>[0,1,2,4,5],
                _=>[0,1,2,3,5,6,7,8,9,10,11]
            };
            if(!pool.Contains((byte)palette))palette=pool[Pick(19,pool.Length)];
        }
        int dye=Pick(5,5) switch{0=>1,1=>2,_=>0};
        int fabric=palette>=6?travel[palette-6][dye]:(female?women:men)[palette][dye];
        int hair=lifeShare>.70||style==6?2:style is 0 or 8?1:style is 1 or 5 or 11?3:0;
        return new(female,fabric,hair);
    }
}
