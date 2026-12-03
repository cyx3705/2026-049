# 圆锥滚子、推力球与滚针 STEP 样件

三件均为 25 mm 孔径。沿包含 Z 轴的平面剖切可以对照各自的滚道、保持架和滚动体。

| 样件 | 孔径 × 外径 × 总宽或总高（mm） | 剖面特征 |
| --- | --- | --- |
| [30205](30205.step) | 25 × 52 × 16.25 | 两道锥形滚道，内圈宽 15 mm，外圈宽 13 mm，滚子倾斜排列 |
| [51105](51105.step) | 25 × 42 × 11 | 轴圈与座圈沿轴向相对，座圈孔径 26 mm，滚珠位于两圈之间 |
| [NA 4905](NA-4905.step) | 25 × 42 × 17 | 带内圈，外圈双挡边，滚针平行于 Z 轴 |

三个文件由 Vulcan 隔离探针装载 Compago 0.1.14 候选后生成。OCCT 回读核对安装尺寸、截面及 STEP AP242 装配层级，三件分别有 20、19 和 28 个实体实例。滚动体尺寸、数量和内部轮廓为参考几何。[离散型号与目录来源](../../b-Office/现行约定.md#轴承离散规格)

## 重建

```text
compago.bearing.generate type=tapered_roller bore_mm=25 outside_mm=52 width_mm=16.25 closure=open
compago.bearing.generate type=thrust_ball bore_mm=25 outside_mm=42 width_mm=11 closure=open
compago.bearing.generate type=needle_roller bore_mm=25 outside_mm=42 width_mm=17 closure=open
```
