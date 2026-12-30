namespace WenXian.Game;

internal sealed partial class FlightStage {
    // A rapid zoom can revisit the same two resolutions many times in a
    // second. Keep the actual surfaces, not snapshots of people or poses.
    // Disabled SubViewports cost no draw passes while parked. The next
    // Commit/Start replaces the previous instance list before submission.
    const int IdlePixels=9_000_000,IdleGroups=4,IdleDetail=2,RetainFrames=90;
    readonly List<GroupPage> spareGroups=new(IdleGroups);
    readonly List<Page> spareDetail=new(IdleDetail);
    int parkedPixels;

    GroupPage GroupFor(List<GroupPage> pages,int index,int density,int columns,bool wide){
        if(index<pages.Count){
            var active=pages[index];
            if(active.Resolution==density&&active.Columns==columns){
                active.Last=draw;return active;
            }
        }
        GroupPage? next=null;
        for(int i=spareGroups.Count-1;i>=0;i--){
            var slot=spareGroups[i];
            if(slot.Resolution!=density||slot.Columns!=columns||slot.Wide!=wide)continue;
            next=slot;spareGroups.RemoveAt(i);parkedPixels-=slot.Pixels;break;
        }
        next??=new GroupPage(owner,density,wide,columns:columns);
        if(index==pages.Count)pages.Add(next);
        else{
            var prev=pages[index];pages[index]=next;
            if(prev.Pixels>IdlePixels)prev.Free();
            else{
                while(spareGroups.Count>=IdleGroups||parkedPixels+prev.Pixels>IdlePixels)DropGroup(0);
                spareGroups.Add(prev);parkedPixels+=prev.Pixels;
            }
        }
        next.Last=draw;return next;
    }
    Page DetailFor(int index,int cols,int grid){
        if(index<pages.Count&&pages[index].Cols==cols&&pages[index].Grid==grid)return pages[index];
        Page? next=null;
        for(int i=spareDetail.Count-1;i>=0;i--){
            if(spareDetail[i].Cols!=cols||spareDetail[i].Grid!=grid)continue;
            next=spareDetail[i];spareDetail.RemoveAt(i);break;
        }
        next??=new Page(owner,cols,grid);
        if(index==pages.Count)pages.Add(next);
        else{
            if(spareDetail.Count==IdleDetail)DropDetail(0);
            spareDetail.Add(pages[index]);pages[index]=next;
        }
        return next;
    }
    void DropGroup(int i){
        var slot=spareGroups[i];
        parkedPixels-=slot.Pixels;slot.Free();spareGroups.RemoveAt(i);
    }
    void DropDetail(int i){
        spareDetail[i].Free();spareDetail.RemoveAt(i);
    }
    void TrimSparePages(){
        for(int i=spareGroups.Count-1;i>=0;i--)
            if(draw-spareGroups[i].Last>RetainFrames)DropGroup(i);
        for(int i=spareDetail.Count-1;i>=0;i--)
            if(draw-spareDetail[i].LastFrame>RetainFrames)DropDetail(i);
    }
}

