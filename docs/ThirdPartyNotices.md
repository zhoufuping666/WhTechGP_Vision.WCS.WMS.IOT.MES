# 第三方组件与授权清单

> 本清单随发布包提供。WhTechGP 自有代码适用仓库根目录 `LICENSE`；下列组件保留各自原始许可。
> 发布前请由法务/采购按实际采购合同复核最后两节「商业 SDK」与「未确认」条目。

## 1. NuGet 依赖（已在 csproj 中声明版本）

| 组件 | 版本 | 常见许可 | 备注 |
|---|---:|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | MIT | MVVM 基础库 |
| Dapper | 2.1.86 | Apache-2.0 | 数据访问 |
| Dirkster.AvalonDock | 4.72.1 | MIT | 停靠框架 |
| MaterialDesignThemes | 5.3.2 | MIT | 平台主题 |
| Microsoft.Data.Sqlite | 9.0.0 | MIT | SQLite 访问 |
| Microsoft.Extensions.* | 10.0.12 | MIT | 配置、DI、日志、Hosting |
| Microsoft.Xaml.Behaviors.Wpf | 1.1.135 | MIT | WPF 行为 |
| MySql.Data | 26.7.0 | GPL-2.0 / 商业双授权 | **发布前确认采购授权**，不要按 MIT 处理 |
| NLog | 5.3.4 | BSD-3-Clause | 文件日志 |
| Newtonsoft.Json | 13.0.3 | MIT | 配置与方案序列化 |
| System.Data.SQLite.Core | 1.0.118 | Public Domain（SQLite） | 原生 interop 一并核对 |
| System.Data.SqlClient | 4.8.6 | MIT | SQL Server 方言 |
| System.IO.Ports | 8.0.0 | MIT | 串口 |
| System.Management | 8.0.0 | MIT | WMI 机器指纹 |
| System.Reflection.Metadata | 9.0.0 | MIT | 反射元数据 |
| WPFLocalizeExtension | 3.10.0 | MIT | 多语言 |

## 2. 随包 DLL（`src/WhTechGP.Vision/libs`）

| 类别 | 组件 | 许可口径 | 处置 |
|---|---|---|---|
| 开源 UI/工具 | MahApps.Metro、ControlzEx、HandyControl、AvalonDock.Themes.VS2013、ICSharpCode.AvalonEdit、ICSharpCode.WpfDesign.*、ICSharpCode.NRefactory.*、Mono.Cecil、Microsoft.Xaml.Behaviors.dll、Microsoft.WindowsAPICodePack.*、WPFLocalizeExtension.dll、XAMLMarkupExtensions.dll、NModbus.dll、zxing.dll、ScottPlot(.WPF).dll | 多为 MIT / BSD / LPGL 变体 | 逐个核对上游 LICENSE，随包保留原文 |
| 开源算法 | OpenCvSharp.dll、ScintillaNET.dll | MIT | 保留版权声明 |
| 商业 SDK | HslCommunication.dll | 商业授权 | 按采购合同，不得单独转授权 |
| 商业 SDK | MVSDK.dll、MvCameraControl.Net.dll（海康） | 商业授权 | **仅随合法相机交付**，用户需自行取得 SDK 许可 |
| 商业 SDK | GxIAPINET.dll（大恒） | 商业授权 | 同上 |
| 商业 SDK | Basler.Pylon.dll | 商业授权 | 同上 |
| 商业 SDK | OPTExtLibrary.dll（激光） | 商业授权 | 同上 |
| 工具库 | Interop.IWshRuntimeLibrary.dll | 系统互操作 | 仅用于快捷方式，不分发源码 |

## 3. 授权实现说明（自 2026-11 起）

- 授权令牌：`v1.<Base64Url(payload)>.<Base64Url(RSA-SHA256 签名)>`，公钥内置于程序，私钥只在签发机。
- Payload 绑定产品码、客户名、机器指纹、签发/到期时间、功能掩码与随机数。
- `MachineFingerprint` 取 CPU + 硬盘 + 网卡并 SHA256；流程文件加密也复用它，换机不可解。
- 授权失效只禁用视觉流程运行，不再由插件关闭宿主；定时复核与命令层/引擎层三处拦截。
- 签发工具：`tools/WhTechGP.Tools.LicenseSigner`。`license-private-key.xml` 已加入 `.gitignore`，**严禁进入发布包**。
