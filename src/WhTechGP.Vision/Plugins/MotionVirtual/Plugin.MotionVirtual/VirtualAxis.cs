using System;
using System.ComponentModel;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;

namespace Plugin.MotionVirtual
{
    /// <summary>
    /// 虚拟轴的运动阶段。用它一个状态机管住定位/回零/JOG 三条路径，
    /// 避免几个 bool 互相打架（例如定位中又被 JOG 抢走，Busy 就永远落不下来）。
    /// </summary>
    public enum eVirtualAxisState
    {
        空闲 = 0,
        定位中 = 1,
        回零中 = 2,
        JOG中 = 3,
    }

    /// <summary>
    /// 仿真虚拟轴：只在内存里维护位置模型，不连任何硬件。
    /// <para>
    /// 设计原则是「时序要真、数值要假」：位置是我们编的，但 <c>Busy</c>、<c>HomeDone</c>、<c>Inp</c>
    /// 的上升下降沿必须真实存在 —— 因为流程模块是靠轮询这几个信号判断结束的
    /// （<c>SingleAxisMoveViewModel</c> 里就是 <c>while(!CancelWait &amp;&amp; SelectedAxis.Busy)</c>，
    /// 没有超时）。若虚拟轴一步到位、Busy 从没为 true，模块会「瞬间成功但位置没动」，
    /// 仿真就变成了假验证。
    /// </para>
    /// </summary>
    [Serializable]
    public class VirtualAxis : AxisParam
    {
        private eVirtualAxisState _state = eVirtualAxisState.空闲;
        private double _startPos;
        private double _targetPos;
        private double _elapsedMs;
        private double _durationMs;
        private int _jogDir = 1;
        private double _jogVel;

        public VirtualAxis(int scanPeriodMs)
        {
            ScanPeriodMs = scanPeriodMs > 0 ? scanPeriodMs : 10;
        }

        #region 仿真参数
        private double _maxPos = 10000;
        /// <summary>
        /// 正向软限位。默认放到 ±10000，是为了不干扰正常演示；要验证越界保护时自己收紧。
        /// </summary>
        [Category("仿真"), Description("正向软限位，JOG 撞到即停"), DisplayName("正向软限位")]
        public double MaxPos
        {
            get { return _maxPos; }
            set { Set(ref _maxPos, value); }
        }

        private double _minPos = -10000;
        [Category("仿真"), Description("负向软限位"), DisplayName("负向软限位")]
        public double MinPos
        {
            get { return _minPos; }
            set { Set(ref _minPos, value); }
        }

        private int _minMoveDurationMs = 50;
        /// <summary>
        /// 一次定位的最短耗时。太快的话「等 Busy 落下」的分支一闪而过，测不出问题。
        /// </summary>
        [Category("仿真"), Description("一次定位的最短耗时(ms)"), DisplayName("最短定位时间")]
        public int MinMoveDurationMs
        {
            get { return _minMoveDurationMs; }
            set { Set(ref _minMoveDurationMs, Math.Max(0, value)); }
        }

        private int _maxMoveDurationMs = 1200;
        /// <summary>
        /// 一次定位的最长耗时。按真实速度算可能要几十秒（5mm/s 跑 100mm），演示没法看，所以夹住。
        /// </summary>
        [Category("仿真"), Description("一次定位的最长耗时(ms)"), DisplayName("最长定位时间")]
        public int MaxMoveDurationMs
        {
            get { return _maxMoveDurationMs; }
            set { Set(ref _maxMoveDurationMs, Math.Max(1, value)); }
        }

        private int _homeDurationMs = 300;
        [Category("仿真"), Description("回零耗时(ms)"), DisplayName("回零耗时")]
        public int HomeDurationMs
        {
            get { return _homeDurationMs; }
            set { Set(ref _homeDurationMs, Math.Max(0, value)); }
        }

        /// <summary>扫描周期，由所属虚拟卡下发，与卡的扫描线程保持一致。</summary>
        [Browsable(false)]
        public int ScanPeriodMs { get; set; } = 10;
        #endregion

        #region 轴运动
        public override bool ClearAlm(uint mode = 0)
        {
            Alm = false;
            Logger.AddLog($"{AxisName}: 已清除报警（仿真）", eMsgType.Info);
            return true;
        }

        public override bool Disable()
        {
            // 下使能要连正在跑的运动一起停掉，否则 Busy 会一直挂着
            StopInternal("下使能");
            SvOn = false;
            return true;
        }

        public override bool Enable()
        {
            SvOn = true;
            return true;
        }

        public override void Home()
        {
            EnsureServoOn("回零");

            HomeDone = false;
            HomeMsg = "回零中（仿真）...";
            Busy = true;
            Inp = false;
            CurVel = 0;
            _elapsedMs = 0;
            _state = eVirtualAxisState.回零中;
        }

        public override bool MoveAbs(double pos, double vel)
        {
            EnsureServoOn("绝对运动");

            if (pos > MaxPos || pos < MinPos)
            {
                // 不置限位信号：轴并没有真的走到那儿，置位会让调试人员以为撞了硬限位
                Logger.AddLog(
                    $"{AxisName}: 目标位置 {pos:0.###} 超出软限位 [{MinPos:0.###}, {MaxPos:0.###}]，已拒绝（仿真）",
                    eMsgType.Warn);
                return false;
            }

            return StartMoveTo(pos, vel);
        }

        public override bool MoveRel(double pos, double vel)
        {
            return MoveAbs(CurPos + pos, vel);
        }

        public override bool MoveJog(eDirection dir, double vel)
        {
            EnsureServoOn("JOG");

            double speed = vel > 0.001 ? vel : JogVel;
            if (speed <= 0.001)
            {
                Logger.AddLog($"{AxisName}: JOG 速度未配置，无法点动（仿真）", eMsgType.Warn);
                return false;
            }

            _jogDir = dir == eDirection.Positive ? 1 : -1;
            _jogVel = speed;
            _elapsedMs = 0;
            _state = eVirtualAxisState.JOG中;
            Busy = true;
            Inp = false;
            CurVel = speed;
            return true;
        }

        public override bool Stop(int mode = 2)
        {
            StopInternal("停止指令");
            return true;
        }
        #endregion

        #region 状态刷新
        /// <summary>
        /// 一个扫描周期的推进。由所属虚拟卡的扫描线程按 <see cref="ScanPeriodMs"/> 周期调用，
        /// 与真实轴卡「后台线程轮询 UpdateData」的结构保持一致。
        /// </summary>
        public override void UpdateData()
        {
            int dt = ScanPeriodMs > 0 ? ScanPeriodMs : 10;

            switch (_state)
            {
                case eVirtualAxisState.定位中:
                    _elapsedMs += dt;
                    if (_elapsedMs >= _durationMs)
                    {
                        CurPos = Math.Round(_targetPos, 3);
                        Arrive();
                    }
                    else
                    {
                        CurPos = Math.Round(
                            _startPos + (_targetPos - _startPos) * _elapsedMs / _durationMs, 3);
                    }
                    break;

                case eVirtualAxisState.回零中:
                    _elapsedMs += dt;
                    if (_elapsedMs >= HomeDurationMs)
                    {
                        CurPos = Math.Round(HomeOffset, 3);
                        Org = Math.Abs(HomeOffset) < 0.001;
                        HomeMsg = "回零完成（仿真）";
                        // 真实轴卡回零失败也会置 HomeDone（否则等它的模块会永久阻塞），这里必定成功
                        HomeDone = true;
                        Arrive();
                    }
                    break;

                case eVirtualAxisState.JOG中:
                    CurPos = Math.Round(CurPos + _jogDir * _jogVel * dt / 1000.0, 3);
                    if (CurPos >= MaxPos)
                    {
                        CurPos = Math.Round(MaxPos, 3);
                        Pot = true;
                        StopInternal("撞到正向软限位");
                    }
                    else if (CurPos <= MinPos)
                    {
                        CurPos = Math.Round(MinPos, 3);
                        Net = true;
                        StopInternal("撞到负向软限位");
                    }
                    break;
            }

            // 离开限位位置后信号复位，避免限位灯常亮
            if (_state != eVirtualAxisState.JOG中)
            {
                if (CurPos < MaxPos)
                    Pot = false;
                if (CurPos > MinPos)
                    Net = false;
            }
        }
        #endregion

        #region 参数设置（虚拟轴直接接受，不落任何硬件）
        public override bool SetEncoderResolution(int value)
        {
            EncoderResolution = value;
            return true;
        }

        public override bool SetFeed(float fValue)
        {
            Feed = (int)fValue;
            return true;
        }

        public override bool GetFeed(ref float pfValue)
        {
            pfValue = Feed;
            return true;
        }

        public override bool SetAcc(double fValue)
        {
            Acc = fValue;
            return true;
        }

        public override bool SetDec(double fValue)
        {
            return true;
        }

        public override bool SetAcc(int feed)
        {
            Acc = feed;
            return true;
        }
        #endregion

        #region 内部
        /// <summary>
        /// 未使能时自动补一次使能。
        /// 为什么不是拒绝：流程模块调用运动指令后只等 <c>Busy</c>，不看返回值
        /// （<c>MoveAbs</c> 返回 false 时 Busy 不会置位），模块会「瞬间成功但轴没动」——
        /// 这种假成功比报错更难查。仿真设备宁可自己使能再动，也不要制造假结果。
        /// </summary>
        private void EnsureServoOn(string action)
        {
            if (SvOn)
                return;

            SvOn = true;
            Logger.AddLog($"{AxisName}: {action}前检测到未使能，虚拟轴已自动使能（仿真）", eMsgType.Info);
        }

        private bool StartMoveTo(double pos, double vel)
        {
            double distance = Math.Abs(pos - CurPos);
            double speed = vel > 0.001 ? vel : 0.001; // 速度配成 0 时不要除零
            double duration = distance / speed * 1000.0;
            int ms = (int)Math.Round(duration);
            ms = Math.Min(Math.Max(ms, MinMoveDurationMs), MaxMoveDurationMs);

            _startPos = CurPos;
            _targetPos = pos;
            GoalPt = pos;
            _elapsedMs = 0;
            _durationMs = Math.Max(ms, 1); // 0 会让下面的比例除法除零
            _state = eVirtualAxisState.定位中;
            Busy = true;
            Inp = false;
            CurVel = vel;
            return true;
        }

        private void Arrive()
        {
            _state = eVirtualAxisState.空闲;
            Busy = false;
            CurVel = 0;
            Inp = true;
        }

        private void StopInternal(string reason)
        {
            if (_state == eVirtualAxisState.空闲)
                return;

            _state = eVirtualAxisState.空闲;
            Busy = false;
            CurVel = 0;
            Inp = true;
            Logger.AddLog($"{AxisName}: {reason}，运动已停止（仿真），当前位置 {CurPos:0.###}", eMsgType.Info);
        }
        #endregion
    }
}
