# 螺钉与螺栓 STEP 样件

七个样件由 Vulcan 中的 Compago 0.1.9 生成，并通过 OCCT 回读。尺寸单位为 mm。

| 头型 | 规格 | 标准 | 回读总长 | STEP |
| --- | --- | --- | ---: | --- |
| 内六角圆柱头 | M6×20 | ISO 4762:2004 | 26 | [M6x20-cap.step](M6x20-cap.step) |
| 内六角沉头 | M6×20 | ISO 10642:2026 | 20 | [M6x20-countersunk.step](M6x20-countersunk.step) |
| 内六角平圆头 | M6×20 | ISO 7380-1:2022 | 23.3 | [M6x20-round.step](M6x20-round.step) |
| 六角头全牙 | M10×35 | ISO 4017:2022 | 41.4 | [M10x35-hex.step](M10x35-hex.step) |
| 六角头半牙 | M10×60 | ISO 4014:2022 | 66.4 | [M10x60-hex_bolt.step](M10x60-hex_bolt.step) |
| 六角法兰头 | M10×60 | ISO 4162:2012 | 69.7 | [M10x60-hex_flange.step](M10x60-hex_flange.step) |
| 内六角圆柱头 | M1.6×2.5 | ISO 4762:2004 | 4.1 | [M1.6x2.5-cap.step](M1.6x2.5-cap.step) |

沉头的公称长度包含头部，其余样件从头底量至杆端。M10 法兰头的回读外径为 20.8 mm。螺纹用公称大径包络表示，半牙的牙段长度随指令回执返回。

## 重建

```text
compago.fastener.screw size=M6 length=20 head=cap
compago.fastener.screw size=M6 length=20 head=countersunk
compago.fastener.screw size=M6 length=20 head=round
compago.fastener.screw size=M10 length=35 head=hex
compago.fastener.screw size=M10 length=60 head=hex_bolt
compago.fastener.screw size=M10 length=60 head=hex_flange
compago.fastener.screw size=M1.6 length=2.5 head=cap
```
