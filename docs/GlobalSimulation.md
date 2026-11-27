# 全局仿真（Global Simulation）

> 目标：**没有相机/PLC/轴卡也能把平台和视觉流程完整跑起来**，同时保证仿真状态不会悄悄带到真实设备上。
>
> 入口：主窗口右上角「偏好设置」→「仿真」→「开启/关闭全局仿真」；开启后状态栏常驻黄色「全局仿真已开启」。

---

## 1. 它到底做了什么

| 行为 | 实现位置 | 说明 |
|---|---|---|
| 单一状态源 | `WhTechGP.Core/Simulation/SimulationContracts.cs` + `WhTechGP.Application/Services/SimulationService.cs` | 全平台只有一个 `IsEnabled`，持久化在 `settings` 表（`Platform/Simulation.Enabled`） |
| 重启保持 | `SimulationService.InitializeAsync` | App 启动、插件加载**之前**恢复状态，避免“上次开了仿真，这次忘了” |
| 切换留痕 | `IAuditService` | 记录 `Simulation.Enable/Disable`、旧值/新值、操作人、原因 |
| 界面常驻警示 | `MainWindow.xaml` 状态栏 | 黄色“全局仿真已开启”，不是一闪而过的通知 |
| 阻挡真实设备 | `CameraBase.ConnectDev` | 基类统一拦截，新接厂商相机不需要再记得加判断 |
| 自动断开真机 | `VisionHostRuntime.OnSimulationRuntimeChanged` | 开启瞬间断开所有已连接的真实相机，虚拟相机保留 |
| 无硬件可跑 | `Plugin.CameraVirtual` | 虚拟相机按目录循环读图；目录为空自动生成示例图 |

关闭仿真后，真实相机恢复可连接；虚拟相机仍可在仿真模式下使用。

---

## 2. 使用方式

1. 打开主窗口 → 右上角齿轮「偏好设置」。
2. 在「仿真」区点「开启全局仿真」。
3. 状态栏出现黄色标识，通知栏提示“真实相机/设备连接已被阻止”。
4. 打开「机器视觉」→「相机设置」，相机类型选择 **虚拟相机（仿真）**，连接。
5. 虚拟相机默认图片目录：`<程序目录>\ConfigFile\SimImages`；把现场图片放进去即可按文件名循环回放，目录为空时自动生成 `sim-sample.png`。
6. 轴卡：硬件配置里的轴卡型号选 **虚拟轴卡（仿真）**，点连接即建立 4 轴 / 24 DI / 20 DO 的内存模型；轴的「仿真」分类下可调软限位、定位耗时、回零耗时。
7. 激光：激光设备页选 **虚拟激光器（仿真）**，点添加即完成初始化；「打标耗时」决定从开始打标到回调 `MarkEnd` 的间隔。
8. 调试结束后，回到偏好设置点「关闭全局仿真」。

> 虚拟相机只在仿真开启时采集；虚拟激光器只在仿真开启时出光。仿真关闭后调用会明确提示“请先开启全局仿真”，不会假装成功。
> 虚拟轴卡在仿真关闭时也能运动（阻止它会让流程假成功或卡死），但初始化时会写一条 Warn 日志提醒“位置与 IO 都是模拟值，不能当真机结果”。

---

## 3. 插件/设备如何接入

### 3.1 新写 GP 原生插件（推荐）

实现 `ISimulationAware`，平台切换时会回调：

```csharp
public sealed class MyDevice : ISimulationAware
{
    public string SimulationComponent => "MyDevice";

    public Task OnSimulationChangedAsync(bool enabled, CancellationToken ct = default)
    {
        // 开启：断开真实连接、切换到回放数据源
        // 关闭：恢复真实连接（或等待用户手动连接）
        return Task.CompletedTask;
    }
}
```

不实现也能用：在连接入口调用 `SimulationRuntime.IsEnabled` 判断即可。

### 3.2 旧代码（VM.Start / 不经过 DI）

直接用静态桥：

```csharp
if (SimulationRuntime.IsEnabled && !IsSimulationDevice)
    SimulationRuntime.EnsureRealDeviceAllowed(GetType().Name); // 抛 SimulationBlockedException
```

真实设备连接入口必须调用；虚拟设备把 `IsSimulationDevice` 覆盖为 `true`。

相机与轴卡已经在基类里封好了这个模式，新写设备插件直接复用，不要再各自抄一遍：

```csharp
// 相机：CameraBase 已拦 ConnectDev
// 轴卡：MotionBase.EnsureCanConnect()，实现类 Init() 首行调用（不要只拦 UI 的 ConnectCommand，
//       OnDeserialized 打开方案时也会直接调 Init，那条路径绕过界面）
public override void Init()
{
    if (!EnsureCanConnect()) { Connected = false; return; }
    // ...连真实硬件
}
```

> 激光是接口（`ILaserDevice`）不是基类，没有基类拦截点，所以做成两层：
> ① 接口新增 `IsSimulationDevice`，厂商实现必须返回 `false` 并在 `Initial()` 首行调
> `EnsureRealDeviceAllowed` —— 少写这一项编译期就过不去，不会再像以前那样静默漏拦；
> ② 「触发激光」模块是所有出光的唯一出口，那里再做一次匹配校验（仿真开禁止驱动真机、仿真关禁止虚拟出光），
> 不匹配直接判 NG 并返回 `false`，不再往下走进「等待激光结束」。

---

## 4. 当前覆盖范围（已完成 / 未完成）

**已完成**

- 平台级开关、持久化、审计、状态栏警示、偏好设置入口。
- 真实相机连接拦截（`CameraBase` 基类统一处理，5 家厂商相机全部生效）。
- **仿真开启时断开全部真实设备**：相机 / 轴卡 / 激光器 / PLC 一次断干净，虚拟设备与虚拟寄存器保留
  （`VisionHostRuntime.DisconnectRealDevices`）。以前只断相机，先连真轴卡再开仿真，运动指令仍会下发。
- 虚拟相机插件（`src/WhTechGP.Vision/Plugins/VisionCamera/Plugin.CameraVirtual`），支持图片循环、帧间隔、示例图自动生成。
- **真实轴卡连接拦截**（`MotionBase.EnsureCanConnect()`，`ZMotionControl.Init()` 首行调用）。
- **虚拟轴卡插件**（`src/WhTechGP.Vision/Plugins/MotionVirtual/Plugin.MotionVirtual`）：4 轴 / 24 DI / 20 DO 的内存模型，
  `Busy`/`Inp`/`HomeDone` 时序真实存在，软限位、JOG、回零齐全。
- **虚拟激光器插件**（`src/WhTechGP.Vision/Plugins/LaserDevice/Plugin.LaserVirtual`）：按配置耗时回调 `MarkEnd`，
  防重入 + 残留自动复位，只在仿真下出光；仿真关闭时拒绝连接（不再"连上了却打不出来"）。
- **激光链路超时兜底**：「等待激光结束」新增 `WaitTimeOut`（默认 60000ms，可配，旧方案字段为 0 时自动兜默认）；
  「触发激光」打标失败时返回 `false` 而不是无条件 `true`。两条合起来，`MarkEnd` 丢失不会再永久阻塞流程线程。

- **PLC 仿真（虚拟 PLC）**：`ECommunacation` 层实现，仿真开启时 PLC 的 `Connect` 只建立**逻辑连接**
  （`IsSimulated=true`），`ReadRegister`/`WriteRegister` 全部走 `PlcSimulationStore` 的内存寄存器表，
  **不下发任何真实 Modbus 地址**。PLC通讯 / PLC读取 / PLC写入 三个模块无需改动即可在无 PLC 的机器上跑通。
  寄存器语义按真实实现对齐（布尔读回 `True`/`False`、写只认 `"1"`；整型按 16/32/64 位截断；浮点按 32/64 位；
  字符串读恒空），避免「仿真通过、现场不对」。开启仿真时寄存器表自动清空。

**未完成（有意留白）**

- **PLC 被动写入（虚拟从站）**：现在虚拟 PLC 只响应视觉侧的读写，没有实现「外部 Modbus 从站可连入、
  可被第三方工具写值」的形态。需要模拟「PLC 主动给视觉发信号」的演示时，目前只能靠 `PlcSimulationStore.Set`
  预置初值（或先跑一个 PLC写入 模块）。真要做虚拟从站，建议单独做成一个可选插件，不要塞进通讯管理类。

> 轴卡与激光为什么必须给虚拟设备、不能只做拦截：运动模块靠轮询 `SelectedAxis.Busy` / `HomeDone` 判断结束，
> 等待激光结束模块是无超时的 `AutoResetEvent.WaitOne()`。只拒绝连接 → Busy 永不置位（模块瞬间"成功"但轴没动）
> 或 `MarkEnd` 永不回调（流程线程永久阻塞），两种结果都比不做仿真更糟。

---

## 5. 验证记录（2026-11-23）

**插件加载缺陷顺手修掉了。** `PluginService.InitPlugin()` 原写法是
`AppDomain.CurrentDomain.Load(Assembly.LoadFile(path).GetName())`：先 `LoadFile` 拿到程序集，再**按名字**加载一次。
第二次加载要求 CLR 能在宿主目录按名探测到同名 dll，而插件实际位于 `Plugins/` 子目录，于是抛
`FileNotFoundException`——表现为「插件文件明明在目录里，却报找不到」。虚拟相机一开始就是卡在这里。

改为 `AssemblyLoadContext.Default.LoadFromAssemblyPath(...)`（并先按简单名复用已加载实例）：

- 装入**默认**上下文，复用同一条依赖解析链（默认上下文缓存 + `AssemblyResolve` 兜底），
  不再需要「按名探测宿主目录」这一步；
- 不用 `Assembly.LoadFile` 是因为 .NET Core 下它每次开新上下文，插件里的 `CameraBase` 会与宿主各持一份类型，
  `IsAssignableFrom` 判定失效、插件被静默跳过——比加载失败更难查。

**实测结果**

| 项目 | 结果 |
|---|---|
| 启动日志 `视觉插件已注册：相机 5、模块 56、轴卡 2、激光 1` | 通过（虚拟相机/虚拟轴卡/虚拟激光器都已进入；轴卡原为 1、激光原为 0） |
| 剩余加载失败 | 1 个，仅 `Plugin.CameraDaHeng.dll`（缺厂商 SDK `GxIAPINET.dll`，与本次改动无关，历史既有） |
| `--selfcheck` | 退出码 1，失败 5 项，均为既有问题（WCS CRUD 页面缺失、菜单折叠分组、两处文本对比度、DataGridColumn 表头本地化），无新增 |
| 主框架离屏快照（`--shot-shell`，临时把 `Simulation.Enabled` 置 true） | 通过：状态栏出现橙色「全局仿真已开启」标签，布局无挤压/错位；验证后已把该设置行删除，默认状态关闭 |
| 虚拟相机端到端冒烟（8 项） | 全部通过：仿真关闭不拦截真机 → 开启后拦截（异常文案含引导）→ 虚拟相机连接成功 1280×960 → 示例图自动生成 → 连续抓帧 3/3 → 图像尺寸正确 → 关闭仿真后拒绝出图 → 真机恢复可连接 |
| 虚拟轴卡 / 虚拟激光器冒烟（29 项） | 全部通过：轴列表 4/24/20 建立 → 绝对/相对运动位置正确 → 运动期间 `Busy` 真为 true 且到位后落下 → `Inp` 置位 → 回零给出 `HomeDone` 且位置回到 `HomeOffset` → 越软限位被拒且不乱置限位信号 → JOG 撞限位自动停并置 `Pot` → `Stop` 立即停 → 虚拟输出设定与回读一致 → **仿真开启时真实 `ZMotionControl.Init` 被拦截（Connected=false，不触达 SDK）** → 激光关仿真拒绝出光、开仿真可打标、`IsMarking` 正确、重入被拒、`MarkEnd` 回调 1 次、图档缺失不阻断、无编辑器不假装成功 |
| 激光链路兜底 + 断开真实设备（2026-11-23 补，8 项） | 全部通过：仿真关闭 `Initial()=false` 且 `IsInit=false` → 仿真关闭 `StartMarkExt()=false`（不产生假成功）→ 仿真开启且未手动初始化时自动补初始化并打标成功 → `MarkEnd` 回调 1 次 → `MarkDurationMs=0` 时回调耗时 62ms（不早于 40ms，保证「等待激光结束」先进入 `WaitOne`）→ 重入被拒、只回调 1 次。另：全解决方案 `Rebuild` 0 错误，改动文件 0 新增警告 |


冒烟测试是临时工程（非交付物），跑完已删除；覆盖的是「连接 / 抓帧 / 互锁」这条最容易在演示现场翻车的路径。

---

## 6. 安全约束

1. **仿真开启时真实设备（相机 / 轴卡 / 激光器）拒绝连接**，异常信息明确写出“全局仿真模式已开启”，不会被误认为驱动故障。
2. **状态栏常驻 + 通知 + 审计**三处可见，避免操作员在仿真状态下误判生产结果。
3. **虚拟设备只在仿真下工作**，仿真关闭后不会静默返回旧图、也不会“假装打过”。
4. 配置文件损坏/数据库不可用时按**关闭仿真**处理（宁可真实设备可用，也不静默进入仿真）。
5. **切换瞬间断开已连接的真实设备**：先连真轴卡、再打开仿真，轴卡会被 `Close()`（句柄置 0），
   不会出现“开关已开、真机还在动”。关闭仿真不自动重连，由用户手动决定连哪台。
6. **PLC 仿真不碰网络**：仿真下 `ECommunacation.Connect` 直接返回虚拟连接，读写不进 HslCommunication，
   连 `127.0.0.1:502` 都不会去试；寄存器表在开启仿真时清空，不会把上一次仿真的值当成现场信号。

---

## 7. 代码索引

| 文件 | 作用 |
|---|---|
| `src/WhTechGP.Core/Simulation/SimulationContracts.cs` | `ISimulationService` / `ISimulationAware` / `SimulationRuntime` / `SimulationBlockedException` |
| `src/WhTechGP.Application/Services/SimulationService.cs` | 状态持久化、审计、通知、事件广播 |
| `src/WhTechGP.Application/ViewModels/MainViewModel.cs` | 状态栏文案、偏好设置命令、事件订阅 |
| `src/WhTechGP.Presentation/Views/MainWindow.xaml` | 状态栏警示、偏好设置入口 |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Core/CameraBase.cs` | 真实相机连接拦截 + `IsSimulationDevice` |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Core/MotionBase.cs` | 真实轴卡拦截入口 `EnsureCanConnect()` + `IsSimulationDevice` |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Core/ILaserDevice.cs` | 激光契约：`IsSimulationDevice`（厂商实现必须返回 false 并在 `Initial()` 拦截） |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Vision/VisionHostRuntime.cs` | 仿真开启时断开真实相机 / 轴卡 / 激光器 / PLC（`DisconnectRealDevices`） |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Communacation/ECommunacation.cs` | PLC 虚拟连接：`IsSimulated`，读写分流到 `PlcSimulationStore` |
| `src/WhTechGP.Vision/WhTechGP.VisionHost/Communacation/PlcSimulationStore.cs` | 虚拟 PLC 寄存器表（按通讯 Key + 地址，位宽/布尔语义对齐真实实现） |
| `src/WhTechGP.Vision/Plugins/ZMotion/Plugin.ZMotion/ZMotionControl.cs` | `Init()` 首行拦截（唯一开句柄处，反序列化也走这里） |
| `src/WhTechGP.Vision/Plugins/VisionCamera/Plugin.CameraVirtual/` | 虚拟相机实现 |
| `src/WhTechGP.Vision/Plugins/MotionVirtual/Plugin.MotionVirtual/` | 虚拟轴卡：`VirtualMotion`（卡）+ `VirtualAxis`（位置模型）+ `VirtualIOOut` |
| `src/WhTechGP.Vision/Plugins/LaserDevice/Plugin.LaserVirtual/` | 虚拟激光器：`MarkEnd` 回调 + 防重入 |
| `src/WhTechGP.Vision/Plugins/LaserTools/Plugin.MMLaser/` | 「触发激光」：仿真/设备类型匹配校验 + 打标失败返回 false |
| `src/WhTechGP.Vision/Plugins/LaserTools/Plugin.WaitLaserFinish/` | 「等待激光结束」：`WaitTimeOut` 超时兜底 + 反序列化后补订阅 `MarkEnd` |
