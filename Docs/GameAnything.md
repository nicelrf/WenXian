# 问仙 · 离线数值与实机工具

Windows 开发机双击 [wenxian.cmd](../../Tools/GameAnything/wenxian.cmd)，等它打开本次报告。输出在上级 Checks 的新目录。每次执行都会重新核对整合源码和资源，使用 Scratch 独立编译 Release 测试，不自动写入项目配置或桌面版。若报告目录出现 drift.json，说明运行期间有人改了输入，需要重跑。

## 斗法与性能

从 D:\WenXian 运行。无参数时临时把出招威力浮动调到 20%，与当前默认值做对照。当前游戏的 C# 模拟器处理走位、弹道、闪身、法器和结算。

~~~powershell
.\Tools\GameAnything\wenxian.cmd --rule bodyBoost=7 --verify
.\Tools\GameAnything\wenxian.cmd --rule strikeSpread=20 --firstseed 418 --seeds 1
.\Tools\GameAnything\wenxian.cmd --population 10000 --size 999 --ticks 600
~~~

每个种子测三组流派、空装与配装、双方分别发起，共十二场。地形只在本次试算内按种子生成，World 为每一场复制原始山野。加 --verify 会再逐场生成地形，核对 battles.csv 和 strikes.csv。直接使用 Tests 时可传 --duel-matrix --firstseed=418 --seeds=1，或附加 --fresh-terrain。没有胜者的对局单列。changed-fights.json 记录胜负变化的首个逐击差异，不能据此断言因果。

数值表采用 Game-Anything Tables 标准。将当次导出的「问仙数值.xlsx」另存一份，只改蓝底的 D 列，保留原始表头、单位和编号。用 --xlsx 加文件路径试算，不与 --rule 混用。以 changes.json 对照最新默认值，旧表可能包含其他差异。试算副本经过原生 Rules 规则校验。不同项目参数可能不影响该斗法样本。

性能记录只测默认数值的自然山野。直接调用 Tests 时用 --ga-profile --seed=418 --population=1000 --size=256 --ticks=600。预热两个月后存档，逐刻记录耗时、本线程分配和 GC，再读回并连续推进到同刻核对世界摘要。月结标识代表该刻有月结，耗时包含该刻的所有工作。此数据不用于证明窗口帧率或万人五倍速验收。

Society 仅在离线报告中演示往事排序。从在世修士自己的有向历史取样，最多导出一万条，挑一个人展示重要往事。上限五条、排序权重仅用于本次观察，不写入正式记忆、好感或存档。

## 实机与美术

~~~powershell
.\Tools\GameAnything\studio.cmd motion
.\Tools\GameAnything\studio.cmd film
.\Tools\GameAnything\studio.cmd steam
.\Tools\GameAnything\ga.cmd doctor --require-browser --json
~~~

- motion 取当前行礼动作作参照，经过 Game-Anything 的三维骨架转换，用 Blender 4.5 与本项目交往动作解算器生成独立 review.npz。也可附带已采集的关节 JSON 路径，采用 body.mjs 的人形命名、右手坐标系、Y 向上、面向正 Z。每段 3–360 帧。仅支持站立上半身动作，双脚固定，不推断根位移、手指、扭转或表情。输出仅供检查，未替换 SocialMotion.wxa。
- film 先核对 release-M6，再用当前山野、三维灵狼和三修围猎场景录制。按 30 帧导出静音 MP4、独立 VTT 字幕、封面和商店文案草稿。若验版失败，先按主工程规则更新发布包。
- steam 对本地 release-M6 做文件清点和预览清单核验。AppID 和 DepotID 留空为零，成就名为草稿，权利状态待核对。没有登录、上传、调用平台 SDK 或同步玩家存档。

本机工具保存在游戏工程外的 Tools\GameAnything。上游来自 [HKUDS/Game-Anything](https://github.com/HKUDS/Game-Anything/tree/c9036015d0176ade0e5149778225ec68c6cbdf61)，源码安装，依赖按其 shrinkwrap 锁定。Node、Python 与表格导出器使用本机 Codex 运行环境，浏览器检查用 Edge。上游引擎适配器排除了 Godot Mono，本项目经 Tests 与已有 Godot .NET 入口运行。工具目录与依赖不随游戏分发。
