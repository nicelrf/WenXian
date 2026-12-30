using WenXian.Sim;

static class BrushTests
{
    const int W=68,H=48,A=W*14+14,B=W*30+30;
    static Region Plain(bool sea=false){
        byte[] cells=new byte[W*H];
        if(!sea)Array.Fill(cells,(byte)Ground.Grass);
        cells[A]=cells[B]=(byte)Ground.Grass;
        return new Region{Width=W,Height=H,Cells=cells,Wild=true};
    }
    public static void Run(Rules rules,Action<bool,string> check){
        var world=new World(15,0,rules,maps:[Plain(),Plain(true)],linkMaps:true);
        var original=Storage.Hash(world);
        var b=new TerrainBrush(world,1);
        bool Dot(int k,Ground? t,int radius=0){bool changed=b.Stroke(k,radius,t);b.End();return changed;}
        check(!Dot(A,Ground.Grass)&&!Dot(B,Ground.Grass)&&!Dot(-1,Ground.Grass)&&!b.CanUndo,
            "unchanged or out-of-map clicks add no undo step");
        Dot(W-1,Ground.Wood,2);
        check(b.Changed==8&&b.Draft.Habitable==10&&b.Draft.Cells[W]==0,"round tip clipped on rectangular edge");
        b.Undo();
        check(b.Changed==0&&b.Draft.Habitable==2&&b.CanRedo&&!Dot(0,Ground.Sea)&&b.CanRedo,
            "undo restores land count and a no-op preserves redo");
        b.Stroke(A,0,Ground.Grass);b.Stroke(B,0,Ground.Grass);b.Stroke(A,0,Ground.Grass);b.End();
        check(!b.CanRedo&&b.Changed==31&&b.Draft.Habitable==33&&Storage.Hash(world)==original,
            "one reversible one-cell causeway across diagonal grid corners, isolated from the world");
        byte[] land=(byte[])b.Draft.Cells.Clone();
        Dot(A, null,64);
        check(b.Changed==0&&b.Draft.Cells.SequenceEqual(world.Maps[1].Cells)&&b.Undo()&&b.Draft.Cells.SequenceEqual(land),
            "restore brush uses the opening terrain, even after overlapping strokes");
        world.Reshape(1,b.Draft.Cells);
        var restored=Storage.Decode(Storage.Encode(world),rules);
        check(Storage.Hash(world)==Storage.Hash(restored)&&restored.Maps[1].Connected(A,B)&&
            restored.Maps[0].Revision==0&&restored.Maps[1].Revision==1&&restored.Gates.Count==0,
            "causeway creates a walkable route, keeps maps separate after reload");
        b=new TerrainBrush(world,0);
        b.Stroke(0,0,Ground.Peak);b.Stroke(-1,0,Ground.Peak);b.Stroke(30,0,Ground.Peak);b.End();
        check(b.Changed==2&&b.Undo()&&b.Changed==0,"leaving the canvas interrupts interpolation but keeps one undo step");
        for(int i=0;i<30;i++)Dot(i,Ground.Wood);
        int backwards=0;while(b.Undo())backwards++;
        int forwards=0;while(b.Undo(true))forwards++;
        check(backwards==24&&forwards==24&&b.Changed==30,"bounded brush history and redo");
        {
            var busy=new World(20,0,rules,maps:[Plain()]);
            var p=busy.SpawnAt(0,A);
            if(!busy.Send(p,busy.Locate(0,B),false))throw new Exception("missing busy route");
            busy.Advance(p.Until/2);
            b=new TerrainBrush(busy,0);
            var tool=Ground.Sea;
            int mid=A+8*(W+1);
            check(Dot(mid,tool)&&Dot(mid+1,tool)&&b.Undo()&&b.Undo()&&Dot(W+2,tool),
                "occupied field can be flooded, undo restores terrain before committing");
            busy.Reshape(0,b.Draft.Cells);
            var after=Storage.Decode(Storage.Encode(busy),rules);
            check(after.MotionAt(after.Get(p.Id)!)==busy.MotionAt(p)&&after.State==busy.State,
                "route still exact after flooding elsewhere");
        }
        var flight=new World(32,0,rules,maps:[Plain(true)]);
        var flyer=flight.SpawnAt(0,A);
        flight.GiveSword(flyer);
        check(flight.Send(flyer,flight.Locate(0,B),false),"begin over-water flight");
        b=new TerrainBrush(flight,0);
        b.Stroke(A,0,Ground.Grass);b.Stroke(B,0,Ground.Grass);b.End();
        flight.Reshape(0,b.Draft.Cells);
        check(flight.Maps[0].Connected(A,B)&&Storage.Hash(flight)==Storage.Hash(Storage.Decode(Storage.Encode(flight),rules)),
            "new causeway changes future walks but does not rewrite an ongoing flight");
        var across=new World(55,0,rules,maps:[Plain(),Plain()]);
        var visitor=across.SpawnAt(0,A);
        across.Promote(visitor,true);across.Promote(visitor,true);
        check(across.Send(visitor,across.Locate(1,A),false),"current cross-realm flight");
        b=new TerrainBrush(across,1);
        check(Dot(A,Ground.Peak)&&b.Undo()&&visitor.CrossingId!=0&&b.Draft.Cells.SequenceEqual(across.Maps[1].Cells),
            "draft edits at the landing can be undone without changing the active crossing");
        var big=new Region{Width=999,Height=999,Cells=new byte[999*999],Wild=true};
        big.Cells[0]=1;
        var large=new World(30,0,rules,maps:[big]);
        b=new TerrainBrush(large,0);
        Dot(999*499+499,Ground.Grass,64);
        check(b.Changed>12000&&b.Changed==b.Draft.Habitable-1&&b.Undo()&&b.Changed==0,
            "129-cell brush and undo on a 999 x 999 map");
        PackedHistory(rules,check);
    }

    static void PackedHistory(Rules rules,Action<bool,string> check){
        // Non-aligned edges exercise every possible packed-byte tail.
        foreach(int width in new[]{97,98,99,100}){
            const int height=67;
            var land=Enumerable.Repeat((byte)Ground.Grass,width*height).ToArray();
            var world=new World(418,0,rules,maps:[Region.Generate(418,0,width,height,pixels:land)]);
            var b=new TerrainBrush(world,0);
            var cells=b.Draft.Cells;
            int end=cells.Length-1;
            b.Stroke(0,16,Ground.Sea);b.Stroke(end,16,Ground.Sea);b.End();
            var expected=(byte[])cells.Clone();
            int changed=b.Changed,habitable=b.Draft.Habitable;
            check(cells[0]==0&&cells[end]==0&&cells[width-1]==1&&cells[^width]==1&&
                b.Undo()&&cells.SequenceEqual(land)&&b.Changed==0&&b.Draft.Habitable==land.Length&&
                b.Undo(true)&&cells.SequenceEqual(expected)&&b.Changed==changed&&b.Draft.Habitable==habitable,
                $"partial tile and diagonal span roundtrip, width {width}");
            b.Undo();
            var mine=b.Prospect(end,3,1);
            check(mine!=null&&b.PlaceOre(end,3,1)&&b.Prospect(end,3,1)==null&&!b.CanRedo,
                $"mine after branching from undone stroke, width {width}");
            b.End();
            b.Stroke(end,0,null);b.End();
            check(b.Changed==0&&b.Additions.Count==0&&b.Prospect(end,3,1)==mine&&
                b.Undo()&&b.Additions.Single()==mine&&b.Prospect(end,3,1)==null&&b.Draft.Habitable==land.Length-1&&
                b.Undo()&&b.Additions.Count==0&&b.Prospect(end,3,1)==mine&&b.Undo(true)&&b.Additions.Single()==mine&&
                b.Undo(true)&&b.Additions.Count==0&&cells.SequenceEqual(land)&&b.Draft.Habitable==land.Length,
                $"terrain and ore share undo, redo and cursor invalidation, width {width}");
            for(int i=0;i<32;i++){
                var tool=i%2==0?Ground.Wood:Ground.Grass;
                b.Stroke(0,64,tool);b.Stroke(end,64,tool);b.End();
            }
            long allocated=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<48;i++)if(!b.Undo(i>=24))throw new Exception("missing brush history");
            long diff=GC.GetAllocatedBytesForCurrentThread()-allocated;
            check(diff<1024&&b.Changed==0&&cells.SequenceEqual(land)&&world.Maps[0].Cells.SequenceEqual(land),
                $"24 undo and redo pairs reuse packed blocks, width {width}, {diff} allocated bytes");
        }
    }
}
