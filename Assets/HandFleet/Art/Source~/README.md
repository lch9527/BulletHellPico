# HandFleet 轨道试飞站 — Blender 美术素材

按《HandFleet-Orbital-Test-Station-Art-Bible-ZH》的资产登记表（E01–E07、P01/P02、D01–D04、F01–F16、U01、12 种弹形）
制作，并补了一批扩展件。全部由 Blender 4.3 的 Python 脚本程序化生成。文件夹名以 `~` 结尾，Unity 不会直接导入这里的东西；
游戏用的那一份由 **HandFleet > Author orbital station art** 复制到 `Assets/HandFleet/Art/Station/`（见下文“起飞与太空”）。

逐件的三角面、尺寸、部件名、挂点和材质槽见 [ASSETS.md](ASSETS.md)。

## 目录

| 路径 | 内容 |
|---|---|
| `fbx/` | 每个资源一个 FBX，可直接拖进 Unity |
| `blend/` | 分类源文件，资源在里面排成一排；`HF_Station_Assembly.blend` 是整间舱室的摆放参考 |
| `previews/` | 每件的四视图，`Station_*.png` 是组装后的舱室，`Fleet_Lineup*.png` 是全舰队等比例对照 |
| `scripts/` | 生成脚本。`hf_lib.py` 是公共库，`build_*.py` 各管一类 |
| `manifest.json` | 机器可读的清单（脚本每次运行都会更新） |

## 导出约定

- 单位米，FBX 内 `UnitScaleFactor = 100`，Unity 导入后缩放为 1，节点旋转为 0。
- Blender 里 +Y 是前方、+Z 是上；导出后对应 Unity 的 +Z 前、+Y 上、+X 右。
- 每个资源一个根节点（做预制体根），下面是网格部件和空物体挂点。部件原点就是它的转轴或铰点。
- 材质只按**槽位名**区分，没有贴图。色值和金属度/粗糙度见下表，在 Unity 里各建一个材质按名字对上即可。
- 所有网格带一套盒式投影 UV（1 UV 单位 = 1 米），够铺平铺的细节贴图；各面在 UV 上会重叠，不能直接当光照贴图 UV，
  要烘焙的话在 Unity 导入设置里勾 Generate Lightmap UVs。
- 超过四条边的面在导出前已经切成三角形，导入器不需要自己处理凹多边形。

## 摆放规则

**环形舱室**：半径 3 m，16 个壁位，每位 22.5°，墙高 3 m，地板顶面 y = 0。

- 壁板类（`E01`、`E08`、`E04` 检修门、`E05` 计分窗）：枢轴在内壁面底边中点。
  第 k 位放在 `position = (3·sin θ, 0, 3·cos θ)`，`rotation.y = θ`，θ = k × 22.5°。
- 环形类（`E03` 地板扇区、`E07` 顶棚扇区、`E02` 拱梁、`X07` 线槽）：枢轴在环心地面，只需要 `rotation.y = θ`。
- `E06_RulerStrip` 贴在两块壁板的接缝上（θ + 11.25°），`E06_SignalLampHead` 在壁位正中、高 2.9 m。
- `E05_ScoreWindow` 的 `ScorePlane` 是放分数字的平面，`Score_Anchor` 是它的中心；`X01_ObservationRoom` 与 E05 同一枢轴，放在窗后。

**飞行甲板**：`D00_FlightDeck` 是装好的整体，`D01`–`D05` 是同一原点的散件，原点 = 停机位上战机的原点（竞技场原点）。
`D05_Pedestal` 把这个原点托到离地 1.05 m。`SliderKnob` 和 `Drawer` 在 FBX 里是平级的，做预制体时把它挂到 `Drawer` 下，抽屉拉出时它才会跟着走。

**舰船**：原点 = 命中球球心。敌舰机头（发光口）朝 Unity 的 +Z，生成时让它的 +Z 指向玩家。

## 运行时会用到的名字

| 资源 | 名字 | 用途 |
|---|---|---|
| `P01_Kestrel` | `F0`–`F4` | 五片导流片，枢轴在铰点，对应现有 `FleetVisuals` 里 `Find("F0".."F4")`（F4 = 拇指稳定翼） |
| `P01_Kestrel` | `Engine`、`Engine_L/R`、`Muzzle`、`Dock` | 尾焰、炮口（原点前 0.10 m）、入坞对位 |
| `P01_Kestrel` | `Core` | 命中核心，直径 4 cm，位于原点；`P02_Core` 是单独的一颗 |
| `F01`–`F16` | `Chassis` | 枪铁骨架，带玫红发光口，活到被击毁 |
| `F01`–`F16` | `Armor 1..N` | 搪瓷装甲片，各自独立、枢轴在自身中心，可逐片烧黑/崩飞（与现有敌舰 FBX 的命名一致） |
| `F01`–`F16` | `Muzzle` / `Muzzle 1..N` | 发射点 |
| 部分敌舰 | `Jaw`、`Leaf 1..3`、`Pod_L/R`、`Needle` 等 | 会动的部件，枢轴在铰点，具体见 ASSETS.md 的说明列 |
| `F16_Gatekeeper` | `Iris 1..8`、`EmitterRing`、`FanPorts`、`GlowCore` | 八片虹膜（枢轴在外缘中点）、七孔发射环、扇形口、核心 |
| `E04_ServiceDoor` | `Door_Leaf_L`、`Door_Leaf_R` | 两扇门叶，可沿 X 滑开 |
| `D00_FlightDeck` | `Key_Menu`、`Key_Settings`、`Drawer`、`SliderKnob`、`WindowCover`、`LaunchArrow`、`GuideLight_L/R` | 两个按键、抽屉和滑块、窗盖、发射箭头、引导灯 |
| `D02_ConsoleShell` | `Readout_Best`、`Readout_Power`、`StatusLed`、`Panel_Center` | 最高分、战力读数、状态灯、面板中心 |
| `FX01_LockFrame` | `Corner 1..4`、`AimDot` | 锁定框四角可向内收拢 |
| `X06_DroneRack` | `Slot 1..3` | 可以挂敌舰模型当陈列 |

弹形 `S01`–`S12` 都归一化到危险直径 1、沿 +Z 飞行，用的时候按判定直径整体缩放。

## 材质槽

| 槽位 | 色值 | 金属度 | 粗糙度 | 用在 |
|---|---|---:|---:|---|
| `HF_Hull` | #283D49 | 0.30 | 0.72 | 舱壁、地板、台体 |
| `HF_HullDark` | #1A2932 | 0.25 | 0.82 | 壁板凹面 |
| `HF_HullLight` | #3A5360 | 0.30 | 0.66 | 压条、凸起饰边 |
| `HF_Graphite` | #243038 | 0.65 | 0.50 | 框架、接缝、骨架 |
| `HF_Carbon` | #0E1418 | 0.20 | 0.90 | 通风口、喷口内壁、橡胶 |
| `HF_Alloy` | #9B958A | 0.55 | 0.58 | 拱梁哑光金属 |
| `HF_Bone` / `HF_BoneShade` | #E6DAC5 / #C9BCA4 | 0 | 0.40 / 0.48 | 骨白陶瓷 |
| `HF_Orange` / `HF_OrangeDark` | #C86232 / #8A3F1E | 0.10 | 0.34 / 0.42 | 信号橙搪瓷 |
| `HF_Glass` | #0B1519，透明度 0.62 | 0 | 0.06 | 烟色玻璃 |
| `HF_Emit_Warm` | #FFC27A | — | — | 灯槽 |
| `HF_Emit_Engine` | #FF9A3C | — | — | 引擎喉口 |
| `HF_Emit_Cyan` | #61DDE5 | — | — | 核心、友方 |
| `HF_Emit_Rose` | #F277A9 | — | — | 敌方 |
| `HF_Emit_Lime` | #B9E074 | — | — | 补给 |
| `HF_Emit_Amber` | #F2A33A | — | — | 短警示、检修灯 |
| `HF_Emit_Violet` | #A070F0 | — | — | 跃迁、波次提示 |
| `HF_Shield` | 冰青半透明 | — | — | 仅 `FX05_ShieldDome` |
| `Enamel` / `EnamelLight` / `EnamelShadow` | #74465F / #8F5B78 / #54324A | 0.15 | 0.55 / 0.50 / 0.62 | 敌舰梅紫搪瓷 |
| `Gunmetal` | #2B2D33 | 0.80 | 0.50 | 敌舰骨架 |
| `Titanium` | #7F838A | 0.90 | 0.38 | 敌舰亮金属 |
| `Ceramic` | #E6DAC5 | 0 | 0.40 | Boss 外壳 |
| `Rose` / `Core` | #F277A9 / #61DDE5 | — | — | 敌舰发光口 / Boss 核心 |
| `HF_Rock` / `HF_RockLight` | #5A4E45 / #8A7262 | 0 | 0.90 / 0.88 | 小行星岩面 / 亮面 |
| `HF_Solar` | #24324A | 0.40 | 0.45 | 卫星太阳翼 |

敌舰用的是项目里现有 FleetPBR 材质的名字，导入时可以直接重映射到现有材质。

## 重新生成

需要 Blender 4.3（脚本里写的是默认安装路径，可用环境变量 `BLENDER` 覆盖）。

```
python scripts/rebuild_all.py              全部重建并渲染预览，约 15 分钟
python scripts/rebuild_all.py norender     只重建模型和 FBX，约 1 分钟
python scripts/rebuild_all.py fleet_B fx   只重建指定的几类
```

改形状就改对应的 `build_*.py`；改颜色改 `hf_lib.py` 里的 `PALETTE`，所有资源一起变。

## 起飞与太空（2026-12-04 加入，已接入游戏）

- `build_launch.py`：`E07_CeilingPetal`（顶盖瓣，铰点在墙顶，绕本地 X 轴打开）、`E09_HullRim`（舱环外壳 + 航行灯）、`E11_LiftColumn`（平台下的伸缩升降柱）。
- `E03_FloorSector` 拆成 `Inner`（r < 1.465，起飞时随玩家留下）和 `Body`。
- `build_skybox.py`：`textures/HF_SpaceSky.png`，8192×4096 等距柱状全景（图中心 = 前方 +Y），太阳在方位 -55°、仰角 32°。
- 接入 Unity：菜单 **HandFleet > Author orbital station art**（`Editor/FleetStationAuthoring.cs`），把这里的 FBX 和天空复制到 `Assets/HandFleet/Art/Station/`，生成材质、预制体和 `Data/StationArt.asset`，并让 HandFleet 场景使用它。

## 战区天空与道具（2026-12-06 加入）

用 Blender 5.2 生成（本机的 4.3 只剩数据目录，没有 blender.exe）：

```
blender -b --factory-startup --python scripts/build_sector_skies.py -- [--sky orbit,lunar,rift] [--res 4096] [--samples 48]
blender -b --python scripts/build_sector_props.py [-- norender]
```

- `build_sector_skies.py`：三张 4096×2048 8 位 sRGB 等距柱状全景，约定与 `build_skybox.py` 相同（图中心 = 前方 +Y，方位角从前方转向右 +X）。
  天体全是自发光材质、自己算 Lambert，所以不打灯、不反弹，GPU 上每张约 6–8 秒。
  - `HF_Sky_Orbit.png` 近地轨道：行星中心方位 0°/仰角 -52°、角半径 49°，正前方地平线在 -3°；左前方日出(太阳 -62°/9°)，右侧夜面城市灯光 + 极光。
  - `HF_Sky_Lunar.png` 月球带：左前方大月球(-40°/8°，角半径 27°，右上受光)，右前方小地球(27°/21°，2.6°)，太阳 46°/13° 带暖色尘埃光晕，两侧和身后有小行星剪影。
  - `HF_Sky_Rift.png` 裂隙：紫/洋红星云，正前方粉白锯齿裂隙(仰角 7.5°–26.5°)+ 能量丝，左上小月球被裂隙照成粉色；主光是右上的冷色远星(58°/42°)。
  - `HF_Sky_Sectors.json`：每张天空的太阳方位/仰角、建议的平行光颜色和强度、环境色、雾色，以及换算好的 Unity 平行光欧拉角。
  - 预览：`previews/Sky_<Orbit|Lunar|Rift>_Front.png`(正前 90°) 和 `_Panorama.png`。
- `build_sector_props.py` → `blend/HF_Sectors.blend`，预览 `A01_Asteroids.png`、`X10/X11/X20/B01..B05_*.png`；`B01_Warden_Assembly.png` = 完整 Boss(外框 + 2 炮舱 + 2 炮塔 + 3 节点 + 4 花瓣，核心用占位球)，`B01_Warden_Damaged.png` = 受损状态，`B01_Warden_F16Check.png` = 套上 F16 的对照(花瓣会被 F16 埋住)。可加 `only=B0,X20` 只重建部分资产(此时不写 .blend / manifest)。
  - `A01_Asteroid_a..d`：约 1 m 的低多边形小行星，枢轴 = 包围盒中心，平直面着色，DriftField 可按最长边缩放。
  - `X10_Satellite`：翼展 1.57 m 的防御卫星，`Wing_L/R` 枢轴在肩部可绕 X 轴转，`Light` = 青色灯。
  - `X11_WreckPlate`：约 1.1 m 的撕裂敌舰外壳碎片，外侧(+Z)梅紫搪瓷，背面枪铁肋，断开的 Rose 灯条。
  - 损伤约定(B02–B05)：完好 = `Break1`+`Break2` 显示、`Scar1`+`Scar2` 隐藏；阶段 1 = 隐藏 `Break1`、显示 `Scar1`；阶段 2 = 再隐藏 `Break2`、显示 `Scar2`。Scar 用 `HF_Emit_Engine`。
  - `B01_WardenHull` v2：翼展 1.885 m，中心圆孔 0.56 m，原点 = 核心中心，正面 +Z。子物体：`Frame`(永远保留的暗色骨架 + 橙色余烬条)、可单独隐藏的装甲 `Armor_Pod_L/R`、`Armor_Turret_L/R`、`Armor_Ring`，以及 `Lights`。
    挂点(Unity 坐标)：`Core` (0,0,0)，`Pod_L` (-0.78,0,0)，`Pod_R` (0.78,0,0)，`Node 1` (0,0.303,0.094)，`Node 2` (-0.262,-0.151,0.094)，`Node 3` (0.262,-0.151,0.094)，`Turret_L` (-0.42,0.21,0.106)，`Turret_R` (0.42,0.21,0.106)，`Petal 1..4` (±0.092,±0.092,0.14)(45°/135°/225°/315°，半径 0.13)。
  - `B02_WeaponPod`：0.26 m 炮舱，`Shell` + `Barrel`(枢轴在炮管根部，可做后坐) + `Break1/2` + `Scar1/2`，`Muzzle` (0,0,0.148)。挂在 Pod_L/R。
  - `B03_ShieldNode`：0.08 m 护盾节点，`Base` + `Glow`(紫色发光) + `Break1/2` + `Scar1/2`，原点 = 底面中心，朝 +Z。挂在 Node 1..3。
  - `B04_Turret`：0.14 m 宽双管炮塔，原点 = 底面中心，炮管朝 +Z。`Base`、`Barrel`(枢轴在炮管根部)、`Break1/2`(左/右护板)、`Scar1/2`，`Muzzle` (0,0,0.152)。挂在 Turret_L/R。
  - `B05_CorePetal`：核心护盾花瓣(四分之一圆环，r 0.04–0.25，z 0.12–0.16)，原点 = 核心中心，占 +X+Y 象限；绕 Z 转 0/90/180/270° 得到四片。`Plate`、`Break1`(内瓦)、`Break2`(外瓦)、`Scar1/2`。
  - `X20_UpgradeCard`：0.10 × 0.13 × 0.004 m 升级卡，原点 = 中心，正面 +Z。`Frame`(青色发光边框 `HF_Emit_Cyan`) + `Back`(下沉 2 mm 的暗色底板)。
- Unity 用的副本在 `Assets/HandFleet/Art/Sectors/Models/`(FBX) 和 `Assets/HandFleet/Art/Sectors/Textures/`(三张天空 + json)。改完脚本重跑后需要手动再复制一次。
- `rebuild_all.py` 没有包含这两个脚本(它写死了 4.3 路径)。

## 没做的事

- 弹形 S01–S12、补给 U01/U02、特效网格 FX01–FX05、道具 X01 还没有接入游戏（游戏里这些仍是运行时画的线条和形状）。
- 没有贴图、没有骨骼和动画；会动的部件只是分好件、放好枢轴。
- 预览图是 Blender Cycles 渲染的，Quest 上的实际观感要进 Unity 后再看。
- 旧的 `ArtSource/HandFleet/Kestrel.blend` 是更新版本的 Blender 存的，4.3 打不开，所以这里的 Kestrel 是按美术圣经重新建的，没有沿用旧文件。
