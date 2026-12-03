# 双列向心球及 NN、NNU STEP 样件

图取自实际 STEP 的 OCCT 回读。NN4920 和 NNU4920 的尺寸和绘图尺度相同，红点标出两端和中央的挡边。4205 ATN9 单独缩放。

![三种双列向心轴承剖切对照](section-comparison.png)

| 样件 | 孔径 × 外径 × 总宽（mm） | 截面特征 |
| --- | --- | --- |
| [4205 ATN9](4205-ATN9.step) | 25 × 52 × 18 | 两列球在内外圈的对置深沟内运行 |
| [NN4920](NN4920.step) | 100 × 140 × 40 | 内圈三挡边，外圈为连续圆柱面 |
| [NNU4920](NNU4920.step) | 100 × 140 × 40 | 外圈三挡边，内圈为连续圆柱面 |

三件由 Vulcan 隔离探针装载 Compago 0.1.17 候选生成。OCCT 回读核对安装尺寸和套圈截面，STEP AP242 保留内、外圈、两件保持架及两列滚动体，依次为 36、76、76 个实体实例。安装尺寸按制造商目录录入，滚动体数量、参考间隙、内部轮廓和保持架采用参考几何。[离散规格与目录来源](../../b-Office/现行约定.md#双列向心球及-nnnnu-双列圆柱滚子)

## 重建

```text
compago.bearing.generate type=double_row_deep_groove_ball bore_mm=25 outside_mm=52 width_mm=18 closure=open
compago.bearing.generate type=cylindrical_roller_nn bore_mm=100 outside_mm=140 width_mm=40 closure=open
compago.bearing.generate type=cylindrical_roller_nnu bore_mm=100 outside_mm=140 width_mm=40 closure=open
```
