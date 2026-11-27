using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.Serialization;
using System.Threading;
using EventMgrLib;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;
using VM.Start.Events;
using VM.Start.Models;
using WhTechGP.Core.Simulation;

namespace Plugin.MotionVirtual
{
    /// <summary>
    /// 仿真虚拟轴卡：不连任何控制器，轴位置与 IO 全在内存里维护。
    /// <para>
    /// 存在的理由不是「让界面能点」，而是让流程能<b>跑完一遍</b>：
    /// 运动模块靠轮询 <c>SelectedAxis.Busy</c> / <c>HomeDone</c> 判断结束，且没有超时；
    /// 只拒绝连接的话，Busy 永远不置位 → 模块「瞬间成功但位置没动」，
    /// HomeDone 永远为 false → 回零模块永久阻塞。两种结果都比没仿真更糟。
    /// </para>
    /// <para>
    /// 与虚拟相机同一套约定：<see cref="IsSimulationDevice"/> 为 true，不受「全局仿真禁止连真实设备」的拦截；
    /// 但真正的数值是假的，所以日志里所有关键动作都带「（仿真）」标记，避免被当成真机结果。
    /// </para>
    /// </summary>
    [Category("轴卡")]
    [DisplayName("虚拟轴卡（仿真）")]
    [Serializable]
    public class VirtualMotion : MotionBase
    {
        [NonSerialized]
        private Thread _scanThread;
        [NonSerialized]
        private volatile bool _scanning;

        public VirtualMotion()
        {
        }

        /// <summary>虚拟设备：全局仿真开启时仍允许连接。</summary>
        [Browsable(false)]
        public override bool IsSimulationDevice => true;

        #region 仿真参数
        private int _axisCount = 4;
        [Category("仿真"), Description("轴数量，默认 4 对齐 ECI3428。只在首次建立轴列表时生效，改完需删除设备重新添加"),
         DisplayName("轴数量")]
        public int AxisCount
        {
            get { return _axisCount; }
            set { Set(ref _axisCount, Math.Max(1, value)); }
        }

        private int _diCount = 24;
        [Category("仿真"), Description("输入点数"), DisplayName("输入点数")]
        public int DICount
        {
            get { return _diCount; }
            set { Set(ref _diCount, Math.Max(0, value)); }
        }

        private int _doCount = 20;
        [Category("仿真"), Description("输出点数"), DisplayName("输出点数")]
        public int DOCount
        {
            get { return _doCount; }
            set { Set(ref _doCount, Math.Max(0, value)); }
        }

        private int _scanPeriodMs = 10;
        [Category("仿真"), Description("状态刷新周期(ms)，与真实卡 5~10ms 的轮询节奏一致"), DisplayName("刷新周期")]
        public int ScanPeriodMs
        {
            get { return _scanPeriodMs; }
            set { Set(ref _scanPeriodMs, Math.Max(5, value)); }
        }
        #endregion

        /// <summary>
        /// 反序列化即连接。真实轴卡（ZMotionControl）也是这么做的，
        /// 打开方案文件就等于连设备，虚拟卡保持同一行为，方案切换时不用额外点「连接」。
        /// </summary>
        [OnDeserialized]
        internal void OnDeserializedMethod(StreamingContext context)
        {
            Init();
        }

        public override void Init()
        {
            if (Axis == null)
                Axis = new ObservableCollection<AxisParam>();
            if (DI == null)
                DI = new ObservableCollection<IOIn>();
            if (DO == null)
                DO = new ObservableCollection<IOOut>();

            if (Axis.Count == 0)
            {
                for (int i = 0; i < AxisCount; i++)
                {
                    Axis.Add(new VirtualAxis(ScanPeriodMs)
                    {
                        CardID = 0,
                        AxisID = (short)i,
                        AxisName = $"{i + 1}轴",
                    });
                }
            }

            // 扫描周期可能被用户改过，逐轴下发，保证推进步长与线程节拍一致
            foreach (var item in Axis)
            {
                if (item is VirtualAxis vAxis)
                    vAxis.ScanPeriodMs = ScanPeriodMs;
            }

            if (DI.Count == 0)
            {
                for (int i = 0; i < DICount; i++)
                    DI.Add(new IOIn { CardID = 0, InputID = (short)i });
            }

            if (DO.Count == 0)
            {
                for (int i = 0; i < DOCount; i++)
                    DO.Add(new VirtualIOOut { CardID = 0, OutputID = (short)i });
            }

            foreach (var item in Axis)
            {
                if (item.IsEnable)
                    item.Enable();
            }

            Connected = true;
            EventMgr.Ins.GetEvent<MotionConnectEvent>().Publish(true);
            EventMgr.Ins.GetEvent<HardwareChangedEvent>().Publish();
            StartScan();

            Logger.AddLog(
                $"虚拟轴卡已连接：{Axis.Count} 轴 / {DI.Count} 输入 / {DO.Count} 输出（仿真，不接真实硬件）",
                eMsgType.Info);

            if (!SimulationRuntime.IsEnabled)
            {
                // 不阻止使用（阻止会让流程假成功或卡死），但必须让人知道现在的结果不是真机结果
                Logger.AddLog(
                    "警告：当前未开启全局仿真，虚拟轴卡仍会运动，但轴位置与 IO 都是模拟值，不能当真机结果使用。",
                    eMsgType.Warn);
            }
        }

        public override void Close()
        {
            _scanning = false;
            Connected = false;
            EventMgr.Ins.GetEvent<MotionConnectEvent>().Publish(false);
            Logger.AddLog("虚拟轴卡已断开（仿真）", eMsgType.Info);
        }

        /// <summary>
        /// 一次状态扫描：推进所有启用轴的位置模型。
        /// 与真实卡一致（ZMotionControl 也是在一个后台循环里逐轴调 UpdateData）。
        /// </summary>
        public override void UpdateData()
        {
            foreach (var item in Axis)
            {
                if (item.IsEnable)
                    item.UpdateData();
            }
        }

        private void StartScan()
        {
            if (_scanning)
                return;

            _scanning = true;
            _scanThread = new Thread(ScanLoop)
            {
                IsBackground = true,
                Name = "VirtualMotionScan",
            };
            _scanThread.Start();
        }

        private void ScanLoop()
        {
            int period = ScanPeriodMs > 0 ? ScanPeriodMs : 10;
            while (_scanning)
            {
                try
                {
                    Thread.Sleep(period);
                    UpdateData();
                }
                catch (Exception ex)
                {
                    // 后台线程抛异常会直接结束进程，这里必须吃掉并留痕
                    Logger.AddLog($"虚拟轴卡状态刷新异常（仿真）：{ex.Message}", eMsgType.Warn);
                }
            }
        }
    }
}
