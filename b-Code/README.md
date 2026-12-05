# Compago 代码组件

| 路径 | 内容 |
| --- | --- |
| `Compago/` | Vulcan 指令适配、模块清单、版本及候选包构建脚本 |
| `Compago.Tests/` | 模块身份和版本测试、独立宿主装载探针 |
| `Compago.ModelApi/` | 模型使用的几何操作、草图和装配契约 |
| `Compago.Parts/`、`Compago.HexNut.Model/` | 独立编译 [零件库](../z-零件库/) 的模型程序集 |
| `Compago.Engine/managed/` | OCCT 托管实现、STEP 写入、回读及渲染 |
| `Compago.Engine/native/` | OCCT 原生接口 |
| `Compago.Workbench/` | 本机模型源码编辑和自动预览 |
| `LegacyBearing049/` | 原 C++、OCCT 和 OndselSolver 验证工程 |
| `Test-ProjectContract.ps1` | 继承自 ModuleReady 的只读项目合同检查 |

构建环境和验证步骤见 [现行约定](../b-Office/现行约定.md)。
