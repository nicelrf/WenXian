# 在 Mac 上开发《问仙》

使用 macOS 14 或更新的受支持系统，Apple 芯片和 Intel Mac 均可。建议在本机磁盘预留 8 GB 空间，包含下载、解压、开发工具和编译缓存。

## 第一次打开

- **离线开发包**　将整个 ZIP 拷到 Mac，使用访达解压，进入 WenXian-Mac 文件夹。隐藏目录 `.mac-tools` 里有两种芯片的官方工具，保留它即可离线启动。
- **GitHub 协作**　先安装 [Git LFS](https://git-lfs.com/)，在终端执行 `git lfs install`，用有权限的账号克隆仓库，进入仓库后执行 `git lfs pull`。首次启动需要联网获取匹配的工具。网页上的 Download ZIP 可能只包含模型指针。

双击 **编译试玩.command** 进入游戏主菜单，或双击 **打开编辑器.command** 进入 Godot，在编辑器右上角点运行项目。首次启动会校验、解压工具和编译 C#，请等终端任务完成。若系统提示脚本没有执行权限，在访达中右键工程文件夹，选择在文件夹位置新建终端，执行 `/bin/bash mac.sh run` 或 `/bin/bash mac.sh editor`。若 macOS 要求确认来源，核对文件后按系统提示操作。

第一次试玩建议新建世界，观察山野和人物，快存后再快读，继续推进时间。快存和快读分别为 F5、F9，部分键盘需同时按 Fn。可在「存档与读取」中点「打开存档目录」，目录在 `~/Library/Application Support/WenXian/M5/m6/` 下，具体子目录由存档版本决定。

## 日常开发

在工程根目录使用以下命令。

| 命令 | 用途 |
| --- | --- |
| `bash mac.sh editor` | 编译并打开 project.godot |
| `bash mac.sh run` | 编译并从 Game/Main.tscn 试玩 |
| `bash mac.sh build` | 只编译 WenXian.csproj |
| `bash mac.sh check` | 编译并检查无画面启动日志 |
| `bash mac.sh test` | 存读档和续推回归 |
| `bash mac.sh test --rules` | 运行规则专项，可替换为其他 Tests 参数 |

双击 **编译试玩.command** 或执行 `bash mac.sh run` 会启用 C# 编译优化。`build` 和 `check` 使用相同设置。`editor` 保留断点调试所需的默认设置。切换两种模式时会重新编译。

至少有 6 个逻辑核心和 16 GB 内存的 Mac 在 `run` 和 `check` 启动游戏时默认启用与独立版相同的并行垃圾回收，使用 4 个堆。这会增加内存占用。需要对照测试或降低占用时可执行 `DOTNET_gcServer=0 bash mac.sh run`。编辑器和系统设置不受影响。

打开 `WenXian.sln` 可编辑 C#。模拟在 Sim，地图与输入在 Game，界面在 UI，默认规则在 Data/rules.json。部分妖兽绘制代码位于 Art/GreatWildBeasts/Rigged。回归日志在 `.godot/checks`。Windows 的 dev.cmd 与发布脚本使用 Windows 工具链。

脚本使用 [Godot 4.8 stable .NET](https://godotengine.org/download/archive/4.8-stable/) 和 [.NET SDK 10.0.405](https://dotnet.microsoft.com/download/dotnet/10.0)，安装在当前用户的 `~/Library/Application Support/WenXian/Development/`。启动时向当前进程和编辑器传入 DOTNET_ROOT 与 PATH。单独从访达打开其他编辑器时，如需识别 SDK，可使用 [微软的 macOS SDK 安装程序](https://learn.microsoft.com/zh-cn/dotnet/core/install/macos)。工具压缩包的 SHA-512 对应 [Godot 校验清单](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/SHA512-SUMS.txt) 和 [微软版本记录](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json)。

脚本首次在工程根目录生成本机 NuGet.Config，包源为 Godot 自带的四个开发包。若有自定义 NuGet.Config，请将 `./.godot/mac-packages` 添加为本地源。使用编辑器前从脚本启动一次即可准备好依赖。

## 协作

离线包是可独立修改的源码快照。长期协作建议先克隆仓库，再把自己的代码改动合入开发分支。更新后执行 `git lfs pull` 和 `bash mac.sh check`。提交新模型时用 `git lfs ls-files` 核对 .wxa。工程目录已有忽略规则，提交前检查 git status，保留源码、实际资源和对应的测试。

以所在分支最新整合工作树生成山野或导入地形进行测试。Windows 工程说明中的磁盘路径和桌面发布入口仅用于原开发机。历史文档里引用的开发机外部目录用于追溯。部分美术重制脚本需要原制作用的 Blender 工程，已有游戏资源可供编译和试玩。
