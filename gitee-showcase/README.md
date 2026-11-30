# WhTechGP 工业上位机平台 — 15 天免费试用版

> **本仓库提供可运行演示程序，不提供源码。** 源码随商业交付提供。
> 下载 → 解压 → 双击运行，无需安装数据库，开箱即用。**免费试用 15 天，从首次启动当天开始算。**

[![.NET](https://img.shields.io/badge/.NET-8.0%20Desktop%20Runtime-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![Trial](https://img.shields.io/badge/试用-15%20天-orange)]()
[![Protection](https://img.shields.io/badge/.NET%20Reactor-84%20assemblies-red)]()

---

## 这是什么

一套 **C# / WPF / .NET 8** 的插件式上位机软件平台，一套底座覆盖五个子系统：

| 子系统 | 一句话说明 |
| --- | --- |
| 通用平台底座 | 插件隔离加载、声明式菜单、权限/日志/主题/语言/任务调度 |
| 机器视觉 | 90+ 算子插件，取图 → 处理 → 判定 → 输出的可视化流程平台 |
| WCS 智能仓储管控 | 库位地图、站台监控、任务调度、AGV/堆垛机管理 |
| WMS 仓储管理 | 收发货、移库、盘点、库存流水与主数据 |
| MES 生产制造 | 工单、质量检验、批次追溯、安灯与设备台账 |
| IoT 物联网 | 设备、物模型、数据桥接、场景联动 |

平台演示数据：26/26 视觉行业方案实测通过 · 10 类典型视觉场景 · 157 条菜单 · 8 种语言。

> 以上为实测口径；实际效果取决于现场板件结构、机台状况与操作水平。

## 界面预览

| 平台底座 | 视觉检测 |
| --- | --- |
| ![平台底座](screenshots/平台底座.png) | ![视觉检测](screenshots/视觉检测.png) |

| WCS | WMS |
| --- | --- |
| ![WCS](screenshots/子系统/Shell.WCS系统.expanded.png) | ![WMS](screenshots/子系统/Shell.WMS仓储.expanded.png) |

| MES | IoT |
| --- | --- |
| ![MES](screenshots/子系统/Shell.MES生产.expanded.png) | ![IoT](screenshots/子系统/Shell.IoT物联网.expanded.png) |

完整功能说明（含 18 张截图）：[软件功能说明与推广手册.md](软件功能说明与推广手册.md)

## 下载与运行

1. 安装 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)（只装 Runtime，不需要 SDK / Visual Studio）。
2. 下载发布包：[`release/WhTechGP_Trial15_20261128.zip`](../release/WhTechGP_Trial15_20261128.zip)。
3. 解压到 `D:\WhTechGP_Trial` 这类纯英文路径。
4. 双击 `WhTechGP.Presentation.exe`，默认账号 `admin` / `admin123`。
5. 首次启动自动建库，免费试用 15 天；到期后复制授权窗口里的机器码联系我们即可解锁。

**没有相机硬件也能跑视觉流程**：内置虚拟相机插件，加载示例图片即可完整体验取图 → 算子链 → 结果输出的流程。

## 试用与保护说明

- 试用期从**首次安装/启动当天**起算 15 个自然日，不是累计运行小时。
- 安装锚点写三处并取最早值，删配置或改系统时间不能重置试用。
- 解决方案内 **84 个自有 DLL/EXE 全部经 .NET Reactor 加固**：控制流混淆、字符串/资源加密、隐藏方法调用、反 ILDASM、反篡改。
- 保留公共类型名与公共成员名，确保插件反射加载、XAML 绑定、历史 `.vm` 反序列化正常。
- 试用条款见 [`TRIAL_LICENSE.md`](../TRIAL_LICENSE.md)。

## 这个演示包含 / 不包含什么

**包含**：
- 完整可运行的程序与全部插件（视觉工作台、全局变量、相机/通讯/硬件配置、HMI 设计器等）
- WCS / WMS / MES / IoT 五个子系统的界面与演示数据
- 26 个视觉行业方案、10 类演示图片、虚拟相机与虚拟轴卡插件
- SQLite 本地库、登录权限、插件管理、日志审计
- 15 天试用闸门与整机单实例运行锁（同一电脑只跑一个实例）

**不包含**：
- 框架与业务源码（随商业交付提供）
- 具体行业的成品插件与项目交付模板
- 真实相机 SDK 的运行授权（海康 / Basler / 大恒等需现场安装厂商驱动后启用对应插件）

## 文件校验

发布文件**未做代码签名**——Windows 可能提示未知发布者，请自行核对 SHA-256 后再运行：

```
cd97fb6da5e6b4a6742172b5042e2822fffaa47febfd559aa6972fb3b5ed18c0  WhTechGP_Trial15_20261128.zip
```

更详细的验证数据与已知边界见 [`release/RELEASE_NOTES_15d.md`](../release/RELEASE_NOTES_15d.md)。

## 商业合作

- 框架源码、行业插件、交付模板随商业交付提供
- 计价方式：按线计价，支持按项目阶段解锁
- 欢迎带着你的板件图、点位表来现场演示：**拿你的图，我们跑一遍，跑通了再谈**

## 联系方式

- 邮箱：948478835@qq.com
- 微信公众号：雯桦科技（后台回复「演示」获取支持）
- GitHub 镜像：<https://github.com/zhoufuping666/WhTechGP_Vision.WCS.WMS.IOT.MES>
- GitHub 下载页：<https://github.com/zhoufuping666/WhTechGP_Vision.WCS.WMS.IOT.MES/releases/tag/v15d-20261128>

---

© 雯桦科技 WhTech
