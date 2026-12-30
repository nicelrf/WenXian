using Godot;
namespace WenXian.Game;
public partial class Main
{
    // Drawn once, as monochrome linework. Reuse the same silhouette for a tab,
    // its keyboard guide and any corresponding action in the world view.
    readonly Dictionary<(string,int),ImageTexture> emblems=new();
    readonly Dictionary<string,string> emblemPaths=new();
    static string PageSymbol(Page p)=>p switch{
        Page.Help=>"指南",Page.Settings=>"设置",Page.Saves=>"存档",Page.Places=>"地名",Page.Roster=>"名录",
        Page.Compound or Page.Sects or Page.Dynasty=>"宗门",Page.Exchange=>"hud-market",Page.Treasury=>"宝阁",
        Page.School or Page.Law or Page.Library or Page.Teaching=>"hud-book",Page.Armory=>"装备",
        Page.Chronicle or Page.Story=>"编年",Page.Books=>"收藏",Page.LifeLedger=>"关系",
        Page.Medicine=>"丹药",Page.Produce or Page.Field or Page.GreatWild or Page.GeoAtlas=>"山河",
        Page.Cultivation or Page.Temperament=>"识海",Page.Divine or Page.Custom=>"天道",
        Page.Meet or Page.Wars or Page.Duels=>"战争",Page.Wardrobe=>"衣橱",_=>""
    };
    void PrepareEmblems(){
        PrepareBarIcons();
        void Engrave(string key,string path)=>emblemPaths[key]=path;
        Engrave("银杏","M16 20Q9 20 3 13Q2 7 8 7Q11 2 15 5L16 12L18 5Q23 2 25 7Q31 7 29 13Q22 20 16 20ZM16 20Q17 25 24 28M9 10L16 20L23 10");
        Engrave("近况","M16 28V17Q5 17 4 7Q15 5 16 17Q17 4 29 4Q29 15 16 17M10 28H22");
        Engrave("关系","M16 11C5 4 22 0 18 10L10 19C0 25 0 7 10 13L20 22C27 31 7 31 13 21L22 12C32 6 32 25 22 19L13 10M11 16L16 11 21 16 16 21ZM14 24L13 30M18 24L19 30");
        Engrave("天道","M12 11A5 5 0 1 0 22 11A5 5 0 1 0 12 11M17 2V3M8 11H6M26 11H28M10 4L11 5M24 4L23 5M2 24L8 20H19Q22 20 20 23L13 24M20 23L27 17Q32 15 29 21L20 28H9L5 30");
        Engrave("小憩","M4 15Q4 27 16 27T28 15Q16 12 4 15ZM5 16Q16 20 27 16M10 28H22M14 11C6 7 20 7 15 2M20 11Q17 9 21 6");
        Engrave("装备","M10 4Q16 11 22 4L29 10 26 17 23 15 25 28 7 28 9 15 6 17 3 10ZM11 6L19 17M21 6L13 17V27M9 18H23M9 22H23");
        Engrave("百工","M3 26L17 11 21 15 7 30ZM10 6L14 2 28 14 23 20ZM18 21L26 30 30 26 22 18M2 7L9 14 13 10 6 3Z");
        Engrave("日晷","M2 22Q2 18 16 17T30 22Q30 27 16 27T2 22M16 22L23 3 19 21ZM16 22L6 20");
        Engrave("灵石","M4 20L14 4 23 2 29 11 18 27 10 30ZM4 20L13 19 23 2M13 19L18 27");
        Engrave("洞府","M2 27L9 8 19 4 25 11 30 27H21Q21 14 16 14T11 27ZM7 16L13 14 16 7M20 9L24 14");
        Engrave("衣冠","M4 23L2 11 10 15 16 5 22 15 30 11 28 23ZM5 26H27M14 18L16 15 18 18 16 21Z");
        Engrave("退出","M18 6V3H5V29H18V26M12 16H29L22 9M29 16L22 23");
        Engrave("山河","M2 25L11 9L19 23M14 14L20 4L30 25H8M8 15L11 16L13 14M17 10L20 12L23 10M12 28H27");
        Engrave("名录","M4 26Q5 20 12 17L16 21L20 17Q27 20 28 26H23M8 26H16L21 18M11 9Q11 5 16 5Q21 5 21 9V12Q16 21 11 12ZM10 10L22 9M14 5V3H18V5");
        Engrave("收藏","M6 6L11 6M21 6H26V28L16 22L6 28V6M16 2L18 8L24 10L18 12L16 18L14 12L8 10L14 8Z");
        Engrave("编年","M5 6H24V24H7A3 3 0 0 0 7 30H24V24M5 25V6M12 10V20M16 10H21M16 14H21M16 18H18M9 3H27V21");
        Engrave("卷宗","M8 6H25V25H8ZM5 3H9V28H5ZM24 3H28V28H24ZM13 10H20M13 14H20M13 18H18M13 22H15");
        Engrave("地名","M16 29L7 16A10 10 0 1 1 25 16ZM16 7A4 4 0 1 1 15.9 7Z");
        Engrave("全景","M4 12V5H11M21 5H28V12M4 20V27H11M21 27H28V20M16 8L24 16L16 24L8 16ZM16 14V18");
        Engrave("寻人","M12 4A10 10 0 1 1 11.99 4M20 21L28 29M13 8L15 12L19 14L15 16L13 20L11 16L7 14L11 12Z");
        Engrave("设置","M3 8H9M14 8H29M3 16H19M24 16H29M3 24H12M17 24H29M9 5H14V11H9ZM19 13H24V19H19ZM12 21H17V27H12Z");
        Engrave("存档","M5 6Q10 3 16 7Q22 3 27 6V25Q22 22 16 26Q10 22 5 25ZM16 7V26M9 10H12M9 14H12M20 9V17L22 15L24 17V9");
        Engrave("指南","M16 3A13 13 0 1 1 15.99 3ZM11 12C11 5 23 6 20 13C19 15 16 15 16 19M16 22V23");
        Engrave("首页","M2 14Q9 12 16 4Q23 12 30 14L26 16H6ZM7 17V25M25 17V25M12 25V19H20V25M4 26H28M15 7H17");
        Engrave("宗门","M16 2V5M7 10L16 5L25 10H7M11 11V14M21 11V14M2 16L16 12L30 16L26 18H6ZM7 19V25M25 19V25M12 25V20H20V25M4 26H28M14 29H18");
        Engrave("战争","M4 3L9 5L24 21L21 24L5 9ZM18 26L26 18M23 23L28 28M18 10L24 4L29 3L27 9L21 14M12 17L7 22L10 25L15 20M5 18L14 27M8 23L3 28");
        Engrave("宝阁","M3 13L9 5H23L29 13L16 28ZM3 13H29M9 5L16 28L23 5M11 13L16 6L21 13");
        Engrave("画笔","M9 19L22 4Q28 0 28 6L14 23ZM9 19Q5 19 5 24L2 29Q11 28 14 23M12 16L17 20M5 26L9 24");
        Engrave("投放","M3 26Q4 20 11 17L15 21L19 17M10 9Q10 5 15 5Q20 5 20 9V12Q15 21 10 12ZM9 10L21 9M13 5V3H17V5M24 16V28M18 22H30");
        Engrave("历法","M4 16A12 12 0 1 1 28 16A12 12 0 1 1 4 16M18 4A12.5 12.5 0 0 0 18 28M15 16H26M20 11V21");
        Engrave("风云","M2 21H22Q31 20 28 13T17 11Q14 2 7 8Q4 10 6 14H4Q0 17 4 18H13M8 25H18Q21 25 20 28M14 17H22Q25 17 23 14");
        Engrave("重掷","M3 9H8Q11 9 15 15T24 23H29L25 19M29 23L25 27M3 23H8Q11 23 13 19M18 12Q21 9 24 9H29L25 5M29 9L25 13");
        Engrave("丹药","M11 3H21V6H11ZM13 7V11C13 14 6 13 6 21C6 28 10 29 16 29C22 29 26 28 26 21C26 13 19 14 19 11V7M11 10H21L26 13M16 17L20 21L16 25L12 21Z");
        Engrave("法器","M16 2L26 7V16C26 22 19 28 16 30C13 28 6 22 6 16V7ZM16 7L22 14L16 24L10 14ZM16 9V21");
        Engrave("符箓","M7 3H25V29H7ZM10 7H22M13 5V9L18 14L12 19L15 22L11 26M19 5V9L13 14L21 20L17 24L22 26");
        Engrave("飞行","M2 24L5 28L23 10L20 7ZM14 6L25 17M21 9L27 3L29 5L23 11M4 23L17 10M13 27Q19 22 27 23Q31 24 27 27");
        Engrave("识海","M16 24Q6 15 16 4Q26 15 16 24ZM16 24Q4 24 3 10Q7 10 11 14M16 24Q28 24 29 10Q25 10 21 14M7 27Q16 30 25 27M16 12L18 15 16 18 14 15Z");
        Engrave("灵根","M4 27L16 15M8 23Q2 9 28 4Q27 28 8 23Z");
        Engrave("衣橱","M10 4l5 5 5-5 7 6-4 7-3-2 2 11H8l2-11-3 2-4-7ZM10 4h10l-8 12v9M10 16h10M10 19h10");
        Engrave("储物","M12 10L8 4Q16 1 24 4L20 10M10 11H22M12 12Q-5 29 16 29T20 12M16 15L20 19 16 23 12 19Z");
        Engrave("前往","M3 16H29M19 7L29 16L19 25M8 12L12 16L8 20");
        Engrave("挚友","M2 8H14L13 16Q8 24 3 16ZM8 20V26M4 26H12M18 8H30L29 16Q24 24 19 16ZM24 20V26M20 26H28M4 12H12M20 12H28M16 2V5M10 3L12 5M22 3L20 5");
        Engrave("道侣","M16 6C10 -1 2 5 7 11L21 25C27 31 34 22 26 16L16 6ZM16 6C22 -1 30 5 25 11L11 25C5 31 -2 22 6 16L16 6ZM12 11L16 7L20 11L16 15ZM11 25L12 30M21 25L20 30");
        Engrave("亲族","M12 3H20V10H12ZM16 10V22M6 22V16H26V22M3 22H9V29H3ZM13 22H19V29H13ZM23 22H29V29H23Z");
    }
    void Emblem(string key,float x,float y,float side,Color tint){
        var rect=new Rect2(Mathf.Round(x-side/2),Mathf.Round(y-side/2),side,side);
        var id=(key,(int)side);
        if(!emblems.TryGetValue(id,out var texture)){
            using var tile=new Image();
            string svg=$"<svg width='32' height='32' viewBox='0 0 32 32' xmlns='http://www.w3.org/2000/svg'><path d='{emblemPaths[key]}' fill='none' stroke='white' stroke-width='1.85' stroke-linejoin='round' stroke-linecap='round'/></svg>";
            if(tile.LoadSvgFromString(svg,side/32f)!=Error.Ok)throw new IOException("图标格式错误 "+key);
            emblems[id]=texture=ImageTexture.CreateFromImage(tile);
        }
        DrawTextureRect(texture,rect,false,tint);
    }
}
