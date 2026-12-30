using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    readonly CanvasTexture?[] mountainGateArt=new CanvasTexture?[8];
    // The second row of the -18 scenery band is premultiplied, like Alpine.
    static readonly V[] MountainGateUv=[new(-18,2),new(-19,2),new(-19,3),new(-18,3)];
    static readonly V GateExtent=new(192,172),GatePivot=new(96,121);
    bool mountainGateList;
    int mountainGatePick=-1,mountainEntryPick=-1;
    Actor[]? mountainInvitees;

    void ReleaseGateScenery(){
        foreach(var texture in mountainGateArt){
            texture?.DiffuseTexture?.Dispose();
            texture?.Dispose();
        }
        Array.Clear(mountainGateArt);
    }
    readonly List<V> gateFeet=[];
    // Evaluate the approach in world coordinates, including nearby gates
    // just outside the viewport. Panning cannot change the surrounding grove.
    void GatherGateFeet(){
        gateFeet.Clear();
        if(world.Mountains==null||Arena||terrainBrush!=null)return;
        foreach(int id in world.IsGreatWild(current)?world.MountainGates:world.HumanMountainGates){
            if(world.Area[id]!=current)continue;
            var site=world.Sites[id];
            gateFeet.Add(new(site.X,site.Y));
        }
    }
    // Retain every trunk at its physical root. Low trees along the approach
    // grade back to full height on either side of the human arch.
    float GateTreeScale(TreeRoot tree){
        float size=tree.Scale;
        if(gateFeet.Count==0||world.IsGreatWild(current)||tree.Garden)return size;
        foreach(var gate in gateFeet){
            float dy=tree.Y-gate.Y,dx=Math.Abs(tree.X-gate.X);
            if(dy<=0||dy>120||dx>76)continue;
            float height=art.Trees[tree.Species].Pivot.Y;
            float limit=Math.Max(17,dy-7)/height;
            if(limit<size)size=Mathf.Lerp(limit,size,Mathf.SmoothStep(30,76,dx));
        }
        return size;
    }
    bool OverMountainGate(int x,int y,float height){
        foreach(var gate in gateFeet){
            if(y>gate.Y&&y-gate.Y<height+8&&Math.Abs(x-gate.X)<54)return true;
        }
        return false;
    }

    void OpenMountainGateList(int gate=-1,int entry=-1,Actor[]? invitees=null){
        if(world.MountainGates.Count==0){Notice("本世尚无十万大山界门");return;}
        if(view!=Page.GreatWild)OpenGreatWild();
        mountainGateList=true;
        mountainInvitees=invitees;mountainEntryPick=entry;
        mountainGatePick=world.MountainGates.Contains(gate)?gate:world.MountainGates[0];
    }
    void AddMountainGateProps(){
        if(Arena||terrainBrush!=null||zoom<.12f)return;
        foreach(int gate in world.IsGreatWild(current)?world.MountainGates:world.HumanMountainGates){
            if(world.Area[gate]!=current)continue;
            var site=world.Sites[gate];V foot=Screen(site.X,site.Y);
            if(!new Rect2(foot-GatePivot*zoom,GateExtent*zoom).Intersects(displayBounds))continue;
            scenery.Add(new(default,foot,zoom,0,MountainGate:gate));
        }
    }
    void DrawMountainGate(Prop prop){
        bool wild=world.IsGreatWild(current);
        int side=wild?world.MountainGateSide(prop.MountainGate):world.Cell(prop.MountainGate)%4;
        int asset=(wild?4:0)+side;
        if(mountainGateArt[asset]==null){
            using var img=Image.LoadFromFile($"res://Art/MountainGates/{(wild?"stone":"jade")}{side}.png");
            if(img.IsEmpty()||(V)img.GetSize()!=GateExtent*4)throw new InvalidDataException("界门场景图缺失或尺寸错误 "+asset);
            img.PremultiplyAlpha();
            img.GenerateMipmaps();
            mountainGateArt[asset]=new(){DiffuseTexture=ImageTexture.CreateFromImage(img),
                TextureFilter=TextureFilterEnum.LinearWithMipmaps,TextureRepeat=TextureRepeatEnum.Disabled};
        }
        batch.Flush();
        var scale=prop.Scale;
        var bounds=new Rect2(prop.Foot-GatePivot*scale,GateExtent*scale);
        var a=bounds.Position;var b=bounds.End;
        ReadOnlySpan<V> quad=[a,new(b.X,a.Y),b,new(a.X,b.Y)];
        DrawColoredPolygon(quad,Colors.White,MountainGateUv,mountainGateArt[asset]);
        if(zoom<.32f)return;
        // Faint glints over the sill follow the simulation clock, including pauses.
        float t=(float)((world.Tick%600+Math.Min(carry,1))*.12);
        for(int i=0;i<3;i++){
            float f=t+i*2.37f+prop.MountainGate*.13f;
            V point=prop.Foot+new V(MathF.Sin(f)*10,-16-MathF.Cos(f*.7f)*7)*scale;
            DrawCircle(point,.67f*scale,new Color(.83f,1,.82f,.4f+.29f*MathF.Sin(f)),true,-1,true);
        }
    }
    void MountainGateLabels(List<Rect2> taken){
        int right=Inspecting?ProfileLeft-4:1440;
        foreach(int gate in world.IsGreatWild(current)?world.MountainGates:world.HumanMountainGates){
            if(world.Area[gate]!=current)continue;
            var site=world.Sites[gate];V foot=Screen(site.X,site.Y);
            if(foot.X<0||foot.X>=right||foot.Y<92||foot.Y>800)continue;
            string title=world.MountainGateName(gate);
            int width=Math.Clamp(Mathf.CeilToInt(TextWidth(serif,title,14))+23,105,right-12);
            int x=Math.Clamp((int)foot.X-width/2,6,right-width-6);
            int bottom=world.PossessedId!=0&&x<922?676:802;
            if(foot.Y>bottom-27)continue;
            int y=Math.Min(bottom-27,(int)(foot.Y+Math.Max(10,20*zoom)));
            // Dense ridges can leave all three rows below a gate occupied.
            // Try above it and beside it at overview scale before giving up.
            ReadOnlySpan<(int side,int rise)> slots=[(0,0),(0,30),(0,60),(0,-54),(-1,-25),(1,-25),
                (-1,11),(1,11),(-1,-61),(1,-61),(0,-84),(0,90),(-1,52),(1,52),(-1,-92),(1,-92)];
            foreach(var (side,rise) in pinCount>0&&zoom<.35f?slots:slots[..3]){
                int shift=side*(width/2+18);
                int left=Math.Clamp(x+shift,6,right-width-6);
                int top=y+rise;
                var box=new Rect2(left,top,width,27);
                if(box.End.Y>bottom||top<92)continue;
                if(OverlapsLabel(taken,box.Grow(1)))continue;
                taken.Add(box);
                bool hot=Hit(left,box.Position.Y,width,27,()=>OpenMountainGateList(
                    world.IsGreatWild(current)?gate:-1,world.IsGreatWild(current)?-1:gate));
                if(hot)Hint(title,"双击查看界门与过门落点");
                V origin=box.Position+new V(0,18);
                DrawStringOutline(serif,origin,title,HorizontalAlignment.Center,width,14,4,new Color("142d2be3"));
                DrawString(serif,origin,title,HorizontalAlignment.Center,width,14,hot?gold:white);
                break;
            }
        }
    }
    void MountainGatePanel(){
        var p=world.Get(world.PossessedId);
        bool inMountain=p!=null&&world.IsGreatWild(world.OnMap(p));
        Modal("十万大山 · 界门",mountainInvitees!=null?"为同行者选一座入山时落脚的界门。":"界门沿大山边缘分布，过门后沿山麓步行。",110,46,1220,808);
        Btn(145,166,136,42,"兽巢",()=>{mountainGateList=false;mountainInvitees=null;},0,17);
        Btn(290,166,136,42,"界门",()=>{},1,17);
        int count=world.MountainGates.Count;
        for(int i=0;i<count;i++){
            int gate=world.MountainGates[i],x=146+i%2*277,y=226+i/2*69;
            Btn(x,y,260,54,world.MountainGateName(gate),()=>mountainGatePick=gate,mountainGatePick==gate?1:0,19);
        }
        if(!world.MountainGates.Contains(mountainGatePick))mountainGatePick=world.MountainGates[0];
        int pick=mountainGatePick;
        var m=world.Maps[world.GreatWildMap];int c=world.Cell(pick);
        T(750,254,world.MountainGateName(pick),31,jade,480,0,true);
        T(752,298,world.Place(pick),18,mute,460);
        if(p!=null&&world.Mountains!.Visits.TryGetValue(p.Id,out var visit))
            T(752,348,"此行归处　"+(world.HumanMountainGates.Contains(visit.Origin)?
                world.MountainGateName(visit.Origin):world.Place(visit.Origin)),19,ink,490);
        else if(mountainEntryPick>=0&&world.HumanMountainGates.Contains(mountainEntryPick))
            T(752,348,"进山起点　"+world.MountainGateName(mountainEntryPick),19,ink,490);
        else T(752,348,"修士须先步行前往一座可达的人界门。",18,mute,490);
        Paragraph(751,413,"山麓可能有炼气级妖兽出没。离山时可走任意一座山界门，仍回到本次进山的人界门或起飞地点。",18,29,4,ink);
        Btn(748,590,169,49,"定位山界门",()=>ViewWild(world.GreatWildMap,c),0,18);
        if(p!=null)Btn(927,590,313,49,mountainInvitees!=null?"发出结伴入山邀约":inMountain?"由此门还界":"由此门入山",()=>{
            var err=mountainInvitees!=null?world.ControlOuting(OutingKind.Mountain,mountainInvitees,landing:pick):
                world.ControlMountainGate(pick,mountainEntryPick);
            if(err!=""){Notice(err);return;}
            mountainInvitees=null;Open(Page.Game);FocusControl(p);
            Notice(speed==0?world.PossessedId!=0?"行程已安排，按 0 继续":"行程已安排，按空格继续":"行程已安排");
        },1,18);
    }
}
