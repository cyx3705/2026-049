# 调心球、调心滚子与双列角接触球 STEP 样件

三件的孔径均为 25 mm，外径均为 52 mm。下图的四分之一剖切和轴向半剖取自回读的 STEP 实体。

![双列轴承剖切对照](section-comparison.png)

| 样件 | 孔径 × 外径 × 总宽（mm） | 剖面 |
| --- | --- | --- |
| [1205 ETN9](1205-ETN9.step) | 25 × 52 × 15 | 外圈共用球面，两列球各有一道内圈球沟 |
| [22205 E](22205-E.step) | 25 × 52 × 18 | 外圈共用球面，两列鼓形滚子反向倾斜 |
| [3205 A](3205-A.step) | 25 × 52 × 20.6 | 30° 背对背布置，外圈中央高肩分隔两条滚道 |

由 Vulcan 隔离探针装载 Compago 0.1.15 候选生成。OCCT 回读核对尺寸、两列滚动体、保持架和套圈，三件分别为 43、38 和 35 个实体实例。安装尺寸按 SKF 表录入，内部轮廓、倒角、滚动体及保持架采用参考几何。[离散型号与目录来源](../../b-Office/现行约定.md#调心球调心滚子和双列角接触球)

## 重建

```text
compago.bearing.generate type=self_aligning_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=spherical_roller bore_mm=25 outside_mm=52 width_mm=18 closure=open
compago.bearing.generate type=double_row_angular_contact_ball bore_mm=25 outside_mm=52 width_mm=20.6 closure=open
```
