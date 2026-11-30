# WhTechGP — 插件式上位机开发框架

> 一套面向工业自动化的**插件式上位机软件底座**，基于 C# / WPF / .NET 8。
> 提供插件隔离加载、停靠布局、事件总线、多数据库方言、多语言/主题、权限与工业通讯等平台级能力，
> 让你专注写业务插件，而不是每次从零搭建框架。

## 15 天免费试用版（2026-11-28）

- 下载：[WhTechGP_Trial15_20261128.zip](release/WhTechGP_Trial15_20261128.zip)（92.6 MB，SHA-256 `cd97fb6da5e6b4a6742172b5042e2822fffaa47febfd559aa6972fb3b5ed18c0`）
- 首次启动起 15 天免费试用；84 个自有 DLL/EXE 全部经 .NET Reactor 加固。
- 单实例运行：同一台电脑同时只能启动一个实例，重复启动会提示并退出（内核级互斥锁，进程崩溃后自动释放）。
- 功能说明与截图：[软件功能说明与推广手册.md](gitee-showcase/软件功能说明与推广手册.md)；发布与验证数据：[RELEASE_NOTES_15d.md](release/RELEASE_NOTES_15d.md)；试用条款：[TRIAL_LICENSE.md](TRIAL_LICENSE.md)。
- 默认账号 `admin` / `admin123`；到期后在授权窗口复制机器码联系 948478835@qq.com 解锁。
- GitHub 下载页：<https://github.com/zhoufuping666/WhTechGP_Vision.WCS.WMS.IOT.MES/releases/tag/v15d-20261128>

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

---

## 为什么需要它

做上位机项目，每个客户一套界面、每个项目重造一遍轮子：插件怎么加载、菜单怎么配、数据库怎么切、
日志往哪写、界面怎么换肤、中英文怎么切……这些**平台级重复劳动**占了大量时间。

WhTechGP 把这些能力沉淀成一套稳定底座：

- **你写插件，框架管一切**——菜单、停靠面板、生命周期、依赖顺序全由框架编排。
- **一套代码，三种数据库**——MySQL / SQL Server / SQLite 通过方言抽象切换，现场机用 SQLite、中心库用 MySQL，业务代码零改动。
- **开箱即用的工程化**——PBKDF2 口令、文件日志兜底、健康检查、后台任务、全局异常兜底，都是长期运行踩过坑后的加固结果。

---

## 核心特性

### 插件体系
| 能力 | 实现 |
|------|------|
| 隔离加载 | `PluginLoadContext`（可卸载 AssemblyLoadContext），优先共享宿主程序集 |
| 元数据 | `[Plugin]` 特性（Id / Name / Version / Author / Icon / LoadOrder / Dependencies） |
| 清单 | `Plugins/plugins.json`（启用状态、顺序、加载时间与错误） |
| 顺序与容错 | `LoadOrder` + 依赖拓扑排序；探测/实例化/注册/初始化四阶段独立容错 |
| 生命周期 | `InitializeAsync(IPluginContext)` / `ShutdownAsync()`，独立日志与私有数据目录 |
| UI 贡献 | `IMenuContributor`（菜单）+ `IDockContributor`（停靠面板） |
| 运行时管理 | 插件管理页：启用/禁用、重新初始化、诊断、重启生效 |

### 平台内核（`WhTechGP.Core`，零 WPF 依赖）
- `Result / Result<T>`：带错误码的函数式结果，替代 `bool + string` 传失败原因
- `IEventBus`：弱引用订阅，插件/VM 忘记退订也不泄漏、不阻止程序集卸载
- `StateMachine<TState, TTrigger>`：轻量状态机，集中声明合法状态流转
- `RetryPolicy`：指数退避 + 抖动，内置 `ForDevice` / `ForNetwork` 预设
- `SnowflakeIdGenerator`：客户端生成全局唯一主键，含时钟回拨保护
- `PagedResult<T>` / `AsyncLock` / `RateLimiter` / `IClock`

### 数据访问（`WhTechGP.Infrastructure`）
- `ISqlDialect` 统一标识符引用、分页、自增回读、`NOW()`、UPSERT、建表列类型
- 仓储支持 `CancellationToken`、服务端分页、软删除、审计字段、乐观并发、批量操作
- `IUnitOfWork` 事务包装：异常回滚、连接异常时先释放旧连接再重建（防连接池耗尽）

### 工业通讯
- `IChannel` 通道抽象 + TCP / 串口 / **Modbus TCP**
- 统一实现状态机、断线指数退避重连、心跳、请求-响应匹配（解决 TCP 粘包拆包）、异常隔离与超时清理

### 界面与体验
- AvalonDock 停靠：内容/文档驱动面板、布局 XML 序列化与自动保存/恢复
- 11 套主题（默认「雪白蔚蓝」= 蓝栏白底；石墨电光青 / 冷灰青柠 / 雾白鸢尾 /
  炭灰晴空 / 冰白湖绿 / 墨灰兰花 / 银白钴蓝 / 钛灰薄荷 / 夜灰冰莓 / 瓷白孔雀）
  + 深色模式 + 字号缩放（工业现场远距离看屏刚需）
- 中英双语（含更多语言可扩展），运行时切换
- `Ctrl+K` 命令面板、登录页品牌可配置（`appsettings.json` 的 `Branding` 节）

### 平台级服务
`IJobScheduler`（周期任务）、`IAlarmService`（告警风暴抑制）、`ISettingService`、`IAuditService`、
`ISequenceService`（单据号）、`IHealthCheckService`、`IPermissionService`、`INotificationService`、`IAppHost`。

---

## 目录结构

```
WhTechGP.sln
├── src/
│   ├── WhTechGP.Core/          平台内核（零依赖，任何层可引用）
│   ├── WhTechGP.Domain/        领域实体与约定（平台实体）
│   ├── WhTechGP.Infrastructure/ 数据访问 + 通讯 + 仓储
│   ├── WhTechGP.Application/   应用服务 + 插件契约 + ViewModel
│   ├── WhTechGP.Docking/       AvalonDock 停靠封装
│   └── WhTechGP.Presentation/  窗口、视图、主题、多语言
├── tools/
│   ├── WhTechGP.Tools.PluginSmokeTest/  插件系统冒烟测试（不启 UI / 不连库）
│   └── WhTechGP.Tools.L10nAudit/        多语言静态体检（漏键 / 键集差异 / 裸键名预防）
└── database/init.sql           平台表初始化脚本（幂等）
```

---

## 快速开始

### 环境
- .NET 8 SDK（[下载](https://dotnet.microsoft.com/download/dotnet/8.0)）
- 数据库三选一：SQLite（零配置，推荐先跑起来）/ MySQL / SQL Server

### 编译与运行
```powershell
dotnet build WhTechGP.sln
dotnet run --project src/WhTechGP.Presentation
```

### 配置数据库
复制配置模板并按需修改：
```powershell
copy src\WhTechGP.Presentation\appsettings.example.json src\WhTechGP.Presentation\appsettings.json
```
- `Database:Provider` 可选 `MySql` / `SqlServer` / `Sqlite`（`Sqlite` 只需在连接串里给一个文件路径，零配置）
- 首次启动自动建平台表 + 种子数据，也可手动执行 `database/init.sql`

### 默认账号
`admin` / `admin123`（首次登录后建议修改；口令以 PBKDF2-SHA256 加盐存储）

### 插件冒烟测试
```powershell
dotnet run --project tools/WhTechGP.Tools.PluginSmokeTest
```

### 多语言静态体检（插件开发者必跑）
```powershell
dotnet run --project tools/WhTechGP.Tools.L10nAudit
# 只扫自己的插件目录：
dotnet run --project tools/WhTechGP.Tools.L10nAudit -- --root D:\MyPlugin --json --out audit.json
```
检查四类问题：源码引用了但资源里没有的键、各语言键集不一致、中英文案疑似漏译、
资源里定义但无人使用的键（提示）。`lex:Loc` / `GetString` / `L("...")` 三种写法都识别，
第三方控件源码自动排除。同一检查已接入 `--selfcheck` 的「多语言-静态体检」阶段，
漏键会让自检失败；本 CLI 可在不启动程序、不连数据库时单独跑，适合放进构建流水线。

---

## 开发一个插件

1. 新建 `net8.0-windows` 类库，引用 `WhTechGP.Application`（需要通讯再引用 `WhTechGP.Infrastructure`）。
2. 标注 `[Plugin]`，实现 `IPlugin`，按需实现 `IMenuContributor` / `IDockContributor`。
3. 在 `ConfigureServices` 中注册自己的 View / ViewModel / 服务。
4. 需要周期任务时注入 `IJobScheduler` 并 `Register(new JobDefinition { ... })`。
5. 把生成的 DLL 放到插件目录，在「插件管理」页启用即可（禁用即时生效，重新启用需重启）。

> 插件通过可卸载 ALC 隔离加载；依赖缺失的插件会被单独标记，不影响其他插件启动。

---

## 稳定性设计

1. **连接池泄漏修复**：`IUnitOfWork` 重建连接前先释放旧连接；Dispose 时回滚未提交事务。
2. **文件日志兜底**：按天滚动 + 单文件 10MB 上限 + 保留 30 个 + 异步队列（不阻塞业务线程）。
3. **口令安全**：PBKDF2-SHA256（10 万次迭代 + 随机盐 + 固定时间比较）。
4. **全局异常兜底**：Dispatcher / AppDomain / TaskScheduler 三处统一捕获，写日志 + 弹窗，进程不崩。
5. **异常隔离**：后台任务之间、事件订阅者之间、通讯通道异常互不影响。
6. **优雅退出**：`AppHost.StopAsync` → 保存布局 → 关闭插件 → 释放日志与容器。

---

## 开源边界

本仓库开源的是**平台底座**——插件框架、停靠布局、事件总线、多数据库方言、多语言/主题、权限、
工业通讯抽象等通用能力。这些代码单独拿去无法构成完整交付项目，但足以证明工程质量并快速起步。

**不在此仓库内**（属于商业交付层）：具体行业的成品插件、组态编辑器、成品画面库、项目交付案例等。

如果你用本框架做了商业项目，欢迎来 Issue 分享经验——但请遵守下方许可协议。

---

## 许可

[MIT License](LICENSE) — 允许商用、修改、闭源分发，仅需保留版权声明。

> 选择 MIT 而非 GPL，是为了让集成商能把本框架用于闭源的商业项目而不被迫开源自己的代码。

---

## 致谢

基于 .NET 8、AvalonDock、CommunityToolkit.Mvvm、Dapper、S7netplus、Helix Toolkit 等优秀开源项目构建。
