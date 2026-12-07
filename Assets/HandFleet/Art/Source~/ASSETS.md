# HandFleet 素材清单

由 `scripts/make_asset_table.py` 根据 `manifest.json` 生成，不要手改。尺寸为 Unity 轴向 X × Y × Z（米）。
共 85 个资源，合计 105926 三角面。


## 环境套件 Environment

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `E01_WallPanel` | 824 | 1.210 × 3.000 × 0.190 | Body | Snap_Lamp, Snap_Ruler | HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight | 弧面壁板 22.5°，枢轴=内面底边中点。Unity 摆放: pos=(R·sinθ,0,R·cosθ), yaw=θ, R=3 |
| `E02_ArchBeam` | 416 | 1.133 × 0.284 × 0.361 | Body | — | HF_Alloy, HF_Emit_Warm, HF_Graphite | 承重拱架横梁 22.5° 弧段，枢轴=环心地面。灯面材质槽 HF_Emit_Warm 独立 |
| `E02_ArchFoot_L` | 640 | 0.960 × 2.860 × 0.389 | Body | — | HF_Alloy, HF_Carbon, HF_Graphite, HF_HullLight, HF_Orange | 拱脚(立柱+橙色肘节+斜撑)，枢轴=环心地面，立在壁板接缝前。L/R 镜像，斜撑朝向跨内 |
| `E02_ArchFoot_R` | 640 | 0.960 × 2.860 × 0.389 | Body | — | HF_Alloy, HF_Carbon, HF_Graphite, HF_HullLight, HF_Orange | 拱脚(立柱+橙色肘节+斜撑)，枢轴=环心地面，立在壁板接缝前。L/R 镜像，斜撑朝向跨内 |
| `E03_FloorHub` | 1328 | 1.224 × 0.110 × 1.224 | Body | — | HF_Carbon, HF_Graphite, HF_Hull, HF_HullLight, HF_Orange | 地板中心盘 r=0.6，带飞行台底座插槽 |
| `E03_FloorRail` | 352 | 1.058 × 0.961 × 0.135 | Body | — | HF_Graphite, HF_Orange | 拓展: 护栏 22.5° 弧段(橙色扶手)，枢轴=环心，立在外平板 r=2.62 |
| `E03_FloorSector` | 1068 | 1.210 × 0.105 × 2.511 | Body, Inner | — | HF_Carbon, HF_Graphite, HF_Hull, HF_HullDark, HF_Orange | 扇形地板 22.5°，枢轴=环心，顶面 z=0。Inner=内平板(r<1.465，起飞时随玩家留下)；Body=格栅带(r 1.48–2.35) + 橙色环线 + 外平板 |
| `E04_ServiceDoor` | 1608 | 1.210 × 3.000 × 0.260 | Body, Door_Leaf_L, Door_Leaf_R | Snap_Lamp | HF_Alloy, HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Amber, HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight, HF_Orange | 检修门模块，替换一个壁板位，枢轴同 E01。净宽 0.85 高 2.0。Door_Leaf_L/R 可沿 X 外滑 0.42 m 开门 |
| `E05_ScoreWindow` | 1296 | 1.210 × 3.000 × 0.324 | Body, Glass, RecessBox, ScorePlane | Score_Anchor | HF_Carbon, HF_Emit_Cyan, HF_Glass, HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight | 观察窗/计分窗模块，替换一个壁板位，枢轴同 E01。净宽 0.95 高 0.45，窗心高 2.12。ScorePlane 为数字平面 |
| `E06_RulerStrip` | 316 | 0.075 × 1.600 × 0.035 | Body, Marks | — | HF_Emit_Cyan, HF_Graphite, HF_HullLight | 距离标尺 1.6 m，枢轴=背面底端，贴在壁板接缝。Marks(刻度+端灯)独立网格可降亮 |
| `E06_ServiceLamp` | 372 | 0.110 × 0.190 × 0.086 | Body | — | HF_Alloy, HF_Emit_Amber, HF_Graphite | 琥珀检修灯(带护笼)，枢轴=背面中心，只靠边使用 |
| `E06_SignalLampHead` | 208 | 0.025 × 0.025 × 0.019 | Body | — | HF_Alloy, HF_Emit_Cyan, HF_Graphite | 信号灯头 直径 0.025 m，枢轴=背面中心，GPU 实例化 |
| `E07_CeilingCap` | 1417 | 1.480 × 0.297 × 1.480 | Body | KeyLight | HF_Alloy, HF_Carbon, HF_Emit_Warm, HF_Graphite, HF_Hull | 顶盖中心盘 + 宽暖主灯环(灯面槽 HF_Emit_Warm)，枢轴=环心地面 |
| `E07_CeilingPetal` | 525 | 1.210 × 0.720 × 3.100 | Petal | — | HF_Alloy, HF_Emit_Amber, HF_Emit_Warm, HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight | 可开合顶盖瓣: 顶盖扇板 + 中心盖楔形 + 外侧屋面板/航行灯。Petal 枢轴=墙顶铰点(0, 2.98, 3.03)，绕本地 X 轴转动即向上向外打开；16 瓣替代 E07_CeilingSector + E07_CeilingCap |
| `E07_CeilingSector` | 298 | 1.210 × 0.680 × 2.413 | Body | — | HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight | 顶盖扇板 22.5°，枢轴=环心地面(顶盖在 z 2.88–3.56)。外侧折边压住墙顶接缝 |
| `E08_WallPanel_Service` | 1700 | 1.210 × 3.000 × 0.190 | Body | — | HF_Carbon, HF_Emit_Amber, HF_Graphite, HF_Hull, HF_HullDark, HF_HullLight, HF_Orange | 拓展: 检修壁板(百叶通风口+接线盒+线管)，只放在两侧/身后 |
| `E09_HullRim` | 3648 | 6.580 × 3.230 × 6.580 | Body | — | HF_Emit_Amber, HF_Emit_Cyan, HF_Graphite, HF_Hull, HF_HullLight | 舱环外壳(r 3.10–3.27)，顶唇 + 外接缝 + 琥珀航行灯 + 青色低灯，枢轴=环心地面。太空里俯看站顶时用 |
| `E11_LiftColumn` | 8320 | 2.956 × 2.200 × 2.956 | Collar, Stage 0, Stage 1, Stage 2, Stage 3 | — | HF_Emit_Amber, HF_Emit_Warm, HF_Graphite, HF_Hull, HF_HullLight, HF_Orange | 升降柱: Collar 固定在内地板下沿(r 1.20–1.465)；Stage 0–3 伸缩筒各长 2 m，枢轴=筒顶(z -0.30)，起飞时按下沉距离依次下移 |

## 玩家机 Player

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `P01_Kestrel` | 6252 | 0.151 × 0.076 × 0.241 | Core, Cowl_L, Cowl_R, F0, F1, F2, F3, F4, Frame, Spine_L, Spine_R | Dock, Engine, Engine_L, Engine_R, Muzzle | HF_Alloy, HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Cyan, HF_Emit_Engine, HF_Graphite, HF_Orange, HF_OrangeDark | 玩家机总成。原点=命中核心球心；全长 0.24 翼展 0.15；F0–F4 为手指驱动导流片(枢轴=铰点) |
| `P02_Core` | 960 | 0.040 × 0.040 × 0.040 | Core | — | HF_Emit_Cyan | 判定核心球 直径 0.04，独立发光材质，不随闪烁放大 |

## 飞行甲板 Flight deck

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `D00_FlightDeck` | 3300 | 0.297 × 0.208 × 0.210 | Cradle, Drawer, GuideLight_L, GuideLight_R, Key_Menu, Key_Settings, LaunchArrow, Readout_Best, Readout_Power, Shell, SliderKnob, StatusLed, WindowCover | Dock, Panel_Center | HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Cyan, HF_Glass, HF_Graphite, HF_Hull, HF_Orange | 飞行台整件(D01–D04 同一层级)。活动件: Key_Settings / Key_Menu / Drawer / SliderKnob / GuideLight_L/R / LaunchArrow / StatusLed / WindowCover |
| `D01_Cradle` | 948 | 0.122 × 0.052 × 0.149 | Cradle | Dock | HF_Bone, HF_Carbon, HF_Graphite, HF_Orange | 双轨托座。原点=停泊飞船原点(核心球心)。橙色 V 形托面贴合两侧尾舱，中部下挖 |
| `D02_ConsoleShell` | 1404 | 0.297 × 0.208 × 0.198 | Readout_Best, Readout_Power, Shell, StatusLed | Panel_Center | HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Cyan, HF_Graphite, HF_Hull | 飞行台外壳(底座+斜面仪表台)。Readout_Best / Readout_Power 为两个数字窗平面，StatusLed 独立；背部有维护盖 |
| `D03_Drawer` | 432 | 0.080 × 0.028 × 0.102 | Drawer | — | HF_Bone, HF_Carbon, HF_Emit_Cyan, HF_Graphite, HF_Orange | 设置抽屉，枢轴=闭合时面板中心，沿 -Y 拉出最多 0.07 m。内有音量滑轨与两个开关位 |
| `D03_KeyCap` | 120 | 0.035 × 0.021 × 0.011 | KeyCap | — | HF_Bone, HF_Graphite | 共用键帽 35.5×21.5 mm，枢轴=底面中心，沿 -Y 按下 2 mm；橙色键换材质 HF_Orange |
| `D03_SliderKnob` | 72 | 0.010 × 0.007 × 0.012 | SliderKnob | — | HF_Graphite, HF_Orange | 音量滑钮，枢轴=滑轨中心，沿 X ±0.025 m 移动 |
| `D04_GuideLight` | 44 | 0.002 × 0.006 × 0.084 | GuideLight | — | HF_Emit_Cyan | 托槽导光条 84 mm，枢轴=中心；左右各一条，嵌在托槽外侧槽内 |
| `D04_LaunchArrow` | 40 | 0.044 × 0.002 × 0.048 | LaunchArrow | — | HF_Emit_Cyan | 启动箭头(双折线)，独立网格，平放，指向 +Z(机身) |
| `D04_WindowCover` | 76 | 0.091 × 0.033 × 0.025 | WindowCover | — | HF_Glass, HF_Graphite | 仪表窗烟色罩(含石墨边框)，位置已对齐 D02 斜面 |
| `D05_Pedestal` | 912 | 0.453 × 0.921 × 0.453 | Pedestal_Base, Pedestal_Column, Pedestal_Head | Floor | HF_Bone, HF_Graphite, HF_Hull, HF_Orange | 拓展: 落地底座。原点=停泊点；默认停泊点离地 1.05 m。Pedestal_Column 枢轴在顶端，可沿 Y 缩放适配高度 |

## 目标舰队 Fleet

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `F01_Sentry` | 832 | 0.142 × 0.070 × 0.076 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Chassis, Jaw | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.12 m。哨兵 首现01。Jaw 下移 4 mm = 横缝张开；Armor 4/5 为左右颊甲 |
| `F02_Tumbler` | 3168 | 0.176 × 0.158 × 0.158 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。翻滚方靶 首现02。绕 X 轴按 90° 翻转；Armor 1 为带方口的正面板，Armor 2/3/4 为顶/背/底方形印模板，Armor 5/6 为围住侧面滚轴大圆盖的侧板 |
| `F03_Follower` | 440 | 0.092 × 0.030 × 0.105 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.08 m。追击蜂 首现03。Armor 1 尖鼻、Armor 2/3 左右双钩、Armor 4 细长尾段、Armor 5 下颏板；击毁时这些零件向后甩 |
| `F04_Skipper` | 2532 | 0.159 × 0.107 × 0.196 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。跳针机 首现03。圆口偏低偏心；Armor 5/6/7 为由前到后逐级升高、逐级变小的三级背脊（对应 Skip 弹的三枚尾点），Armor 8 为左舷吊舱壳 |
| `F05_Sniper` | 1648 | 0.120 × 0.088 × 0.191 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.12 m。长镜狙击机 首现04。长光筒穿过短环座并与细弹同轴，筒口单一小亮点提示蓄势；Armor 5/6 为后掠侧翼，Armor 7/8 为背鳍与腹鳍 |
| `F06_Needle` | 2708 | 0.114 × 0.114 × 0.238 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Chassis, Guard_B, Guard_T, Needle | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。针刺机 首现06。Needle 为中央注射针(沿Y轴伸缩，玫红针尖在轴心)；Guard_T/Guard_B 为上下两片叉形护片，枢轴在尾端铰链；Armor 1/2 为左右颊甲，Armor 3 为尾罩，Armor 4-7 为尾翼 |
| `F07_Grenadier` | 3464 | 0.154 × 0.140 × 0.181 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle 1, Muzzle 2, Muzzle 3, Muzzle 4, Muzzle 5, Muzzle 6 | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。散种机 首现07。正面六孔发射盘(Muzzle 1-6 自右上起顺序一孔一个)，中心玫红小灯；Armor 1-3 各包两根发射管，Armor 4 为尾罩，Armor 5-8 为尾翼 |
| `F08_Shutter` | 3812 | 0.166 × 0.166 × 0.184 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis, Leaf 1, Leaf 2, Leaf 3 | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。快门机 首现08。Leaf 1-3 为三片可分离快门叶片(枢轴在各自外缘铰链销)，叶片间保留三条暗缝，中心玫红眼；Armor 1-3 为外缘环甲，Armor 4 为尾罩，Armor 5-8 为尾翼 |
| `F09_Frigate` | 2592 | 0.171 × 0.119 × 0.203 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Chassis, Pod_L, Pod_R | Muzzle 1, Muzzle 2 | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。护卫舰 首现09。Pod_L/Pod_R 为左右短舱外罩(枢轴在桥接关节，沿Y轴后坐)，各带一个圆形玫红炮口(Muzzle 1 左, 2 右)；Armor 1/2 下颚刃，Armor 3/4 外侧裙甲，Armor 5/6 背鳍，Armor 7 桥盖 |
| `F10_Spindle` | 3516 | 0.214 × 0.242 × 0.198 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis, Disc | Muzzle 1, Muzzle 2, Muzzle 3, Muzzle 4, Muzzle 5, Muzzle 6, Muzzle 7 | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。纺锤机 首现10。Disc 绕 Z 轴自转；环盘 8 等分，7 个玫红发射口 (Muzzle 1-7)，正前方 (+Y) 的暗缺口为出口 |
| `F11_Comet` | 1328 | 0.216 × 0.088 × 0.245 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。彗星冲撞机 首现11。Armor 1/2 为上下撞角板（钛合金刃口属于 Chassis），右舷刃口一道斜玫红缝；Armor 4/5 后掠翼，Armor 6/7 立尾 |
| `F12_Battleship` | 2652 | 0.353 × 0.089 × 0.203 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle 1, Muzzle 2, Muzzle 3, Muzzle 4, Muzzle 5, Muzzle 6, Muzzle 7 | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.26 m。战列舰 首现12。炮梁与 7 个竖直炮口 (Muzzle 1-7) 属于 Chassis；Armor 6/7 为两端肩甲，可独立碎裂，不遮挡首尾炮口 |
| `F13_Carrier` | 3512 | 0.458 × 0.265 × 0.280 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle 1, Muzzle 2 | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.36 m。蜂群母舰 首现13。两侧机库舱前开口略朝下，Muzzle 1/2 = 左右舱口（Follower 出生点）；Armor 1-4 舱壳，Armor 5 舰桥顶盖，Armor 8 独眼面板 |
| `F14_Lancer` | 2376 | 0.189 × 0.097 × 0.238 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。长矛机 首现14。两条导轨前伸越出判定球，轨尖外张并留有真实负空间；玫红条在轨尖内侧 (Chassis)。Armor 2/3 导轨护板，Armor 4/5 轨尖，Armor 6/7 肩甲+立鳍 |
| `F15_Bell` | 3796 | 0.169 × 0.139 × 0.194 | Armor 1, Armor 2, Armor 3, Armor 4, Armor 5, Armor 6, Armor 7, Armor 8, Chassis | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose, Titanium | 命中直径 0.18 m。钟罩机 首现15。罩口朝前下 25 度，口内玫红发射器；Armor 1 冠，Armor 2/3 上罩两半，Armor 4-8 五片裙甲，裙缘底部缺一段 (约 80 度) 即断面 |
| `F16_Gatekeeper` | 11260 | 0.522 × 0.518 × 0.460 | Armor 1, Armor 2, Armor 3, Armor 4, Chassis, EmitterRing, FanPorts, GlowCore, Iris 1, Iris 2, Iris 3, Iris 4, Iris 5, Iris 6, Iris 7, Iris 8 | Muzzle | Ceramic, Enamel, EnamelShadow, Gunmetal, HF_Orange, Rose, Titanium | 命中直径 0.48 m。守门者 BOSS 首现16。Armor 1-4 骨白四分外壳 (上-X / 上+X / 下-X / 下+X)，十字槽、活塞与橙色卡箍在 Chassis；Iris 1-8 虹膜瓣 (轴在外缘虹膜环上，闭合时留中缝)；EmitterRing 珠环八位七发一空 (自 -X 端数第 3 位为空)；FanPorts 扇面五路薄缝；GlowCore 发光芯 |

## 补给 Pickups

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `U01_Pickup` | 64 | 0.044 × 0.072 × 0.044 | Body | — | HF_Emit_Lime | 黄绿镂空升级环：两道相交窄菱框，高 72 mm，适配拾取扫掠半径 4 cm；绕 Y(竖轴)自转 |
| `U02_EnergyDrop` | 72 | 0.015 × 0.026 × 0.017 | Body | — | HF_Emit_Cyan, HF_Graphite | 拓展: 能量掉落物(手势战役)，青色六棱晶 + 石墨箍，高 26 mm |

## 弹幕形状 Shots

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `S01_Bolt` | 120 | 0.612 × 0.480 × 2.050 | Body | — | HF_Emit_Cyan | 友方弹 BOLT：青白前芯 + 分叉尾迹 |
| `S02_Pulse` | 80 | 0.951 × 1.000 × 0.970 | Body | — | HF_Emit_Rose | 脉冲 PULSE：哨兵/护卫舰的紧凑弹头 |
| `S03_Dart` | 24 | 0.346 × 0.400 × 2.600 | Body | — | HF_Emit_Rose | 针弹 DART：针刺机与首阶段 Boss |
| `S04_Bead` | 80 | 0.951 × 1.000 × 1.000 | Body | — | HF_Emit_Rose | 珠弹 BEAD：实心珠，编出带缺口的环阵 |
| `S05_Sliver` | 60 | 0.500 × 0.110 × 1.900 | Body | — | HF_Emit_Rose | 薄片 SLIVER：末阶段 Boss 的五路扇片 |
| `S06_Seed` | 100 | 0.951 × 0.820 × 1.570 | Body | — | HF_Emit_Rose | 种弹 SEED：散种机的六枚种形弹头 |
| `S07_Sight` | 44 | 0.394 × 0.440 × 3.607 | Body | — | HF_Emit_Rose | 狙击弹 SIGHT：极细长轴 + 小而亮的弹尖 |
| `S08_Bar` | 44 | 0.300 × 1.000 × 0.360 | Body | — | HF_Emit_Rose | 栅弹 BAR：战列舰七路等向平射 |
| `S09_Skip` | 140 | 0.951 × 1.000 × 2.711 | Body | — | HF_Emit_Rose | 跳点弹 SKIP：主弹后跟三个渐小尾点 |
| `S10_Petal` | 76 | 1.000 × 0.200 × 1.150 | Body | — | HF_Emit_Rose | 瓣弹 PETAL：三枚宽扁花瓣横向散开 |
| `S11_Tile` | 76 | 1.000 × 1.000 × 0.070 | Fill, Frame | — | HF_Emit_Amber, HF_Emit_Rose | 方块脉冲 TILE：Frame=0.72 s 预告框(琥珀)，Fill=0.14 s 脉冲时补的薄面(玫红)。面朝 ±Y |
| `S12_Ring` | 344 | 1.000 × 0.883 × 0.104 | Body | — | HF_Emit_Rose | 开口环 RING：危险在环缘，约 80° 缺口(朝下)与中心可穿；钟罩机 |

## 特效网格 FX

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `FX01_LockFrame` | 100 | 1.000 × 1.000 × 0.059 | AimDot, Corner 1, Corner 2, Corner 3, Corner 4 | — | HF_Emit_Cyan | 青白四角锁定框：单位方框(边长 1)，四角独立可收拢；AimDot=瞄线终点亮点 |
| `FX02_WarpRings` | 816 | 2.000 × 2.000 × 0.020 | Ring_Inner, Ring_Outer | — | HF_Emit_Violet | 紫色跃迁预告：外环(半径 1)收缩、内环扩张、相向运动后相遇；两环独立，面朝 ±Y |
| `FX03_LancerBeam` | 40 | 1.000 × 1.000 × 1.000 | Beam, WarningLine | — | HF_Emit_Amber, HF_Emit_Rose | 长矛机危险束：单位长度(+Y)、直径 1 的八棱柱；WarningLine=琥珀细预告线。原点在起点 |
| `FX04_ArmorShards` | 72 | 0.133 × 0.009 × 0.068 | Shard 1, Shard 2, Shard 3, Shard 4, Shard 5, Shard 6 | — | Enamel, Gunmetal | 击毁碎甲 6 片(通用补充；首选仍是复用真实舰体装甲片)，外搪瓷内枪灰 |
| `FX05_ShieldDome` | 36 | 1.902 × 2.000 × 1.000 | Dome | — | HF_Shield | 拓展: 手势战役护盾罩(手背朝外)。半径 1 的前半球折面壳，单面，需双面/半透明材质 |

## 扩展道具 Props

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `X01_ObservationRoom` | 632 | 1.780 × 1.020 × 1.360 | Body | — | HF_Alloy, HF_Carbon, HF_Emit_Amber, HF_Emit_Cyan, HF_Emit_Warm, HF_Graphite, HF_Hull, HF_Orange | 拓展: 观察窗后的控制室(暖灯+机械臂剪影)。枢轴同 E01；启用时关闭 E05 的 RecessBox |
| `X02_ToolCart` | 1024 | 0.671 × 0.840 × 0.421 | Body | — | HF_Alloy, HF_Bone, HF_Carbon, HF_Graphite, HF_Hull, HF_Orange | 拓展: 检修工具车 0.6×0.42×0.8 |
| `X03_PartsCrate` | 432 | 0.581 × 0.300 × 0.381 | Body | — | HF_Alloy, HF_Bone, HF_Graphite, HF_Hull, HF_Orange | 拓展: 零件箱 0.52×0.38×0.30，可堆叠 |
| `X04_CoolantCanister` | 728 | 0.290 × 0.553 × 0.250 | Body | — | HF_Bone, HF_Carbon, HF_Graphite, HF_Orange | 拓展: 冷却剂罐(骨白+橙箍) 高 0.55，概念图左侧出现过 |
| `X05_Workbench` | 2926 | 1.200 × 1.360 × 0.520 | Body | — | HF_Alloy, HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Engine, HF_Emit_Warm, HF_Graphite, HF_Hull, HF_Orange, HF_OrangeDark | 拓展: 检修工作台 1.2×0.52，台面放着备用尾舱和机脊 |
| `X06_DroneRack` | 880 | 0.360 × 1.800 × 0.400 | Body | Slot 1, Slot 2, Slot 3 | HF_Alloy, HF_Bone, HF_Emit_Amber, HF_Emit_Cyan, HF_Graphite, HF_Orange | 拓展: 靶机挂架(3 个橙色托环，托环内径 15×9 cm 可放停机的哨兵) |
| `X07_CableTray` | 272 | 1.155 × 0.080 × 0.221 | Body | — | HF_Alloy, HF_Carbon, HF_Graphite, HF_Orange | 拓展: 线缆桥架 22.5° 弧段，枢轴=环心地面，贴墙高 2.42 m |
| `X08_WallLocker` | 396 | 0.500 × 1.820 × 0.326 | Body | — | HF_Bone, HF_BoneShade, HF_Carbon, HF_Graphite, HF_Hull, HF_Orange | 拓展: 靠墙储物柜 0.5×0.3×1.84 |
| `X10_Satellite` | 1012 | 1.570 × 0.595 × 0.646 | Body, Wing_L, Wing_R | Light | HF_Alloy, HF_Bone, HF_BoneShade, HF_Carbon, HF_Emit_Cyan, HF_Graphite, HF_Orange, HF_Solar | 轨道防御卫星 翼展 1.54 m。Body 骨白+橙带+青色灯；Wing_L/R 太阳翼(HF_Solar)，枢轴在肩部 x=±0.15，绕本地 X 轴转动。Light=青色灯中心；枢轴=机身中心，灯朝 +Z |
| `X11_WreckPlate` | 540 | 1.143 × 0.853 × 0.215 | Body | — | Enamel, EnamelLight, EnamelShadow, Gunmetal, Rose | 撕裂的敌舰外壳碎片 约 1.1 m：弧形梅紫搪瓷板(外侧朝 +Z)，枪铁撕裂边与内肋，断开的暗玫红灯条(Rose)。枢轴=包围盒中心 |
| `X20_UpgradeCard` | 184 | 0.100 × 0.130 × 0.004 | Back, Frame | — | Gunmetal, HF_Emit_Cyan | 升级卡全息边框 0.10 × 0.13 × 0.004 m：Frame=青色发光细边+四角折角+底部标签(HF_Emit_Cyan)，Back=枪铁暗色底板，正面比边框低 2 mm(文字放在底板前 2 mm 即与边框齐平)。原点=中心，正面朝 +Z |

## 小行星 Asteroids

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `A01_Asteroid_a` | 168 | 1.004 × 0.782 × 0.957 | Body | — | HF_Rock, HF_RockLight | 背景小行星(圆钝块)，约 1.0 m，枢轴=包围盒中心，平直面片着色。HF_Rock + 少量 HF_RockLight 亮面 |
| `A01_Asteroid_b` | 154 | 1.095 × 0.574 × 0.724 | Body | — | HF_Rock, HF_RockLight | 背景小行星(长条块)，约 1.2 m，枢轴=包围盒中心，平直面片着色。HF_Rock + 少量 HF_RockLight 亮面 |
| `A01_Asteroid_c` | 150 | 0.939 × 0.544 × 0.874 | Body | — | HF_Rock, HF_RockLight | 背景小行星(扁平碎片)，约 1.0 m，枢轴=包围盒中心，平直面片着色。HF_Rock + 少量 HF_RockLight 亮面 |
| `A01_Asteroid_d` | 176 | 0.955 × 0.870 × 0.956 | Body | — | HF_Rock, HF_RockLight | 背景小行星(坑洼块)，约 0.9 m，枢轴=包围盒中心，平直面片着色。HF_Rock + 少量 HF_RockLight 亮面 |

## Boss 战舰部件 Boss parts

| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |
|---|---:|---|---|---|---|---|
| `B01_WardenHull` | 3018 | 1.885 × 0.695 × 0.308 | Armor_Pod_L, Armor_Pod_R, Armor_Ring, Armor_Turret_L, Armor_Turret_R, Frame, Lights | Core, Node 1, Node 2, Node 3, Petal 1, Petal 2, Petal 3, Petal 4, Pod_L, Pod_R, Turret_L, Turret_R | Enamel, EnamelLight, EnamelShadow, Gunmetal, HF_Emit_Engine, Rose, Titanium | Boss 战舰外框 v2(可分阶段破坏)：翼展 1.88 m，中心圆孔直径 0.56 m。Frame=始终保留的骨架(枪铁肋/内壳/下颌+橙色余烬灯条)；Armor_Pod_L/R=翼外段装甲，Armor_Turret_L/R=翼内段上部装甲(含炮塔座围壳)，Armor_Ring=中心环外罩，五块装甲各为独立网格，隐藏任意一块都露出骨架；Lights=玫红灯条。原点=核心中心，正面朝 +Z。Core 放核心；Pod_L/R 放 B02；Node 1..3 放 B03；Turret_L/R 放 B04；Petal 1..4=四片 B05 的中心标记 |
| `B02_WeaponPod` | 830 | 0.143 × 0.152 × 0.261 | Barrel, Break1, Break2, Scar1, Scar2, Shell | Muzzle | Ceramic, Gunmetal, HF_Emit_Engine, HF_Orange, Rose, Titanium | Boss 炮舱 长 0.26 m：Shell=陶瓷壳+橙色卡箍(枢轴=舱心)，Barrel=枪铁炮管+玫红炮口(枢轴=炮管根部，可后坐)。Break1/Break2=从壳上切下的两块陶瓷装甲(阶段 1/2 隐藏)，壳体在其下自带暗色凹槽；Scar1/Scar2=凹槽里的橙色发光线圈(对应阶段起显示)。Muzzle=炮口；原点=舱心，挂在 B01 的 Pod_L/Pod_R |
| `B03_ShieldNode` | 310 | 0.080 × 0.080 × 0.057 | Base, Break1, Break2, Glow, Scar1, Scar2 | — | Gunmetal, HF_Emit_Engine, HF_Emit_Violet, Titanium | 护盾发射节点 直径 0.08 m：Base=钛金属底座+三爪，Glow=紫色发光核(HF_Emit_Violet，枢轴=核心)。Break1/Break2=底座盘面的两块扇形壳片，Scar1/Scar2=其下的橙色发光裂纹。原点=底座底面中心，发射方向 +Z，挂在 B01 的 Node 1..3 |
| `B04_Turret` | 384 | 0.140 × 0.112 × 0.151 | Barrel, Base, Break1, Break2, Scar1, Scar2 | Muzzle | Enamel, EnamelLight, EnamelShadow, Gunmetal, HF_Emit_Engine, Rose, Titanium | Boss 双管炮塔 宽 0.14 m：Base=钛转盘+枪铁内体+中脊，Barrel=双六角炮管+玫红炮口(枢轴=炮管根部，可后坐)。Break1/Break2=左/右半搪瓷装甲(阶段 1/2 隐藏)，Scar1/Scar2=内体上的橙色发光裂纹。Muzzle=两炮口之间；原点=底面中心，炮口朝 +Z，挂在 B01 的 Turret_L/Turret_R |
| `B05_CorePetal` | 150 | 0.246 × 0.246 × 0.039 | Break1, Break2, Plate, Scar1, Scar2 | — | Enamel, EnamelLight, Gunmetal, HF_Emit_Engine | 核心护甲瓣(四分之一圆，沿 45° 对角线)：半径 0.04–0.25 m，厚 0.02 m，位于核心中心前方 0.12–0.16 m。Plate=枪铁底板，Break1=内圈搪瓷甲片，Break2=外圈甲片，Scar1/Scar2=底板上的橙色发光裂纹。原点=核心中心：放四份并绕前向轴转 0/90/180/270°，相邻瓣间隙 8 mm |
