using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;
using RFile=Godot.FileAccess;

namespace WenXian.Game;
public partial class Main {
    const string WildLandscape="res://Art/GreatWildLand/land";
    const float WildAtlasUnitsPerTexel=.25f;
    ImageTexture? wildLand;
    Godot.Bitmap? wildCoverage;
    sealed record WildPiece(Rect2 Rect,V Pivot,float Scale,float Min,string Name,ImageTexture? Texture=null,Godot.Bitmap? Mask=null,V Offset=default,int Kind=-1,string Group=""){
        // Ancient cypress, cliff, pine ridge, arboreal den and cliff cave.
        public bool Tree=>Group is "land2" or "den2"||Kind is 4 or 6&&Group=="edge";
        public bool Canopy=>Tree||Group is "land3" or "land5" or "den3"||Kind==4&&Group=="land";
    }
    readonly Dictionary<string,WildPiece> wildPieces=[];
    readonly record struct WildLayer(V Foot,WildPiece? Part,WildBeast? Beast,float Size=1);
    readonly List<WildLayer> wildStack=[];
    int wildCursor;
    readonly Dictionary<int,Rect2> beastBounds=[];
    void DisposeWildArt(){
        ReleaseWildScenery();DisposeBossInk();
    }
    void ReleaseWildScenery(){
        DisposeRemains();
        wildStack.Clear();beastBounds.Clear();wildCaptionBoxes.Clear();
        foreach(var part in wildPieces.Values){part.Texture?.Dispose();part.Mask?.Dispose();}
        wildLand?.Dispose();wildLand=null;wildCoverage?.Dispose();wildCoverage=null;wildPieces.Clear();
    }
    void LoadWildLand(){
        if(wildLand!=null)return;
        using var pixels=ReadWildAtlas();
        InstallWildAtlas(pixels);
    }
    sealed class WildImagePixels(Image image,Godot.Bitmap coverage):IDisposable {
        public readonly Image Image=image;
        Godot.Bitmap? mask=coverage;
        public Godot.Bitmap TakeMask(){
            var owned=mask!;
            mask=null;
            return owned;
        }
        public void Dispose(){Image.Dispose();mask?.Dispose();}
    }
    sealed record WildAtlasPixels(WildImagePixels Pixels,Dictionary<string,WildPiece> Pieces):IDisposable {
        public void Dispose()=>Pixels.Dispose();
    }
    void InstallWildAtlas(WildAtlasPixels pixels){
        LoadTerritoryIndex();
        foreach(var (name,piece) in pixels.Pieces)wildPieces[name]=piece;
        wildLand=ImageTexture.CreateFromImage(pixels.Pixels.Image);
        wildCoverage=pixels.Pixels.TakeMask();
    }
    IEnumerable<string> VisibleTerritoryPieces(){
        var map=world.Maps[current];
        foreach(var den in world.Mountains!.Dens){
            if(!WildStage.Rigged(den.Kind))continue;
            var origin=CellScreen(map,den.Cell);
            if(Visible("bed"))yield return "bed"+den.Kind;
            foreach(var layer in SiteLayers)
                if(TerritoryLayerReady(den,layer)&&Visible(layer))yield return layer+den.Kind;
            bool Visible(string layer)=>OnScreenTerritory(wildPieces[layer+den.Kind],origin,out _);
        }
    }
    static WildAtlasPixels ReadWildAtlas(){
        using var index=JsonDocument.Parse(RFile.GetFileAsString(WildLandscape+".json"));
        var image=new Image();
        var coverage=new Godot.Bitmap();
        try{
            if(image.LoadPngFromBuffer(RFile.GetFileAsBytes(WildLandscape+".png"))!=Error.Ok)
                throw new InvalidDataException("十万大山场景图集损坏");
            var pieces=new Dictionary<string,WildPiece>();
            foreach(var item in index.RootElement.EnumerateObject()){
                var v=item.Value;var a=v.GetProperty("rect");var b=v.GetProperty("pivot");
                var r=new Rect2(a[0].GetInt32(),a[1].GetInt32(),a[2].GetInt32(),a[3].GetInt32());
                if(!r.HasArea()||r.Position.X<0||r.Position.Y<0||r.End.X>image.GetWidth()||r.End.Y>image.GetHeight())
                    throw new InvalidDataException("山野图集索引越界");
                pieces[item.Name]=new(r,new(b[0].GetSingle(),b[1].GetSingle()),1/v.GetProperty("ppu").GetSingle(),
                    v.GetProperty("minZoom").GetSingle(),v.GetProperty("name").GetString()!,Group:item.Name);
            }
            coverage.CreateFromImageAlpha(image,.36f);
            // Keep source coordinates for picking and prepare only CPU images here.
            PixelArt.PrepareMapTexture(image,WildAtlasUnitsPerTexel);
            return new(new WildImagePixels(image,coverage),pieces);
        }catch{
            coverage.Dispose();image.Dispose();
            throw;
        }
    }
    double WildTime=>world.Tick+Math.Clamp(carry,0,1);
    internal Region WildRegion(int map)=>world.Maps[map];
    V BeastFoot(WildBeast b){
        var at=World.BeastPosition(world.Maps[b.Map],b,WildTime);var t=Screen(at.X,at.Y);
        if(!b.Boss&&world.Get(b.Target) is {} p&&world.OnMap(p)==b.Map&&world.ActualCell(p)==b.Cell)
            t+=new V((b.Id%2==0?1:-1)*19,3)*zoom;
        return t;
    }
    static string HabitatKey(string layer,int kind){
        int site=World.WildHabitat(kind);
        int piece=layer switch{
            "den" when site==0=>2,"den" when site==5=>3,
            "detail" when site==5=>2,_=>site
        };
        return layer+piece;
    }
    void QueueWildArt(){
        liveWilds?.Begin();
        wildStack.Clear();beastBounds.Clear();wildCursor=0;
        if(Arena||terrainBrush!=null)return;
        var m=world.Maps[current];
        if(world.IsGreatWild(current)&&world.Mountains is {} w){
            LoadWildLand();
            LoadBossInk();
            DrawBossScars();
            QueueRemains(m);
            void Add(int cell,string key){
                if(!wildPieces.TryGetValue(key,out var piece)||zoom<piece.Min)return;
                var foot=CellScreen(m,cell);
                var bounds=new Rect2(foot-piece.Pivot*zoom*piece.Scale,piece.Rect.Size*zoom*piece.Scale);
                if(bounds.Intersects(displayBounds))wildStack.Add(new(foot,piece,null));
            }
            foreach(var d in w.Dens){
                if(WildStage.Rigged(d.Kind)){DressTerritory(d,m);continue;}
                Add(d.View,HabitatKey("land",d.Kind));Add(d.Cell,HabitatKey("den",d.Kind));
                if(d.Fresh<=world.Tick)Add(d.Detail,HabitatKey("detail",d.Kind));
            }
        }
        foreach(var b in world.BeastsOn(current)){
            var foot=BeastFoot(b);
            float pad=zoom*(b.Boss?(float)World.TurnRadius(b.Kind,b.Size)+192:100);
            if(!displayBounds.Grow(pad).HasPoint(foot))continue;
            if(b.Boss&&zoom>=.38f){
                LoadBossInk();
                if(view==Page.Game&&!placing)BossGroundArt(m,b);
            }
            wildStack.Add(new(foot,null,b));
        }
        wildStack.Sort(static (x,y)=>x.Foot.Y!=y.Foot.Y?x.Foot.Y.CompareTo(y.Foot.Y):x.Foot.X.CompareTo(y.Foot.X));
        if(zoom>=.38f&&view==Page.Game){
            int patrols=0,bosses=0;
            foreach(var layer in wildStack)if(layer.Beast is {} beast){
                if(beast.Kind>=8)patrols++;else bosses++;
            }
            if(patrols+bosses>0)LiveWilds.ExpectVisible(patrols,bosses);
        }
    }
    void DrawWildDepth(ref int next,float depth){
        while(wildCursor<wildStack.Count&&wildStack[wildCursor].Foot.Y<=depth){
            var row=wildStack[wildCursor++];
            // A distant beast records a hit box only. Keep the surrounding
            // foliage in the same batch until something actually draws here.
            if(zoom<.38f&&row.Beast is {} distant){
                beastBounds[distant.Id]=new(row.Foot-V.One*4,V.One*8);
                continue;
            }
            DrawPropsTo(ref next,row.Foot.Y);
            batch.Flush();
            if(row.Part is {} piece){
                float scale=zoom*piece.Scale*row.Size;
                var rect=new Rect2(row.Foot-piece.Pivot*scale,piece.Rect.Size*scale);
                bool Covered(V pos){
                    if(!rect.HasPoint(pos))return false;
                    var pixel=piece.Rect.Position+(pos-rect.Position)/scale;
                    return (piece.Mask??wildCoverage!).GetBitv(new((int)pixel.X,(int)pixel.Y));
                }
                bool hide=!piece.Canopy&&focusFoot is {} here&&row.Foot.Y>=here.Y&&Covered(here-V.Down*16*PersonSize);
                if(!hide&&zoom>.55f)foreach(var item in wildStack){
                    if(item.Beast==null||item.Foot.Y>row.Foot.Y)continue;
                    if(Covered(item.Foot-V.Down*13*zoom)||beastBounds.TryGetValue(item.Beast.Id,out var box)&&
                       (Covered(box.GetCenter())||Covered(box.GetCenter()+V.Down*box.Size.Y*.28f))){hide=true;break;}
                }
                var tint=piece.Group=="remains"?new Color(.81f,.83f,.83f):new Color(.73f,.76f,.81f);
                if(hide)tint.A=.45f;
                if(piece.Canopy&&batch.Mask!=null){
                    var texture=piece.Texture??wildLand!;
                    Rect2 region=new(0,0,1,1);
                    if(piece.Texture==null){
                        V factor=V.One*(WildAtlasUnitsPerTexel*PixelArt.MapTexelsPerUnit)/texture.GetSize();
                        region=new(piece.Rect.Position*factor,piece.Rect.Size*factor);
                    }
                    batch.TextureRegion(texture.GetRid(),rect,region,tint);
                    batch.Canopy(piece.Tree,row.Foot);batch.Flush();
                }
                else if(piece.Texture is {} tex)DrawTextureRect(tex,rect,false,tint);
                else{
                    const float fraction=WildAtlasUnitsPerTexel*PixelArt.MapTexelsPerUnit;
                    DrawTextureRectRegion(wildLand!,rect,new Rect2(piece.Rect.Position*fraction,piece.Rect.Size*fraction),tint);
                }
                if(!hide&&piece.Kind>=0&&zoom>.72f)WildSiteLife(piece,row.Foot);
            }else if(row.Beast is {} b){
                double time=WildTime;
                beastBounds[b.Id]=LiveWilds.Beast(b,row.Foot,zoom*b.Size/100f,zoom,time,WildHeading(b));
            }
        }
    }
    bool WildOccluded(Prop p){
        var bounds=new Rect2(p.Foot-p.Sprite.Pivot*p.Scale,p.Sprite.Size*p.Scale);
        foreach(var pt in huntMarks)
            if(pt.Y<p.Foot.Y&&bounds.HasPoint(pt)&&SolidProp(p,pt))return true;
        foreach(var rect in beastBounds.Values){
            var c=rect.GetCenter();
            if(bounds.HasPoint(c)&&SolidProp(p,c))return true;
        }
        return false;
    }
    WildBeast? WildAtPointer(){
        WildBeast? best=null;float near=float.MaxValue;
        foreach(var row in wildStack)if(row.Beast is {Dead:<0} b&&b.Map==current){
            if(!beastBounds.TryGetValue(b.Id,out var r)||!r.Grow(7).HasPoint(pointer))continue;
            if((b.Boss||b.Scout!=null)&&zoom>=.38f&&!LiveWilds.NearBody(b,pointer))continue;
            float d=pointer.DistanceTo(r.GetCenter());
            if(d<near){near=d;best=b;}
        }
        return best;
    }
    readonly List<Rect2> wildCaptionBoxes=[];
    const float MountainMarkerScale=1.5f;
    static readonly Color beastOutline=new("301923"),beastRed=new("ff584b"),chiefRim=new("ffe497");
    void DrawBeastMarker(V foot,bool boss){
        // Keep the tip legible at atlas scale and the centre on the existing pick target.
        var at=foot.Round();
        void Triangle(int halfWidth,int top,int bottom,Color color){
            var tip=at+V.Down*bottom;
            batch.SolidQuad(at+new V(-halfWidth,top),at+new V(halfWidth,top),tip,tip,color);
        }
        if(boss){
            Triangle(9,-8,8,beastOutline);
            Triangle(7,-7,6,chiefRim);
            Triangle(5,-5,3,beastRed);
        }else{
            Triangle(6,-5,6,beastOutline);
            Triangle(4,-4,3,beastRed);
        }
    }
    void DrawWildEffects(){
        var m=world.Maps[current];
        if(world.LastShots!=null)foreach(var shot in world.LastShots)DrawHuntEffects(shot.Fallen,shot);
        foreach(var (id,f) in world.WildCombat){
            if(f.Attack!=null)DrawHuntEffects(id,f.Attack);
            if(f.Contact!=null)DrawHuntEffects(id,f.Contact);
            if(f.VeilUntil<=WildTime&&f.WardAt+4<=WildTime||world.Get(id) is not {} warrior||world.OnMap(warrior)!=current)continue;
            if(f.Ward is {} ward&&ward!=Design.StarVeil&&WildTime>=f.WardAt&&WildTime<f.WardAt+4&&zoom>.42f){
                var loc=world.MotionAt(warrior,Math.Min(1,carry));
                (attackEffects??=new()).HighWard(ward,Screen(loc.X,loc.Y)+V.Up*18*PersonSize,PersonSize,(float)((WildTime-f.WardAt)/4));
                attackEffects.Submit(GetCanvasItem());
            }
            if(f.VeilUntil>WildTime&&f.VeilUntil>0&&zoom>.42f){
                var loc=world.MotionAt(warrior,Math.Min(1,carry));
                (attackEffects??=new()).HighWard(Design.StarVeil,Screen(loc.X,loc.Y)+V.Up*18*PersonSize,PersonSize,(float)Math.Clamp(1-(f.VeilUntil-WildTime)/20,0,1));
                attackEffects.Submit(GetCanvasItem());
            }
        }
        foreach(var row in wildStack)if(row.Beast is {Dead:<0} b){
            var v=row.Foot;var k=World.WildKinds[b.Kind];
            if(!b.Boss&&b.Strike>0){
                var aim=CellScreen(m,b.Aim);
                float radius=k.Radius*45.25f*zoom;
                DrawSetTransform(aim,0,new V(1,.5f));
                DrawCircle(V.Zero,radius,new Color("fa5a323b"),true,-1,true);
                DrawArc(V.Zero,radius,0,Mathf.Tau,48,new Color("ff9368"),2,true);
                DrawArc(V.Zero,radius*(float)Math.Clamp((WildTime-b.Charge)/(b.Strike-b.Charge),0,1),0,Mathf.Tau,48,new Color("ffe1a1"),2,true);
                DrawSetTransformMatrix(Transform2D.Identity);
                DrawDashedLine(v,aim,new Color("ffbaa6"),2,6);
            }
            if(b.Scout is {} member&&zoom>=.38f)PatrolEffects(m,b,member,v);
            if(b.Boss&&zoom>=.38f)DrawBossMagic(m,b,v);
            if(zoom<.38f)DrawBeastMarker(v,b.Boss);
        }
        if(zoom<.38f)batch.Flush();
    }

    const int WildBossNameSize=16,WildHealthWidth=34,WildHealthHeight=4;
    void DrawWildStatus(List<Rect2> taken){
        wildCaptionBoxes.Clear();
        if(zoom<.38f){
            // A den often shares its cell with the chief. Let the pin move,
            // keeping the moving figures and their pick targets at their feet.
            foreach(var (foot,_,_) in mountainMarkers)taken.Add(new Rect2(foot-V.One*6,V.One*12));
            foreach(var row in wildStack)if(row.Beast is {Dead:<0} b){
                int r=b.Boss?10:7;
                taken.Add(new Rect2(row.Foot-V.One*r,V.One*(2*r)));
            }
            return;
        }
        if(wildStack.Count==0)return;

        int mapControls=AtlasShown?788:308+world.Maps[current].Name.Length*17;
        taken.Add(new Rect2(16,16,904,74));
        taken.Add(new Rect2(18,AtlasShown?94:100,mapControls,AtlasShown?136:46));
        if(CanEditMap)taken.Add(new Rect2(FirstPlacement?1246:1092,18,FirstPlacement?176:330,70));

        for(int pass=0;pass<2;pass++)foreach(var row in wildStack){
            if(row.Beast is not {Dead:<0} b||b.Boss!=(pass==0))continue;
            bool inCombat=b.Strike>0||b.Target!=0||WildTime-b.Hit<2*World.TickRate;
            if(inCombat&&(b.Boss||b.Hp<1))DrawWildBeastStatus(b,taken);
        }
    }
    void DrawWildBeastStatus(WildBeast b,List<Rect2> taken){
        if(!beastBounds.TryGetValue(b.Id,out var model)||!displayBounds.Intersects(model))return;
        float width=b.Boss?Math.Max(62,Mathf.Ceil(TextWidth(serif,b.Name,WildBossNameSize))+6):WildHealthWidth;
        float height=b.Boss?Mathf.Ceil(serif.GetHeight(WildBossNameSize))+WildHealthHeight+1:WildHealthHeight;
        float left=ViewLeft+3,right=ViewRight-3-width;
        if(left>right)return;
        float x=Mathf.Round(Math.Clamp(model.GetCenter().X-width*.5f,left,right));
        var bounds=new Rect2(x,Mathf.Floor(model.Position.Y-height-5),width,height);
        for(int row=0;row<2;row++,bounds.Position-=V.Down*(height+3)){
            if(!displayBounds.Encloses(bounds))return;
            if(OverlapsLabel(taken,bounds.Grow(2)))continue;
            taken.Add(bounds);
            wildCaptionBoxes.Add(bounds);
            float y=bounds.End.Y-WildHealthHeight;
            Fill(x,y,width,WildHealthHeight,new Color("261d19ea"));
            Fill(x+1,y+1,(width-2)*Math.Clamp((float)b.Hp,0,1),WildHealthHeight-2,new Color("c4826c"));
            if(b.Boss){
                var baseline=new V(x,bounds.Position.Y+serif.GetAscent(WildBossNameSize));
                DrawStringOutline(serif,baseline,b.Name,HorizontalAlignment.Center,width,WildBossNameSize,3,new Color("201911eb"));
                DrawString(serif,baseline,b.Name,HorizontalAlignment.Center,width,WildBossNameSize,new Color("f0e5d1"));
            }
            return;
        }
    }
    void WildHoverHint(WildBeast b){
        if(b.Boss){
            double health=world.BeastHealth(b);
            Hint(b.Title+" · "+b.Name,$"气血 {b.Hp*health:N0} / {health:N0}。{World.WildTactic(b.Kind)}\n"+World.BeastYield(b)+"\n"+world.BeastClue(b));
        }else if(b.Scout is {Team:>=0} scout){
            var team=world.Mountains!.Patrols[scout.Team];
            Hint($"巡山 · {b.Name}",$"气血 {b.Hp*world.BeastHealth(b):N0}，警戒 {team.Watch} 格，巡视半径 {team.Radius} 格，追到 {team.Leash} 格即回。{World.WildTactic(b.Kind)}\n"+World.BeastYield(b)+"\n"+world.BeastClue(b));
        }else Hint(b.Title+" · "+b.Name,$"气血 {b.Hp:P0}   左键出招，红圈落定前移出范围或按 E 闪身。\n"+World.BeastYield(b)+"\n"+world.BeastClue(b));
    }
}
