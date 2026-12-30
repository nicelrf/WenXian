namespace WenXian.Sim;

internal static class GeoNames {
    // Readable pairs lead each pool. Later islands in heavily fragmented
    // imported maps can also take an aspect or a direction as a prefix.
    static readonly string[][] Pairs=[
        "照野 云钧 玄台 宿星 怀璧 长风 岁华 玉衡 青旸 太微 广寒 丹阙 悬圃 灵均 清晏 天游 高阳 承露 九霄 流景 霁明 照尘 紫微 凌虚 启明 景行 沧溟 霜序 临霄 望舒 大衍 苍梧".Split(),
        "眠鸥 留鹭 怀沙 双螺 梨雪 悬灯 系舟 白苇 回帆 听潮 照汐 寄月 碎玉 一叶 斜阳 拾翠 孤篷 浮槎 海棠 卧鲸 沉璧 望津 雾隐 明珠 枕流 落星 棠阴 归雁 青螺 栖霞 夜泊 松烟 汀兰 闻笛 灯花 断虹 轻帆 映竹 渡鸦 落梅".Split(),
        "暮潮 澄霄 天镜 星渊 霜潮 卷雪 碧落 落日 长鲸 流霞 沉星 鹤鸣 苍烟 清波 雁影 远帆 素月 归墟 雾凇 逐浪 碎金 琉璃 冰轮 云涛 玉鳞 澄明 霞光 悬月 藏锋 青冥 星垂 清露".Split(),
        "抱月 眠荷 金鳞 秋镜 镜花 双鲤 凝碧 澄心 剪影 明净 照影 连璧 烟雨 松月 寒玉 采菱 秋水 莲心 晚照 雨花 望星 流萤 映雪 幽篁 暮云 青莲 含珠 白芷 叠翠 萍踪".Split(),
        "问津 飞练 漱石 白虹 烟柳 归舟 玉带 明沙 花渡 春涧 落英 萦川 双鹭 流觞 暮雨 钓雪 澄沙 过云 桃花 九曲 星槎 送月 回雪 泊雁 断霞 渡星 绕青 鸣玉 浮光 千帆".Split(),
        "倚天 铜雀 横云 抱朴 剑鸣 虎踞 飞霜 问道 玄鹤 断玉 叠嶂 扶摇 双阙 照胆 斩虹 惊雷 天柱 摩霄 鸣凤 穿云 叩月 石鼓 龙眠 伏虎 落雁 苍虬 独秀 开霁 天池 卷云 凝霜 碧虚 见日 听雪 屏风 绝尘 观棋 折戟 石门 犀照".Split(),
        "惊鹿 逐萤 听泉 栖凤 寻芳 琼枝 鸣蝉 幽兰 洗尘 归猿 晚枫 惊鹊 猿啸 暖烟 合欢 沉香 青萝 鹿鸣 啼莺 松涛 石泉 疏影 暗香 琥珀 新篁 栖鹤 眠云 落照 灵芝 遮月 雪松 鸟鸣 寂照 空翠 长生 风吟".Split()
    ];
    static readonly string[] Endings=["洲","岛","屿","海","湖","河","岭","林"];
    static readonly string[] Prefixes=["东","南","西","北","上","下","小","大","前","后","远","内","外"];
    static int Group(GeoKind t)=>t switch{GeoKind.Continent=>0,GeoKind.Island or GeoKind.Islet=>1,_=>(int)t-1};
    internal static bool Valid(string? name)=>name is {Length:>=2 and <=8}&&name.All(c=>c is >= '一' and <= '鿿' or '〇')
        &&name[^1] is not ('宗' or '派')&&name is not ("山野" or "界外" or "无名" or "宗门");
    static uint Scramble(uint x){
        unchecked{
            x^=x>>16;x*=0x7feb352d;x^=x>>15;x*=0x846ca68b;
            return x^(x>>16);
        }
    }
    internal static string Draw(Region m,int map,GeoFeature f,HashSet<string> used,HashSet<string> stems,string prior=""){
        var pool=Pairs[Group(f.Kind)];
        var salt=Scramble(unchecked((uint)(m.Seed+map*16127+f.First*109+f.Id*9176)));
        string ending=Endings[(int)f.Kind];
        if(f.Kind==GeoKind.Ridge&&f.Area<32)ending="峰";
        if(f.Kind==GeoKind.River&&f.Area<72)ending="溪";
        if(f.Kind==GeoKind.Islet&&(salt&1)!=0)ending="礁";
        if(prior.Length>1&&!used.Contains(prior[..^1]+ending))return prior[..^1]+ending;
        // Exhaust the unmodified pairs before using a directional variant.
        for(int pass=0;pass<=Prefixes.Length;pass++){
            string prefix=pass==0?"":Prefixes[(pass-1+(int)(salt%4))%Prefixes.Length];
            for(int i=0;i<pool.Length;i++){
                string pair=pool[(i+(int)(salt%(uint)pool.Length))%pool.Length];
                if(prefix!=""&&prefix[0]==pair[0])continue;
                string stem=prefix+pair;
                if(!stems.Contains(stem)&&!used.Contains(stem+ending))return stem+ending;
            }
        }
        // Long series of edits keep retired names reserved as well.
        const string ink="春秋青碧金玉丹玄素白云霜雨风雪天星月晓暮清松鹤霞竹";
        for(int i=0;i<ink.Length*ink.Length*pool.Length;i++){
            uint h=unchecked(salt+(uint)i);
            string stem=string.Concat(ink[(int)(h%ink.Length)],ink[(int)(h/ink.Length%ink.Length)],pool[(int)(h/ink.Length/ink.Length%pool.Length)]);

            if(!stems.Contains(stem)&&!used.Contains(stem+ending))return stem+ending;
        }
        const string glyphs="春秋青碧金玉丹玄素白云霜雨风雪天星月晓暮清松鹤霞竹兰瑶光锦舟羽岚";
        Span<char> letters=stackalloc char[7];
        for(uint i=0;;i++){
            uint h=unchecked(salt+i);
            int length=0;
            do{letters[length++]=glyphs[(int)(h&31)];h>>=5;}while(h!=0||length<2);
            string stem=new(letters[..length]);
            if(!stems.Contains(stem)&&!used.Contains(stem+ending))return stem+ending;
        }
    }
}
