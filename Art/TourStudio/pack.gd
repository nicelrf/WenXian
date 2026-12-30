# Pack the Cycles renders in linear-filterable, pre-multiplied cells.
# The order is also used by TourPiece in Game/TourPieces.cs.
extends SceneTree

const sets = [
    ["tea","wine","picnic","weiqi","qin","painting0","painting1","painting2","painting3","blade"],
    ["cup","goblet","bun","black","white","brush","fan","flower","fish","float_tip","rod_base","rod_tip","pebble","scroll","gift","pill","pouch","rush"]
]

# Match the restrained cloth colours and stepped lighting of the little
# figures. Work once at map resolution, before computing the mip chain.
func finish(sprite:Image):
    var side = sprite.get_width()
    for y in side:
        for x in side:
            var c = sprite.get_pixel(x,y)
            if c.a < 0.045:
                sprite.set_pixel(x,y,Color(0,0,0,0))
                continue
            var rgb = Vector3(c.r,c.g,c.b) / c.a
            var lum = rgb.dot(Vector3(0.26,0.62,0.12))
            rgb = rgb.lerp(Vector3.ONE*lum,0.28)
            rgb = rgb * Vector3(0.86,0.855,0.82) + Vector3(0.014,0.021,0.034)
            rgb = (rgb*30.0).round()/30.0
            sprite.set_pixel(x,y,Color(rgb.x*c.a,rgb.y*c.a,rgb.z*c.a,c.a))

func _initialize():
    var args = OS.get_cmdline_user_args()
    if args.size()!=1:
        quit(1)
        return
    var page = Image.create(1024,512,false,Image.FORMAT_RGBA8)
    for tier in 2:
        var cell = 168 >> tier
        var span = 6 << tier
        var side = 144 >> tier
        for index in sets[tier].size():
            var name = sets[tier][index]
            var sprite = Image.load_from_file(args[0].path_join(name+".png"))
            if sprite==null or sprite.get_width()!=sprite.get_height():
                printerr("Missing model ", name)
                quit(2)
                return
            sprite.convert(Image.FORMAT_RGBA8)
            sprite.premultiply_alpha()
            sprite.resize(side,side,Image.INTERPOLATE_LANCZOS)
            finish(sprite)
            var pad = (cell-side)/2
            var origin = Vector2i(index%span*cell+pad,index/span*cell+pad+tier*336)
            page.blit_rect(sprite,Rect2i(0,0,side,side),origin)
    var err = page.save_png("res://Art/Songling/TourCraft.png")
    if err==OK: print("TOUR ATLAS ",sets[0].size()+sets[1].size())
    quit(err)

