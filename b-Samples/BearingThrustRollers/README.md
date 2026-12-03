# 三种推力滚子轴承 STEP 样件

图取自这三件 STEP 的 OCCT 回读。左、中两件同尺度，29412 E 单独缩放。下排标出轴向半剖的比例尺。

![三种推力滚子轴承剖切对照](section-comparison.png)

| 样件 | 孔径 × 外径 × 总高（mm） | 剖面特征 |
| --- | --- | --- |
| [81105 TN](81105-TN.step) | 25 × 42 × 11 | 两道平滚道，圆柱滚子沿径向排列 |
| [AXK 2542 + 双 AS 2542](AXK-2542.step) | 25 × 42 × 4 | 2 mm 保持架组件与两片各 1 mm 的薄垫圈 |
| [29412 E](29412-E.step) | 60 × 130 × 42 | 单列斜置鼓形滚子，座圈为球面滚道 |

三件由 Vulcan 隔离探针装载 Compago 0.1.16 候选生成。STEP AP242 分开保留轴圈、座圈、保持架与滚动体组。回读核对安装尺寸、套圈及滚道轮廓，样件依次为 19、37、23 个实体实例。外形尺寸按 SKF 目录录入，内部几何为参考截面。[离散规格与目录来源](../../b-Office/现行约定.md#推力圆柱滚子推力滚针和推力调心滚子)

## 重建

```text
compago.bearing.generate type=thrust_cylindrical_roller bore_mm=25 outside_mm=42 width_mm=11 closure=open
compago.bearing.generate type=thrust_needle_roller bore_mm=25 outside_mm=42 width_mm=4 closure=open
compago.bearing.generate type=thrust_spherical_roller bore_mm=60 outside_mm=130 width_mm=42 closure=open
```
