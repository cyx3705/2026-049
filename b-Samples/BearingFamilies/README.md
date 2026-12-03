# 轴承 STEP 样件

## 25 × 52 × 15 开式截面对照

三件安装尺寸均为孔径 25、外径 52、总宽 15 mm。沿 XZ 平面剖切可以比较滚道和套圈肩部。

| 型号 | 剖面区别 | STEP |
| --- | --- | --- |
| 6205 | 深沟球，单列钢球与两侧对称的滚道肩部 | [6205.step](6205.step) |
| 7205 BECBP | 单列角接触球，目录接触角 40°，内外圈高肩分居两侧 | [7205-BECBP.step](7205-BECBP.step) |
| NU 205 ECP | 单列圆柱滚子，外圈双挡边、内圈圆柱滚道无挡边 | [NU-205-ECP.step](NU-205-ECP.step) |

7205 和 NU 205 由 Vulcan 中的 Compago 0.1.12 生成并通过 OCCT 回读。内部轮廓、滚动体数量与尺寸以及保持架采用参考几何。

## 单列深沟球样件

下列样件由 Vulcan 中的 Compago 0.1.11 生成，并通过 OCCT 回读。尺寸单位为 mm。

| 型号 | 端部 | 回读孔径 × 外径 × 总宽 | 钢球 | 盖件数 | STEP |
| --- | --- | --- | --- | ---: | --- |
| 6000 | 开式 | 10 × 26 × 8 | 7 颗 × Ø4.762 | 0 | [6000.step](6000.step) |
| 6205 | 开式 | 25 × 52 × 15 | 9 颗 × Ø7.938 | 0 | [6205.step](6205.step) |
| 6205ZZ | 双面金属防尘盖 | 25 × 52 × 15 | 9 颗 × Ø7.938 | 2 | [6205ZZ.step](6205ZZ.step) |
| 6205DDU | 双面橡胶密封圈 | 25 × 52 × 15 | 9 颗 × Ø7.938 | 2 | [6205DDU.step](6205DDU.step) |

STEP AP242 保留内外圈、保持架、滚珠组和盖件的装配层级。滚道、保持架和盖件截面采用参考几何。

## 重建

```text
compago.bearing.generate type=deep_groove_ball bore_mm=10 outside_mm=26 width_mm=8 closure=open
compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=shield
compago.bearing.generate type=deep_groove_ball bore_mm=25 outside_mm=52 width_mm=15 closure=seal
compago.bearing.generate type=angular_contact_ball bore_mm=25 outside_mm=52 width_mm=15 closure=open
compago.bearing.generate type=cylindrical_roller bore_mm=25 outside_mm=52 width_mm=15 closure=open
```
