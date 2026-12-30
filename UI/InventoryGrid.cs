using Godot;

namespace WenXian.Game;

public partial class Main {
    // All inventories share the same slot geometry for drawing and input.
    readonly record struct ItemGrid(int X,int Y,int Columns,int Rows,int Step,int Size,int RowStep=0){
        public int Capacity=>Columns*Rows;
        public (int X,int Y) Position(int slot)=>(X+slot%Columns*Step,Y+slot/Columns*(RowStep>0?RowStep:Step));
    }
    static readonly ItemGrid bagGrid=new(DetailX+3,DetailY+112,6,4,72,64);
    static readonly ItemGrid hallGrid=new(469,347,10,4,82,74);
    static readonly ItemGrid drugGrid=new(469,251,10,5,82,74);
    static readonly ItemGrid wearGrid=new(543,241,10,5,82,74);

    // Keep the full integer in the detail panel, including values beyond 10^8.
    static string SlotNumber(long n){
        if(n<1000000)return n.ToString();
        var (scale,unit)=n switch{
            <100000000=>(10000L,"万"),
            <1000000000000=>(100000000L,"亿"),
            <10000000000000000=>(1000000000000L,"万亿"),
            _=>(10000000000000000L,"京")
        };
        long whole=n/scale;
        long tenths=n%scale/(scale/10);
        return whole>=1000||tenths==0?whole+unit:$"{whole}.{tenths}{unit}";
    }
    bool ItemSlot(ItemGrid grid,int slot,string title,long amount,bool selectedSlot,bool darkPanel,
                  Action choose,bool equipped=false,bool broken=false,
                  bool book=false,char cut='B',int caveLevel=0,string? countText=null,int extraHeight=0){
        var (x,y)=grid.Position(slot);int d=grid.Size;
        bool hot=Hit(x,y,d,d+extraHeight,choose);
        if(selectedSlot||hot)SoftBox(x,y,d,d,jade,16);
        int pad=selectedSlot?2:hot?1:0;
        SoftBox(x+pad,y+pad,d-2*pad,d-2*pad,hot||selectedSlot?celadon:tilePaper,16-pad);
        if(caveLevel>0)JadeScene(art.Retreats[caveLevel-1],x+d/2,y+d-10,d-8,d-16);
        else if(!ItemIcon(title,x+d/2,y+d/2-3,d-7,book,cut,grid:true))
            T(x+d/2,y+d/2+4,Short(title,3),16,ink,d-6,1,true);
        if(equipped||broken){
            var at=new Vector2(x+12,y+12);
            DrawCircle(at,9,broken?new Color("962e27"):new Color("147464"));
            if(broken)T(x+12,y+17,"!",14,white,16,1);
            else DrawPolyline([at+new Vector2(-5,0),at+new Vector2(-1,4),at+new Vector2(5,-4)],white,2,true);
        }
        string number=countText??SlotNumber(amount);
        if(number.Length==0)return hot;
        var pos=new Vector2(x+2,y+d-5);
        int size=number.Length>=5?14:16;
        DrawStringOutline(body,pos,number,HorizontalAlignment.Right,d-7,size,4,page);
        DrawString(body,pos,number,HorizontalAlignment.Right,d-7,size,ink);
        return hot;
    }
}
