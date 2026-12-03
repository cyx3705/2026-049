# 向心滚针轴承 STEP 样件

剖切图由 OCCT 从实际 STEP 读取，四件采用相同绘图尺度。参照件 NA 4904 的内圈安装孔为 20 mm，内圈公称滚道直径为 25 mm。三款新样件的滚针内切圆 Fw 同为 25 mm。

![NA、RNA、HK 和 K 向心滚针轴承剖切对照](section-comparison.png)

| 样件 | 指令规格（mm） | 装入后的滚道 |
| --- | --- | --- |
| [RNA 4904](RNA-4904.step) | 25 × 37 × 17 | 轴提供内侧，机加工外圈提供外侧 |
| [HK 2512](HK-2512.step) | 25 × 32 × 12 | 轴提供内侧，薄壁冲压外圈提供外侧 |
| [K 25X30X17](K-25X30X17.step) | 25 × 30 × 17 | 轴和座孔分别提供内外侧 |

三件由 Vulcan 隔离候选导出。STEP AP242 保留保持架、共享滚针定义和各滚针实例，RNA 和 HK 各带独立的外圈零件。内部滚道、滚针及保持架采用参考几何。[离散规格与目录来源](../../b-Office/现行约定.md#向心滚针-rnahk-和-k)

## 重建

```text
compago.bearing.generate type=needle_roller_rna bore_mm=25 outside_mm=37 width_mm=17 closure=open
compago.bearing.generate type=needle_roller_hk bore_mm=25 outside_mm=32 width_mm=12 closure=open
compago.bearing.generate type=needle_roller_k bore_mm=25 outside_mm=30 width_mm=17 closure=open
```
