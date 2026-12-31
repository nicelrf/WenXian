extends SceneTree

func _initialize():
    if OS.get_cmdline_user_args().size() != 1:
        push_error("请通过 dev.cmd publish 发布，或明确指定本轮独立构建目录")
        quit(2)
        return
    var target = OS.get_cmdline_user_args()[0].replace("\\","/").trim_suffix("/") + "/"
    var pack = PCKPacker.new()
    assert(pack.pck_start(target+"WenXian.pck")==OK)
    # PCKPacker reads the prepared resources when it flushes.
    var baked := "%s.wild-%s-%s/" % [target, OS.get_process_id(), Time.get_ticks_usec()]
    assert(DirAccess.make_dir_recursive_absolute(baked) == OK)
    var config = FileAccess.get_file_as_string("res://project.godot").replace('config/icon="res://Game/Seal.svg"','')
    var cfg = FileAccess.open("user://pack.cfg",FileAccess.WRITE)
    cfg.store_string(config.replace("config_version=5",'config_version=5\n_custom_features="dotnet,windows,x86_64,release"'))
    cfg.close()
    assert(pack.add_file("res://project.godot","user://pack.cfg")==OK)
    var cache = FileAccess.open("user://global_script_class_cache.cfg",FileAccess.WRITE)
    cache.store_string("list=[]\n")
    cache.close()
    assert(pack.add_file("res://.godot/global_script_class_cache.cfg","user://global_script_class_cache.cfg")==OK)
    for name in DirAccess.get_files_at("res://Art/Music"):
        if name.ends_with(".ogg"):
            var track = "res://Art/Music/" + name
            assert(pack.add_file(track, track) == OK)
    assert(pack.add_file("res://Data/RelicModels.wxa","res://Data/RelicModels.wxa")==OK)
    assert(pack.add_file("res://Data/ManualModels.wxa","res://Data/ManualModels.wxa")==OK)
    assert(pack.add_file("res://Data/WolfKing.wxa","res://Data/WolfKing.wxa")==OK)
    assert(pack.add_file("res://Data/SpellSeals.wxa","res://Data/SpellSeals.wxa")==OK)
    assert(pack.add_file("res://Data/Strides.wxa","res://Data/Strides.wxa")==OK)
    assert(pack.add_file("res://Data/SwordSteps.wxa","res://Data/SwordSteps.wxa")==OK)
    assert(pack.add_file("res://Data/SocialMotion.wxa","res://Data/SocialMotion.wxa")==OK)
    assert(pack.add_file("res://Data/RoadTalk.wxa","res://Data/RoadTalk.wxa")==OK)
    for kind in ["jade","stone"]:
        for facing in range(4):
            var gate = "res://Art/MountainGates/%s%d.png" % [kind,facing]
            assert(pack.add_file(gate,gate)==OK)
    for file in ["Game/Main.cs","Game/Main.tscn","Data/rules.json","Data/CourtPreview.wxs","Data/Millennium.wxs","Data/Sample.wxs","Data/Youth.wxa","Data/Adult.wxa","Data/Daily.wxa","Data/GroundModels.wxa","Data/BuilderMotion.wxa","Data/FlightModels.wxa","Data/RelicIcons.png","Data/SilkIcons.webp","Data/Arsenal.wxa","Data/Arsenal40.png","Data/Arsenal80.png","Data/Arsenal160.png"]:
        if file == "Data/Sample.wxs" and not FileAccess.file_exists("res://"+file): continue
        var f = "res://"+file
        assert(pack.add_file(f,f)==OK)
    for name in ["MaShanZheng-Regular.ttf", "SourceHanSansCN-Regular.otf", "SourceHanSerifCN-SemiBold.otf", "CloudRiver.png", "Goods.png", "Attire.png", "Frontispiece.png",
                 "OFL.txt", "source-han-sans-LICENSE.txt", "source-han-serif-LICENSE.txt"]:
        var source = "res://Art/Folio/" + name
        assert(pack.add_file(source,source)==OK)
        if name.ends_with(".txt"):
            assert(DirAccess.copy_absolute(ProjectSettings.globalize_path(source),target+"Font-"+name)==OK)
    # Package only the live map art. A restored atlas must never reenter a build.
    var song := "res://Art/Songling/"
    var layers := ["Alpine","AlpineGrass","AlpinePeak","AlpineValley","AlpineWood","CompassRose","Construction",
                   "Dynasty","ProduceGrass","ProduceTracks","ProduceWild","Riparian","Shuttlecock","SpiritHerbs","TalkMark","TourCraft","WildBreath",
                   "YunMossSteps","YunSilt","YunSea"]
    var courts: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(song+"YunCourt.json"))
    for key in courts:
        layers.append("YunCourt"+key)
    var yun: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(song+"Yun.json"))
    for page in range(int(yun["pages"])):
        layers.append("YunSet"+str(page))
    layers.append_array(["FoundingTent","FoundingMat","MeetCourt","MeetStele","MeetScarlet","MeetTeal","MeetDeck"])
    for sector in range(6):
        layers.append("MeetFan%d" % sector)
    for name in layers:
        var path = song+name+".png"
        assert(pack.add_file(path,path)==OK, "缺少地图资源 "+path)
    for name in ["Alpine.json","Construction.json","Riparian.json","WildBreath.json","Yun.json","YunCourt.json",
                 "Banks.gdshaderinc","River.gdshaderinc","Stream.gdshaderinc","Yun.gdshaderinc"]:
        assert(pack.add_file(song+name,song+name)==OK)
    var land = "res://Art/GreatWildLand/land"
    assert(pack.add_file(land+".json",land+".json")==OK)
    # Keep only the active scenery regions in the distribution.
    var atlas := Image.load_from_file(land+".png")
    var trimmed := Image.create(atlas.get_width(),atlas.get_height(),false,atlas.get_format())
    var regions: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(land+".json"))
    for item in regions.values():
        var bounds: Array = item["rect"]
        var rect := Rect2i(int(bounds[0]),int(bounds[1]),int(bounds[2]),int(bounds[3]))
        trimmed.blit_rect(atlas,rect,rect.position)
    assert(trimmed.save_png(baked+"land.png")==OK)
    assert(pack.add_file(land+".png",baked+"land.png")==OK)
    var relic_crops = "res://Art/GreatWildLand/Relics/crops.json"
    assert(pack.add_file(relic_crops,relic_crops)==OK)
    for study in ["wyrm","aurochs","roc","arches","viper","blade","bow","monk","veil","spear","scroll"]:
        var remains = "res://Art/GreatWildLand/Relics/"+study+".png"
        assert(pack.add_file(remains,remains)==OK)
    var rig = "res://Art/GreatWildBeasts/Rigged/"
    for kind in ["boar","pangolin","serpent","dhole","mill","toad","stump","mantis","watchman","shanxiao","gatherer","lotus","kite"]:
        for suffix in [".glb",".json",".hull.json"]:
            var model = rig + kind + suffix
            assert(pack.add_file(model,model)==OK)
        var document := GLTFDocument.new()
        var state := GLTFState.new()
        assert(document.append_from_buffer(FileAccess.get_file_as_bytes(rig+kind+".glb"),"",state)==OK, kind)
        var model_root := document.generate_scene(state)
        assert(model_root != null, kind)
        var model_scene := PackedScene.new()
        assert(model_scene.pack(model_root)==OK, kind)
        model_root.free()
        var model_file = baked+kind+".scn"
        assert(ResourceSaver.save(model_scene,model_file)==OK, kind)
        assert(pack.add_file(rig+kind+".scn",model_file)==OK)
    for effect in ["ink.png","cliff.png"]:
        assert(pack.add_file(rig+effect,rig+effect)==OK)
    var ground = "res://Art/GreatWildBeasts/Territory/"
    var catalog = ground + "territories.json"
    assert(pack.add_file(catalog,catalog)==OK)
    for kind in ["1","4","6"]:
        for motif in ["land","den","detail","spine","growth","scar","bed","edge"]:
            var art_file = ground + motif + kind + ".png"
            assert(pack.add_file(art_file,art_file)==OK)
    assert(pack.flush()==OK)
    for file in DirAccess.get_files_at(baked):
        assert(DirAccess.remove_absolute(baked+file)==OK)
    assert(DirAccess.remove_absolute(baked.trim_suffix("/"))==OK)
    if target.ends_with("/release-M6/"):
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/问仙-M6-试玩说明.txt"),target+"先读我.txt")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/问仙-M5-试玩说明.txt"),target+"世界与宗门.txt")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/问仙-心声全录.csv"),target+"心声全录.csv")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/同一场救护与四十二心性.csv"),target+"同一场救护与四十二心性.csv")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/同向心性与情境心声.csv"),target+"同向心性与情境心声.csv")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/炼气法器全录.csv"),target+"炼气法器全录.csv")==OK)
        assert(DirAccess.copy_absolute(ProjectSettings.globalize_path("res://Docs/五境装备全录.csv"),target+"五境装备全录.csv")==OK)
    var license = FileAccess.open(target+"Godot-LICENSE.txt",FileAccess.WRITE)
    license.store_line(Engine.get_license_text())
    license.store_line(JSON.stringify(Engine.get_copyright_info(),"  "))
    license.store_line(JSON.stringify(Engine.get_license_info(),"  "))
    license.close()
    print("PCK ok")
    quit()
