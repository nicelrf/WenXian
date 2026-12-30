# godot --headless --path . --script Tests/BakeSilks.gd
# Sample the original garment layer at its native proportions, with no wearer.
extends SceneTree

func _initialize():
    var bank := FileAccess.open("res://Data/Adult.wxa",FileAccess.READ)
    if bank == null or bank.get_32() != 0x31415857:
        push_error("Adult.wxa")
        quit(2)
        return
    var index = JSON.parse_string(bank.get_buffer(bank.get_32()).get_string_from_utf8())
    var start := bank.get_position()
    var sheet := Image.create_empty(1280,1280,false,Image.FORMAT_RGBA8)
    for i in 400:
        var name := "%s%03d/robe0" % ["BDCP"[i / 100],i%100+1]
        var loc = index.files[name]
        bank.seek(start+int(loc[0]))
        var robe := Image.new()
        if robe.load_webp_from_buffer(bank.get_buffer(int(loc[1]))) != OK or robe.get_used_rect().has_area() == false:
            push_error(name)
            quit(2)
            return
        robe.convert(Image.FORMAT_RGBA8)
        var item := robe.get_region(robe.get_used_rect())
        var factor := minf(60.0/item.get_width(),60.0/item.get_height())
        var size := Vector2i((Vector2(item.get_size())*factor).round())
        item.resize(size.x,size.y,Image.INTERPOLATE_TRILINEAR)
        var pos := Vector2i(i%20*64,i/20*64)+(Vector2i(64,64)-size)/2
        sheet.blit_rect(item,Rect2i(Vector2i.ZERO,size),pos)
    var result := sheet.save_webp("res://Data/SilkIcons.webp",true,0.94)
    if result == OK:
        print("SILKS 400 · 4 cuts of 100 original clothes")
    quit(result)
