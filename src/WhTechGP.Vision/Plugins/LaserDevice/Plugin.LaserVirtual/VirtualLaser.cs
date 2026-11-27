using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;
using WhTechGP.Core.Simulation;

namespace Plugin.LaserVirtual
{
    /// <summary>
    /// 仿真虚拟激光器。
    /// <para>
    /// 它在本仓库里不只是「仿真凑数」：接这个实现之前 <c>PluginDic_Laser</c> 一直是空的
    /// （启动日志「激光 0」），激光工具（触发激光 / 等待激光结束）根本没有设备可选。
    /// 这个实现顺便把激光链路从「无设备」变成「能跑通」。
    /// </para>
    /// <para>
    /// 仿真与设备类型的匹配规则（否则仿真开关形同虚设）：
    /// <list type="bullet">
    /// <item>仿真关闭 → 本设备拒绝连接（<see cref="Initial"/> 返回 false），也不出光。</item>
    /// <item>仿真开启 → 真实激光器由 <c>触发激光</c> 模块统一拦下（激光是接口，没有基类基拦截点）。</item>
    /// <item>将来接厂商实现：<see cref="IsSimulationDevice"/> 必须返回 false，
    /// 并在 <see cref="Initial"/> 首行调用 <c>SimulationRuntime.EnsureRealDeviceAllowed</c>。</item>
    /// </list>
    /// </para>
    /// <para>
    /// 最关键的一条：<b>打完必须回调 <see cref="MarkEnd"/></b>。
    /// <c>WaitLaserFinishViewModel</c> 等的是 <c>m_finishLaserSignal.WaitOne(超时)</c>，
    /// 不回调会一直等到超时判 NG —— 有兜底，但那是失败路径，不是正常路径。
    /// </para>
    /// </summary>
    [Category("激光")]
    [DisplayName("虚拟激光器（仿真）")]
    [Serializable]
    public class VirtualLaser : ILaserDevice
    {
        private DateTime _markingStart = DateTime.MinValue;

        public VirtualLaser()
        {
        }

        /// <summary>
        /// 厂商 SDK 控件对象，虚拟设备没有。
        /// 设备管理页把 LaserControl 作为内容托管，null 表示该区域空白。
        /// </summary>
        [Browsable(false)]
        public object LaserControl
        {
            get { return null; }
        }

        #region 标识
        private string _laserName = "Dev_Virtual";
        [Category("激光"), Description("设备名称"), DisplayName("设备名称")]
        public string LaserName
        {
            get { return _laserName; }
            set { _laserName = value; }
        }

        private string _laserFilePath;
        [Category("激光"), Description("激光图档路径（仿真不下发，仅记录）"), DisplayName("激光图档")]
        public string LaserFilePath
        {
            get { return _laserFilePath; }
            set { _laserFilePath = value; }
        }

        private int _laserIndex;
        [Browsable(false)]
        public int LaserIndex
        {
            get { return _laserIndex; }
            set { _laserIndex = value; }
        }

        private bool _isInit;
        [Browsable(false)]
        public bool IsInit
        {
            get { return _isInit; }
            set { _isInit = value; }
        }

        /// <summary>虚拟设备：不受「全局仿真禁止连真实设备」的拦截，但没开仿真时不允许连接。</summary>
        [Browsable(false)]
        public bool IsSimulationDevice
        {
            get { return true; }
        }

        private bool _isMarking;
        /// <summary>当前是否正在打标。流程停止时会被 <see cref="StartMarkExt"/> 的超时逻辑复位。</summary>
        [Browsable(false)]
        public bool IsMarking
        {
            get { return _isMarking; }
            private set { _isMarking = value; }
        }

        /// <summary>
        /// 打标完成回调。委托不能序列化，方案存盘时必须排除，
        /// 否则 BinaryFormatter 存 .vm 方案会直接抛异常。
        /// </summary>
        [field: NonSerialized]
        public Action<int> MarkEnd { get; set; }
        #endregion

        #region 仿真参数
        private int _markDurationMs = 800;
        /// <summary>
        /// 一次打标的模拟耗时。设成 0 也能跑，但「开始激光 → 等待激光结束」的时序就测不出来了。
        /// </summary>
        [Category("仿真"), Description("单次打标的模拟耗时(ms)"), DisplayName("打标耗时")]
        public int MarkDurationMs
        {
            get { return _markDurationMs; }
            set { _markDurationMs = Math.Max(0, value); }
        }
        #endregion

        private string Tag
        {
            get { return string.IsNullOrWhiteSpace(LaserName) ? "虚拟激光器" : LaserName; }
        }

        #region 生命周期
        public bool Initial()
        {
            // 未开仿真时不允许「看起来连上了」：StartMarkExt 本来就拒绝出光，
            // 若这里还返回 true，设备会显示成已连接、一打标就失败，现场很容易判成设备故障。
            if (!SimulationRuntime.IsEnabled)
            {
                IsInit = false;
                Logger.AddLog(
                    $"{Tag}: 当前未开启全局仿真，虚拟激光器不允许连接（避免把仿真结果当成真的打标结果）。"
                        + "请先在偏好设置中开启全局仿真。",
                    eMsgType.Warn);
                return false;
            }

            IsInit = true;
            Logger.AddLog($"{Tag}: 虚拟激光器已初始化（仿真，不下发任何图档）", eMsgType.Info);
            return true;
        }

        public bool Finish()
        {
            IsMarking = false;
            IsInit = false;
            Logger.AddLog($"{Tag}: 虚拟激光器已释放（仿真）", eMsgType.Info);
            return true;
        }
        #endregion

        #region 图档
        public bool LoadFile(string filePath)
        {
            LaserFilePath = filePath;

            if (string.IsNullOrWhiteSpace(filePath))
            {
                Logger.AddLog($"{Tag}: 图档路径为空（仿真）", eMsgType.Warn);
                return true;
            }

            // 文件缺失不阻断：仿真本来就不读图档内容。但必须留痕，
            // 否则现场会以为「图档选中了就是打这个」，实际什么都没打。
            if (!File.Exists(filePath))
            {
                Logger.AddLog(
                    $"{Tag}: 图档不存在：{filePath}（仿真模式跳过加载，打标位置以图档为准时请先纠正路径）",
                    eMsgType.Warn);
                return true;
            }

            Logger.AddLog($"{Tag}: 已记录图档 {Path.GetFileName(filePath)}（仿真，不加载）", eMsgType.Info);
            return true;
        }

        public bool GoEdit(string filePath)
        {
            // 没有厂商编辑器可调，不假装成功
            Logger.AddLog($"{Tag}: 虚拟激光器没有图档编辑器，请用厂商软件编辑后把文件路径配进来。", eMsgType.Warn);
            return false;
        }

        public bool MarkDataLock()
        {
            return true;
        }

        public bool MarkDataUnLock()
        {
            return true;
        }

        public bool MarkDataRotate(double offsetX, double offsetY, double angle)
        {
            Logger.AddLog(
                $"{Tag}: 图档旋转偏移 X={offsetX:0.###} Y={offsetY:0.###} R={angle:0.###}（仿真，仅记录）",
                eMsgType.Info);
            return true;
        }
        #endregion

        #region 打标
        public bool StartMarkExt(double offsetX = 0, double offsetY = 0, double angle = 0, int iMode = 4)
        {
            if (!SimulationRuntime.IsEnabled)
            {
                Logger.AddLog(
                    $"{Tag}: 虚拟激光器只在全局仿真模式下出光，请先在偏好设置中开启全局仿真。",
                    eMsgType.Warn);
                return false;
            }

            if (!IsInit)
            {
                // 设备页「添加」时会立刻调一次 Initial：那时如果还没开仿真会被拒（IsInit=false）。
                // 仿真中途打开后，不该逼用户删掉设备重新添加，这里补一次初始化即可。
                if (!Initial())
                {
                    Logger.AddLog($"{Tag}: 未初始化，无法打标。请先在设备管理页连接激光器。", eMsgType.Warn);
                    return false;
                }
                Logger.AddLog($"{Tag}: 已自动补做初始化（仿真开启后首次打标）", eMsgType.Info);
            }

            // 防重入。流程被强停时不会有人调 Finish，若一直卡在 IsMarking=true，
            // 这台设备之后就永久不可用了 —— 超过「打标耗时 + 2 秒」视为上次残留，自动复位。
            if (IsMarking)
            {
                double elapsed = (DateTime.Now - _markingStart).TotalSeconds;
                if (elapsed < MarkDurationMs / 1000.0 + 2)
                {
                    Logger.AddLog($"{Tag}: 上一次打标尚未结束（{elapsed:0.0}s），忽略本次打标请求。", eMsgType.Warn);
                    return false;
                }

                Logger.AddLog($"{Tag}: 检测到上一次打标未正常结束，已自动复位后继续（仿真）", eMsgType.Warn);
                IsMarking = false;
            }

            IsMarking = true;
            _markingStart = DateTime.Now;

            int index = LaserIndex;
            Logger.AddLog(
                $"{Tag}: 开始打标（仿真）X={offsetX:0.###} Y={offsetY:0.###} R={angle:0.###}，"
                    + $"模拟耗时 {MarkDurationMs}ms",
                eMsgType.Info);

            Task.Run(async () =>
            {
                try
                {
                    // 最小 50ms：0ms 打标会在「等待激光结束」模块进入 WaitOne 之前就回调，
                    // 信号被那个模块开头的 Reset() 吃掉，只能干等到超时。留一个进入窗口即可，
                    // 对时序没有实际影响（真机打标远不止 50ms）。
                    int delayMs = Math.Max(MarkDurationMs, 50);
                    await Task.Delay(delayMs).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"{Tag}: 打标延时异常（仿真）：{ex.Message}", eMsgType.Warn);
                }
                finally
                {
                    IsMarking = false;

                    // 必须回调：等待激光结束模块是一个无超时的 AutoResetEvent.WaitOne
                    try
                    {
                        MarkEnd?.Invoke(index);
                    }
                    catch (Exception ex)
                    {
                        Logger.AddLog($"{Tag}: 打标完成回调异常（仿真）：{ex.Message}", eMsgType.Warn);
                    }
                }
            });

            return true;
        }
        #endregion
    }
}
