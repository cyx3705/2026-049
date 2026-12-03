# 凸缘微型、仪表精密与 Magneto STEP 样件

剖切图来自 OCCT 对实际 STEP 的回读。F684 和仪表精密球轴承采用相同绘图尺度，E10 单独缩放。

![三组轴承剖切对照](section-comparison.png)

| 样件 | 孔径 × 主体外径 × 总宽（mm） | 截面特征 |
| --- | --- | --- |
| [F684](F684.step) | 4 × 9 × 2.5 | 一体式外圈凸缘，直径 10.3 mm，厚 0.6 mm |
| [ISO1224-180409](ISO1224-180409.step) | 4 × 9 × 2.5 | 仪表精密组的开式公制球轴承 |
| [E10](E10.step) | 10 × 28 × 8 | 单肩外圈及一侧让位孔，内圈组件沿 +Z 退出 |

三件由 Vulcan 隔离探针装载 Compago 0.1.18 候选生成。STEP AP242 保留套圈、保持架和滚动体的装配层级。E10 和 EN10 共用公称截面，型号和 Class N 外径偏差由回执区分。仪表精密组同时提供圆柱滚子选项。内部轮廓和保持架采用参考几何。[离散规格与目录来源](../../b-Office/现行约定.md#凸缘微型向心球仪表精密与-magneto)

## 重建

```text
compago.bearing.generate type=flanged_miniature_ball bore_mm=4 outside_mm=9 width_mm=2.5 closure=open
compago.bearing.generate type=instrument_precision_ball bore_mm=4 outside_mm=9 width_mm=2.5 closure=open
compago.bearing.generate type=magneto_e bore_mm=10 outside_mm=28 width_mm=8 closure=open
```
