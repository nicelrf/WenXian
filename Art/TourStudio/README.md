# 问仙 · 游山器物

此目录是游山及修士互动器物的 Blender 源码。离线使用 Blender 4.5 LTS 和 Cycles 建模、布光与渲染。材质、雕花、笔触、穗饰均随模型生成。运行游戏不需要安装 Blender。

## 查看模型

模型包内的 .blend 文件为独立场景。打开后按小键盘 0 可看游戏使用的正交视角，按 F12 可重新渲染，鼠标中键可环绕查看。画面按正面与俯角 30 度设计。画上山水、嵌花等薄片及笔触按这一投影布置。模型以单件或整套陈设为单位，可直接编辑物体、材质、灯光和相机。

| 模块 | 物件 |
| --- | --- |
| banquet.py | tea 茶案、wine 酒案、picnic 野餐、cup 茶盏、goblet 酒盏、bun 面点、rush 蒲团 |
| scholar.py | qin 琴与琴架、weiqi 棋局、painting0 至 painting3 从空卷到落款、brush 毛笔 |
| relics.py | blade 竞速飞剑、fan 折扇、flower 山花、fish 锦鲤、float_tip 鱼漂、rod_base 与 rod_tip 竹竿、black 与 white 棋子、pebble 水漂石 |
| tokens.py | scroll 画卷、gift 礼盒、pill 药瓶、pouch 钱袋 |

## 重新生成

在工程根目录运行以下 PowerShell 命令。将 blender 和 godot 换成本机 Blender 及 Godot 4.8 控制台可执行文件路径。输出到工程外的目录。

```powershell
$bake = [IO.Path]::GetFullPath((Join-Path $PWD '../Checks/RambleSeats/Bake'))
blender -b --factory-startup --python-exit-code 1 -P Art/TourStudio/render.py -- $bake
godot --headless --path . --script Art/TourStudio/pack.gd -- $bake
```

可在第一条命令末尾追加模型名，例如 `tea fan rush`，只重做这些器物。首次打包需全部 28 张素材。环境变量 TOUR_SAVE=1 可另存独立 .blend 文件，同时设置 TOUR_MODELS_ONLY=1 可跳过渲染。TOUR_THREADS、TOUR_SAMPLES 与 TOUR_WIDTH 分别控制线程数、采样数和分辨率。

## 接入游戏

pack.gd 把离线渲染图缩小，降低亮色与饱和度并合并相近色阶。1024 × 512 的图集写入 Art/Songling/TourCraft.png。Tests/Package.gd 随松岭图像一并打包。Game/TourPieces.cs 与 pack.gd 的顺序、各格宽度、原点偏移需与 render.py 一致。地图首次启动时加载图集并建立多级纹理，绘制时沿用角色批次和深度顺序。镜头切换不会生成新模型、载入材质或启动渲染器。

Game/RambleSeats.cs 统一座次、屈膝与起身时间。Game/RambleProps.cs 负责落地和棋子坐标。Game/RambleContact.cs、RambleOutdoors.cs、RambleCompanion.cs 与 SocialProps.cs 负责手持、转交和动作时间。测试可用独立 --capture 目录与 --scenario=ramble、ramble-film、tour-sheet、social、road-talk、lens、ramble-10000 或 ramble-switch。
