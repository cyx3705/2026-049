# 垫圈 STEP 样件

六个样件由 Vulcan 中的 Compago 0.1.10 生成，并通过 OCCT 回读。尺寸单位为 mm。

| 规格 | 类型 | 标准 | 回读孔径 | 回读外径 | 回读厚度 | 回读总高 | STEP |
| --- | --- | --- | ---: | ---: | ---: | ---: | --- |
| M6 | 平垫 | GB/T 97.1-2002 | 6.4 | 12 | 1.6 | 1.6 | [M6-flat.step](M6-flat.step) |
| M6 | 大平垫 | GB/T 96.1-2002 | 6.4 | 18 | 1.6 | 1.6 | [M6-large.step](M6-large.step) |
| M6 | 开口弹垫 | GB/T 93-2025 | 6.1 | 9.3 | 1.6 | 3.2 | [M6-spring.step](M6-spring.step) |
| M10 | 平垫 | GB/T 97.1-2002 | 10.5 | 20 | 2 | 2 | [M10-flat.step](M10-flat.step) |
| M10 | 大平垫 | GB/T 96.1-2002 | 10.5 | 30 | 2.5 | 2.5 | [M10-large.step](M10-large.step) |
| M10 | 开口弹垫 | GB/T 93-2025 | 10.2 | 15.4 | 2.6 | 5.2 | [M10-spring.step](M10-spring.step) |

弹垫是自由状态的开口螺旋实体，外径由孔径与截面宽度推得。两件弹垫均回读验证了开口和两端的高度差。

## 重建

```text
compago.fastener.washer type=flat nominal_mm=6
compago.fastener.washer type=large nominal_mm=6
compago.fastener.washer type=spring nominal_mm=6
compago.fastener.washer type=flat nominal_mm=10
compago.fastener.washer type=large nominal_mm=10
compago.fastener.washer type=spring nominal_mm=10
```
