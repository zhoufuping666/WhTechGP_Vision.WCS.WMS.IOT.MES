# WhTechGP × MachineVision 整合方案（最佳实践版）

> 目标：把 `D:\WorkBuddy\VS2022MachineVision\MachineVision.sln` 的**全部功能**整合进
> `D:\WorkBuddy\WhTechGP\WhTechGP.sln` 插件式通用开发平台，做到**功能零遗失、整合全面彻底**，
> 最终交付一套"带机器视觉的插件式工业开发平台"。
>
> 版本：v1.0（2026-11-21）　作者：AI 方案（基于对两个解决方案的全量勘察）

---

## 1. 勘察结论（方案的客观依据）

### 1.1 MachineVision（源方案）
- 目标框架 **.NET Framework 4.7.2**（旧式 csproj），74 个工程：
  1 个主程序 MachineVisionStart（原 VM.Start）+ 11 个基础库 + 56 个算法插件 + 6 个设备插件。
- 插件体系：**反射目录扫描**（`OutputExe\Plugins\` 下 `Plugin.*.dll`），
  契约 = 继承 `ModuleBase / CameraBase / MotionBase / ILaserDevice`，
  元数据 = `[Category]/[DisplayName]/[ModuleImageName]` 三特性。
- 流程引擎：`Project.Execute()` 顺序执行 + `LogicMethod()` 按**模块显示名前缀**
  （如果/否则如果/否则/循环开始/循环结束/文件夹/坐标补正…）做结构化跳转；树形流程视图，非节点连线图。
- 变量流转：`&模块名.变量名` 链接约定 + `OutputMap` + `Solution.SysVar` 全局变量，只能引用上游模块输出。
- 视觉核心：`VM.OpenCv`（VMHWindowControl 显示 + HRoi/ROI 体系 + RImage）+ `OpenCvCompat`
  （`OpenCvDotNet.dll`，214 个 Cv* 算子，OpenCvSharp 实现，**已有 net8 测试台 105 项算子测试全绿的先例**）。
- 脚本：ICSharpCode.MyScript + CodeCompletion + AvalonEdit（C# 模块脚本、条件表达式脚本）。
- HMI：WpfDesign 运行界面可视化设计器。
- 持久化：`.vm` 方案文件（BinaryFormatter）+ SQLite（VMDatabase.db）+ SystemConfig.json。
- UI：MahApps.Metro 2.x + AvalonDock（旧版）+ HandyControl，9 分屏图像窗口（WindowsFormsHost 承载 WinForms 控件）。

### 1.2 WhTechGP（目标平台）
- 目标框架 **net8.0 / net8.0-windows**，6 工程：Core（零依赖内核）→ Domain → Infrastructure
  （Dapper 三方言 + IChannel 通讯）→ Application（插件契约 + 平台服务）→ Docking（AvalonDock 4.72.1 封装）→ Presentation（组合根）。
- 插件体系：`IPlugin` 接口 + `[Plugin]` 特性 + `plugins.json` 清单 + **可卸载 AssemblyLoadContext** +
  `IMenuContributor`/`IDockContributor` 贡献菜单与停靠面板。
- 顶栏模块投影：资源键前缀 → 顶栏一级模块（`MenuModuleProjection`），当前只有「系统管理」进顶栏，**其余 13 模块槽位空着**。
- 平台服务：告警/审计/调度（IJobScheduler）/单据号/权限（role_menus 按 WpfTypeName 判权）/
  多语言（8 语种 3810 键 + IResourceProvider 插件词条注册）/主题 11 套（默认雪白蔚蓝，蓝栏白底）/备份/健康检查。
- **视觉/相机/点位能力 = 空白**，仅 IChannel（TCP/串口/Modbus TCP）底座。

### 1.3 结论
两边是**互补关系**：GP 有壳没魂（平台级服务齐、业务空），MV 有魂没壳（功能齐、无权限/无数据库方言/无审计/无多语言/无登录体系）。
整合的本质 = **把 MV 的"视觉魂"装进 GP 的"平台壳"，并用一个宿主插件作为翻译层**。

---

## 2. 六大核心决策（方案骨架）

### 决策 1：框架统一 —— MV 全量移植到 net8.0-windows
- 不做"net472 进程内加载"（WPF 宿主不可能跨运行时）；
- 不做"双进程 IPC"（破坏"一套平台"的体验与交付形态）；
- 做法：旧式 csproj → SDK 风格 csproj 批量转换 + `net8.0-windows` 重定向。
- **最有利证据**：OpenCvCompat 已有 `opencvdotnet-net8` 测试台且 **105 项算子测试全绿**，
  证明视觉核心库在 net8 可用——移植风险最大的底层已提前验证过。
- BinaryFormatter：net8 过渡期开 `EnableUnsafeBinaryFormatterSerialization`（保持 .vm 旧文件可读），
  二期换 System.Text.Json（见决策 6）。

### 决策 2：插件策略 —— "宿主插件 + 契约适配"双层，62 个插件源码零改动
这是"功能不遗失"的硬保证：
- GP 新增一级插件 **`WhTechGP.Plugins.Vision`（视觉宿主）**，实现 `IPlugin + IMenuContributor + IDockContributor`；
- 宿主内部内嵌 **ModuleHost**：把 MV 的 `PluginService / ModuleBase / ModuleViewBase / Project / Solution / LogicMethod`
  流程引擎**原样搬入**宿主工程（命名空间迁到 `WhTechGP.Vision.*`），**ModuleBase 契约一个方法不改**；
- 56 个算法插件 + 6 个设备插件**只改 csproj**（目标框架、引用路径），**业务源码一行不动**；
- 宿主对外通过一个薄的 `VisionBridge` 与 GP 平台互通（见决策 4）。

> 反例说明：把 62 个插件逐个重写成 GP 原生 IPlugin——工作量 ×60、每写一个都可能引入回归，违反"功能不遗失"。
> 适配器方案让 214 个算子、15 个工具箱分区、结构化跳转引擎等**全部能力原封不动**进入新平台。

### 决策 3：UI 整合 —— 顶栏新增「机器视觉」一级模块
- 资源键前缀 `Menu.Vision`，经 `MenuModuleProjection` 投影为顶栏一级模块（补进 `ModuleDefinitions`）；
- 视觉宿主 `GetMenus()` 返回页面：流程设计、工具箱、图像窗口、HMI 设计、运行界面、模块输出、设备管理、统计看板；
- 停靠面板映射（`IDockContributor.GetDockPanes()`）：
  | MV 面板 | GP 落位 |
  |---|---|
  | ToolView 工具箱（15 分区） | 左侧 AnchorablePane |
  | ProcessView 流程树 | 左侧 AnchorablePane（与工具箱并排） |
  | VisionView 图像窗口（9 分屏整体） | 中央 DocumentPane（内部自管 1/2/…/9 分屏，避免与 GP Docking 深耦合） |
  | ModuleOut / Log / Data / DeviceState | 底部 AnchorablePane |
  | 模块属性面板 ModuleViewBase | 保留独立 MetroWindow 弹窗（所见即所得，迁移成本 0） |
- 9 分屏图像窗口整体作为一个文档页注册，内部 `WindowsFormsHost` 承载 `VMHWindowControl`（net8 原生支持）。

### 决策 4：平台服务打通 —— VisionBridge 六条通道
视觉宿主内置 `VisionBridge`，把 MV 事件翻译成 GP 服务调用（单向解耦，MV 引擎不感知 GP）：
1. **告警**：流程 NG/异常 → `IAlarmService.RaiseAsync`；
2. **审计**：模块参数修改、方案打开/保存 → `IAuditService.LogAsync`；
3. **调度**：方案定时执行/整点跑批 → `IJobScheduler.Register`；
4. **数据**：ModuleOut 结果、统计（OK/NG/Yield）→ GP `Repository<T>` 落库（三方言），
   并提供「视觉统计看板」页面（产线看板价值最大化点）；
5. **权限**：视觉页面 WpfTypeName 纳入 role_menus，按角色控制流程编辑/运行/设备参数权限；
6. **多语言**：视觉 UI 词条经 `IResourceProvider` 注册进 GP 8 语种体系，主题跟随 GP 11 套换肤。

### 决策 5：底层库取舍（复用 / 替换 / 废弃清单）
| MV 库 | 处置 | 说明 |
|---|---|---|
| OpenCvCompat（OpenCvDotNet.dll） | **原样移植** | 已有 net8 先例，插件引用路径不变 |
| VM.OpenCv（显示/ROI） | **原样移植** → 改名 `Vision.Disp` | H 残留已在前期清理 |
| EventMgrLib | **保留**（视觉域内部通信） | 另加桥：关键事件转发 GP `IEventBus` |
| AvalonDock（旧版源码） | **废弃** | 统一用 GP Docking（AvalonDock 4.72.1） |
| MahApps.Metro 2.x（源码工程） | **重定向 net8 保留** | ModuleViewBase : MetroWindow 弹窗短期保留；长期换 GP 对话框风格 |
| HandyControl | 保留（插件私有依赖，ALC resolver 解析） | |
| ICSharpCode.AvalonEdit / CodeCompletion / MyScript | **移植**；CodeCompletion 若 NRefactory 在 net8 报错 → 备选换 Roslyn 补全 | 脚本能力是核心卖点，不能丢 |
| WpfDesign 系列（HMI 设计器） | **移植** | 独立「HMI 设计器」插件 |
| HslCommunication（PLC 插件依赖） | 短期插件私有保留；中期底座换 GP `IChannel` | 六面钻等同类项目已验证 GP 通讯层 |
| BinaryFormatter + .vm | 过渡开 unsafe 开关；二期 JSON 序列化 + 迁移工具 | 保证老方案文件无损打开 |
| VMDatabase.db（SQLite） | 业务表迁 GP Repository；方案缓存文件保留 SQLite | GP 三方言化 |

### 决策 6：持久化与兼容
- `.vm` 方案文件：net8 开 `EnableUnsafeBinaryFormatterSerialization` + 保留前期写好的
  `LegacyAssemblyBinder`（旧类型名映射），**旧方案文件直接可开**；
- 二期提供 `vm→json` 迁移工具（一次性转换），随后关闭 unsafe 开关；
- `DataIn/DataOut`（主程序内建模块）与 `Plugin.QueueIn/QueueOut` 功能重叠——保留两者行为不动（不遗失原则），文档标注优先用插件版。

---

## 3. 目标工程结构（整合后）

```
WhTechGP/
├─ src/（平台底座，不动）
├─ plugins/
│  ├─ Vision/                        ← 视觉域（新）
│  │  ├─ WhTechGP.Plugins.Vision/    ← 视觉宿主（IPlugin + ModuleHost + VisionBridge）
│  │  ├─ WhTechGP.Vision.Core/       ← 原 VM.OpenCv + 引擎契约（ModuleBase/Project/Solution）
│  │  ├─ WhTechGP.Vision.Disp/       ← 原 VM.OpenCv 显示/ROI 部分
│  │  ├─ OpenCvDotNet/               ← 原 OpenCvCompat（产物名不变，插件引用零改动）
│  │  ├─ WhTechGP.Vision.Script/     ← 原 MyScript + CodeCompletion + AvalonEdit
│  │  ├─ WhTechGP.Vision.Hmi/        ← 原 WpfDesign HMI 设计器
│  │  └─ Plugins/                    ← 62 个插件（目录结构与 [Category] 完全保留）
│  │     ├─ DetectionRecognition/（8）
│  │     ├─ ImageProcessing/（7）
│  │     ├─ CommonTools/（3）  CoordinateCalibration/（3）
│  │     ├─ GeometricMeasurement/（3） GeometricRelationship/（3） AlignmentTool/（1）
│  │     ├─ LogicalTools/（5） SystemTools/（7） VariableTool/（7）
│  │     ├─ FileCommunication/（6） LaserTools/（2） TestingTools/（1）
│  │     ├─ VisionCamera/（5） ZMotion/（1）
│  │     └─ DeepLearning/（预留空分区，保留）  Instrumentation/（预留）
│  └─ plugins.json                   ← 视觉宿主注册项
└─ docs/VisionIntegrationPlan.md     ← 本方案
```

输出约定：视觉域产物进 GP 的 `Plugins\` 插件目录，`Plugin.*.dll` 命名**保持不变**——
ModuleHost 的目录扫描协议原样工作，GP 的 ALC `AssemblyDependencyResolver` 解析插件私有依赖（Basler.Pylon、MVSDK、HslCommunication、zmotion 原生库等）。

---

## 4. 分阶段实施计划（7 期）

> 原则：每期结束都"可编译 + 可运行 + 可验收"，不做长期大爆炸切换。

**P0 基线冻结（0.5 天）**
- 两个 sln 各打 git tag（`mv-pre-merge` / `gp-pre-merge`）；
- 跑通并保存当前 105 项算子测试基线；整理 74 工程 × 入口清单（验收对照表的原料）。

**P1 net8 移植 PoC（2~3 天，最大风险期）**
- 先移植 4 个代表工程验证全链路：`VM.OpenCv` + `OpenCvCompat` + `Plugin.Matching` + `Plugin.CSharpScript`；
- 攻关点：BinaryFormatter 开关、NRefactory net8 兼容性、MahApps 2.x 重定向、WinFormsHost 混合、
  HslCommunication/HK SDK/Basler 原生依赖加载；
- 验收：4 工程 net8 编译 0 错误 + Matching 在临时宿主跑通匹配流程 + 105 测试在新库全绿。
- **PoC 通过才继续；任何攻关点失败即触发备选方案（Roslyn 换补全、SDK 桥接相机等），不让问题带进 P2。**

**P2 全量移植（3~5 天，机械工作量）**
- 74 工程批量转 SDK csproj + net8.0-windows；每个工程编译 0 错误才过；
- 105 项算子测试迁移到新库；建立「74 工程 × 编译 × 入口」验收对照表并逐行打勾。

**P3 视觉宿主插件（3~4 天，方案核心）**
- `WhTechGP.Plugins.Vision`：IPlugin + ModuleHost（搬 PluginService/Project/Solution/LogicMethod）
  + VisionBridge（六条通道）+ GetMenus/GetDockPanes；
- `Menu.Vision` 投影进顶栏；ToolView/ProcessView/VisionView/ModuleOut 四面板挂进 GP Docking；
- 验收：GP 启动 → 登录 → 顶栏出现「机器视觉」→ 新建方案 → 拖 5 个模块（采集→预处理→Blob→条件→PLC 写）→
  F5 运行一次全链路结果正确。

**P4 设备插件 + 平台服务贯通（2~3 天）**
- 5 相机 + ZMotion + 2 激光插件接入；设备状态页实时刷新；
- NG→告警、参数修改→审计、结果→Repository 统计表、定时跑批→JobScheduler、词条→IResourceProvider；
- 验收：NG 触发 GP 告警弹窗；统计看板出数；切 8 语种视觉 UI 跟随；换 3 套主题无样式崩坏。

**P5 HMI 设计器 + 脚本（2 天）**
- WpfDesign HMI 插件、C# 脚本模块 + 表达式补全（含 Roslyn 备选落地）；
- 验收：HMI 画布拖控件绑定视觉变量；脚本模块编辑有补全、运行正确。

**P6 数据与权限收尾（1~2 天）**
- 老方案文件（.vm）兼容验证（含 LegacyAssemblyBinder）；SQLite→GP 三方言迁移脚本；
- 视觉页面权限项录入 role_menus（管理员/工程师/操作员三角色模板）；
- `vm→json` 迁移工具（可选二期）。

**P7 品牌化交付（1~2 天）**
- 启动页/关于页/Logo/产品命名（如"WhTechGP 视觉一体化工业平台"）；
- 交付物：整合版 sln + 验收对照表（74 工程 × 入口 × 结果）+《视觉工具手册》章节 + 演示方案
  （拿 `数据统计.vm` 改造为 GP 演示：视觉跑批 + GP 看板 + 告警 + 报表一键展示）。

**总量级：约 2~3 周净工期**（P1 是决定性关卡，其余多为机械迁移）。

---

## 5. 风险登记表

| # | 风险 | 等级 | 对策 |
|---|---|---|---|
| 1 | NRefactory/CodeCompletion 在 net8 不兼容（CodeDom/Remoting 依赖） | 高 | P1 即验证；备选 Roslyn 补全（AvalonEdit 有现成集成） |
| 2 | BinaryFormatter 行为差异（net8 需显式开关） | 中 | P1 验证 .vm 开关读取；二期 JSON 化 |
| 3 | 相机 SDK 原生库（MVSDK/zauxdll/Basler）net8 加载 | 中 | 插件私有目录 + AssemblyDependencyResolver；x64/x86 子目录保留 |
| 4 | MahApps 2.x 弹窗与 GP 主题双体系风格割裂 | 低 | 短期接受；P7 用 GP 主题令牌给 MetroWindow 做表层统一 |
| 5 | 62 插件中个别用了 net472 独有 API | 中 | P2 逐工程编译清零；API 对照（WebRequest/Remoting/CodeAccessPermission）提前列清单 |
| 6 | GP Docking 与 VisionView 内嵌 DockingManager 冲突 | 低 | 已规避：9 分屏整体单文档页，内部不分两层 Docking |
| 7 | 模块名前缀驱动的 LogicMethod 与重命名工具耦合 | 信息 | 行为原样保留，文档警示（原方案既有特性） |
| 8 | OutputExe\Plugins 里 5 个旧 DLL（DataIn/DataOut/CRCode…）不属于 sln | 低 | P0 盘点，决定保留或移除，避免加载歧义 |

---

## 6. 验收标准（"功能不遗失"的量化定义）

1. **74 个工程全部在整合版编译 0 错误**（P2 对照表逐行勾）；
2. **62 个插件全部出现在 GP 工具箱/设备管理对应分区**（15 个 [Category] 分区与原版一一对应，截图对照）；
3. **105 项算子测试在新平台全绿**；
4. **流程引擎行为等价**：如果/否则/循环/嵌套循环/断点/急速模式/坐标补正链，用原版 `Test.vm` 等用例跑出相同结果；
5. **旧方案文件可打开**（.vm + LegacyAssemblyBinder）；
6. **平台化增量生效**：登录权限、告警、审计、统计落库、8 语种、9 主题、单据号、定时调度——逐项演示；
7. **一套交付**：单进程、单目录发布（GP 发布清单 + 插件目录），客户拿到就是"全新的带机器视觉的插件式开发平台"。

---

## 7. 需要用户拍板的 3 个点

1. **产品命名**：整合后的平台叫什么？（影响 P7 的启动页/授权/文档，建议如 WhTechGP Vision / 视觉一体化平台）
2. **License 策略**：沿用 MV 的加密狗/试用体系，还是并入 GP 的登录+数据库授权体系？（建议：GP 登录体系为主，
   EXE 级防复制沿用既有 WhTech.DB 方案，与三套同构工程授权设计保持一致）
3. **旧方案文件兼容期**：只保证"能打开"（推荐，P6 即完成），还是承诺长期双向兼容（二期 JSON 化的优先级提高）？

---

## 8. 交付验收（2026-11-21 实际执行结果）

### 8.1 已拍板决策（用户确认）
| 项 | 决策 |
|---|---|
| 产品名 | WhTechGP上位机开发平台 |
| License | GP 登录授权为主 + 既有 WhTech.DB 防复制为辅（与三套同构工程一致） |
| .vm 兼容深度 | 只保证旧文件能打开（LegacyAssemblyBinder） |
| 视觉主界面 | 用 GP 自身停靠区拼同屏（不整体搬 DockView，避免嵌套 DockingManager） |
| 顶部按钮 | 全部移到 GP 左侧菜单；运行/停止/单次因主界面[流程栏]已自带，左侧不再列出 |

### 8.2 P0~P7 完成对照
| 阶段 | 内容 | 状态 | 关键证据 |
|---|---|---|---|
| P0 | Halcon→OpenCV 算子审计与修复 | 已完成 | 105 项算子测试基线；HRegion.Connection / Threshold 双阈值 / usedThreshold / 1D 测量等已修 |
| P1 | net8 移植 PoC（4 代表工程） | 已完成 | OpenCvCompat / VM.OpenCv / Matching / CSharpScript |
| P2 | 全量移植 net8 | 已完成 | WhTechGP.sln 96 工程 0 错误；62/62 插件收集 |
| P3 | 视觉宿主插件 + 四区同屏 | 已完成 | Plugin 实例注册入 DI（修复面板定义 0 个）；pane:/pane-group: 导航；9 功能页由弹窗改 TabPage；工具箱+流程树双左栏；底部四面板；截图见 artifacts/vision-final3 |
| P4 | 设备插件接入 + 平台服务贯通 | 已完成 | VisionBridge 六通道（告警/审计/调度/数据/权限/多语言）接通；设备状态页 HardwareChangedEvent 实时刷新、双击开对应 TabPage |
| P5 | HMI 设计器 + 脚本能力 | 已完成 | HMI 设计器 TabPage 可开；AvalonEdit 资源补全（xshd/xsd/cur pack URI）；空文档保护；C# 脚本/表达式/布尔脚本 + 补全接线保留 |
| P6 | 数据与权限收尾 | 已完成 | .vm 旧文件 `数据统计.vm` 经 LegacyAssemblyBinder 加载成功；三方言 vision_run_records 表；视觉菜单 18→15 项、运行/停止三条从历史库清理 |
| P7 | 品牌化交付 | 已完成 | Branding.ProductName=WhTechGP上位机开发平台（登录页+主窗口统一驱动） |

### 8.3 关键数字
- 解决方案工程数：96（`WhTechGP.sln`）
- 视觉插件输出：62/62 收集成功，`collect-vision.sh` 校验关键 DLL 齐全
- 视觉菜单：15 项（原 18 项，去掉运行一次/循环/停止）
- 视觉工作台面板组：8 个面板（工具箱、流程树、视觉工作台、主界面、运行日志、数据记录、模块输出、设备状态）
- 编译：全解决方案 0 错误
- 点击级导航（视觉模块）：EXIT=0、异常 0；17 叶子页中 11 项通过，6 项为 `action:` 命令类（自动化无人值守下被抑制，非页面，属验证器误报）

### 8.4 未完成 / 后续建议
| 项 | 说明 |
|---|---|
| 105 项算子测试在整合版复跑 | 已由第六轮的无硬件验证资产替代：`tools/WhTechGP.Tools.VisionAtlas`（图集 + 29 用例，见 §12）；仍需接 CI |
| 设备硬件联调 | 相机/ZMotion/激光为现场设备，本环境无硬件，只验证到插件加载与界面接线 |
| 中央图像窗口实际画面 | 离屏截图下 WinForms 承载的 9 分屏图像控件显示为空白（RenderTargetBitmap 限制），需现场有硬件时目视确认 |
| Git 提交 | 本轮 P3~P7 改动尚未提交 |

### 8.5 演示方案（拿 `数据统计.vm` 一键展示）
1. 登录 GP → 顶栏切「机器视觉」模块；
2. 点左侧「视觉工作台」→ 一次铺开工具箱+流程树+图像+主界面+底部四面板（同屏四区）；
3. 流程栏点绿色运行按钮 → 视觉跑批；
4. 展示 GP 侧增量：告警（NG→IAlarmService）、审计（方案操作→IAuditService）、统计看板（vision_run_records 落库）、多语言（8 语种随平台切换）。

## 9. 主题适配与本地化隔离（第三轮返工）

用户现场反馈三条：「主题色彩没适配好」「界面标签文字很多地方不显示」「视觉默认主界面纯黑背景不适配」，
另加一条「常用工具菜单要与菜单主题一致」。四条都已定位到根因并修完。

### 9.1 文字消失的真根因：本地化 provider 被插件全局改写

`WPFLocalizeExtension` 的 `ResxLocalizationProvider.DefaultAssembly / DefaultDictionary` 是**附加属性但语义是全局**——
其 `DefaultAssemblyChanged` 回调直接把 `ResxLocalizationProvider.Instance.FallbackAssembly` 改掉（反编译 3.10.0 确认）。
视觉 XAML 有 25 个文件写了这两个属性，于是视觉页面一加载，全平台的词条解析就被改到 `VM.Start.Resource`：

- 平台键（`Logout` 等）查不到 → 界面上出现 `Key: Logout`；
- 视觉键本身能查到，所以「看起来只有平台坏了」，实际是两头共用了一个会被踩的全局单例。

**修法**（不再依赖全局单例）：

1. 新增 `WhTechGP.Application.Services.PluginLocalization`：按「键前缀」路由到插件自带的词条来源；
   新增 `GpLocalizationProvider : ResxLocalizationProvider`，覆写 `GetLocalizedObject`：
   先按前缀查插件词条，查不到再走 `base`（平台 `Strings` 资源）。
2. `App.ConfigureLocalization` 里把 `ResxLocalizationProvider.Instance` 换成该 provider
   （只设 `LocalizeDictionary.DefaultProvider` 不够——`FallbackAssembly` 是实例属性，新建实例默认为空，
   会让平台词条全数解析失败），`DefaultProvider` 再指向同一实例。
3. 视觉 XAML 删掉全部 50 处 `ResxLocalizationProvider.Default*` 属性；
   282 处 `{lex:Loc}` 统一加 `Vision.` 前缀；`VisionStringSource` 解析时先按整键查、查不到再剥前缀按历史键查
   （历史键 `Dock_Log` 等 resx 不用改，C# 强类型资源零影响）。
4. 借这个口子一并修掉「浅色底上的白字」：`VisionResources.xaml` 的 `Run` 隐式样式白字改语义色；
   `ProcessView` 模块号/名称、`SystemParamView` 展开器标题、`CommunicationSetView` 状态字、
   `GlobalVarView` 图标色等 10 余处硬编码前景色改 `Gp.Brush.*`（脚本 `tools/theme-vision-views.py`）。

### 9.2 主题不适配：MahApps 深色皮肤 + 深紫强调色

视觉域原版挂在 MahApps `Dark.Purple` 上，`MahApps.Brushes.*` 全是深色值，与 GP 浅色主题完全脱节
（流程树/工具栏底 `#252525`、分组条 `#512BD4`）。`VisionThemeService` 改为把视觉实际用到的
37 个 `MahApps.Brushes.*` 键重定向到 GP 语义色（`Gp.Brush.Primary / Page / Card / TextPrimary / Border / Gray*`），
并随 `IThemeService.ThemeChanged` 切换 AvalonDock `Vs2013Light/Dark`。

两个踩过的坑，写在代码注释里：

- **画刷插入资源字典后会被 WPF 冻结**（实测 `IsFrozen=True`），「共享画刷改 Color」只生效一次，
  第二次切深浅主题就停在旧配色。改为「画刷 `Color` 用 Binding 绑到 `VisionThemePalette`」——
  带绑定的 Freezable 不会被冻结，换肤改调色板属性即全量变色（含被 `StaticResource` 提前抓走的实例）。
- **`ContentControl.Background` 默认模板不绘制**，给面板补底板必须套一层 `Border`
  （`VisionPaneHost.WrapInBackdrop`，绑 `Gp.Brush.Page`）。否则深色主题下页面仍是白底，
  浅色文字压上去等于隐形。
- `Accent4 / Accent2` 在视觉界面里被当成「图标按钮底色 / 选中选项卡底色」使用，上面压白字，
  必须映射到**饱和**主色；映射成 `PrimaryLight/PrimaryHover` 会让按钮退化成「一排空白方块」。

### 9.3 附带修掉的启动阻塞

`PluginService.InitPlugin()` 对每个插件用 `MessageBox` 报加载失败。现场少一个厂商 SDK
（如 `GxIAPINET.dll`）就会弹模态框把整个平台卡在启动，`--click-nav / --selfcheck / --shot-*`
无人值守流程直接死锁（本轮实测卡死 8 分钟）。改为：逐条写日志 + 结束汇总一次弹窗，自动化模式下完全不弹。

`tools/collect-vision.sh` 增加「三方 SDK 依赖补齐」步骤（`libs/*.dll` 中 `Plugins/` 还没有的复制进去），
因为相机/轴卡插件对这些 DLL 是 `Private=false` 引用，构建不会复制。

### 9.4 本轮验证

| 项 | 结果 |
|---|---|
| 全解决方案编译 | 0 错误 |
| 浅色主题（IceJade 冰白湖绿，中文） | 工作台/相机/通讯/硬件/系统参数/全局变量/方案/激光/统计看板逐页截图核对：无 `Key:` 裸键、无纯黑块、分类条与左侧菜单同色 |
| 深色主题（GraphiteCyan 石墨电光青） | 工作台与设置页整体转深，文字浅色可读，无白底割裂 |
| 英文（en-US） | 视觉键解析为英文（`[Tool]`、`Search tools...`、`00.COMMON TOOLS`），无裸键 |
| 视觉键巡检 | `tools/audit-vision-l10n.py`：210 个键、0 未加前缀、0 缺中文、0 缺英文 |
| 点击级导航 | EXIT=0，异常 0；6 项 `action:` 命令属验证器误报（无人值守下弹窗被抑制） |
| 截图 | `artifacts/vision-light-final2/`、`artifacts/vision-dark-final3/`、`artifacts/vision-en/` |

### 9.5 已知遗留（不影响本轮验收）

| 项 | 说明 |
|---|---|
| 中央 9 分屏图像画面 | 离屏截图下 WinForms 图像控件渲染为空（`RenderTargetBitmap` 限制），需现场目视确认 |
| 视觉工具栏图标 | 原版 PNG 图标为深色底设计，浅色主题下偏淡但可见；如需重制图标另立任务 |
| 视觉插件 DisplayName（延时工具/点动运行/单轴移动等） | 来自插件特性，按「插件业务源码零改动」约束保持中文 |
| 视觉域 C# 内硬编码中文 | 「流程总耗时」「视觉图像/主界面」面板标题等为运行时字符串，未纳入词条体系 |

## 10. HMI 设计器报错 + 流程栏拖拽/右键/双击（第四轮）

### 10.1 HMI 设计器「点一下就报错、界面关不掉」

日志里 29 条同栈异常：`UIToolboxView.PrepareTool` → NullReferenceException，
触发点是 `TreeView.GotKeyboardFocus` / `SelectedItemChanged`——只要焦点回到工具箱就抛，
模态框叠着，所以关不掉。

根因是**部署里 `ConfigFile\UIDesignTemplate.xaml` 是 0 字节空文件**（`FilePaths`
旧逻辑「文件不存在就 File.Create 一个空文件」造出来的）。空文档 → WpfDesign 设计面无法载入
→ `Document.designSurface` 恒为 null → `CurrentDocument.DesignContext.Services.Tool` 空引用。

修法（不依赖现场是否补过文件）：

| 位置 | 处理 |
|---|---|
| `Common/Const/DefaultUIDesignTemplate.cs`（新增） | 内置与原版一致的 650 字节模板，`EnsureFile` / `Load` |
| `Common/Helper/FilePaths.cs` | 缺文件或空文件时写回默认模板，不再造空文件 |
| `ViewModels/UIDesignViewModel.cs` | 三处读模板改走 `DefaultUIDesignTemplate.Load` |
| `UIDesign/Document.cs` | `DesignContext` 改走 `DesignSurface` 属性；`UndoService`/`UpdateDesign` 判空 |
| `Views/UIToolboxView.xaml.cs` | `PrepareTool` 判空 + 设计面未载入时补加载，失败安静返回 |
| `tools/collect-vision.sh` | 补齐 `UIDesignTemplate.xaml / Logo.png / Regions.xml / UserConfig.xml / Background.bmp` |

缺 `Logo.png` 会在加载系统配置时抛 `FileNotFoundException`，同一批补齐。

### 10.2 流程栏：拖拽 / 右键菜单 / 双击参数窗

原版这三个功能的代码其实都在 `ProcessView` 里，插件化后不работ的原因有三条：

1. **`DragOver` 从不给 `e.Effects` 赋值** → 系统按 `None` 处理，`Drop` 根本不触发，
   表现为「工具拖不进流程栏」。改为按数据源设置 `Copy/Move` 并 `Handled`。
2. **没有任何方案**：`Solution.Ins.CurrentProject == null` 时拖入只弹「当前流程为空」，
   右键/双击也没有对象可选。现在启动时若方案为空，静默建默认流程
   （Home / 主流程 / End，等价原版「新建方案」但不弹确认框），当前流程落在「主流程」；
   拖入时若方案被清空也会顺手补建。
3. **右键没真正选中节点**：`PreviewMouseRightButtonDown` 原来只 `Focus()`，
   菜单里的重命名/删除/断点作用在上一次选中项上。改为 `IsSelected = true`；
   同时给 TreeView 补背景色，空白区域也能弹出菜单。

补齐的菜单项（原来是空实现或无 Click）：

| 菜单项 | 行为 |
|---|---|
| 显示所有 | 递归展开全部节点 |
| 启用超级工具 | 切换 `ModuleParam.IsUseSuperTool` |
| 模块参数 | 打开参数窗口（与双击同一入口 `OpenModuleParamView`） |
| 禁用 | 切换 `ModuleParam.IsUse`，节点变灰，执行链跳过 |
| 复制 / 剪切 / 粘贴 | JSON 克隆模块，粘贴时复用 `AddModule` 生成的新名字，参数完整带过来 |

双击与右键「模块参数」统一走 `OpenModuleParamView`（判空 + 异常兜底）；
工具箱生成拖拽缩略光标失败时不再打断拖拽（个别插件没配图标）。

### 10.3 硬件配置顺手修掉同类空引用

Jog±/使能/定位/停止/回零/清告警在未选中轴时直接返回。原来每点一次就是一条
`NullReferenceException` 模态框（日志 22:14:49 一条），和设计器那批是同一种「点按钮就报错」。

### 10.4 本轮验证

| 项 | 结果 |
|---|---|
| 全解决方案编译 | 0 错误 |
| 设计器模板 | 文档 650 字符，设计面 + 根元素加载成功，`PrepareTool` 不再抛异常且 `CurrentTool` 生效 |
| 拖拽链路 | 探针直接调 `Drop` 所用的 `AddModule`：模块数 0→1，流程树 1 个节点 |
| 右键菜单 | 16 个菜单项，TreeView 背景可命中 |
| 逐页截图 | 13 页全部正常，未处理异常 0 |
| 截图 | `artifacts/vision-b/`、`artifacts/vision-c/` |

## 11. 右键菜单/配方按钮「点了没反应」+ 看板入口收敛（第五轮，2026-11-23）

用户实测提了 7 条，另有 1 条追加（移除【视觉统计看板】菜单）。这轮的重点不是「功能缺失」，
而是「控件在，但点了完全没反应」——全部落到三类根因上。

### 11.1 真根因一：弹窗图标 URI 抛异常被 `catch {}` 吞掉

`MessageView.MessageBoxShow` / `EditRemarksView.MessageBoxShow` 里拼图标用的是
`new Uri("pack://application:,,,/VM.Start;component/Assets/Images/xx.png", UriKind.Relative)`，
`pack://` 必须 `UriKind.Absolute`，否则构造即抛 `UriFormatException`；
外面正好套着 `try { … } catch (Exception ex) { }`，于是：

- 右键菜单「重命名」「编辑备注」→ 调 `MessageBoxShow` → 异常 → 函数直接返回 → **界面毫无反应**；
- 用户看到的现象就是「右键菜单点了没用」「配方按钮点了没用」。

修法（三处同类一起改）：URI 改 `UriKind.Absolute`；图标加载单独 try/catch（图标挂了不该毁掉整个弹窗）；
`catch {}` 一律改成「记日志 + 系统 `MessageBox` 兜底」。`MessageView` 还额外暴露
`FallbackConfirmed`，便于上层判断是不是走了兜底路径。

### 11.2 真根因二：右键菜单作用在「上一次选中项」或空选中项

`ContextMenu` 弹出时 WPF 可能不更新 `TreeView.SelectedItem`（尤其是菜单抢先拿到焦点的情况），
菜单项处理器读 `SelectedItem` 就拿到 null 或旧节点，表现同样是「点了没反应」。

修法：`PreviewMouseRightButtonDown` 时把命中的节点抓成快照字段
（`ProcessView.m_ContextNode` / `ToolView.m_ContextProcessNode`），所有菜单项统一走
`RequireContextNode("动作名")`；取不到时明确写一条 Warn 日志 + Growl，不再静默。
`ToolView` 的右键原来只 `Focus()` 不 `IsSelected`，一并改成 `IsSelected = true`。

### 11.3 真根因三：权限下发时机错，按钮一直 `IsEnabled=False`

`全局变量`页三个配方按钮（`btnNewRepice` / `btnSaveRepice` / `btnDeleteRepice`）的
`IsEnabled` 绑的是 `RightControl.Ins.DeviceParam`。权限链上有两处竞争：

1. `VisionBridge.Start()`（插件初始化，**早于登录**）里按「未授权兜底」下发 `isAdmin:false`，
   而且走 `Dispatcher.BeginInvoke` **异步**生效——它可能晚于登录后的正式下发执行，把刚打开的权限又改回全禁用；
2. `HookLoginPermission` 只在「初始化那一刻」读一次用户名，那时还没登录（用户名为空），
   于是把空用户名当成非管理员，之后再也不下发。

两者叠加 = 管理员登录后按钮全是灰的，点了自然没反应。
（UI 自动化实测：`btnNewRepice ... enabled=False`，改用**同一份代码**在 `admin` 会话里
强制下发后变 `enabled=True`，点击即弹出「New an Repice file」保存框。）

修法：
- 删掉 `VisionBridge.Start()` 里的 `ApplyPermission(isAdmin:false)` 兜底（定时机不应该「先禁用再等」）；
- `VisionPlugin.ApplyPermissionFromCurrentUser()`：用户名空 → 返回 `false` 保持待命；
  用户名未变**也要**核对 `RightControl.Ins.DeviceParam` 是否与期望一致（防被别处改回去）；
- 三处时机会各刷一次：插件初始化、`Application.Activated`（登录后首次激活）、
  **每次打开视觉面板时**（`VisionPaneHost` 构造）——最后这条不依赖任何事件，
  用户点开页面那一刻权限一定是对的。

### 11.4 表格底色与配方按钮

- 配方三个按钮：`Directory.CreateDirectory(RecipePath)` 兜底（现场首次使用目录不存在，
  `SaveFileDialog` 会退回到「我的文档」，看起来像没反应）、成功/失败都写日志 + Growl；
- `全局变量`表格：`Background/BorderBrush/Foreground/RowBackground/AlternatingRowBackground/
  HorizontalGridLinesBrush/VerticalGridLinesBrush` 全部改绑 `Gp.Brush.*`，表头/单元格用
  `VisionDataGridColumnHeaderStyle` / `VisionDataGridCellStyle`。
  **这两个样式必须放 `VisionAppResources.xaml`（应用级）**，不能放面板级的 `VisionResources.xaml`：
  视觉视图多为饿汉单例（`GlobalVarView.Ins = new GlobalVarView()`），静态构造早于被挂进
  `VisionPaneHost`，那一刻资源查找链上只有 Application 级字典，面板字典里的键解析不到会抛
  `TypeInitializationException`，整页变成「全局变量 加载失败」。

### 11.5 菜单收敛

| 变更 | 说明 |
|---|---|
| 移除【运行界面】【画布设置】【软件授权】 | 左侧菜单不再重复入口；`DockPane` 定义与 `Show*` 调用保留 |
| 移除【视觉统计看板】 | 5 个统计项已常驻视觉工作台顶部，页面与统计逻辑保留（`VisionDashboardView` 未删） |
| 【急速模式】图标 | `FastForward` → `Rocket`（与原视觉软件一致） |
| 统计条 | 新建 `VM.Start.Views.Statistics.VisionStatisticsBar`，工作台顶部与看板页共用同一套绑定 |

数据库侧：`RemovedExactMenuKeys` 增加 `Menu.Vision.UIDisplay / CanvasSet / License / Dashboard`，
种子同步删掉四条，`admin` 角色授权数组一并收敛——存量库启动即自动清理。

### 11.6 本轮验证

| 项 | 结果 |
|---|---|
| 全解决方案编译 | 0 错误 |
| 点击级导航（`--click-nav --click-perleaf`） | 9/9 叶子页通过；4 个动作项（急速模式/新建/打开/保存）确认执行体已登记 |
| 动作项判定 | 验证器改为「查登记、不执行」，不再把 `action:` 项误报成「页面打不开」 |
| 新建方案 | 真机点击 → 弹出「警告：创建新的解决方案会覆盖…」确认框，取消正常关闭 |
| 保存方案 | 真机点击 → 弹出「另存为」对话框 |
| 配方三个按钮 | UI 自动化读 `IsEnabled`：修复前 `False`，修复后 `True`；`新建配方` 弹出「New an Repice file」，`保存配方` 落盘 `Recipe/PersistentVar.rep` |
| 菜单结构 | 左侧 14 项，无【运行界面/画布设置/软件授权/视觉统计看板】；急速模式为火箭图标 |
| 截图 | `artifacts/vision-f/`、`artifacts/vision-g/`、`artifacts/vision-h/` |

### 11.7 弹窗配色（追加：新建方案 / 保存配方 的对话框）

现象：左侧菜单点【新建方案】弹出的「警告」确认框是**黑底白字**，浅色平台里像另一个软件的弹窗；
【保存配方】等同类提示走同一个 `MessageView`，一并中招。

根因有两条，缺一条都还是黑的：

1. **窗口模板直接画了一块暗色 Grid**。`MessageView/EditRemarksView/LoadingView` 三个
   `MahApps.MetroWindow` 的模板里，内容区背景不走 `Window.Background`，也不走我们已映射的
   `ThemeBackground`，而是一块 `#252525` 的 Grid（实测：遍历可视树，报「#252525 背景元素：Grid」）。
   → 在三个弹窗的内容根 `Grid` 上显式给 `Background="{DynamicResource Gp.Brush.Card}"`，
   模板怎么画都被内容盖住。
2. **一批 MahApps 画刷键没在映射表里**。`VisionThemeService.KeyMap` 原来只覆盖视觉界面用到的键，
   弹窗用到的 `WindowBrush`（老命名）、`MahApps.Brushes.Flyout.Background`、
   `Menu/ContextMenu/MenuItem.Background` 都不在表内，仍取 Dark.Purple 的暗值。
   → 一并补进映射表（表面色 → `Card`，窗口底 → `Page`）。

顺带把弹窗内的硬编码颜色也改成语义色，深浅主题都跟得住：

| 位置 | 原来 | 现在 |
|---|---|---|
| 正文/输入框文字 | `White` | `Gp.Brush.TextPrimary` |
| 窗口背景 | `StaticResource MahApps.Brushes.ThemeBackground`（静态取暗值） | `DynamicResource Gp.Brush.Card` |
| 确认按钮 | `#FFFF2000` + 默认前景 | `Gp.Brush.Danger` + 白字 |

**验证手段**（同时补进 `--shot-ui`）：`--shot-ui` 原来只能拍页面，遇到 `Window` 目标会抛
「Window must be the root of the tree」。现在加了弹窗分支：把窗口 `Show` 到 (-32000,-32000)
再按实际尺寸渲染（`RenderDialogToPng`），并在报告里输出一行配色体检
（窗口 Background / ThemeBackground / Window.Background / Gp.Brush.Card）。

```
WhTechGP.Presentation.exe --shot-ui --shot-out=shots-dlg \
    VM.Start.Dialogs.Views.MessageView VM.Start.Dialogs.Views.EditRemarksView VM.Start.Dialogs.Views.LoadingView
```

| 项 | 结果 |
|---|---|
| 三个弹窗渲染底色 | 全部 `#FFFFFFFF`（Card），标题栏随活动状态取强调色 |
| 配色体检 | `窗口Background=#FFFFFFFF；ThemeBackground=#FFFFFFFF；Window.Background=#FFF6F7F9；Gp.Brush.Card=#FFFFFFFF` |
| 点击级导航回归 | 9/9 通过（改动只碰弹窗与资源映射，未影响页面） |
| 截图 | `artifacts/MessageView4.png`、`artifacts/EditRemarksView.png`、`artifacts/LoadingView.png` |

## 12. 无硬件验证资产：PLC 仿真 + 分类图集 + 算子验证器（第六轮，2026-11-23）

### 12.1 这一轮补的三个缺口

前一轮把仿真开关做到了"轴卡 / 激光 / 相机"三类设备断真连，但还剩三块空档，凑在一起就是
"离开现场机器就什么也验证不了"：

| 缺口 | 具体表现 | 后果 |
|---|---|---|
| PLC 没仿真 | 开关打开后相机轴卡激光都断了，PLC 仍走真实 Modbus | 含 PLC 读写的方案连跑都跑不起来，含 PLC 的插件只能人眼读代码 |
| 算子没有语义正确的输入 | 标定要"已知像素↔毫米映射"、码要"已知明文"、量测要"已知半径" | 手搓一张图只能测"不崩"，测不出"算错"；换台机器重搓一遍，结论不可复现 |
| 62 个算子无断言 | 移植期改错的地方集中在算子层（坐标系、半长、符号、通道） | 编译过、页面能开，但结果是错的——这类错只有断言能抓 |

三者咬合关系：**PLC 仿真**让含硬件的方案能启动 → **图集**给图像算子提供带标准答案的输入 →
**验证器**用断言把答案钉住。图集的期望值全写在 `manifest.json` 里，验证器只读不算，改图必须同时改清单。

### 12.2 PLC 仿真：虚拟寄存器表

拦截点选在 `ECommunacation`（单条通讯对象）而不是 `EComManageer`（静态字典 + 上层门面）：
所有插件最终都经 `WriteRegister` / `ReadRegister` 出网，在最低一层分流，`PLCCommunicate`、
`PLCRead`、`PLCWrite`、`HKSetOutPut` 四条路径一次全覆盖，不用逐个插件改。

| 环节 | 仿真开启时 | 仿真关闭时 |
|---|---|---|
| `Connect()` | 先断开可能存在的真实连接 → `IsSimulated=true`、`IsConnected=true`、直接返回 true（不建 TCP / 不开串口） | 若 `IsSimulated` 则复位虚拟连接，再走真实连接 |
| `WriteRegister()` | 首行分流到 `PlcSimulationStore.Write` | HslCommunication 真实写 |
| `ReadRegister()` | 首行分流到 `PlcSimulationStore.Read` | HslCommunication 真实读 |
| `DisConnect()` | 只清标志，不碰底层 | 正常关闭 |

`PlcSimulationStore` 的读写语义**刻意对齐真实实现**（否则仿真跑通、现场跑挂，等于白验）：

| 类型 | 写入 | 读回 |
|---|---|---|
| Bool | 只有 `"1"` 视为 true | `"True"` / `"False"`（字符串，与真实层一致） |
| Int | 按 16 / 32 / 64 位截断 | 截断后的整数 |
| Double | 原值 | 原值 |
| String | 存入但不回读 | 恒为 `""`（真实层同样不回读字符串） |

寄存器表按「通讯 Key + 地址」建索引，`ResetAll()` / `Reset(key)` / `Set(...)` / `Dump(key)` 齐备；
仿真开关每次打开都 `ResetAll()`，避免上一轮残留值造成"看起来有信号"的假象。

### 12.3 分类测试图集：17 张图，全部自带标准答案

位置 `testdata/vision-atlas/`，由 `tools/WhTechGP.Tools.VisionAtlas` 生成（`gen` 幂等，
随机量固定种子 `20261123`，重跑结果逐字节一致）。

| 文件 | 类别 | 尺寸 | 通道 | 用途 | 服务插件数 |
|---|---|---|---|---|---|
| `calibration/calib-9pt.png` | calibration | 2000×2000 | 1 | 9 点标定板（3×3 实心圆 r=60，间距 700，首点 300；0.1mm/px） | 4 |
| `calibration/calib-chess.png` | calibration | 800×800 | 1 | 8×8 棋盘格（100px 格），人工核对标定 | 1 |
| `code/qr-1.png` | code | 640×640 | 1 | QR 码，明文 `WHTECH-GP-0001` | 1 |
| `code/dm-1.png` | code | 460×460 | 1 | DataMatrix，明文 `DM-0001` | 1 |
| `code/barcode128-1.png` | code | 840×300 | 1 | Code128，明文 `ABC123456` | 1 |
| `standard-part/circle-d120.png` | standard-part | 1024×1024 | 1 | 标准圆件 ⌀120，中心 (512,512) | 2 |
| `standard-part/rect-300x200-rot15.png` | standard-part | 1024×1024 | 1 | 标准矩形件 300×200，绕心旋转 15° | 3 |
| `standard-part/blob-dots.png` | standard-part | 1024×1024 | 1 | 3 个实心圆 r=40/25/8，连通域计数与按面积筛选 | 3 |
| `matching/match-template.png` | matching | 240×240 | 1 | 匹配模板：开口圆环 + 长横线 + 短竖线 + 偏心小圆（**刻意非对称**） | 2 |
| `matching/match-scene.png` | matching | 1024×1024 | 1 | 匹配场景：模板位于 (489,549)，内容旋转 10° | 2 |
| `defect/defect-ok.png` | defect | 1024×1024 | 1 | 合格样图：白板无暗点 | 2 |
| `defect/defect-ng.png` | defect | 1024×1024 | 1 | 缺陷样图：白板上一枚 ⌀20 暗点 | 2 |
| `preprocess/gray-gradient.png` | preprocess | 512×512 | 1 | 水平灰度渐变 0→255 | 2 |
| `preprocess/rgb-bars.png` | preprocess | 640×360 | 3 | 三通道色条（R/G/B/白/黑/灰） | 2 |
| `preprocess/salt-pepper.png` | preprocess | 512×512 | 1 | 椒盐噪声（底灰 128，固定种子） | 1 |
| `preprocess/thin-lines.png` | preprocess | 512×512 | 1 | 1px 细线网格，形态学验证 | 1 |
| `general/general-1024x768.png` | general | 1024×768 | 3 | 通用彩色图，取图/存图/显示/脚本类 | 5 |

匹配模板为什么必须非对称：环 + 正十字在 90° 旋转下近似自同构，NCC 在任何角度都给同样高的分数，
**只能测"找得到"，测不出"角度对不对"**。这一条是上一轮踩过的坑，已写进 manifest 的
`asymmetricReason` 字段，避免以后有人"顺手把它改成对称的"。

### 12.4 算子验证器：29 个用例，按算子分组

```
dotnet run --project tools/WhTechGP.Tools.VisionAtlas -- test
```

| 组 | 用例数 | 用例 |
|---|---|---|
| region | 6 | 连通域计数、按面积选最大、缺陷 OK/NG、布尔并差、点是否在区域内 |
| measure | 2 | 圆半径 + 圆心、矩形尺寸 + 角度（含半长×2 口径） |
| matching | 2 | NCC 定位 + 角度、形状模板定位 + 角度 |
| code | 3 | QR / DataMatrix / Code128 解码明文比对 |
| calibration | 1 | 9 点标定 → `VectorToHomMat2d` / `AffineTransPoint2d` 反算毫米 |
| geometry | 8 | 圆拟合、直线拟合、两点距 / 点线距、垂足、斜线点线距、两线交点 + 平行、刚体变换、绕心旋转 |
| preprocess | 4 | 通道分解、自动阈值、灰度腐蚀、反相 |
| image | 3 | 尺寸 + 通道数、灰度范围、存盘重载一致性 |

实测输出（全部 PASS）：

| 用例 | 实测 |
|---|---|
| `region/connection-count` | 3 个连通域，面积 5025 / 1961 / 197 |
| `region/select-max-area` | 5025（期望 5026.55，π·40²） |
| `region/defect-ok` / `-ng` | 0 个 / 1 个暗点 |
| `measure/circle-radius` | r=60，圆心 (512,512) |
| `measure/rect-size-angle` | 302.5×201.8，φ=14.88° |
| `matching/ncc-find` | score=0.956，pos=(489,549)，angle=−11.03° |
| `matching/shape-model` | score=0.981，pos=(488.6,548.5)，angle=−9.99° |
| `calibration/9pt-hommat` | (col=300,row=1000) → (30,100)mm |
| `geometry/*` | 垂足 (100,300)/200；斜线点线距 70.711；交点 (50,50) 且平行判定 0/1；原点→(100,200)；绕心旋转中心不动 |
| `preprocess/*` | 红条 (255,0,0)；自动阈值 127 且亮区占比 0.5；腐蚀 16128→0；反相左端 255 |

### 12.5 验证器反查出的 4 个兼容层缺陷（本轮真收益）

图集本身不产生价值，**用标准答案去比对**才产生价值。这一轮据此修掉 4 处，全部属于"编译过、
界面正常、结果错"的类型：

| # | 缺陷 | 现象 | 根因 | 修法 |
|---|---|---|---|---|
| 1 | `CvImage.ReduceDomain` 小掩膜静默跳过 | ROI 小于整图时，限定区域没生效，结果按全图算 | 掩膜尺寸与图像不等就直接 return，既不缩放也不报错 | 把小掩膜嵌入同尺寸画布后再限定 |
| 2 | `CvRegion.SmallestCircle` / `SmallestRectangle2` 对容器 region 返回 0 | 量测类模块"尺寸永远是 0" | 取 `FirstMat()`，而多对象容器的 `FirstMat` 为 null，直接跳过 | 改走 `PrimaryRegion()`（最大面积项）；元组重载改为逐对象返回 |
| 3 | **NCC 角度符号与框架约定相反** | 同一张 +10° 素材：`find_ncc_model` 报 +11.6°，`find_shape_model` 报 −10°。拿 NCC 的角去 `vector_angle_to_rigid` 跟随 ROI，会转到反方向（约 20° 偏差） | `CreateNccModel` 用 `GetRotationMatrix2D(+a)` 旋转模板并**直接回报 +a**。这个 +a 是"图像内容"的旋转方向，而下游 hommat（`[[cos,sin],[−sin,cos]]`）要的是它的逆 | 模板按 `−a` 旋转，回报角仍为 `a`；此时 `a` 才是框架口径 |
| 4 | 形状模型候选角度被粗层钉死 | 真值 −10°、得分 0.946，实际却报 0.02°、得分 0.613 | 粗层用"距离场 patch 相关"，模糊抹平方向信息 → 同一位置 ±20° 分数几乎一致，候选角度随机；精定位坐标下降步长仅 0.05 rad，跨不过两峰之间的凹谷 | 进精定位前用方向一致性在角度维上重扫一遍，把种子放进正确的峰 |

第 3 条的判定方法（可复现，不依赖任何假设）：把模板上偏心小圆点相对中心的偏移 `(−50,+50)`
用**框架自己的** `HomMat2dRotate` 转 ±10°，再取场景图灰度：

| 假设角 | 偏置落点 | 场景灰度 | 结论 |
|---|---|---|---|
| +10° | (448, 607) | 0（黑底） | 错 |
| −10° | (431, 590) | 255（压在白点上） | **对** |

分数曲线同向佐证（固定角度扫 `FindScaledShapeModel`）：−10° → 0.946，0° → 0.582，+10° → 0.533。
修复后两条路径一致：NCC −11.03°（0.956）、形状模型 −9.99°（0.981），
而修复前形状模型在 0.613 的假峰上。

> 顺带说明为什么之前的用例没抓到第 3 条：`matching/ncc-find` 当初写的是
> `Math.Abs(angle)` 再和 10° 比，**取绝对值把符号吃掉**，于是"符号反了"被判成通过。
> 现在两个匹配用例都改成带符号比对 manifest 里的 `frameworkAngleDeg = −10`。

### 12.6 覆盖口径：62 / 65 / 19 / 7（不同口径必须分开说）

| 数字 | 含义 |
|---|---|
| 62 | 需求口径「62 个算子」，来自早期一轮的插件收集校验 |
| 65 | 本轮按工程目录实扫到的插件工程数（与 `tools/collect-vision.sh` 注释的 65 一致）：图像算子 26 + 设备类 17 + 逻辑变量 22，未分类 0 |
| 19 | 有**直接断言用例**的插件：Blob、BuildLl、CalculateOffset、Coordinate、CreateROI、DistancePL、DistancePP、FitCircle、FitLine、GrabImage、LinesDistance、Matching、Matching1、MeasureCircle、MeasureRect、NPointCal、PerProcessing、QRCode、SaveImage |
| 7 | 仅**间接覆盖**（走同一套底层算子，但没有点名断言）：CreatePoints、DiplayData、ImageScript、MeasureLine、RotateNewPoint、ShowImage、ShowPoint |

这 7 个不是"漏了"，但也不该算"验过"，原因分三类：

- `ShowImage` / `ShowPoint` / `DiplayData`：显示类，输出到 WPF 窗口，无头环境无可断言的产物；
- `ImageScript`：C# 脚本引擎（Roslyn 编译 + 动态执行），属脚本运行时而非图像算子；
- `MeasureLine` / `CreatePoints` / `RotateNewPoint`：计算体量极小（量测线沿边缘取点、几何包装或纯 `Math.Cos/Sin`），
  风险主要在编辑期 UI 交互，由插件冒烟测试与真机点击覆盖更划算。

### 12.7 本轮验证

| 项 | 结果 |
|---|---|
| 整解决方案编译 | `dotnet build WhTechGP.sln` → **0 错误**，192 警告（均为既有 CS0108 / MSB3243 模式） |
| 图集生成 | `gen` → 17 张图 + `manifest.json`，重跑幂等 |
| 算子验证器 | `test` → **29/29 通过**，覆盖盘点 65 个工程，未分类 0 |
| PLC 仿真自测 | 11 项全过（Bool/Int/Double 语义、位宽截断、字符串不回读、不碰网络） |
| 激光仿真自测 | 8 项全过（含超时回退、停止不挂死） |
| 匹配一致性回归 | NCC 与形状模型对同一素材的角度、位置一致（−11.03° / −9.99°） |

### 12.8 未完成

| 项 | 说明 |
|---|---|
| 7 个插件无直接断言用例 | 见 §12.6 分类，属显示/脚本/薄包装，需要的话补"无头渲染"基建才有意义 |
| 设备类协议字节级验证 | 17 个设备插件只验证到"虚拟设备不碰硬件、返回值形态正确"，真实报文未在无硬件下验证 |
| 图集接入 CI | 需要先有构建机；当前靠手动两条命令（`gen` / `test`），退出码已可用于门禁 |
| 现场硬件联调 | 与 §8.4 同：相机 / 轴卡 / 激光 / PLC 的真实连接仍须现场确认 |


## 12. 视觉子系统源码迁移至 src/WhTechGP.Vision（2026-11-24）

按「源码目录结构一致性」要求，把 `plugins/Vision/` 整体迁到 `src/WhTechGP.Vision/`：

| 项 | 数量/结果 |
|---|---|
| 迁移文件 | 1654 个（含 73 个真实 csproj、libs、tests、资源） |
| 不迁移 | bin/obj（可重建）、4 个 `*_wpftmp.csproj`（WPF 构建临时文件） |
| sln 路径 | 71 处 `plugins\Vision\` → `src\WhTechGP.Vision\` |
| sln 结构 | Vision 解决方案文件夹从 `plugins` 节点改挂到 `src` 节点；删除已空的 `plugins` 文件夹 |
| 外部引用 | 工具项目 VisionAtlas（5 处 HintPath/ProjectReference）、collect-vision.sh、两个工具 py、GlobalSimulation.md（15 处）全部改指新路径 |
| 内部引用 | 视觉项目之间的相对路径（兄弟目录）整体搬迁后自然成立，无需改一行 |
| 全量编译 | 0 错误；71 个视觉项目均被识别 |
| 插件部署 | 新路径 bin 产出 VM.Start + 65 个 Plugin.*.dll，收集进主程序 Plugins 目录 |
| 点击级导航 | 8/8 通过 |
| 弹窗渲染 | 三个弹窗底色均 #FFFFFFFF（主题未退化） |

### 12.1 迁移时顺带修掉的真实缺陷：「关掉标签后再点同一菜单项，页面打不开」

回归时 `--click-perleaf` 首项稳定失败（标签 0→0），诊断出两处连锁问题：

1. `WorkspaceService.IsMenuPageOpen` 用 `Workspace.FindPane` 判断，而 `FindPane` 查的是全量
   `Panes` 集合——`PaneViewModel.Close()` 只把面板标记 `IsClosed=true`，**并不从 Panes 移除**。
   于是「已经关掉的页面」仍被判为已打开，`AutoOpenModuleFirstPage` 和打开兜底都跳过。
2. `MainViewModel.SelectMenuItem` 在 `SelectedMenuItem` 已是同一节点时，属性变更回调
   `OnSelectedMenuItemChanged` 不会触发，页面自然不会再开。

修法：`IsMenuPageOpen` 三处分支统一改为 `is { IsClosed: false }`；`SelectMenuItem`
增加兜底——选中项未变但该页不在工作区时主动 `OpenMenuPage`（动作型菜单跳过）。
这是平台级缺陷，不只影响视觉域；修完后 8/8 通过。

### 12.2 未提交改动的处理

迁移开始时工作区有 3 处属于另一条工作线（历史 `.vm` 方案反序列化）的未提交改动：
`LinkVarModel.cs` 的 `[NonSerialized]`、`WhTechGP.Presentation.csproj` 的
`EnableUnsafeBinaryFormatterSerialization`、以及 VisionAtlas 工具。迁移按字节搬运，
这些改动原样保留在新路径；备份存于 `artifacts/migration-uncommitted-backup.diff`。
