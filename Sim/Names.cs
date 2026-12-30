namespace WenXian.Sim;

public static partial class Lore {
    // 《百家姓》通行简体字，单、复姓分开取样。复姓保持完整传给下一代。
    internal const string SingleNames=
        "赵钱孙李周吴郑王冯陈褚卫蒋沈韩杨朱秦尤许何吕施张孔曹严华金魏陶姜"+
        "戚谢邹喻柏水窦章云苏潘葛奚范彭郎鲁韦昌马苗凤花方俞任袁柳酆鲍史唐"+
        "费廉岑薛雷贺倪汤滕殷罗毕郝邬安常乐于时傅皮卞齐康伍余元卜顾孟平黄"+
        "和穆萧尹姚邵湛汪祁毛禹狄米贝明臧计伏成戴谈宋茅庞熊纪舒屈项祝董梁"+
        "杜阮蓝闵席季麻强贾路娄危江童颜郭梅盛林刁钟徐邱骆高夏蔡田樊胡凌霍"+
        "虞万支柯昝管卢莫经房裘缪干解应宗丁宣贲邓郁单杭洪包诸左石崔吉钮龚"+
        "程嵇邢滑裴陆荣翁荀於羊惠甄曲家封芮羿储靳汲邴糜松井段富巫乌焦巴弓"+
        "牧隗山谷车侯宓蓬全郗班仰秋仲伊宫宁仇栾暴甘钭厉戎祖武符刘景詹束龙"+
        "叶幸司韶郜黎蓟薄印宿白怀蒲邰从鄂索咸籍赖卓蔺屠蒙池乔阴鬱胥能苍双"+
        "闻莘党翟谭贡劳逄姬申扶堵冉宰郦雍郤璩桑桂濮牛寿通边扈燕冀郏浦尚农"+
        "温别庄晏柴瞿阎充慕连茹习宦艾鱼容向古易慎戈廖庾终暨居衡步都耿满弘"+
        "匡国文寇广禄阙东欧殳沃利蔚越夔隆师巩厍聂晁勾敖融冷訾辛阚那简饶空"+
        "曾毋沙乜养鞠须丰巢关蒯相查后荆红游竺权逯盖益桓公"+
        "仉督晋楚闫法汝鄢涂钦岳帅缑亢况郈有琴商牟佘佴墨哈谯笪年爱阳佟";
    internal static readonly string[] DoubleNames=(
        "万俟 司马 上官 欧阳 夏侯 诸葛 闻人 东方 赫连 皇甫 尉迟 公羊 澹台 公冶 宗政 濮阳 "+
        "淳于 单于 太叔 申屠 公孙 仲孙 轩辕 令狐 钟离 宇文 长孙 慕容 鲜于 闾丘 司徒 司空 "+
        "亓官 司寇 子车 颛孙 端木 巫马 公西 漆雕 乐正 壤驷 公良 拓跋 夹谷 宰父 谷梁 "+
        "段干 百里 东郭 南门 呼延 归海 羊舌 微生 梁丘 左丘 东门 西门 伯赏 南宫 第五 言福").Split();
    static readonly HashSet<string> CompoundNames=new(DoubleNames,StringComparer.Ordinal);
    public static string SurnameOf(string name)=>name.Length>=3&&CompoundNames.Contains(name[..2])?name[..2]:name[..1];
    public static string NameOf(int i,int seed)=>NameOf(i,seed,null,World.Female(seed,i),0);
    internal static string NameOf(int id,int seed,string? family,bool female,int attempt){
        int Roll(int n,int channel)=>(int)(World.IdentityRoll(seed,id,unchecked(72000+attempt*8+channel))%n);
        family??=Roll(100,0)<6?DoubleNames[Roll(DoubleNames.Length,1)]:SingleNames[Roll(SingleNames.Length,1)].ToString();
        const string first="云青玄秋清霜寒远知问照若听怀雨明映临书松灵长守行流衡皓千南望念归游拂梦观景如子疏一承怀以安乐嘉永允方敬思予时亦怀初向平锦文瑞怀言昭新正玉言";
        const string last="川舟砚玄尘白风宁衡言歌秋雪棠溪澜山霄桐竹微真河星瑜然心林笙鹿夜音尧光荷芷澈寻之羽玉松岚逸远舟";
        string plain=female?"兰萍燕芸莹娟岚芙妍桃杏棠宁慧灵瑶绣月荷清春蓉梅玲青云琦菱湘琴雪榆瑾巧雁敏蝶蕊珊蓁柔静灵雨晴":
            "云川石虎舟海山峰明松安乔林宁成武杰志文远青风钟凡衡朗奕岩阳鸿毅勇诚昭岳刚河卓简庭修泽博辰恒鹿";
        string repeat=female?"盈欢月圆晓柔青青萱琳瑶静婉燕星灵依宁桃莹晴双芸真蓉雪棠思思珊": "安平宁乐朗明星昭阳远舟林石冬松元川丰然旭浩哲";
        char Pick(string pool,int channel)=>pool[Roll(pool.Length,channel)];
        int style=Roll(100,2);
        char c=Pick(plain,3),r=Pick(repeat,4);
        string given=style switch{
            <27=>c.ToString(),
            <37=>new string(r,2),
            <46=>"小"+c,
            _=>string.Concat(Pick(first,5),Pick(Roll(2,6)==0?plain:last,7))
        };
        // Very large lineages may eventually exhaust the usual combinations.
        // Add a generation character before retrying, keeping the surname intact.
        if(attempt>=48)given=Pick("元承景怀尚宁世知云安思昭正明弘长清和修行",8)+given;
        return family+given;
    }
}
