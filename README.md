# 2026-049 Compago

Compago 是 OneHistory 的个人代码化零件与结构库，继承 `0000-002-ModuleReady`。C# 保存零件生成和参数化装配规则，OCCT 执行原生 B-rep 几何运算。

现行的 26 类生成指令对应的 C# 零件/装配源码位于 [z-零件库](z-零件库/)。每类模型的 C# 文件定义建模尺寸和方法，规格表也保存在零件库。调试台保存后会单独编译模型并生成新的 STEP。

首版已在 [TwinBearingSupport.cs](z-零件库/TwinBearingSupport.cs) 验证双列轴承座从 Ø20 / 60 mm 重建到 Ø25 / 84 mm，并以 STEP AP242 保留装配层级和重复实例；现已将轴承座指令全面升级为全系列标准件轴承座。

## 从 Vulcan 生成轴

```text
compago.transmission.shaft segments=20x25,30x50,24:16x20 bore_mm=8 start_chamfer_mm=1 end_chamfer_mm=0.5 keyways=4:14:5:2,42:20:8:3:90 shoulder_fillets=1:1,2:0.6
```

用逗号按顺序添加轴段。`20x25` 表示 Ø20、长 25 mm 的圆柱段，`24:16x20` 表示从 Ø24 渐缩到 Ø16、长 20 mm 的锥段。相邻段直径不同会形成台阶，插入一小段较细的圆柱可形成环槽。以上示例生成长 95 mm、通孔 Ø8 的空心轴，两端倒角分别为 1 mm 和 0.5 mm。

`keyways` 按 `起点Z:总长:宽:深[:周向角度]` 逐槽填写。示例的第二个槽从 Z=42 mm 开始，长 20、宽 8、深 3 mm，位于 90° 方向。角度从 +X 向 +Y 增大，默认 0°。`shoulder_fillets` 按 `段号:半径` 指定该段与下一段之间的轴肩根部圆角。`1:1,2:0.6` 分别在前两个轴肩设置 R1 和 R0.6。

只填 `segments=20x80` 可生成 Ø20、长 80 mm 的实心直轴。也可以在本机模型调试台的「传动件 → 轴」里修改参数并预览三维模型。[轴段与验收](b-Office/现行约定.md#自定义轴)

## 从 Vulcan 生成轴承座

```text
compago.support.twin_bearing model=UCP205 include_bearing=true end_cover=none
compago.support.twin_bearing model=SN506 include_bearing=true end_cover=closed
compago.support.twin_bearing model=BK12 include_bearing=true
```

依据 GB/T 7810-2017（带座外球面球轴承 `UCP201`–`215`、`UCPA201`–`210`、`UCF201`–`215`、`UCFL201`–`215`、`UCFC201`–`215`、`UCT201`–`215`）、GB/T 7813-2008（剖分式立式轴承座 `SN505`–`518`）与 JIS B 1192 / FA 丝杠支撑座标准（`BK`/`BF10`–`40`、`EK`/`EF06`–`20`、`FK`/`FF08`–`30`）生成共 13 个系列、144 个型号的标准轴承座 STEP AP242 装配体。支持 `include_bearing=true|false`（完整组件含内配标准轴承、密封圈、锁紧螺钉/螺母与油嘴 vs 仅座体）及外球面座/剖分座可选防护端盖 `end_cover=none|through|closed`。构建与安装候选包见[现行约定](b-Office/现行约定.md)。

## 从 Vulcan 生成梯形丝杆

```text
compago.transmission.lead_screw diameter_mm=16 pitch_mm=4 length_mm=300 end_style=mounted
```

以上生成单头右旋 Tr16×4 装机丝杆。总长 300 mm，包含固定端轴伸和浮动支撑端。省略 `end_style` 则生成通丝型。加 `starts=2 hand=left` 可生成双头左旋，导程为 8 mm。回执包含 STEP 回读的螺纹尺寸、旋向、倒角和安装轴端尺寸。[规格与验收](b-Office/现行约定.md#梯形丝杆)

```text
compago.transmission.lead_screw_nut outside_mm=26 length_mm=24
```

以上生成配合单头右旋 Tr16×4 丝杆的圆柱螺母，外径和总长可独立调整。梯形丝杆、梯形丝杆螺母、链轮、轴承和轴承座在页面中同属「传动件」。[螺母尺寸与验收](b-Office/现行约定.md#梯形丝杆螺母)

## 从 Vulcan 生成滚子链链轮

```text
compago.transmission.sprocket chain=08B teeth=20 strands=1 hub_type=b bore_mm=20 keyway=true
```

按 GB/T 1243-2006（ISO 606）与三圆弧一直线齿形生成短节距精密滚子链链轮。支持 B 系列 `04B`–`24B` 与 A 系列 `08A`–`24A` 共 15 种链号，齿数 `9`–`120`，可选单/双/三排（`strands`）、平板或单双侧轮毂（`hub_type=a|b|c`）、轴孔 `bore_mm` 及按 GB/T 1095-2003 的平键键槽（`keyway=true`）。回执含分度圆、齿根圆、齿槽底圆、齿顶圆、齿宽、轮毂、轴孔及键槽回读。[规格与验收](b-Office/现行约定.md#滚子链链轮)

## 从 Vulcan 生成滚子链条

```text
compago.transmission.chain chain=08B strands=1 links=12
compago.transmission.chain chain=08B strands=1 path="M 0,-40.43 L 150,-40.43 A 40.43,40.43 0 0 1 150,40.43 L 0,40.43 A 40.43,40.43 0 0 1 0,-40.43 Z"
```

按 GB/T 1243-2006（ISO 606）生成滚子链条 STEP AP242 装配（复用内链板、外链板、套筒、滚子和销轴五个零件定义）。支持 B 系列 `04B`–`24B` 与 A 系列 `08A`–`24A` 共 15 种链号、单/双/三排（`strands`）、节数 `links`，以及可选的二维线条 `path`（支持 `x,y` 点列、JSON 点数组或 SVG `M/L/H/V/A/Q/C/Z` 路径）与 `closed=auto|true|false`；链节严格按国标节距 `p` 沿给定二维线条连续排布或闭环。

## 从 Vulcan 生成带轮

```text
compago.transmission.pulley section=SPA diameter_mm=125 grooves=2 structure=auto hub_type=c keyway=true
```

依据 GB/T 13575.1（普通 V 带 `Y`/`Z`/`A`/`B`/`C`/`D`/`E`、窄 V 带 `SPZ`/`SPA`/`SPB`/`SPC`）、GB/T 16588（多楔带 `PH`/`PJ`/`PK`/`PL`/`PM`）、GB/T 11358（平带 `FLAT`，支持轮冠凸度）与工业圆带 U 型槽（`R3`–`R12`）生成非同步带类带轮 STEP（不含同步带轮）。支持 `solid`/`web`/`holed`/`spoked` 四种轮体结构（或 `auto` 自动选型）、`a`/`b`/`c` 三种轮毂及可选 GB/T 1095-2003 平键键槽。

## 从 Vulcan 生成配套传动带

```text
compago.transmission.belt section=SPA length_mm=800 grooves=2 pulley_diameter_mm=125
compago.transmission.belt section=PK grooves=6 path="M 0,-40 L 150,-40 A 40,40 0 0 1 150,40 L 0,40 A 40,40 0 0 1 0,-40 Z"
compago.transmission.belt section=FLAT length_mm=200 width_mm=28 thickness_mm=3 closed=false
```

传动带与带轮共用 24 种槽型规格。普通 V 带、窄 V 带和圆带每槽生成一根，多个带体以 STEP 装配导出。多楔带每槽生成一楔，共用一条带背。无路径时默认生成环形带，指定 `closed=false` 则生成直带。可用点列、JSON 或 SVG 指定带的二维基准线。[参数与验收](b-Office/现行约定.md#带轮配套传动带)

## 从 Vulcan 生成同步轮与同步带

```text
compago.transmission.timing_pulley section=5M teeth=24 width_mm=15 flange=auto structure=auto hub_type=b keyway=true
compago.transmission.timing_belt section=5M teeth=60 width_mm=15
compago.transmission.timing_belt section=5M width_mm=15 path="M 0,-30 L 150,-30 A 30,30 0 0 1 150,30 L 0,30 A 30,30 0 0 1 0,-30 Z"
```

依据 GB/T 11361-2018 / GB/T 11616-2013（英制梯形齿 `MXL`/`XXL`/`XL`/`L`/`H`/`XH`/`XXH`）、GB/T 24619-2021（圆弧齿 HTD `3M`/`5M`/`8M`/`14M`/`20M`）与 GB/T 13487-2025 / ISO 17396（公制梯形齿 `T2.5`/`T5`/`T10`/`T20`/`AT5`/`AT10`/`AT20`）生成同步轮和同步带 STEP。同步轮支持双/单/无挡边法兰（`flange=auto|double|single|none`）、四类轮体结构、`a`/`b`/`c` 轮毂、GB/T 6403.4-2008 倒角及 GB/T 1095-2003 键槽；同步带支持闭环环形带、直线开口带及按可选二维线条 `path` 连续排布。

## 从 Vulcan 生成联轴器

```text
compago.transmission.coupling model=LM85 bore1_mm=20 bore2_mm=25 bore_type=Y keyway=true
compago.transmission.coupling model=GYS5 bore1_mm=35 bore2_mm=40 bore_type=Y keyway=true
```

依据国家与机械行业标准生成可采购的标准联轴器 STEP AP242 装配体（共 36 个规格型号）：GB/T 5272-2017 梅花形弹性联轴器（`LM50`–`LM200`）、GB/T 5843-2003 凸缘联轴器与对中榫凸缘联轴器（`GY1`–`GY8` / `GYS1`–`GYS8`）、GB/T 4323-2017 弹性套柱销联轴器（`LT1`–`LT8`）、GB/T 5014-2003 弹性柱销联轴器（`LX1`–`LX6`）及 JB/T 9147-1999 膜片联轴器（`JMI1`–`JMI6`）。主从动端轴孔可独立指定或默认优选，长度系列按 GB/T 3852-2017（`Y` 长圆柱孔 / `J` 短圆柱孔），可选 GB/T 1095-2003 平键键槽与 GB/T 6403.4-2008 装配倒角。

## 从 Vulcan 生成齿轮与齿条

```text
compago.transmission.gear type=spur module_mm=2 teeth=24 width_mm=20
compago.transmission.gear type=helical module_mm=2 teeth=24 helix_angle_deg=15 hand=right
compago.transmission.gear type=herringbone module_mm=2.5 teeth=28 helix_angle_deg=25
compago.transmission.gear type=internal module_mm=2 teeth=48
compago.transmission.gear type=bevel module_mm=2.5 teeth=20 mate_teeth=30
compago.transmission.gear type=rack module_mm=2 teeth=12
```

依据 GB/T 1357-2008（标准模数第一、第二系列 `0.5`–`20` mm）、GB/T 1356-2001（20° 压力角标准基本齿条齿廓）与 GB/T 12368-1990 / GB/T 12369-1990（直齿锥齿轮模数与基本齿廓）生成渐开线直齿圆柱齿轮（`spur`）、斜齿圆柱齿轮（`helical`，支持左右旋及螺旋角 `5°`–`35°`）、人字齿轮（`herringbone`，带中心退刀槽）、内齿圈（`internal`）、90° 轴交角直齿锥齿轮（`bevel`）和直齿条（`rack`）。轴装圆柱齿轮支持 `solid`/`web`/`holed`/`spoked` 四类轮体结构、`a`/`b`/`c` 轮毂、变位系数 `profile_shift`、GB/T 6403.4-2008 倒角及 GB/T 1095-2003 平键键槽。

## 从 Vulcan 生成轴承

```text
compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield
compago.bearing.generate type=angular_contact_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=cylindrical_roller bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=tapered_roller bore_mm=25 outside_mm=52 width_mm=16.25 closure=open
compago.bearing.generate type=thrust_ball bore_mm=25 outside_mm=42 width_mm=11 closure=open
compago.bearing.generate type=needle_roller bore_mm=25 outside_mm=42 width_mm=17 closure=open
compago.bearing.generate type=needle_roller_rna bore_mm=25 outside_mm=37 width_mm=17 closure=open
compago.bearing.generate type=needle_roller_hk bore_mm=25 outside_mm=32 width_mm=12 closure=open
compago.bearing.generate type=needle_roller_k bore_mm=25 outside_mm=30 width_mm=17 closure=open
compago.bearing.generate type=self_aligning_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=spherical_roller bore_mm=25 outside_mm=52 width_mm=18 closure=open
compago.bearing.generate type=double_row_angular_contact_ball bore_mm=25 outside_mm=52 width_mm=20.6 closure=open
compago.bearing.generate type=thrust_cylindrical_roller bore_mm=25 outside_mm=42 width_mm=11 closure=open
compago.bearing.generate type=thrust_needle_roller bore_mm=25 outside_mm=42 width_mm=4 closure=open
compago.bearing.generate type=thrust_spherical_roller bore_mm=60 outside_mm=130 width_mm=42 closure=open
compago.bearing.generate type=double_row_deep_groove_ball bore_mm=25 outside_mm=52 width_mm=18 closure=open
compago.bearing.generate type=cylindrical_roller_nn bore_mm=100 outside_mm=140 width_mm=40 closure=open
compago.bearing.generate type=cylindrical_roller_nnu bore_mm=100 outside_mm=140 width_mm=40 closure=open
compago.bearing.generate type=flanged_miniature_ball bore_mm=4 outside_mm=9 width_mm=2.5 closure=open
compago.bearing.generate type=instrument_precision_ball bore_mm=4 outside_mm=9 width_mm=2.5 closure=open
compago.bearing.generate type=instrument_precision_roller bore_mm=4 outside_mm=9 width_mm=2.5 closure=open
compago.bearing.generate type=magneto_e bore_mm=10 outside_mm=28 width_mm=8 closure=open
compago.bearing.generate type=magneto_en bore_mm=10 outside_mm=28 width_mm=8 closure=open
```

`type` 选择截面族。`bore_mm`、`outside_mm`、`width_mm` 分别填写内径、主体外径和装配轴向尺寸，按目录校验组合。深沟球有开式、双面防尘盖、双面密封。其他截面均收录开式。输出为 STEP AP242 装配。[规格表和几何范围](b-Office/现行约定.md#轴承离散规格)

Aurora 的 Compago 只读目录页按分类列出指令、参数和输出。

```text
compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=thin
compago.fastener.nut diameter_mm=0.6 type=micro
compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=flange
```

用 `diameter_mm` 输入公称直径，按需用 `pitch_mm` 指定螺距，省略螺距时选粗牙。`type` 可选普通、薄型、微型、2 型加高、六角法兰面和尼龙锁紧。尼龙锁紧型的本体和尼龙圈一起导出为两实体装配。选项来源与模型范围见[现行约定](b-Office/现行约定.md)。

## 从 Vulcan 生成 Toolbox 平垫圈与锁紧垫圈

```text
compago.fastener.washer type=plain_chamfer_a nominal_mm=10
compago.fastener.washer type=lock_internal_serrated nominal_mm=2.5
compago.fastener.washer type=lock_round_nut nominal_mm=10
```

所有垫圈通过 `type` 选型，尺寸只填 `nominal_mm`，支持 2.5 等小数。只填型式可列出对应公称尺寸。[选型参数](b-Office/现行约定.md#垫圈选型参数) · [17 种型式与 STEP 样件](b-Samples/FlatLockWashers/README.md)

## 从 Vulcan 生成 Toolbox 弹性垫圈

```text
compago.fastener.washer type=wave_spring nominal_mm=8
```

在「紧固件 → 垫圈」选择型式与规格。[七个型式、105 项规格和 STEP 样件](b-Samples/ToolboxSpringWashers/README.md)

## 从 Vulcan 生成挡圈

```text
compago.fastener.ring type=e_ring nominal_mm=2.5
compago.fastener.ring type=shaft_a nominal_mm=6
compago.fastener.ring type=wire_lock nominal_mm=100
```

「紧固件 → 挡圈」收录 GB Toolbox 的 19 种型式与 683 个合法组合。先用 `type` 选型式，再用 `nominal_mm` 选公称尺寸，支持 2.5 等小数。[型式、标准和样件](b-Samples/RingFamilies/README.md)

## 从 Vulcan 生成往复运动密封圈

```text
compago.seal.generate type=FC inner_mm=40 outer_mm=48 groove_length_mm=5
compago.seal.generate type=Y_rod inner_mm=40 outer_mm=50 groove_length_mm=6.3
compago.seal.generate type=S inner_mm=32 outer_mm=40 groove_length_mm=10
```

在 Compago 页选择「密封件」。型式与安装规格共同确定自由状态截面。[七种截面与 STEP 样件](b-Samples/SealFamilies/README.md) · [尺寸依据](b-Office/现行约定.md#往复运动密封圈)

## 从 Vulcan 生成 O 型圈

```text
compago.seal.o_ring series=G inner_mm=25 cross_section_mm=2.65
compago.seal.o_ring series=A inner_mm=16 cross_section_mm=3.55
```

`series` 选择 A 或 G 系列，`inner_mm` 和 `cross_section_mm` 分别输入公称内径和线径。指令位于「密封件」分类，输出自由状态的单实体 STEP AP242 并回读尺寸。[规格与验收](b-Office/现行约定.md#o-型圈离散规格)

## 从 Vulcan 生成螺钉与螺栓

```text
compago.fastener.screw size=M6 length=20 head=cap
compago.fastener.screw size=M6 length=20 head=countersunk
compago.fastener.screw size=M10 length=60 head=hex_bolt
```

`size` 是标准公称直径，`length` 是公称长度选项（mm），`head` 选择圆柱头、沉头、平圆头、全牙六角头、半牙六角头或六角法兰头。长度随头型和直径查表。沉头量总长，其余从头底量至杆端。各头型的标准、收录范围和几何简化见[现行约定](b-Office/现行约定.md)。

## 从 Vulcan 生成垫圈

```text
compago.fastener.washer type=flat nominal_mm=8
compago.fastener.washer type=large nominal_mm=8
compago.fastener.washer type=spring nominal_mm=8
```

`size` 选择配套螺栓的公称规格，`type` 选择平垫、大平垫或开口弹垫。各型的尺寸依据和弹垫自由状态约定见[现行约定](b-Office/现行约定.md)。

## 从 Vulcan 生成键与销

```text
compago.fastener.key type=parallel_a width_mm=8 height_mm=7 length=40
compago.fastener.key type=spline teeth=6 minor_diameter_mm=23 major_diameter_mm=26 width_mm=6 length=30
compago.fastener.key type=woodruff width_mm=4 height_mm=7.5 arc_diameter_mm=19
compago.fastener.pin type=cylindrical size=6 length=30
```

两条指令覆盖 SOLIDWORKS 2025 GB 库「键和销」的十个目录。矩形外花键分别填写齿数、小径、大径和单齿宽度，再选齿长。半月形键和切向键由规格确定全部尺寸。型式、标准版本、长度基准及几何简化见[键销规格约定](b-Office/现行约定.md#键与销离散规格)，样件按型式列在[STEP 回读索引](b-Samples/KeyPinFamilies/README.md)。

## 从 Vulcan 生成铝型材

```text
compago.profile.aluminum section=gb_4040 length_mm=300
compago.profile.aluminum section=eu_j4040ge length_mm=300
compago.profile.aluminum section=gb_2020 length_mm=80
compago.profile.aluminum section=eu_4080 length_mm=80
compago.profile.aluminum section=eu_80160 length_mm=300
```

`section` 从 44 款商品截面中选择，`length_mm` 决定垂直下料长度。各型号由 C# 建模方法生成单实体 STEP AP242，并回读槽喉、轴向孔和截面积。[铝型材建模方法](z-零件库/ProfileAluminum.cs) · [型号与图纸来源](b-Office/现行约定.md#工业铝型材截面)

## 从 Vulcan 生成型材角码

```text
compago.profile.bracket model=TPFE-408-4040
compago.profile.bracket model=TPFE-408-4040 hardware=eu
```

`model` 选择完整厂家型号。可选 `hardware=gb` 或 `hardware=eu`，按角码适用槽系为每个安装孔放置一颗螺丝和一个 T 型螺母，生成 STEP AP242 装配。省略 `hardware` 时生成单件角码。回执包含两腿安装尺寸、孔位和槽型，`step_path` 可交给四视图渲染器。[角码目录与图纸来源](b-Office/现行约定.md#型材角码)

## 从 Vulcan 生成型材 T 型螺母

```text
compago.profile.t_nut type=gb series=30 thread_mm=5
compago.profile.t_nut type=eu series=40 slot_mm=8 thread_mm=6
compago.profile.t_nut type=eu series=40 slot_mm=10 thread_mm=8
```

选型参数分别是配套型材类别、型材系列、公称螺纹直径。同一类别和系列只有一种槽宽时可省略 `slot_mm`。回执包含 STEP、配套槽系、螺距及实测外包尺寸。[槽系与螺纹规格表](b-Office/现行约定.md#型材-t-型螺母)

## 从 Vulcan 生成型材地脚

```text
compago.profile.leveling_foot base_diameter_mm=60 thread_mm=12 thread_length_mm=68
```

输入底盘直径、公制螺纹直径和螺纹段长度，输出圆盘万向地脚 STEP AP242。装配含底盘、防滑垫、球头螺杆和锁紧螺母。实际安装端按端板或螺纹嵌件的螺纹选型。[地脚规格和图纸](b-Office/现行约定.md#型材地脚)

## 从 Vulcan 生成型材机台

```text
compago.profile.machine_frame length_mm=2100 width_mm=850 height_mm=900 mode=fixed_bay
compago.profile.machine_frame length_mm=2100 width_mm=850 height_mm=900 mode=proportional tabletop_screw_head=cap
```

外包长宽高以毫米输入，两种模式都自动加一块外沿齐平的 12 mm 桌板。每根立柱正上方有一个紧固点，`tabletop_screw_head` 默认是 `countersunk`，用 M8×25 锥形沉头螺钉。选 `cap` 时用 M8×16 圆柱头螺钉及平底沉孔。两种螺钉头顶均比桌面低 1 mm。总高量到桌板上表面。每条纵向格线两侧各设一条立柱和一个调平脚，上下两层纵横梁每个端头均带角码及紧固件。定格长默认按 800 mm 排格，定比例默认用横向柱距的 1.5 倍作为目标格长再等分。示例分别生成 8 脚和 6 脚。STEP 回执带桌板及孔尺寸、脚位、实际格距、紧固件数量和型材下料表。[机台尺寸规则](b-Office/现行约定.md#型材机台)

## 渲染标件三视图和轴测图

```text
compago.render.views step_path="C:/models/part.step"
```

接受 Compago 导出的 STEP，也可传入其他 CAD 导出的 STEP。四视图自动标出毫米坐标刻度和外包尺寸，回执同时提供数值。支持视觉的 AI 客户端可接入本地 MCP 工具 `compago_render_views`，直接接收合图。[刻度、尺寸、MCP 配置和验证](b-Office/现行约定.md#标件四视图渲染)

## 本机模型调试台

```powershell
pwsh -NoProfile -File ./b-Code/Compago/eng/Start-CompagoWorkbench.ps1 -OcctSdkRoot ./build/compago/sdk
```

在 Visual Studio Developer PowerShell 中启动后，打开 [本机模型调试台](http://127.0.0.1:8765/)。按类别和指令选择样件，上方自动预览，下方编辑对应的 C# 模型源码。三维模型支持拖动和滚轮缩放。参数改动、自动保存和外部 IDE 保存都会刷新预览。[调试台启动与验收](b-Office/现行约定.md#本机模型调试台)

## 项目入口

| 入口 | 内容 |
| --- | --- |
| [项目清单](project.manifest.json) | 模板来源、049 身份、活动目录和验证命令 |
| [AI 工作合同](AGENTS.md) | 冷启动读取顺序和修改边界 |
| [现行约定](b-Office/现行约定.md) | 长期设计共识、生成器构建及验收、原 C++ 验证方法 |
| [代码组件](b-Code/README.md) | 宿主适配器、C# 生成器和原验证工程 |
| [首版回读报告](b-Samples/CompagoV1/verification.txt) | 两套参数、实体尺寸和 STEP 装配位姿 |
| [螺母 STEP 样件](b-Samples/NutFamilies/README.md) | 加高、法兰和尼龙锁紧三类的 M10 粗牙与细牙 |
| [螺钉与螺栓 STEP 样件](b-Samples/ScrewFamilies/README.md) | 六类头型和 M1.6 小规格样件 |
| [垫圈 STEP 样件](b-Samples/WasherFamilies/README.md) | M6 和 M10 的平垫、大平垫和开口弹垫 |
| [轴承 STEP 样件](b-Samples/BearingFamilies/README.md) | 6205、7205 和 NU 205 同尺寸截面对照，以及其他深沟球样件 |
| [圆锥滚子、推力球和滚针 STEP 样件](b-Samples/BearingTaperThrustNeedle/README.md) | 30205、51105 和 NA 4905，各为 25 mm 孔径 |
| [向心滚针轴承 STEP 样件](b-Samples/BearingRadialNeedle/README.md) | RNA、HK、K 以 25 mm 滚针内切圆和 NA 4904 对照剖切 |
| [调心球、调心滚子和双列角接触球 STEP 样件](b-Samples/BearingDoubleRow/README.md) | 1205 ETN9、22205 E 和 3205 A 的同孔径剖切对照 |
| [三种推力滚子轴承 STEP 样件](b-Samples/BearingThrustRollers/README.md) | 81105 TN、AXK 2542 配双 AS 和 29412 E 的剖切对照 |
| [双列向心球及 NN、NNU STEP 样件](b-Samples/BearingDoubleRowRadial/README.md) | 4205 ATN9、NN4920、NNU4920 与挡边剖切对照 |
| [凸缘微型、仪表精密及 Magneto STEP 样件](b-Samples/BearingMiniatureInstrumentMagneto/README.md) | F684、公制仪表球和 E10 的剖切对照 |

## 验证模块基线

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\b-Code\Test-ProjectContract.ps1 -Instantiation
dotnet run --project .\b-Code\Compago.Tests\Compago.Tests.csproj -c Release -p:NuGetAudit=false
```

模块探针在临时目录验证生成指令、只读页面协议与分类取数。生成器的独立验证步骤和 NuGet 消费设计见现行约定。

## 保留内容

### logo与作者

- 作者：pinavia
- ![logo](./Logo.png)

### 学习许可与权利保留

- 本项目允许个人、学校和研究者进行非商业性的学习、研究和引用。
- 未经著作权人书面许可，不得将项目内容用于商业开发、产品制造、商业服务、商业宣传、投标交付、毕业设计成品交付或再授权。
- 不得删除作者、来源、版本历史和第三方许可证声明，不得将本项目或其衍生成果宣称为与作者无关的原创项目。
- 软件源码适用 [PolyForm Noncommercial 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0/)；机械模型、PCB、原理图、图片、文档、Unity 工程和其他非软件资料适用 [CC BY-NC-ND 4.0](https://creativecommons.org/licenses/by-nc-nd/4.0/)。
- SE、SW、STEP/STP 及其他三维模型仅允许个人或学校进行非商业学习、评审和研究；未经著作权人书面许可，不得用于加工、打样、制造、销售、量产、投标、产品交付、商业宣传、改作或再授权。
- 第三方组件、模板、元件库、外购件模型和工具仍受其原始许可证约束；本声明不扩大作者对第三方内容的权利。

商业使用、产品化、公司内部长期使用、转让或排他性授权需另行取得著作权人的书面许可。
