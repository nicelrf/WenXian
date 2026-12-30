# 问仙 · 独立版 M6 天道与附身

**入口让行**　建筑正门、洞府、矿口、山门、界门和桥梯、单格窄道两端，默认半径 8 格内只通行，边界算在内。桥面、石阶和窄道中段也要保持畅通。本宗成员可在自家宗地上避开道路、门前和公共入口的空地短歇，最多一个游戏月，有人靠近两格内就让路。建筑与洞府正门、矿洞和各类界门允许重叠通行，室内修士互不阻挡。矿位满时另谋生计，同班矿工可同时出洞。普通野外、桥梯与窄道保留碰撞。按 F3 进入开发者设置，在「行路与飞行 → 行路与奔跑」调整半径。模拟专项用 `--passages`，画面检查用 `--scenario=passages`。

**修仙压力**　选中成年修士，在「近况」点「修仙压力」，可查看居所、灵石、寿限三项压力和当前筹资目标。修士会根据缺口找矿、安家、回府修行，减少新约和远行。已有的约定仍按约期处理。详见[修仙压力与安居](Docs/修仙压力与安居.md)。

**Mac 开发**　离线开发包解压后双击「编译试玩.command」或「打开编辑器.command」。从 GitHub 开发时先安装 Git LFS，执行 `git lfs install` 后克隆并运行 `git lfs pull`。首次运行会按芯片准备 Godot 4.8 .NET 与 .NET 10 SDK。详见 [Mac 开发与协作](Mac开发.md)。

**面板与操作**　关系页、师门图和人物往事中，已故修士显示为生前形貌的黑白立绘。缺少临终着装记录时只列文字。从「关系 → 师徒 → 师门图」查同门排行。点师父或同门，可切换往事。按 F4 打开交易行，点图或单价选货，点右页「买入」成交。「我的寄售」管理当前修士的寄售。新存档在列表显示首张地图的缩略图。详见[面板样式与复验](Docs/面板样式与复验.md)。

**当前志向**　修士在入世或成年时依人格和心性立志，重要经历与长期实践能推动改志。炼器、制符或炼丹熟练度达到 80 后，首次独立完成该门手艺的成品，会成为考虑「精研百艺」的一次经历。日常备料、研图与开炉不积累这项改志经历。心性占比设为 0% 后，心性不再参与立志和改志取舍。选择修士，点姓名下的人格或心性查看志向与缘由，改志也记入生平。定制投放和天道改命可从十一项志向中选定。专项用 --aspirations，实机用 --scenario=aspirations。

**物品格**　储物袋、随身装备、药匣和宗门库房使用图标格。看右下角数量，悬停看说明，选中后从下方操作。点书卷或图谱直接查看详情。详见[兵器和物品图标](Docs/兵器和物品图标.md)。

**寻药见闻**　选中修士按 U，在「寻药见闻」里看他亲眼见过或听说的药点、预计成熟时间和寻药近况。缺药时，修士会考虑循旧闻回访，或按生境探路。详见[灵植与炼丹](Docs/灵植与炼丹.md)。模拟专项用 `--herb-journey`，实机复验用独立 `--capture` 目录和 `--scenario=medicine`。

**心性与物品取舍**　在储物袋、药匣或山野物产里查看修士打算自留、出售和赠人的数量。相谈时遇到有需要的人，修士会按心性和交情决定是否送出余物。见[心性与物品取舍](Docs/心性与物品取舍.md)。

**山野物产**　在「山野见闻 → 山野物产」打开物产志，或在修士的「百工」「药庐」里找材料。按 F2 点「资源」，双击产地图案回查，附身时按住 Alt 双击。沿水割苇、淘铁砂，林边剥楮、循兽径取皮，松林里烧烟制墨。修士到场作业，完工才带走收成。缺符笔时用玄铁、兽皮各一份扎一支。关闭天道宝阁后仍可亲采、猎妖、寄售和交易。见[山野物产](Docs/山野物产.md)。模拟专项用 `--produce`，实机复验用独立 `--capture` 目录和 `--scenario=produce`。

**宝阁与交易行**　宝阁和交易行按图标选货，右下角是余量，图标下方是灵石单价。点图标或价格查看详情，再单独买入或赐予。按 T，点右上角「关闭天道宝阁」，确认后本世界的修士和宗门停止向宝阁采购。仍可天赐和使用随身物品，按 F4 也能买卖修士寄售的实物。再次按 T 可在同一处重新开启，原价、剩余数量、销量和单品上下架状态保留。开关随世界存档。宝阁全目录均可在交易行流通，包括玄铁、兽皮、符纸、灵墨、符笔、高阶法器、秘籍卷册和霓裳。详见[交易规则](Docs/问仙-M3-个人交易与天道宝阁.md)。模拟专项用 `--personal`，实机复验用独立 `--capture` 目录和 `--scenario=treasury-exchange`。

**装备与行囊图标**　按 F7 选「随身」后点兵器的「整备」，在预览区横移鼠标可转动实物。九类兵器共 148 件，图标从与手持、背负共用的网格导出。衣冠、霓裳、丹药、法器、符箓、材料、图谱与书卷在物品列表中按物品显示图案。见 [兵器和物品图标](Docs/兵器和物品图标.md)。

**功法研习**　创法者悟出即掌握。后来者学同一门自悟功法时，各自累计实际研习的游戏时间。黄阶默认 1 年，玄阶 3 年，地阶 5 年。筑基初悟仍只可师徒私授，传人按黄阶研习。面授默认三个月，计入总时长。听完后在小憩、打坐时接着研习。中途分开可再求授，公开功法也能另取同一门功法的抄本续读。藏书阁、宝阁、抄本、探遗、共参和补授都要学满才入谱，重复收卷不会加速。

在「功法 → 功法与秘籍 → 研习中」查看每卷累计时间和所需年限，点「先读」切换。一个人同一刻只研习一门，换卷、出行、交战和养伤时保留进度。按 F3 在「开发者设置 → 功法与招式 → 传承」调整后续新开始的研习年限。模拟专项用 `--fixed-arts`，实机复验用独立 `--capture` 目录和 `--scenario=art-study`。

**瞬间学习**　选中修士，在「储物袋」点开要学的书卷，按「瞬间学习」。缺秘籍时可先从「天道 → 赐予 → 赠送秘籍」赐卷。赠送后照常研习，只有按下「瞬间学习」才跳过这一本的学习时间。已开始研习的功法可在「功法 → 功法与秘籍 → 研习中」操作。学习条件照旧，直接读功法抄本用掉一卷，已开始研习的功法不再扣卷。模拟专项用 `--manuals`，实机用独立 `--capture` 目录和 `--scenario=instant-study`。

**修士面板**　选中修士后按 I，或从「天道 → 自定义信息」进入，可改修为与寿元、人格与志向、心性和人际关系。附身时也可编辑本人。改境界在「修为与寿元」选择境界和修途，再点「应用本页修改」确认。「令其寿尽」单独确认。物品从「储物袋」查看，在「天道 → 赐予」送出。已有功法的调整在「开发者设置 → 功法与招式」，宗门事务从地图底栏或 F8 进入。在「关系 → 师徒」择徒传法，在「功法」页点「参悟新功法」。「天道」可直接赐予、引路、斗法、自定义信息和附身。赠送秘籍在「赐予」，按 Esc 返回天道。点姓名下的人格或心性，可查人格八维与心性变迁。

**战中飞离**　结丹后期及以上的修士可在交战中直接飞离。境界更低时，须彻底脱战，或与最近的交战敌人相距至少 80 格。按下撤离键后若仍在交战，距离限制依然有效。飞离仍会消耗航程，负伤者落地后养伤。附身按空格起飞，自主撤离也遵循同一规则。F3 的「开发者设置」可搜索「战中起飞距离」。模拟专项用 `--combat-flight`，实机按键复验用独立的 `--capture` 目录和 `--scenario=combat-flight`。

**空中追杀**　主动撤离成功后，交战双方停手。战败后若胜者决定追杀，败者起飞时，达到结丹后期且有可用航程的追兵会跟着起飞。双方按各自的速度和余程追逃，追上可击杀。败者先落地，追兵仍能追。追兵航程耗尽、相距达到 80 格或败者成功跨界，追击结束。F3 的「空中追丢距离」与「战中起飞距离」分别设置。附身逃跑时用 WASD 改向，松开会悬停，右键选落点，空格降落。按 Z 可消耗遁地符脱身。附身追兵会自动跟随目标，按 Z 收手。实机复验用独立的 `--capture` 目录和 `--scenario=air-hunt`。

**游戏设置**　主菜单点「游戏设置」，或在地图按 F3。音乐音量、背景音乐、天地生机、垂直同步和全屏保存在本机。可开启「显示帧数」在右上角查看实时 FPS，并将「帧率上限」设为 30、60、120、144、240 FPS 或不限。默认上限为 60 FPS，开启垂直同步时实际帧率也受屏幕刷新率限制。最大化和全屏都等比显示，宽屏可看到更多地图。「开发者设置」左侧有九个主题，右侧点具体内容后才会看到数值。可直接搜索，按 Esc 逐层返回。预设、撤回和恢复默认在「预设与恢复」。进入世界后，在「功法与招式 → 已有功法」按卷选招。按 T 进入「天道宝阁 → 管理货架」，可改价、设余量、上下架或按品类停售。恢复品类售卖会沿用各件原有的价格、余量和上下架状态。修士间的寄售不受影响。普通游玩建议保留默认值，详见[数值调整与单招](Docs/数值调整与单招.md)。

**地图人数上限**　在「游戏设置」打开「解除地图人数上限」，投放和育子可超过各界合计的人口上限。游戏内按 F3 修改当前世界，随存档保存。主菜单中的选择适用于新建世界。重新启用上限会保留现有人物。各界合计人口低于上限后，便可继续增加。他乡客仍按迁入人口线和年度名额迁入。

**入山路线复验**　普通云游不抽取山界。自主历练优先走界门。隔海无法步行抵达界门的修士仍按原有遁术资格和余程判断。实机检查使用独立 `--capture` 目录和 `--scenario=border-mountain`、`--scenario=realm-mountain`。

**飞行余程**　落地保留余程，地面行走或停留时逐刻恢复。飞剑与飞舟共用消耗，遁术独立计算。默认炼气、筑基、结丹、元婴、化神每年分别恢复 10、20、50、100、200 格，化神遁空仍不限距离。按 F3 → 开发者设置，搜「飞行余额」调整，按空格选飞行方式或打开人物修行页查看余程。模拟专项用 `--flight-recovery`，实机用独立 `--capture` 目录和 `--scenario=possess-live` 或 `--scenario=rules`。

**斗法命中**　境界相同时保留原来的闪身和走位。高一层或一期时，默认有 75% 的机会压制对手的身法。高一个大境界时为 95%，高两个及以上时为 100%。受压制者仍能在招式范围内移动、出招和防御。弹道、射程、障碍和挡箭照常判定。按 F3 → 开发者设置，搜「命中」调整，模拟专项用 `--realm-hits` 和 `--live-fight`。

**修士自主跨界**　每段遁空只向所在界的正东、正南、正西或正北飞往该方向最近的一界，从对侧入界。斜向目的地经其他人界中转，例如从中州去西北，先到北界或西界。行前按各段界距之和判断余程，每段出发时扣本段里数，最终抵达原定落点。未跟随时镜头留在当前地图。山界门照常通行。模拟专项用 `--realm-flight`，实机跟随用独立 `--capture` 目录和 `--scenario=realm-flight`。

**附身遁空跨界**　按 M 查八方舆图。结丹起按空格选「遁空」，向正东、正南、正西或正北飞到边界，余程足够便能进入该方向最近的一界。从对侧入界后保留本次航程，松键悬停。前往斜向地图可手动逐界飞行，也可在地面切到目标界并右键指定落点，由修士沿路线中转。跟随时显示方向、进度和入界加载画面。[附身指令](Docs/附身.md) · 模拟专项 `--border-flight`，实机往返使用独立 `--capture` 目录和 `--scenario=border-flight`。

**全景资源图案**　拉远地图可见缩小的矿洞，洞顶晶簇沿用近景配色。橙、青、蓝、紫依次代表次品、中品、上品、极品，灰色表示暂不可采。相邻矿脉共用一个图案，右下角数字是矿脉总数，晶簇显示其中可采的最高品级。悬停看详情，双击矿群放大，双击单矿打开矿务。十万大山的石洞上方用金爪和灰爪区分有遗材和已拾取的兽巢。按 F2 点「资源」可加看山林和已成熟灵植的代表位置，树丛表示山林，白莲代表各类成熟灵植，双击可近看。独立截图及交互检查使用 `--scenario=resource-icons`。

**灵修猎妖**　筑基初次结契带两只灵狼，到筑基中期可按原有养狼规则补到三只。进入战斗后，灵狼各自追击、绕障、扑咬，接触目标才造成伤害。持杖灵修在后方增伤，优先治疗气血不高于七成且伤势最重的出战灵狼。未持杖时仍可御狼，无法使用法杖增伤和疗伤。体修持近战兵器时靠近再停步挥击。

用独立的 `--capture` 目录运行 `--scenario=trio-hunt` 可复验三名满装筑基中期修士围猎筑基后期赭掌魈。`--scenario=trio-unarmed` 让同队卸下装备、法器和符纸，保留功法和灵狼。`--scenario=trio-care` 让一只狼负伤入场，供复验法杖治疗。这些设置只对指定的测试场景生效。

**所有窗口只测试最新整合版。** 测试、截图、录像和性能对照前，从当前主工程重新构建，或确认 release-M6 的程序集和资源与当前工作树一致。旧包及下文的历史实测仅供追溯。灵狼随行、交战、追逃和图鉴共用当前三维骨架，平时仍然隐去。使用独立输出目录运行 `--scenario=trinity` 检查救治灵狼，`--scenario=directions` 和 `--scenario=young` 检查地图模型。

**猎妖交战**　修士迎敌时转身起手，兵器、符箓和术法沿用修士斗法的动作与特效。飞针、火球与凝气击离手后直线飞行，按实际相交的位置判定命中。妖兽躲开或被障碍挡住就不受伤。修士阵亡前已发出的攻击仍会飞到落点。结伴猎妖时，未选流派的炼气修士、法修和灵修被追近才会跑开拉距，其他远程同伴站稳出手。收招后若离妖兽太近、挡在追击路线上或与同伴挤在一起，会在射程内错开几步，站位合适时留在原地。妖兽跑远时适度靠拢，失去射界则跟进。妖兽转攻同伴时，双方随之换位。重伤者可以在掩护下撤向界门，领队被妖兽击杀后，若还有至少两人则由下一人带队。附身者仍由玩家控制。指令 `--scenario=hunt-film` 搭配独立的 `--capture` 目录可复验三名炼气六层修士围猎裂颌豺。

**山林遮挡**　近看时，挡住修士的树冠整体略微变淡，树干保留实感。山体只在修士身边渐隐。渐隐中心通常保留约 60% 不透明度，双击查看或跟随时范围扩大，中心保留约 25%。多人靠近时渐隐区域相连，镜头拉远时范围收小。实机对照使用独立的 `--capture` 目录和 `--scenario=canopy`，同路行走录像使用 `--scenario=canopy-walk --film`。

桌面「问仙测试版」直启 [M6 优化发布版](../release-M6/WenXian.exe)。主线交付时执行 `.\dev.cmd publish` 或 `.\dev.cmd publish-m6`，也可用「生成试玩版.cmd」更新同一目录。更新后重新打开游戏即可使用新版本。开发调试可用 `.\dev.cmd run` 或「运行最新版.cmd」。

**高阶法器**　选中修士进入「百工 → 锻造法」，按境界查看十二件法器的成书、研读与炼造状态。后续待处理事项见[开发准备](Docs/开发准备.md)。

**背景音乐**　从主菜单进入游戏设置，或在世界地图按 F3，点「背景音乐」。首次启动以 60% 音量循环播放《又见春山》。「人间」与「山野」各三首，「别录」收录《又见春山》增强版和《百年一瞬》二采版。可单曲循环、同类连播或全部连播。选曲、播放方式、音量和静音状态自动保存在本机，所有世界共用。

**[启动游戏](../release-M6/WenXian.exe)　[试玩说明](Docs/问仙-M6-试玩说明.txt)**　点选修士后按 I 自定义信息，按 F 附身或退出。附身期间锁定一倍速，按 0 暂停。WASD、方向键和右键都可走位，退格键停步。用键盘上排 1–5 或点击图标出招，Q 选闪身方向，E 朝鼠标闪身。空格起降，空中用 WASD 改向。H 安排行动，单击修士后按 J 交往、O 论道，L 回到本人。按 F8 查故宗外交、历次盟主与援战。创世后按 Y 查看十万大山的界门。

**[附身指令](Docs/附身.md)**　上排 1 至 5 或点击招式图标直接释放，按 X 换招。弹道和挥击按实际碰撞命中，地面招式按落点范围命中。有敌意的修士头顶显示自己的红色姓名。战中右键点敌人可追近连击，WASD、点地或退格键可停止连击。按 F10 展开或收起人物详情。H 左侧「游历与事务」可独自寻访、照料灵狼、处理矿务和安居。J 可传讯拜访、告知见闻、当面赠礼或追问旧怨。模拟专项用 `--m6`，界面复验在独立的 `--capture` 目录运行 `--scenario=possess-aim`。

**自悟功法**　全世界默认每百年安排五次自悟机会，有合适的修士才会成书。筑基、结丹、元婴各有黄、玄、地三阶。每门增加一种固定属性。按成书时的标准属性定阶，圆满修士以前期为基准。固定加值以本境界内的成长量为上限。功法可在所属大境界前期起学习，突破后仍可运转。每门公开功法总共可抄录五次，修士、藏书阁及宝阁共用额度。已有抄本可流通，师徒可直接传授。筑基初悟仅限师徒私授，默认功法谱只列公开功法。选中合资格的修士后，可在「功法 → 参悟新功法」体验。模拟专项用 `--fixed-arts`。

**七本天阶秘籍**　选中修士后，按 T 打开宝阁的「秘籍」赐卷。宝阁中的七本秘籍仅供天赐。双击修士进入「功法 → 功法与秘籍 → 秘籍」查看学习条件、剩余年月和主修。万剑一发的十八剑横向绕行，巨灵神功变身期间践踏落点附近的全部敌人，地面步幅增至五倍。狼神使用独立的三维蒙皮模型 `Data/WolfKing.wxa`。使用 Blender 4.5 执行 `Tests/BakeWolfKing.py` 可按上级 `Checks/WolfKing/Source/Alpha.png` 四视图重建模型、动作和可编辑工程。剑阵和普通灵狼使用 `Data/ManualModels.wxa`，由 `Tests/BakeManuals.py` 重建。模拟专项用 `--manuals`，实机截图用 `--scenario=manuals`，逐帧录制用 `--scenario=manual-film`。后两项需指定独立的 `--capture` 目录。实机截图加 `--wolf-views` 可检查狼神近景、反向、远景、仰啸、移动和扑击。

**交战走位**　修士交战时，体修用拳脚或近战兵器追击超出招式距离的对手会跑起来。体修或妖兽逼近时，法修和灵修优先跑开，直退受阻就往侧面跑。追击和拉距都按实际跑动距离消耗体力，力竭后减速。拉到合适的出手距离或退路被堵时就地还击，围猎时能边跑边还手。附身时由玩家控制。模拟专项用 `--spacing`。

**法修十诀**　每名法修按自己的施法次数依次使出凝霜指、挑月诀、弹星诀、托灯式、合炉印、引霆诀、合峰印、分云式、覆鼎印、斜落式。第十式之后回到第一式。换对手和读档保留次序，法术被打断、用符或动用法器都不会跳过一式。

**[十万大山](Docs/十万大山.md)**　每次创世都在人界之外生成十万大山，山中只有妖兽常住。十万大山全境同名，山水和兽巢都不另取地名。按 K 打开[山河图志](Docs/地理命名与山河沿革.md)看全境，按 Y 查界门、兽巢和坐标，按 U 开[药庐](Docs/灵植与炼丹.md)。炼气修士可走青玉月门入山，自选山界边缘的太古石门落脚。界门即到即过。结伴者在山界会合，历练收获按顺序轮分。离山可选任意山界门，各自回到原人界门或起飞处。

**山野妖兽**　十种小怪只在十万大山内成批出现。小怪、守巢小首领和百年小首领都留在山界，人界不生成妖兽。修士会估量实力、脚程和备料需求，自行追猎取材。「山野见闻 → 山野妖兽」可定位。小怪主要掉落百工材料，偶尔额外掉灵石。世界每满百年进行一次判定，默认 65% 几率出现一只百年小首领。首领优先出现在入山修士能够赶到的山地，常见首领适合筑基修士合围。按累计伤害排名，由前三名分得战利品，三人时按 65%、25%、10% 分配。出现与分配结果可查世界编年。刷新间隔、数量和概率见 F3 → 开发者设置 →「天地与山野 → 山野妖兽」。

**人物与宗门**　生平页可追溯事件发生时的人物身份与地点，关系页可切换双方往事。[附身](Docs/附身.md)后可参与邀约、求援和本宗战事。另见[血仇与伤残](Docs/血仇与伤残.md)、[宗门附庸与征战](Docs/宗门附庸与征战.md)、[数值调整与单招](Docs/数值调整与单招.md)。

本版使用单独的 `user://m6/v44` 存档和预设目录。旧档保留原处。用 `.\dev.cmd publish-m6` 发布至上级 release-M6。运行 `dotnet run -c Release --project Tests -- --specials` 检查人口边界、入山往返、炼丹与伤残联动。其他专项参数包括 `--gear-care`、`--sect-gifts`、`--wilds`、`--medicine`、`--fate`、`--courts`、`--possession`、`--life`、`--names`、`--rules`。实机使用独立 `--capture` 目录和同名 `--scenario`，宗战用 `--scenario=courts-war`。旧版本的记录见下方「历次开发记录」。

**[装备整备](Docs/装备强化与养护.md)**　选中修士，按 F7 →「随身」→「整备」，查看单件装备的阶数、耐久和强化成功率。可以强化、维修，或卸下后回收。按 F3 → 开发者设置 →「百工与交易 → 穿戴装备」调整损耗、费用与自主整备。

**[宗门送礼](Docs/宗门送礼.md)**　按 F8 选择宗门，进「外交」，点对方宗门旁的「宗门送礼」。使者从本宗公库支取余款，到对方库房交礼。途中可以「跟随使者」或代受礼方决定收礼、辞礼。有旧怨的宗门可自行送礼求和，收下可化解一桩旧怨。按 F3 → 开发者设置 →「宗门与战争 → 宗门与外交」调整自主送礼机会、礼金、亲善和间隔。

**宗门外交**　按 F8 →「外交」→「两宗往来」看亲善变化、争端和调停。按 F3 → 开发者设置 →「宗门与战争 → 宗门与外交」调整「旧怨重提几率」和「争端淡忘间隔」。[外交规则](Docs/问仙-M6-宗门外交.md) · [实测](../Checks/DiplomacyM6/宗门外交实测.md)

**存档与传记**　压缩主体上限 256 MiB，卷首另占 44 字节。超限会提示并保留原档和备份。生平和双方各自的往事在世时完整保存。身故后清空本人的逐条生平，仍在收藏中的修士先写成一篇传记，包括初入元婴后自动收藏的修士。故人身份、亲属、师承与世界大事仍可查证。创世和正常读档均可从主菜单进入。

**结伴游山**　按 Ctrl+F 搜「游山」，拉近地图跟随一位同行者。看师徒边走边说、好友溪边打水漂，或看众人围坐敬茶、随琴击节。行程一至四站，随地形、兴致和同行者的本领挑选。悬停行程看前几站的收获和胜负。[二十二种活动和验收方法](Docs/问仙-M6-结伴游山.md)

**修士相见**　拉近地图，以一倍速看修士相互行礼、演示法诀、赠卷接丹或疗伤。游山歇脚时轮流发言，孩子会合后才聊。悬停看双方动作，双击看「近况」，空格可定格。[互动动作说明](Docs/问仙-M5-修士相见.md)

**结伴与邀约**　浏览地图时能偶遇修士三五成群地出游、切磋或交手。同行者各走各的脚程，途中相互等候。觊觎别人宝物又自觉打不过的修士可能邀人合抢，得手后与帮手分赃。宝主可向亲友、师徒和同门传讯求救，附近的熟人也能主动赶来援战。救援没有人数上限。劫匪、宝主和援手都会根据战况和性情判断要不要撤离，逃跑途中也可能回头反击。一方主动撤退，对手就停止追打。气血耗尽而战败的人仍可能遭到追杀。走火入魔或心魔满十层时独来独往，满层者仍可能独自抢劫成年子女、父母或道侣。熟人还可相邀取遗物、引荐入宗或当面赠礼。按 F3 → 开发者设置 →「交往与家族 → 结伴同行」调「结伴人数上限」，默认含发起人共五人。[同行和邀约规则](Docs/问仙-M5-结伴与邀约.md)

**筑基丹**　炼气修士优先保留自用的一份，购买、领用、受赠所得都只卖余丹。成年后凑齐、余寿足够且得闲时会主动炼化，少数洒脱者可能稍迟。大限将至、来不及炼化且不足一份时，才可能当面赠给缺丹的亲人、师徒或挚友。「储物袋」可查看还缺几颗，悬停看留用和愿售数量。

**天道赐物**　选中修士后，点「天道 → 赐予」里的灵石，或点货架中的物品。数量默认 1，可批量赐予的物品在点选后才显示「+10」「+100」和输入框。选好数量，按回车或点确认才会送出。筑基丹不可天赐，想改境界可按 I 进入「修为与寿元」。逐件生成的物品每批最多一万件。天赐不扣灵石和宝阁库存，下架、售罄物品同样可赐。穿戴装备仍在图鉴中点「天赐」穿上。

**当前界面**　从「储物袋」查看物品、佩戴法器、补灵、炼化或研读，悬停查看去留。点「百工」安排制作，点「衣橱」换衣。地图底栏的「交易行」可查各界挂单。生平默认看要事，点「全部」查日常。「关系」悬停查看双方好感和信任。[实机对照](../Checks/ClearUI/界面对照.html) · [测试记录](../Checks/ClearUI/界面实测.md)

**修士日常与地图操作**　拖动平移，双击地图人物、建筑和标记查看。姓名按《百家姓》取单姓或复姓，兼有单名、叠名和带「小」的名字。道侣与亲子可以同府修行，论道双方会一起交谈。普通飞剑和飞舟的界内速度取限速与本人满体力跑速中的较低值。F6 可筛选争财和身故，F3 → 开发者设置 →「斗法与伤势 → 交手与节奏 → 见财起意」控制山野劫财的基础概率。

**天下宗门斗法交流大会**　F2 地图工具或 F6 斗法录中点「天下斗法大会」，也可双击大会碑。各小世界在四宗并立时首发会帖，十年后开赛，此后百年一届。炼气、筑基各派本宗最强弟子一人，各组至少四人到场。参赛弟子乘天道临时飞舟往返。开赛后点「入席观战」跟看整届，赛后按组查阅历届三甲与实发灵石。可指定公共会址，发帖后指定的新址待闭幕后迁建。

会帖发出后，观礼席以擂台为圆心，按八方布局在左、右、正前三面各摆两组，大会碑后方留空。每圈容纳六宗，同宗两人并坐，缺额留空，未分配的席位不挂宗旗。来客多时沿原来的方位逐圈向外增设，临水处可搭设临时栈道。弟子候场时可以饮茶、交谈，同门上台时起身观战。附近闲行的修士也会驻足。闭幕撤下临时设施。

下一场双方确定后，可趁本场斗法时提前到台下候场。前两圈走轻身步，从第三圈起乘大会飞舟往返，台下收舟。选手须逐级登台，见礼后开打。决胜后双方先收势，近身时面对对手退开，站稳再还礼。下阶让出通道后，下一场即可登台，上一场选手各自归席，转身坐回原位。

点「近观选手」跟拍起身、上阶与归席。点画面左上或右上方姓名，可分别切换到下一场候场或上一场归席的弟子。点「全景观战」查看所有座位。独立捕获场景 `--scenario=meet-relay` 覆盖二十四宗乘舟换场，`--scenario=meet-salute` 跟拍近身决胜、收势与还礼。

[石台、碑亭与旗幡](Tests/BakeMeet.py) 和 [观礼席、编藤蒲团与石几茶具](Tests/BakeMeetSeats.py) 共用 Blender 4.5 的相机、灯光和材质。脚本顶部列出重建命令，源模型为 [天衡台](../Checks/GrandMeet/Models/TianHeng.blend) 和 [观礼席](../Checks/GrandMeet/Bagua/观礼席.blend)。地图分层绘制 `Art/Songling/Meet*.png` 的正交渲染图，宗旗沿用各宗山门的纹样。模拟专项用 `--meet --runs=30`，界面联调用独立捕获目录和 `--scenario=meet`。用 `--scenario=meet-gallery` 查看五宗观礼、行礼、斗法和路过修士的连续采样，用 `--scenario=meet-rows` 查看二十宗四十人落座和登阶。

**主菜单**　在标题页选择「创世」或「读取存档」。世界种子可在创世页左下角修改，建议先选好种子再手绘或导入地形。游玩中返回主菜单可继续当前世界、存读档或另创世界。确认退出时先保存到「退出存档」。

**人格与心性**　十六型的八维分别影响五类经历的触动和心性稳固程度。每人有一至三项心性。点击姓名下方的「人格」→「感受与稳固」看积累，「心性变迁」查缘由，按 N 回看实际取舍。偏好默认人格六成，心性合计四成。[规则与查看方法](Docs/问仙-M5-人格与心性.md) · [三局一百五十年对照](../Checks/HeartLife42/心性百五十年.html) · [实测](../Checks/HeartLife42/实测.md)

**心性与决断**　按 P 定制，按 N 查看分项、当时的同级入选概率和最近三次决断。[42 种心性及 36 对互斥关系](Docs/问仙-M5-心性与决断.md)

**相识与听闻**　两人当面交谈后才算相识。收到示警、证言或师嘱时，可以在「关系 → 听闻」查看提及此人的来源和时间。详见[相识与消息来源](Docs/相识与消息来源.md)。

**挚友与旧怨**　挚友默认要双方已经相识，好感各达 90，师门、道侣、亲属另算。挚友当面提起与仇人的交情后，修士才会结合人格与心性权衡。「关系 → 恩怨与遗愿」可查看好感和信任的变化。[三组实机对照](../Checks/Friend90/挚友与仇人.html) · [16 种人格](../Checks/Friend90/tests/十六种心性.md) · [实测记录](../Checks/Friend90/挚友实测.md)

**相识与成家**　散修在游山、论道和历练中有机会相识，相谈投契可提前约好重逢。道侣各自修炼，久别后会设法回到共同住处。点「关系 → 道侣」看意中人、约期、共同住处和归期。按 N 查看结缘和育子受阻的原因，按 F3 → 开发者设置 →「交往与家族 → 婚育与家族」调整意愿。[道侣与后代](Docs/问仙-M3-道侣与后代.md)

**人物关系与心声**　近况只显示本人的主立绘。关系页可按仇人、挚友、道侣、师徒、亲族查看，分组独立翻页。[12 张实机图](../Checks/RelationsM5/人物关系实机.html) · [实测记录](../Checks/RelationsM5/关系与心声实测.md)

**青玉仙宫 · 第二版实装**　地图双击修士后，点「收藏」旁的「识海」、点心声或按 N 查看脑图。再按 N 或 Esc 返回原页。点三横线打开存读档等菜单。[青玉实机与草稿、旧版对照](../Checks/JadeUI/青玉实机对照.html) · [实测记录](../Checks/JadeUI/青玉界面实测.md)

**新版界面**　地图按 F2 展开工具，点底栏「修士名录」查人。名录可悬停预览，选中人物后按 F7 比较装备。世界编年支持年份和关键词组合检索，F1 可查分章指南。[26 张实机图与新旧对照](../Checks/UiM5/实机界面图册.html) · [设计与实测](../Checks/UiM5/界面改版与实测.md)

**长弓蓄力与直射**　17 把弓统一蓄力 0.8 秒，离弦前 0.3 秒固定射向。松弦后箭沿直线飞至命中、遇障或射程耗尽。按 F7 搜「弓」比较射程和威力。选中交战者后可按 Q 指引侧闪。[十七弓试招与胜率](../Checks/Bow25/十七弓.html) · [逐弓实测](../Checks/Bow25/长弓实测.md) · [试招视频](../Checks/Bow25/十七弓试招.mp4)

## 历次开发记录

以下为各阶段的实现记录。试玩和复验使用当前整合版，操作见本页前半与[试玩说明](Docs/问仙-M6-试玩说明.txt)。

**v36 三修与炼气法器**　炼气不持武器，筑基后体修可用刀、枪、剑、戟、战斧、金锤、长弓、拳套，灵修只持法杖，法修空手掐诀。各境界共用攻防法器各一槽。F7 查兵器，「储物袋 → 器物」查法器。佩戴与品质规则见[试玩说明](Docs/问仙-M5-试玩说明.txt)，另有[全部装备](Docs/五境装备全录.csv)和[法器四档数值](Docs/炼气法器全录.csv)。v36 旧存档保留在原目录。

**秘境暂不开发**　心塔和器冢继续关闭，秘境系统暂不列入开发计划。读取含开放秘境的当前版本存档时，修士回到地图，原有物品、修为和历史保留。关闭状态见 [SecretRealmsEnabled](Sim/SecretRealm.cs)。

**山林与水岸**　山峰、山谷、矿山、矿口碎石、瀑布崖壁和草地、林下、岩地底纹采用每地图单位 4 个采样点的近景素材。山脚的土坡、草丛和岩石投影随山形变化。拉近看矿晶和浅水倒影，拉远看山林起伏。水线随地形画笔变化。海面轻轻起伏，波峰上的碎光随波明灭，浅滩和远景的反光较淡。暂停或在 F3 关闭「天地生机」时水纹和波光停住。

用独立的 `--capture` 目录运行 `--scenario=bank-art` 检查倒影、暂停和缩放。用 `--scenario=sea-bench` 在同一渡口交替测近景与中景的绘制耗时，`--scenario=sea-film` 输出两个镜头的 `sea.rgb`，按窗口实际分辨率、RGB24、每秒 30 帧读取。

[山林新旧对照](../Checks/Highlands/山林对照.html) · [400% 山脚](../Checks/Highlands/main-highland-art/peak.png) · [山林实测](../Checks/Highlands/山林实测.md) · [同一水湾新旧对照](../Checks/JadeBank/水岸对照.html) · [水岸实测](../Checks/JadeBank/水岸实测.md)

**室内跟随与灵狼**　修士在屋内修炼、休息、疗伤或研习时，位置始终在建筑内部。开启「跟随」后，所在建筑变为半透明，只显示跟随的修士。取消跟随或修士出门，建筑恢复原貌。选中、收藏或打开「人迹」都不会让屋内修士现身。灵狼只在主人交战和追逃时显示，照常成长。点人物的「功法 → 随行灵狼」可查气血和等级。

**交易行**　个人摆摊和临时集市已关闭。修士出售余货统一通过交易行寄售，买家按货架报价买入，成交时灵石直接进卖家行囊。按 **F4** 或点地图下方「交易行」，无需选人就能查看各界挂单。点「选买家」找同地买家，或在右侧按姓名、编号和地点选择交易修士。选人后可在「同地」与「各界」之间切换，洞府按界交易。

**洞府挂牌**　选中洞主，按 F4 →「洞府挂牌」，可填售价、改价或撤单。同界无私人洞府的成年修士可按挂牌价买入，成交时交割洞府并支付灵石。修士筹划安居时会比较可达洞府的挂牌价与灵气。

**修士会让路**　山野地面行走每刻先看附近的来人。迎面时各向自己的右侧让行，过后回到原路。路窄会慢行、等候，赶路时间相应顺延。中途保存也会记住正在走的这一步。[迎面通行实机录像](../Checks/Passing/passing.mp4) · [避让与万人实测](../Checks/Passing/行路避让实测.md)

**矿路与交货**　出发采矿前先看矿洞工位和运回库房的路。修士亲自把矿款送到收款宗门的库房，进屋、入账、领工钱、出门在同一刻完成。多人同时送到也不用排队。路堵死时，修士保留货物，先做别的事再试。受阻后若联系得到收款宗门，愿意帮忙且航程足够的修士可以飞来接人，一起飞回库房。[千年对照](../Checks/MineRoutes/矿路千年对照.html) · [实测记录](../Checks/MineRoutes/矿路千年验收.md)

**v35 宗门联盟与议事**　按 F8 选宗门，点「联盟与议事」查看提议、宗主与长老的态度、盟主和援战。地图盟色默认关闭。按 V 查战争，战后仅存宣战和战果，援军在「守方各宗」合并统计。点修士看当前宗门归属感。

[联盟与议事规则](Docs/问仙-M5-宗门联盟与议事.md) · [实测记录](../Checks/League35/实测.md)

**v34 宗门财权与亲传**　公库低于 2,000 灵石时，除宗主外全员强制劳动，停俸期间不记欠款。满百人的宗门会选出 3 至 5 名亲传。点山门查「门人与居所」「库房」「公账与岁俸」，按 F3 → 开发者设置可调整门槛和宗主的人格参数。

[完整规则](Docs/问仙-M5-宗门财权与亲传.md) · [实测记录](../Checks/CourtRights/实测.md)

**修士心声**　点选修士看「近况」，按 N 进「识海」可读到同一句。每人只存最近一条，新的心声会替换旧句。拜师、破境、丧亲、失友等重要经历另在「生平」记下事实和日期。走路、歇脚、打坐和闲聊合计每五年最多写一条，人生转折后两年内不写琐事。

冲关失手按当前境界累计，心魔打断闭关不算落败。晋境后重新计数。师父亲授的功法又传给弟子、曾相救的人反目、旧友再次来访，都会影响当下的念头。可看[陆照川的冲关前后与其他实例](../Checks/VoicePast/心路对照.html)及[实测记录](../Checks/VoicePast/心路实测.md)。

[温皓溪的近况](../Checks/HeartVoices/After/inspector/reflection.png) · [识海](../Checks/HeartVoices/After/inspector/reflection-mind.png) · [心声选读](../Checks/HeartVoices/心声选读.html) · [心声全录](Docs/问仙-心声全录.csv) · [心声实测](../Checks/HeartVoices/心声实测.md)

**地图与收藏**　地图下方依次是修士名录、宗门、功法谱、世界编年、战事、交易行和宝阁。到左上「山野见闻」查洞府、矿脉、妖兽、物产与领地。按 C 查看收藏和人物传记。收藏修士遇险时世界照常运转，选中交战者按 F6 可观战或止戈。

**地图交战与战争记录**　宗战在原地图上进行，开战不切换界面，镜头保持原位。点下方「战事」或按 V，查各界正在进行和已经结束的战争。再按 V 或 Esc 回图。点「追踪前线」可跟随战事，拖动或缩放即可停止。概况只看起因、双方参战与阵亡人数、战况或结果。编年只记宣战与战果。

[地图实机](../Checks/WarLedger/山门遇袭·原地图.mp4) · [战争面板](../Checks/WarBrief/release/war-map/wars.png) · [战后记录](../Checks/WarBrief/release/war-map/history.png) · [编年](../Checks/WarBrief/release/war-map/chronicle.png) · [实测](../Checks/WarBrief/战争简报实测.md)

**山门与林间避障**　宗战、切磋和日常行走共用地面碰撞。修士绕墙、绕树干和山石行走，旧路上有人经过时会暂缓落成。屋后修士可点檐上的标记选中。洞府留出门前，山门留出柱间通道。射出的箭遇到实体会停下。

[四人绕行实机](../Checks/HouseWar/View/林山绕行·四人避障.mp4) · [山门混战实机](../Checks/WarLedger/山门遇袭·原地图.mp4) · [复验说明](../Checks/HouseWar/林山避障实测.md)

**天地生机**　地图修士和新添的点缀采用原宽高的 60%。拉近看桃花引蝶、浅湾游鲤、崖雾和过山鹤。按 F3 可单独开关天地生机。视野内修士达到 400 人时只留空中远景，达到 1,200 人时关闭这层点缀。建筑、立绘、装备预览和玩法数值保持原样。

[实机画面](../Checks/WildBreath/Production/view/天地生机.mp4) · [实测记录](../Checks/WildBreath/Production/天地生机实测.md)

**v32 追击与回援**　打开「山门遇袭」按空格，看败兵向掌门与长老传讯、后援赶到、追兵被截或追上击杀。按 V 查看战争，点「参战修士」查看正在参战的人。山门战的争夺点设在殿外，交锋和追逃结束后才计时。

[新版实测与视频](../Checks/RoutWar/追击与回援验收.md) · [试玩说明](Docs/问仙-M5-试玩说明.txt)

**v31 山门遇袭**　按 V 查战争记录。攻方分路奔袭，守军沿山门巡防，途中碰面就打。按 F8 可以追踪前线或定位目标。攻方须连续控制据点才能拿下，守军赶回可以解围。战斗中左键选修士，右键点敌人转火、点同门支援、点自己恢复自主。F6 观战与调度。

[旧版录像](../Checks/MarchWar/View/山门遇袭.mp4) · [地图上进军与截击](../Checks/MarchWar/View/进军与接战.mp4) · [行军与混战验收](../Checks/MarchWar/山门遇袭验收.md)

**画面设置**　主菜单或地图顶部点「游戏设置」，地图上也可按 F3。「垂直同步」默认开启，点击立即切换。偏好保存在本机 `%APPDATA%\WenXian\M5\display.cfg`，所有世界共用，独立于数值草稿和预设。启动参数 `--disable-vsync` 只在本次启动时覆盖偏好，游戏内仍可切换。

**v31 月结和万人同屏**　密集人群的神识判定按位置复用查询，按原顺序判定，批量更新观察关系。远景交锋和单人飞行使用分组绘制。万人测试分为行走、5,000 对同时切磋、飞剑飞舟遁术混合飞行三项。试玩包与主发布目录分开放置。

[万人交手](../Checks/CrowdM5/final-crowd-fight/fight-1.png) · [万人飞行](../Checks/CrowdM5/final-crowd-air/air-1.png) · [逐帧曲线](../Checks/CrowdM5/万人逐帧实测.html) · [月结与万人同屏实测](../Checks/CrowdM5/月结与万人同屏实测.md)

**地图人物实时三维**　四龄修士的行走、采矿、修行、交往、游水、救援和战斗均由 Blender 骨架与网格在游戏内实时演出，可按路线和交互对象连续转向 360°。采矿只在山内发生，跟随时降低遮挡山体的透明度，只显示跟随目标。选中成年或老年修士，按 F7，点带下划线的兵器名，将视角切到「环绕」可看整圈，按 ← 或 → 定格并逐度旋转。

[逐帧查看](../Checks/Motion360/人物环视.html) · [动作环视录像](../Checks/Motion360/人物环视.mp4) · [山内采矿](../Checks/Motion360/跟随采矿.mp4) · [万人同屏实测](../Checks/Motion360/人物三维实测.md)

**v30 即时战斗**　选中交战者，按 Q 后左键点选闪身方向，或将鼠标指向空地按 E 闪身。点「近观斗法」查看个人交手，F6 查看交手双方与结果。

[弓枪闪身反击](../Checks/FlowArt/final/弓枪试战Q闪避.mp4) · [上一版临阵实测](../Checks/Flow/临阵战斗实测.md) · [1,200 场节奏对照](../Checks/FlowTest/即时交手节奏对照.md)

**兵器试招**　选一位成年或老年修士，按 F7，选「武器」和筑基或更高境界，点带下划线的名称。可试九类兵器、四件神话武器与玄铁针、离火镜，支持换向、半速、逐帧或隐藏特效。按 Esc 回图鉴。

[试玩说明](Docs/问仙-M5-试玩说明.txt) · [玩法与实现](Docs/问仙-M5-宗门风云.md) · [v29 宗门实测](../Checks/DynastyM5/实测.md)

开发回归使用独立的 `--capture=目录`，在 `--scenario=` 后指定 `spear-trial`、`dynasty`、`millennium` 或 `test`，分别复验弓枪、山门、千年兴衰和四百五十年人物传记。主菜单回归依次使用 `title` 和 `title-restore`，两次共用同一个独立目录以验证退出存档。

当前工程执行 `dev.cmd run`。使用 `dev.cmd check`、`dev.cmd test` 和 `dev.cmd publish` 检查、回归和打包。下方为分阶段记录，历史包不再用于测试。

## M4 试玩进展

**飞行救援**　修士用遁术、飞剑或飞舟接人，出发前要有够往返的飞行余额。飞行时人物、背负武器和载具用 Blender 网格在 Godot 里连续转向。遁术返程牵手，飞剑和飞舟从侧面拉人上来，等同乘者站稳后再一起转向。脚下的站位固定在剑面或甲板上，人物与船舷按实际深度遮挡。本段链接保留飞行阶段的独立包，当前版本见页首。[逐度查看](../Checks/Orbit/舟剑环视.html) · [接应实录](../Checks/Orbit/临水接应.mp4) · [实测与制作](../Checks/Orbit/飞行实测.md) · [游水与呼救](../Checks/WaterFlight/临水御风.html)

**M4 山野场景重制**　山峰、树木、建筑和地形改用 Blender 离线渲染的像素素材。江南书院、青玉仙宫、朱金天阙各有十套配色。弟子房分三种，长老房分两种。矿口按坡向显示，背坡可直接点山。按 **B** 改岸线后，水草、沙岸和岩坡随地图重建。[场景实测与建模工程](../Checks/BlenderScenery/Production/实装记录.md)

**v28 山野定居**　创世后所有地图均无人营建。按 **P** 在草地或林地放下第一位修士，空格继续推演。修士可以在野外修炼、结交与交易，筑基后选择建府、入宗、筹资开宗或继续云游。点地图左上「山野见闻」查看修士行止、个人洞府、矿脉、临时集市和领地。按 **B** 可添加矿山或改动地貌。淹没地基会毁坏建筑。矿口封闭时，不能飞离的矿工留在洞内求救。

[玩法简报](Docs/问仙-修士定居与洞府开宗-玩法简报.md) · [规则与实现](Docs/问仙-M4-山野定居实现说明.md) · [实测与存档](../Checks/Settlement/实测.md) · [跟随采矿](../Checks/FieldEight/跟随采矿.gif) · [山门](../Checks/Settlement/delivery/court.png)

**v28 山野动作与景物**　13 种新动作由原 Blender 绑骨模型分别从八个方向烘焙。点击有矿晶的山体查矿，背坡的矿口可以被山挡住。点名单中的「跟随」后，原地图上遮挡目标的山体变淡，可以看到他在山体内挥镐。点「跟随中」取消，山体恢复。只看资料或收藏不会显示洞内人物。山门石阶与跨水木桥随实际路线显示。[实机片段](../Checks/FieldEight/山野八向.mp4) · [动作源文件](../Checks/FieldEight/models/) · [实测与限制](../Checks/FieldEight/八向动作实测.md)

本页按版本保留开发记录。旧版的聚落、免费库房、地形保护和示例人物只对应原版本。当前用 `dev.cmd run` 启动本地源码，原发布包独立保留。

**五档世界尺寸**　点「创世」，在顶部统一选择一隅 128×128、洞天 512×512（默认）、山河 1000×1000、九州 2500×2500、大千 5000×5000。增图沿用选定档位。单独调整时先点左侧的一界，再改「本界宽高」并点「生成本界」，每边可填 48–5000。滚轮拉近，Home 回全景。大图的生成、地形重勘和读取耗时更长。[创世界面](../Checks/WorldSizeM4/release/world-sizes/daqian.png) · [实测记录](../Checks/WorldSizeM4/世界尺寸实测.md)

**八向行走与待机**　地图拉到 250% 至 400%，按 **F** 选一位出行的修士跟随。八种年龄与男女体型共 1,728 套模型已接入，原有霓裳、校服、散修服及停配规则不变。可在[动作册](../Checks/MapMotionFull/八向动作册.html)按衣号选人查看，另有[游戏实录](../Checks/MapMotionFull/问仙·地图行旅.mp4)和[实测记录](../Checks/MapMotionFull/动作实测.md)。

**v27 择徒传法**　选中成年修士，打开 **关系 → 师徒**。没有师徒记录时直接择徒，已有师门时点「弟子」旁的「择徒传法」。可只收徒，也可指定功法和传人。自悟功法的面授时间计入研习年限，弟子在面授结束后可自行研习至学成。

**v27 百工与赠装**　试读示例，回到地图按 **F** 搜「林归之」，进入「近况 → 百工」，可见玄罡绶带已完成 3/4 工时。**F7 → 常规图鉴 → 打造** 可安排本人制作。进入「随身」卸下一件再赠予同地修士。首次请新建世界或试读新版示例。[玩法](Docs/问仙-M4-百工与赠装.md) · [实测](../Checks/CraftM4/百工与赠装实测.md)

**五境装备与背负武器**　选中修士按 **F7**，或点立绘下方「装备」。在「常规图鉴」选部位、境界、主属性，或点「神话套装 → 天赐并穿上适用部件」。按 Esc 回地图看背负武器。F3 → 开发者设置 → 百工与交易 → 穿戴装备可调装备规则。[玩法](Docs/问仙-M4-五境装备与背负武器.md) · [全录](Docs/五境装备全录.csv) · [八向背负](../Checks/ArmoryM4/release/armory/back.png) · [实测](../Checks/ArmoryM4/五境装备实测.md)

**斗法与追击**　选人后按 **F6** 安排同地交手，查看交手结果。交手中可转到地图观战或中途存读。**F3 → 开发者设置 → 斗法与伤势** 可调规则。[v25 玩法记录](Docs/问仙-M4-多回合斗法与追击.md) · [发布实测](../Checks/ChaseM4/多回合斗法与追击实测.md) · [地图追击](../Checks/ChaseM4/release/duels/map.png) · [旧示例战报](../Checks/ChaseM4/release/duels/natural.png)

## 延续的 M3 玩法

**山野地图**　新世界按种子生成地形。开局没有固定聚落或预铺道路。宗门院路、桥梁和栈桥按现行建设与地形条件显示。截图、录像与回归使用同一套地图代码。

**托管交易坊**　按 **F4** 查看在售余货，选择成年修士后可买入、停止或恢复寄售。挂单可跨月，成交时立即交货付款。**F3 → 开发者设置 → 百工与交易 → 材料与行情** 可分别调整平价符箓和初阶图谱的缺货涨幅。[规则与操作](Docs/问仙-M3-托管交易坊.md) · [正式版实机](../Checks/Market09Merge/logs/release-market/buyer.png) · [合入验收](../Checks/Market09Merge/正式版交易坊验收.md)

**霓裳**　按 **T** 到「天道宝阁 → 霓裳」试穿、选色、购买或直接赐予。人物面板「天道 → 赐予 → 赐予霓裳」可直达选衣页。每款默认 399 灵石，天赐免灵石且不占供应。按 **F4** 到「交易行 → 霓裳」看同地寄售和宝阁供应。闭阁后保留修士寄售与天赐。人物「近况 → 衣橱」可换回出生衣、校服或免费换色，换下的霓裳可标价寄售。成交后同体型的买家获得该款，原主收款并失去该款。霓裳只改变外观，带属性的衣冠另在「衣冠寄售」交易。

**双倍像素山水（前版记录）**　按 **F** 跟随修士，滚轮放大至 **250% 至 400%** 看发冠、神态、衣褶和随身玉饰。灵狼、飞行法器、山林、水岸、聚落与三十套宗门也已同步细化。[拖动对比](../Checks/Pixel2x/对照.html) · [地图近景](../Checks/Pixel2x/Release/art/close.png) · [修士](../Checks/Pixel2x/Release/directions/faces.png) · [孩子](../Checks/Pixel2x/Release/young/child-faces.png) · [楼阁](../Checks/Pixel2x/Release/directions/courtyard.png) · [绘制与实测](Docs/问仙-M3-双倍像素山水.md)

**幼年修士与玩伴**　默认满 **16 岁** 成年。按 **F** 搜「幼年」「玩耍」「聊天」「读书」「吐纳」或「儿时好友」，点人跟随。孩子会走到一起对踢毽子、轮流聊天，也能独自练习、翻书或静坐。相聚三次会在双方生平和关系页留下记录。F3 → 开发者设置 → 交往与家族 → 幼年与监护可调结伴年龄和寻找玩伴的概率。[规则](Docs/问仙-M3-道侣与后代.md#幼年修士与玩伴) · [实机动图](../Checks/Young/童年日常.gif) · [八面行止](../Checks/Young/release-young/child-steps.png) · [童年日常](../Checks/Young/release-young/child-days.png) · [随行飞渡](../Checks/Young/release-young/child-flight.png)

**修士立绘**　点地图上的修士或按 **F** 从名录选择。个人页左上角展示上半身，点图看全幅，按 **Esc** 或右键返回。0 至 9 岁为男童或女童，10 至 15 岁为少年或少女，满 16 岁换成年立绘。成年后剩余寿元降至总寿元的 **30% 或以下**，换同一人的老年立绘。突破延寿后重新计算，若余寿高于 30% 就恢复成年立绘。按出生至当前寿限的实际模拟刻计算，保留衣装、发色和瞳色。世间规则里的成年年龄仍控制独立行动。[少时近景](../Checks/ProfileArt/少时四人.png) · [成年四型](../Checks/ProfileArt/成年四型.png) · [十六岁前后](../Checks/ProfileArt/十六岁前后.png) · [老年前后](../Checks/ElderInGame/寿元三成.png)

**行囊与个人取舍**　选中修士，在「近况」点击「储物袋」。悬停查看留用量、愿售量和理由。人格、心性、志向、修炼需要、旅途、伤势及收支会影响修士的选择，交易坊按同一判断统计货物。[玩法和对照](Docs/问仙-M3-储物囊与个人取舍.md) · [收起](../Checks/Pouch/release-pouch/closed.png) · [展开](../Checks/Pouch/release-pouch/careful.png) · [专项](../Checks/Pouch/pouch-final.log)

**个人交易与天道宝阁**　选中修士，点「储物袋」管理筑基丹、抄写和研读功法。悬停材料可看留用量和愿售量。按 **F4** 查看同地修士寄售的物品。宗门公产不参与个人交易。按 **T** 查看货架。[规则与操作](Docs/问仙-M3-个人交易与天道宝阁.md)

**宗门营建**　开宗时带有大殿、库房和首间弟子房。此后扩建与原址重建由一位门人负责，优先派能到场的弟子，其次是长老、宗主。宗门总览可查看承建人、进度、费用，点「查看工地」跟进放线、筑台、立柱、上梁、砌墙、覆瓦。默认单栋工期一年（12 个月），赶路不计工。开辟个人洞府仍默认为一个月。材料费与工钱分列，弟子和长老按进度领取每栋共 60 灵石，宗主亲建不拿工钱。工价见 F3 → 开发者设置 →「宗门与战争 → 营建与洞府」。专项回归使用 Tests 的 `--construction --rounds=20`，画面检查用 `--scenario=construction`。

**宗门建筑群**　江南书院、青玉仙宫、朱金天阙各有 10 套配色。开宗时抽取一套，扩建、传位和读档都沿用。点地图「宗门」后点宗名进入总览，点「定位山门」看全院。长老房最多四间，每间弟子房住二十人，住满后扩建。点建筑看对应功能，点房舍查住户。F3 → 开发者设置 → 宗门与战争 → 营建与洞府可调工期。[玩法](Docs/问仙-M3-宗门建筑群.md) · [同图三宗](../Checks/ThirtyCourts/Release/courts/three.png) · [实机全院](../Checks/ThirtyCourts/Release/compound/map.png) · [居所](../Checks/ThirtyCourts/Release/compound/room.png)

**三修功法与灵狼**　筑基择道后自动领悟一门本门黄级功法。点人物 → 功法 → 所学与换法，可搜索、翻页、更换主辅修。学习数量不限，同时最多一主两辅。点「详情 → 招式」看黄、玄、地、天各一至四技。选中灵修，在「随行灵狼」查看等级、气血、阵亡数和补召时间。F3 → 开发者设置 → 功法与招式，分别在「传承」与「灵狼与法杖」调整品级概率与灵狼成长。[玩法](Docs/问仙-M3-三修功法与灵狼.md) · [实测](../Checks/Schools/三修功法与灵狼实测.md) · [所学](../Checks/Schools/Release-schools/library.png) · [招式](../Checks/Schools/Release-schools/skills.png) · [狼群](../Checks/Schools/Release-schools/wolves.png)

**器符与百工**　点修士 → 近况 → 行囊查看和更换攻防法器，补充储灵。点百工安排炼器或制符，查图谱。F 搜「炼器师」「制符师」或器符名。T 查看天道宝阁，F3 → 开发者设置 →「百工与交易 → 器符与百工」。[玩法和接口](Docs/问仙-M3-器符与百工.md) · [装备](../Checks/Workshop/UI/equipment.png) · [工坊](../Checks/Workshop/UI/craft.png) · [行情](../Checks/Workshop/UI/market.png)


**境界与三修**　选中修士，点「属性择道」查看升境进度、五项属性、行路和传讯。炼气每 100 修为升一层，900 显示圆满，1,000 才能自行冲关。筑基前可预选法修、灵修或体修，默认修士自选。结丹转化 ×8。[数值与分工](Docs/问仙-M3-境界与三修.md) · [择道界面](../Checks/Progression/release-progression/choice.png)

**天道宝阁与宗门**　按 **T** 对全界货架搜索、上下架、改价或限量。修士用自己的灵石购买。筑基丹单价默认 250，零修为可购丹炼化。炼丹房落成后，宗主可每颗出资 250 灵石炼制筑基丹，成丹留在本宗库房。[宝阁](../Checks/Progression/release-origins/shop.png) · [宗门](../Checks/ThirtyCourts/Release/treasury/sect.png)

**入世、筑基丹与心魔**　按 **P** 随机投放或定制一位成年炼气修士。天道诞生增寿 100 年。首次投放后，全界不足 1000 人时，每年最多迁入三位他乡客。选中修士后按 T 查看购丹和闭关条件。按 **F** 搜「心魔」，按 **N** 查看层数、权重与冷却。

[前版规则记录](Docs/问仙-M3-入世筑基与心魔.md) · [实测记录](../Checks/Origins/入世筑基与心魔实测.md) · [定制](../Checks/Origins/origins/custom.png) · [心魔](../Checks/Origins/origins/demon.png)

**功法与心魔**　按 **F** 搜「兼修」「入魔」「清醒」「心劫」或功法名。选中修士 → 功法 → 兼修与心魔，可看每门实际增益、相冲代价和决断八维，改主修或停运。点「详情」看历代传人、断绝与重现。按 **F3 → 开发者设置** 调整「心魔」「传承」和「已有功法」。[上一阶段记录](Docs/问仙-M3-功法与心魔.md) · [实测](../Checks/Lineage/功法与心魔实测.md) · [三门兼修](../Checks/Lineage/full/three.png) · [第九代传人](../Checks/Lineage/full/ninth.png)

**识海展示更新**　选中修士按 **N**。把鼠标移到一念上，图中会突出影响它的连线，下方会显示权重和冷却。点击可固定右栏，点「心念牵连」中的来源继续追溯，点图内空白处恢复跟随。幼年修士默认显示成长进度。[全图](../Checks/MindView/full/mind.png) · [云游的促成与牵制](../Checks/MindView/full/wander.png) · [操作与实测](../Checks/MindView/识海展示实测.md)

**道侣与后代**　按 Ctrl+F 搜「幼年」「后代」「道侣」或「待监护」。点修士 → 关系 → 家谱与监护，追溯父母两系并跟随家人。成年后按 N 看「结缘」「育子」，F3 → 开发者设置 → 交往与家族可调整。婚育记录从第 12 版起保存。[规则与限制](Docs/问仙-M3-道侣与后代.md) · [十年实机、千年推演与回归](../Checks/Generations/道侣与后代实测.md)

**相约与旧怨**　访友时可能为云游或遗迹改道，收到消息才会知道缘故。争占修行地、拒绝救护、师父偏授和同门抢先求授都可能生怨。点修士 → 关系 → 恩怨与遗愿，或按 N 回看决断。[玩法](Docs/问仙-M3-识海与决断.md#相约与旧怨) · [自然观察与性能](../Checks/Bonds/相约与旧怨实测.md)

**恩怨与遗愿**　按 N 查看「分享」「独吞」「报复」「化解」。修士关系页点「恩怨与遗愿」，可查同一人的恩与怨、事发和知情月份、师父所托与弟子的答复。[玩法与冷却](Docs/问仙-M3-识海与决断.md#恩怨与遗愿)　·　[五组十年观察及性能对照](../Checks/Karma/恩怨与遗愿实测.md)

**师门与人情**　按 N 看「召集」「求援」「邀伴」。远方救护要等传讯送达，同探遗迹要等双方到场。关系页可看恩情与回报，生平可查前因后果。[玩法说明](Docs/问仙-M3-识海与决断.md#师门与人情)　·　[四组十年观察与性能](../Checks/Favors/师门与人情实测.md)

**传讯与相约**　访友时按境界和地理判断能否传讯。等信期间修士会在当地练功，收到回信后可以赴约、改期或另作打算。识海新增「应约」节点。悬停查看对象、地点和约期。「人格与心性」的牵挂也能看到约定。[玩法说明](Docs/问仙-M3-识海与决断.md#传讯与相约)　·　[本机实测与性能对照](../Checks/Messages/传讯与相约实测.md)

**识海与行动反馈**　论道和访友要真正见面，寻徒要结成师徒。救护先估算路程并协调人选，出行先查路。连续打坐或近期失利会影响下一次选择。[行动规则](Docs/问仙-M3-识海与决断.md#行动规则)　·　[本机三组十年复测](../Checks/MindRework/Final/识海十年复测.md)

**识海与决断**　选中修士，按 **N** 或点「识海」。将鼠标移到神经元或名称上查看状态、优先级、权重和冷却。点击节点查看起念缘由和心念牵连。按空格推演或暂停，点顶部的行动回看最近三次决断。单人天道干预可随时解除。**F3 → 开发者设置 → 人格与识海** 调整全世界的规则。要回到原版继续游玩，请保留旧存档。

[玩法与测试](Docs/问仙-M3-识海与决断.md)　·　[实机全图](../Checks/MindView/full/mind.png)　·　[救护师父](../Checks/MindView/full/aid.png)　·　[悬停查看](../Checks/MindView/full/aid-hover.png)　·　[回看决断](../Checks/MindView/full/past.png)

**心性与山行**　已取消图内航线和渡船。修士会在草地和林间自行择路，陆路走不通时可御剑、乘飞舟或施展遁术。炼气和筑基只可借飞行法器，飞剑和飞舟各 100 格。结丹起可直接遁空，结丹 400 里，元婴 900 里，化神不限距离。飞行不消耗灵力和灵石。选中空闲修士，按住 **Shift** 左键点本界草地或林地可指引一次往返。点「天道」可赐予飞剑、飞舟或指引前往已登记的野外落点。点「人格与心性」查看八维、心性变迁、先天属性与牵挂。按 Ctrl+F 可搜先天属性或「飞剑」。

[本轮改动与实测](Docs/问仙-M3-心性与山行.md)　·　[心性详解](Docs/问仙-M3-实测/traits.png)　·　[山野漫步](Docs/问仙-M3-实测/stroll.png)　·　[御剑过河](Docs/问仙-M3-实测/flight.png)

**修士信息栏**　点选地图上的修士，或按 Ctrl+F 从名录选择。右栏顶部显示身份、灵根和修为，悬停境界印章查看冲关条件。近况只显示最新一条心声，跨界时一并显示行程和进度。人格旁显示先天属性。生平和关系每页显示六条，传记正文通栏阅读。

[近况与心声](Docs/问仙-M2-实测/文字侧栏/latest.png)　·　[生平](Docs/问仙-M2-实测/文字侧栏/life.png)　·　[跨界行程](Docs/问仙-M2-实测/文字侧栏/passage.png)　·　[本传](Docs/问仙-M2-实测/文字侧栏/chronicle.png)

**山谷**　生成山河时，邻近的两道山脊之间会形成灰青色的谷地，水域保持原貌。修士可以沿谷底步行，普通山峰挡路，宗门石阶仍可通行。创世时也能选「山谷」手绘山口。

**地形画笔**　在已有的创世地图或导入地图上按 **B**，选水域、草地、林地、山峰或山谷，按住左键涂画。数字键 5 选山谷，6 选还原。滚轮缩放，Ctrl 加滚轮调笔径，中键拖动地图。用「还原」刷回局部原貌，Ctrl+Z 撤销，Ctrl+Y 重做。点「完成」或按右键应用并重勘道路，Esc 可取消。完成后按 F5 快存。

[画笔入口](Docs/问仙-M2-实测/地形画笔/entry.png)　·　[原地貌](Docs/问仙-M2-实测/地形画笔/before.png)　·　[开河、植林与堆山](Docs/问仙-M2-实测/地形画笔/palette.png)　·　[生效后的道路](Docs/问仙-M2-实测/地形画笔/applied.png)

编辑时各界暂停，只修改当前一界。白边圈出笔尖覆盖的格子。应用新地形后，在途修士会重新判断通行与逃生。本次编辑可撤销最近 24 笔，完成后回到原来的推演速度。原来的俯视编辑器可从左上角「平面修图」进入。M1 旧卷没有可编辑的地形格网。

**八方行旅**　修士入世、出游、返乡和御剑都能沿八个方向行进。放大地图可见重绘的正脸、侧脸、背影和两步行走动作。停步后保留到达时的朝向。远景仍用金点标注普通修士。

[修士近景](Docs/问仙-M2-实测/八方行旅/faces.png)　·　[八方向对照](Docs/问仙-M3-实测/directions.png)　·　[八人入世](Docs/问仙-M2-实测/八方行旅/approach.png)

[随机山海与手动投放](Docs/问仙-M2-随机山海.md)　·　[像素山水与前后遮挡](Docs/问仙-M2-像素山水.md)　·　[中州八方与万人到站优化](Docs/问仙-M2-中州八方与到站优化.md)　·　[多图试玩和实测](Docs/问仙-M2-多图试玩与实测.md)　·　[原版旧卷和 M1 回归记录](Docs/问仙-M1-试玩与实测.md)

新建世界从「创世」进入，默认 3 张 512×512 的随机人界和一张十万大山，开局暂停，各界无人。中州居中，其余人界从正东、正南、正西、正北随机取位。十万大山使用剩余方位，四正方位占满时落在一个斜向方位。点击地图边缘的邻界名称可切换视角，按 Home 回到全景可查看边缘。按 P 开启投放，默认单击投放 1 人，底栏可选 5、20 或 100 人。按住左键移动一段距离才继续投放，同一笔最多 100 人，底栏显示本笔人数。右键退出，空格推演。按 M 看方位、人数与跨界记录，按 Ctrl+F 打开名录。

本工程从空项目编写。Windows x64、Godot 4.8 stable .NET、.NET 10。场景用 Art/Songling 原图和 Game/Songling.cs 生成地图图集，Game/MapWardrobe.cs 负责地图人物和衣装。中文使用系统字体。本机当前发布目录为上级 release-M6。

## 本机持续开发入口

**主工程位于 D:\WenXian\问仙独立版**。在 Codex 中选择这个文件夹即可。这里同时有 project.godot、WenXian.csproj、源码与 Git 历史。项目根目录名不随版本号变化。

| 要做的事 | 入口 |
|---|---|
| 修改后立即试玩 | 双击「运行最新版.cmd」，编译当前源码后启动 |
| 检查与调试 | 双击「运行模拟测试.cmd」，报告保存在上级 Checks 目录 |
| 更新 Windows 版本 | 关闭正在运行的发布版，双击「生成试玩版.cmd」，运行上级 release-M6 目录里的 WenXian.exe |
| 修改人物逻辑、传承、存档 | Sim 目录 |
| 修改地图绘制、输入和游戏入口 | Game 目录 |
| 修改面板、名录和传记阅读页 | UI 目录 |
| 修改数值默认值 | Data/rules.json。地图里的 F3 → 开发者设置用于当前存档 |
| 追溯设计取舍与版本范围 | [讨论结论](Docs/问仙-独立版设计与验收-V1.1.md) 和 [M1 实测](Docs/问仙-M1-试玩与实测.md) |

### 在这台电脑上开发

在本目录执行 `dev.cmd check` 编译并无画面启动检查，`dev.cmd test` 跑模拟回归，`dev.cmd run` 编译并运行源码，`dev.cmd publish` 更新 release-M6。PowerShell 中在命令前加 `.\`。本地命令自动选用上级 Tools 中的引擎、SDK、模板和包源，不需要安装系统级 SDK。上级 NuGet.Config 只指定已准备好的本地依赖。按 F5 快存，按 F9 快读。

Git 的 m1-original 标签对应交付时未经改动的 24 个原始文件。版本记录只保存在本机。源码、规则和文档保存在项目里，Tools、Checks、release 在旁边。整机迁移时复制 D:\WenXian 整个目录即可保留离线工具。原试玩版和压缩包是版本快照，不会随源码自动更新。

## 在其他机器上手动准备环境

1. 安装 .NET 10 SDK，准备 Godot 4.8 stable .NET 版。用 PowerShell 进入含 WenXian.csproj 的目录。下文环境变量 GODOT_CONSOLE 指向 Godot 的控制台版可执行文件。
2. 运行 `dotnet build WenXian.csproj`。若 NuGet 无法获得引擎依赖，把 Godot 目录下 GodotSharp/Tools/nupkgs 设为本地包源。本项目不依赖原开发机器的绝对路径。
3. 运行 `& $env:GODOT_CONSOLE --path .` 启动调试版。程序入口为 Game/Main.tscn，可在编辑器导入 project.godot。
4. 准备 4.8.stable.mono 的 Windows 导出模板。运行 `./Tests/Build-Windows.ps1 -Godot $env:GODOT_CONSOLE`，模板不在默认位置时添加 `-Template $env:GODOT_RELEASE_TEMPLATE` 指向 windows_release_x86_64.exe。工程上级的 release-M6 目录将生成发布文件，请使用独立工作目录构建。此脚本依赖 .NET 10 SDK、匹配的 Godot 目录和首次还原所需的 NuGet 源。

这台机器的 Godot 编辑器在常规无头导出时崩溃。交付版本使用上面的脚本直接发布 .NET 自包含目录，用 Godot 自带 PCKPacker 生成资源包并配合官方运行模板。本次测试采用此流程。`dev.cmd publish` 通过引擎用户参数指定独立目录。Tests/Package.gd 只打包列明的资源，新增场景、纹理、字体或其他独立资源时需同步扩充清单。脚本的场景入口脚本存入 PCK，其他 C# 代码均编入程序集。不要把 PCK 单独从发布目录拿走。调整装备名录后请用 Tests 的 `--armory` 重新导出五境装备全录.csv，更新 Docs 下的同名文件后发布。

## 用当前整合版重测

运行 `.\dev.cmd verify` 可在本机检查桌面版和当前构建是否一致。它核对发布程序集、源文件时间和资源索引，遇到旧灵狼或旧动作包会报错。新增松岭资源时请更新 `Tests/Package.gd` 的清单。八向灵狼图由 `--scenario=directions` 在本次输出目录生成 `wolves.png`。

~~~powershell
dotnet run -c Release --project Tests -- --craft --out=../evidence/craft
dotnet run -c Release --project Tests -- --duels --out=../evidence/duels
dotnet run -c Release --project Tests -- --duel-sample --out=../evidence/duel-sample
dotnet run -c Release --project Tests -- --out=../evidence --runs=30
dotnet run -c Release --project Tests -- --out=../evidence/m3 --maps=3 --runs=30
dotnet run -c Release --project Tests -- --burst --repeats=12 --out=../evidence/burst
dotnet run -c Release --project Tests -- --out=../evidence/scale --scale
dotnet run -c Release --project Tests -- --world-sizes --maps=5 --out=../evidence/world-sizes
dotnet run -c Release --project Tests -- --sim-test --maps=5 --width=999 --height=999 --origin=2 --population=10000 --years=10 --out=../evidence/world
dotnet run -c Release --project Tests -- --sim-test --seed=418 --population=300 --years=5000 --out=../evidence/long
dotnet run -c Release --project Tests -- --sample=../evidence/Sample.wxs --out=../evidence
~~~

前三行分别检查百工、斗法和斗法采样。不指定专项参数时运行常规模拟回归，可用 `--maps` 改变地图数。`--burst` 记录集中结算时的模拟耗时和分配量。`--scale` 测单图及五图的人口分档。`--sim-test` 可附带 `--config=预设路径`，载入开发者设置导出的通用配置。`--maps` 启用多图，`--origin` 从 1 开始。末行 `--sample` 将新生成的示例写入指定位置。

先在主工程执行 `.\dev.cmd publish`，确认发布成功。以下示例各自使用本轮新建的输出目录，避免与以前的截图和日志混用。命令面向开发者，截图与存档写入指定目录。脚本从视口输入鼠标与按键，完成后程序自行退出。使用 --scenario=duels 验证斗法，--scenario=treasury-exchange 验证交易行与天道宝阁。检查日志中的 DUELS COMPLETE、MARKET COMPLETE、SCHOOLS COMPLETE、 ORIGINS COMPLETE、LINEAGE COMPLETE、MIND COMPLETE、FAMILY COMPLETE、HEART COMPLETE、INSPECTOR COMPLETE、BRUSH COMPLETE、DIRECTIONS COMPLETE、WILD COMPLETE、ART COMPLETE、PLAYTEST COMPLETE、ATLAS COMPLETE、ARRIVAL COMPLETE 或 SCALE COMPLETE。

使用独立的 `--capture=目录`。指定 `--scenario=quiet-hud` 检查六个底栏入口、山野见闻、收藏传记、五倍速下的交手与追击、手动观战和止戈。指定 `--scenario=teaching` 检查择徒传法与授业途中读档。日志应分别以 `QUIET HUD COMPLETE` 和 `TEACHING COMPLETE` 结束。

~~~powershell
$run = (New-Item -ItemType Directory -Path ("..\Checks\Live-" + [guid]::NewGuid().ToString("N"))).FullName
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/lineage.log" -- "--capture=$run/lineage" --scenario=lineage
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/world-sizes.log" -- "--capture=$run/world-sizes" --scenario=world-sizes
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/mind.log" -- "--capture=$run/mind" --scenario=mind
New-Item -ItemType Directory -Force ../heart | Out-Null
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/origins.log" -- "--capture=$run/origins" --scenario=origins
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/progression.log" -- "--capture=$run/progression" --scenario=progression
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/treasury.log" -- "--capture=$run/treasury" --scenario=treasury
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/personal.log" -- "--capture=$run/personal" --scenario=personal
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/pouch.log" -- "--capture=$run/pouch" --scenario=pouch
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/family.log" -- "--capture=$run/family" --scenario=family
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/young.log" -- "--capture=$run/young" --scenario=young
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/heart.log" -- "--capture=$run/heart" --scenario=heart
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/brush.log" -- "--capture=$run/brush" --scenario=brush
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/directions.log" -- "--capture=$run/directions" --scenario=directions
& ../release-M6/WenXian.exe --resolution 1280x800 --audio-driver Dummy --log-file "$run/wild.log" -- "--capture=$run/wild" --scenario=wild
& ../release-M6/WenXian.exe --resolution 1280x800 --audio-driver Dummy --log-file "$run/art.log" -- "--capture=$run/art" --scenario=art
& ../release-M6/WenXian.exe --resolution 1440x900 --audio-driver Dummy --log-file "$run/inspector.log" -- "--capture=$run/inspector" --scenario=inspector
& ../release-M6/WenXian.exe --resolution 1280x800 --log-file "$run/test.log" -- "--capture=$run/test" --scenario=test
& ../release-M6/WenXian.exe --resolution 1280x800 --log-file "$run/atlas.log" -- "--capture=$run/atlas" --scenario=atlas
& ../release-M6/WenXian.exe --resolution 1280x800 --audio-driver Dummy --log-file "$run/arrival.log" -- "--capture=$run/arrival" --scenario=arrival
& ../release-M6/WenXian.exe --resolution 1280x800 --log-file "$run/scale.log" -- "--capture=$run/scale" --scenario=scale
& ../release-M6/WenXian.exe --resolution 1280x800 --log-file "$run/crowd.log" -- "--capture=$run/crowd" --scenario=crowd
& ../release-M6/WenXian.exe --resolution 1280x800 --log-file "$run/bench.log" -- "--capture=$run/bench" --scenario=bench
~~~

## 工程结构

| 路径 | 职责 |
|---|---|
| Sim/Armory.cs、Sim/Wearing.cs、UI/Armory.cs、Game/WeaponArt.cs、Game/ArmoryProbe.cs、Tests/ArmoryTests.cs | 穿戴装备、图鉴、背负武器与回归，模拟参数 `--armory`，实机参数 `--scenario=armory` |
| Sim/CraftWork.cs、Sim/Workshop.cs、UI/Workshop.cs、UI/WearGift.cs、Game/CraftProbe.cs、Tests/CraftWorkTests.cs | 兼职入行、制作工时、打造与赠装，模拟参数 `--craft`，实机参数 `--scenario=craft` |
| Sim/WarField.cs、Sim/WarStrikes.cs、Sim/WarAftermath.cs、Sim/WarStorage.cs、Sim/LiveFight.cs、Game/BattleView.cs、Sim/Duels.cs、Sim/Pursuit.cs、Sim/Testimony.cs、Sim/Estates.cs、UI/Duels.cs、UI/WatchFight.cs、Tests/DuelTests.cs、Tests/DuelSurvey.cs 与 Game/DuelProbe.cs | 即时斗法、地图追击、三修对照、证人传讯、遗物交接与战报 |
| Sim/Model.cs | 规则校验、数据结构、永久人物编号、独立随机源、地点与寻路 |
| Sim/Geography.cs、Sim/Region.cs 与 Sim/Atlas.cs | 多层地形、聚落、陆地连通性、入世山路和跨界路径缓存 |
| Sim/Motion.cs、Tests/MotionTests.cs | 地图投影、分段距离、朝向、飞行高度与八方向回归 |
| Sim/Walking.cs、Sim/Flight.cs 与 Tests/FlightTests.cs | 林地寻路、漫步、起落点、飞行法器与遁空距离 |
| Sim/Progression.cs、UI/Progression.cs 与 Tests/ProgressionTests.cs | 分层、属性与择道 |
| Sim/Disposal.cs、UI/Pouch.cs、Tests/PouchTests.cs | 行囊与物品使用、交易取舍、与行情核对 |
| Sim/PersonalTrade.cs、Sim/ArtisanMarket.cs、Sim/Exchange.cs、Tests/PersonalTradeTests.cs | 个人丹药与抄本、聚落报价、交易和宝阁备料 |
| Sim/Wardrobe.cs、UI/Wardrobe.cs、Tests/WardrobeTests.cs 与 Game/WardrobeProbe.cs | 出生衣、宗门校服、霓裳、个人衣橱和游戏内复验 |
| Sim/Treasury.cs、Sim/Sects.cs、UI/Treasury.cs 与 Tests/TreasuryTests.cs | 天道宝阁、自动购买、开宗、宗主接续与制丹 |
| Sim/SectBuildings.cs、Sim/SectStock.cs、Game/CompoundArt.cs、Game/CourtDyes.cs、Game/Compounds.cs、UI/Compound.cs 与 UI/SectStores.cs | 营建、居所、仓储、藏书及地图呈现，回归见 Tests/CompoundTests.cs、Game/CompoundProbe.cs 和 Game/CourtProbe.cs |
| Sim/Personality.cs、Sim/Natures.cs、Sim/Disposition.cs、Sim/HeartAxes.cs、UI/Temperament.cs、Game/HeartProbe.cs 与 Tests/HeartTests.cs | 人格、心性变迁、先天属性、决策与实机回归 |
| Sim/Family.cs、Sim/Childhood.cs、UI/Family.cs、Tests/FamilyTests.cs、Game/FamilyProbe.cs | 结缘与育子、血缘校验、童年与监护、家谱及回归 |
| Sim/Life.cs | 年月推进、出行、决策、情绪与修行 |
| Sim/Division.cs、Sim/Disputes.cs、Sim/Testament.cs、Tests/DisputeTests.cs | 共参分配、旧事查证、恩怨、遗愿与传讯 |
| Sim/Joint.cs、Sim/Appeals.cs、Sim/Kindness.cs、Tests/JointTests.cs | 归门、求援、共同探遗、记恩与报恩 |
| Sim/Mind.cs、Sim/Decisions.cs、Tests/MindTests.cs | 行为优先级、冷却与受阻、救护、心念牵连与最近三次决断 |
| Game/MindWeave.cs、UI/Sea.cs、Game/MindProbe.cs | 识海绘图、单人干预、实时推演、回看与实机回归 |
| Sim/Origins.cs、Sim/Malice.cs、UI/Birth.cs、Tests/OriginTests.cs | 出身与迁入、定制修士、购丹、闭关时长和心魔层数 |
| Sim/Cultivation.cs、Sim/Lineage.cs、UI/Cultivation.cs、UI/Lineage.cs | 兼修明细、心魔、谱系、遗迹与按代查阅 |
| Sim/Legacy.cs | 社交、传承、功法、死亡和传记 |
| Sim/Storage.cs | 版本、校验、压缩、原子替换、备份和预设 |
| Sim/Equipment.cs、Sim/Workshop.cs、Sim/KitConflict.cs、Sim/Estates.cs 与 UI/Workshop.cs | 装备、研制、器符攻防、遗物和职业面板 |
| Sim/GearTreasury.cs、Sim/Exchange.cs 与 Sim/ArtisanMarket.cs | 器符宝阁、聚落行情和本地交易 |
| Data/rules.json | 通用参数，含中文名称、组别、单位、步长与约束 |
| Game/Main.cs、Game/Terrain.cs 与 Game/Ground.cs | 运行循环、视口、输入、地形和地表绘制 |
| Game/Songling.cs、Game/PixelArt.cs 与 Game/Shore.cs | 重绘图集、宗门着色、远景小图、栈桥和瀑布 |
| Game/Scenery.cs、Game/Wolves.cs 与 Game/SonglingProbe.cs | 飞行法器、随行灵狼、岸线和实机检查 |
| Game/YoungCultivators.cs、Game/YoungProbe.cs 与 Sim/Playmates.cs | 幼年道具、结伴与交友、八方向动作和实机检查 |
| Game/MapWardrobe.cs、Game/GroundModels.cs、Game/CrowdStage.cs、Data/GroundModels.wxa 与 Sim/Wardrobe.cs | 四龄骨骼动画、连续转向、人群分级显示、出生衣与霓裳同步 |
| Sim/Thoughts.cs、Sim/VoiceWords.cs、Tests/ThoughtTests.cs | 心声选取、文案和去重检查。测试程序传入 `--thoughts`，在 `--out` 指定的目录生成心声全录.csv |
| UI/Inspector.cs 与 Game/InspectorProbe.cs | 右侧修士信息栏、五个分页和最新心声显示回归 |
| Game/Ground.cs、Game/Scenery.cs 与 Game/SpriteBatch.cs | 地表、道路、同层遮挡、点选与批量绘制 |
| Game/Terrain.cs、UI/Creation.cs、UI/Variants.cs 与 UI/Placement.cs | 等距地形、六图任选、地图导入、平面修图与手动投放 |
| Sim/TerrainBrush.cs、UI/Brush.cs、Game/BrushProbe.cs 与 Tests/BrushTests.cs | 地图画笔、受保护的格子、笔迹撤销与实机回归 |
| Sim/Bearings.cs 与 UI/Compass.cs | 方位、飞越距离与八方舆图 |
| UI | 地图与菜单、名录、个人、传记、调参及存档界面 |
| Tests 与 Game/Probe.cs | 独立模拟测试、发布脚本、引擎内操作回归与计时 |

## 后续修改须知

- 正式版推出前，开发和验收无需兼容旧存档。后续可以直接变更数据结构，按需重建示例及测试档。当前版本仍需验证保存、读回及继续推演。
- 立绘由 `Game/ProfileArt.cs` 和 `UI/ProfilePicture.cs` 按需合成。少时用 YouthWardrobe05 第 20 稿，成年、老年用 Wardrobe100 同型衣发和 Iris01 对应年龄的头颈。B090、D068、C077、P066 原色另有 Elder02 老年衣装。素材变更后，在立绘制作环境按需执行 `node Tests/Build-Youth.cjs` 或 `node Tests/Build-Adult.cjs` 生成 `Data/Youth.wxa` 与 `Data/Adult.wxa`。用独立的 `--capture` 目录配合 `--scenario=youth`、`--scenario=adults`、`--scenario=elders` 和 `--scenario=profile-sheet` 复验。旧的 M2 立绘仍隔离，保留[原实现说明](Docs/问仙-M2-修士立绘.md)和[历史复核记录](Docs/问仙-M2-立绘复核.md)。`WenXian.csproj` 排除 `Game/Portrait*.cs` 与 `UI/Portrait.cs`，不打包 `Data/Portraits.wxa`。
- 每年 600 个模拟刻，每月 50 刻，默认每秒 10 刻。玩家速度只有暂停和 1 至 5 倍。游戏使用固定步长和累计时间，镜头与美术随机数独立。
- 玩家创世时各界无人。回归从现行山野生成或现行地形导入开始，按场景需要投放修士。
- 目前由集中列表、永久编号字典、按地点分组和事件截止时间管理多代人物。当前实现仍逐刻检查部分状态。万人分档短测已做，长程内存和集中结算仍需跟踪。
- 把通用参数同时接入 rules.json、Rules.Validate、行为计算和回归样本。单门功法保存在世界内，不属于跨世界预设。调整八维冲突强度时按月生效。
- 当前存档格式以 `Sim/Storage.cs` 中的 `Storage.Version` 为准。版本或校验不符时拒绝读取。未收藏者死亡后保留身份摘要、必要亲缘和其他人物对其引用。
- 八方向按画面上北下南、左西右东划分。格网按 2:1 投影，走过格角时需两侧都可通行，路程按格边的 √2 倍累计。人物和飞剑朝向取自同一次位置计算。绘制不会消耗模拟随机数。
- 首次投放前不会自行生人。首次投放后，世界总人口低于迁入线时接纳他乡客，生育仍按家庭规则进行。不要把后半程空世界的耗时算成万人模拟成绩。师徒知情采用直接通知，遗迹落在最后持有人所在或最近出发的地点。编年面板保留最近 450 件普通摘要，跨界账目与个体生平独立存储。
