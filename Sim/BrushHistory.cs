namespace WenXian.Sim;

public sealed partial class TerrainBrush
{
    // Pack two terrain values in each byte. Keep only touched tiles and share
    // their storage between undo and redo. Pages belong to this edit session.
    const int HistoryLimit=24,Side=32,TileBytes=Side*Side/2,PageTiles=8;
    readonly int columns;
    readonly bool[] touched;
    sealed class Snapshot {
        public int Changed,Habitable;
        public List<Deposit> Added=[];
        public readonly List<int> Tiles=[];
        public readonly List<byte[]> Pages=[];
        public Span<byte> Tile(int index)=>Pages[index/PageTiles].AsSpan(index%PageTiles*TileBytes,TileBytes);
    }
    readonly List<Snapshot> undo=new(HistoryLimit),redo=new(HistoryLimit);
    readonly Stack<Snapshot> spareSteps=new();
    readonly Stack<byte[]> sparePages=new();
    Snapshot? current;
    // The preview consumes these invalidations each frame. History's
    // touched[] lasts until mouse-up, so it cannot serve both purposes.
    internal Action<int,int,int>? TileChanged;
    public bool CanUndo=>undo.Count>0;
    public bool CanRedo=>redo.Count>0;

    void Recycle(Snapshot step){
        // Keep up to 1 MiB idle after replacing a very large stroke.
        foreach(var page in step.Pages)if(sparePages.Count<256)sparePages.Push(page);
        step.Pages.Clear();step.Tiles.Clear();step.Added.Clear();
        spareSteps.Push(step);
    }

    Snapshot BeginChange(){
        // Don't discard redo on an empty stroke or a protected cell.
        foreach(var entry in redo)Recycle(entry);
        redo.Clear();
        if(undo.Count==HistoryLimit){Recycle(undo[0]);undo.RemoveAt(0);}
        if(!spareSteps.TryPop(out var step))step=new Snapshot();
        step.Changed=Changed;step.Habitable=Draft.Habitable;
        step.Added.AddRange(Additions);
        undo.Add(step);
        return step;
    }

    void Remember(int x,int y){
        TileChanged?.Invoke(x/Side*Side,y/Side*Side,Side);
        int tile=(y/Side)*columns+x/Side;
        if(touched[tile])return;
        var step=current??=BeginChange();
        touched[tile]=true;
        int index=step.Tiles.Count;
        step.Tiles.Add(tile);
        if(index%PageTiles==0)
            step.Pages.Add(sparePages.TryPop(out var page)?page:new byte[PageTiles*TileBytes]);
        Transfer(tile,step.Tile(index),false);
    }

    // When swapping, pack the outgoing draft into exactly the bytes we just
    // read. Clip both dimensions for partial tiles on custom-sized maps.
    void Transfer(int tile,Span<byte> block,bool swap){
        int x=tile%columns*Side,y=tile/columns*Side;
        if(swap)TileChanged?.Invoke(x,y,Side);
        int w=Math.Min(Side,Draft.Width-x),h=Math.Min(Side,Draft.Height-y);
        for(int j=0;j<h;j++){
            var row=Draft.Cells.AsSpan((y+j)*Draft.Width+x,w);
            int b=j*(Side/2),i=0;
            for(;i<=w-2;i+=2,b++){
                byte old=block[b];
                block[b]=(byte)(row[i]|row[i+1]<<4);
                if(!swap)continue;
                row[i]=(byte)(old&15);row[i+1]=(byte)(old>>4);
            }
            if(i==w)continue;
            byte tail=block[b];
            block[b]=row[i];
            if(swap)row[i]=tail;
        }
    }

    public void End(){
        if(current!=null)foreach(int tile in current.Tiles)touched[tile]=false;
        current=null;Drawing=false;last=-1;
    }

    public bool Undo(bool forward=false){
        End();
        var from=forward?redo:undo;
        if(from.Count==0)return false;
        var step=from[^1];from.RemoveAt(from.Count-1);
        lastSurvey=null;
        (forward?undo:redo).Add(step);
        (Changed,step.Changed)=(step.Changed,Changed);
        (Draft.Habitable,step.Habitable)=(step.Habitable,Draft.Habitable);
        (Additions,step.Added)=(step.Added,Additions);
        for(int i=0;i<step.Tiles.Count;i++)Transfer(step.Tiles[i],step.Tile(i),true);
        return true;
    }
}
