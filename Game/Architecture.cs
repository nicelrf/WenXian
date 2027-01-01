using Godot;
using WenXian.Sim;

namespace WenXian.Game;

internal sealed partial class PixelArt {
    void LoadCourts(Dictionary<string,Sprite> frames){
        if(Book.Length!=Courts.Length)throw new InvalidDataException("宗门配色表数量异常");
        string[] halls=[..Enum.GetValues<Hall>().Select(h=>h.ToString()),"Dorm2","Dorm3","Elder2"];
        for(int i=0;i<Courts.Length;i++){
            var c=Courts[i]=new CourtSet(i);
            string family="ABC"[c.Style].ToString();
            int first=c.Style*Sect.Tones;
            for(int n=0;n<halls.Length;n++){
                var left=c.Halls[n]=frames[family+halls[n]] with{Dye=i+1};
                c.Right[n]=n==0?left:left.Mirrored();
                var small=i==first?Mini(left,3):Courts[first].SmallHalls[n];
                var far=c.SmallHalls[n]=small with{Dye=i+1};
                c.SmallRight[n]=n==0?far:far.Mirrored();
            }
            c.Arch=frames[family+"Arch"] with{Dye=i+1};
            for(int n=0;n<3;n++){
                c.Steps[n]=frames["Steps"+n];c.Paving[n]=frames["Pave"+n];
                c.Garden[n]=OrnamentTrees[n];
            }
            c.Garden[3]=frames["Lantern"] with{Dye=i+1};
            c.Garden[4]=frames["Flag"] with{Dye=i+1};
            c.Garden[5]=Grass[2];c.Landmark=frames["Landmark"];
        }
    }

    // Keep the two rows per court and five mineral ramps in the sprite atlas.
    // A separate ninth sampler returned black after text draws on macOS GL.
    internal Vector2I DyeOrigin {get;}
    Vector2I PackSceneDyes(){
        uint[][] ore=[
            [0x422924,0x7f3921,0xbc6130,0xe79b4b,0xeeb068,0xfdd599],
            [0x103831,0x095950,0x178f75,0x44ca96,0x78cba4,0xb6e3c9],
            [0x202e52,0x214978,0x2979b8,0x4ca4e4,0x83c5e9,0xc4e6f0],
            [0x432553,0x5d3379,0x8c4cab,0xbc72dc,0xd39de3,0xf0caff],
            [0x252429,0x353639,0x515059,0x767472,0x908e89,0xafa89a]];
        void Row(int row,uint[] stops,int[] at){
            for(int x=0,j=0;x<256;x++){
                while(j<at.Length-2&&x>at[j+1])j++;
                uint c=MixInk(stops[j],stops[j+1],Math.Clamp((x-at[j])*100/(at[j+1]-at[j]),0,100));
                tile[row*W+x]=Pixel(c);
            }
        }
        for(int i=0;i<Book.Length;i++){
            var ink=Book[i].Ink;
            Row(i*2,ink,[0,54,90,131,175,222]);
            Row(i*2+1,[0x271e24,ink[7],ink[8],MixInk(ink[8],ink[6],38)],[0,77,159,246]);
        }
        for(int i=0;i<ore.Length;i++)Row(Book.Length*2+i,ore[i],[0,75,121,168,208,250]);
        return (Vector2I)Store(0,0,256,Book.Length*2+ore.Length,Vector2.Zero,1).Region.Position;
    }
}
