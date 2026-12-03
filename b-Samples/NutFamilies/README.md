# M10 螺母 STEP 样件

六个样件由 Vulcan 中的 Compago 0.1.8 生成，并通过 OCCT 回读。尺寸单位为 mm。

| 类型 | 螺距 | 标准 | 回读高度 | 回读对边 | STEP |
| --- | --- | --- | ---: | ---: | --- |
| 2 型加高 | 粗牙 1.5 | GB/T 6175-2016 | 9.3 | 16 | [M10x1.5-high.step](M10x1.5-high.step) |
| 2 型加高 | 细牙 1.25 | GB/T 6176-2016 | 9.3 | 16 | [M10x1.25-high.step](M10x1.25-high.step) |
| 六角法兰 | 粗牙 1.5 | GB/T 6177.1-2016 | 10 | 15 | [M10x1.5-flange.step](M10x1.5-flange.step) |
| 六角法兰 | 细牙 1.25 | GB/T 6177.2-2016 | 10 | 15 | [M10x1.25-flange.step](M10x1.25-flange.step) |
| 尼龙锁紧 | 粗牙 1.5 | GB/T 889.1-2015 | 11.9 | 16 | [M10x1.5-nylon.step](M10x1.5-nylon.step) |
| 尼龙锁紧 | 细牙 1.25 | GB/T 889.2-2016 | 11.9 | 16 | [M10x1.25-nylon.step](M10x1.25-nylon.step) |

法兰型实测外径为 21.8 mm。尼龙型的两个子实体为 MetalBody 和 NylonInsert。

内螺纹用公称大径圆柱包络表示。粗牙和细牙保留各自的标准号与螺距标识，表中的同型样件使用相同外形尺寸。

## 重建

```text
compago.fastener.nut diameter_mm=10 type=high
compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=high
compago.fastener.nut diameter_mm=10 type=flange
compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=flange
compago.fastener.nut diameter_mm=10 type=nylon
compago.fastener.nut diameter_mm=10 pitch_mm=1.25 type=nylon
```
