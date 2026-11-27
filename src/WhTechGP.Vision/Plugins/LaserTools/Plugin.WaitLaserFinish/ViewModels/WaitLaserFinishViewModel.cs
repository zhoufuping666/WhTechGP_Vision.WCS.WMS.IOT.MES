using EventMgrLib;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VM.Start.Attributes;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;
using VM.Start.Events;
using VM.Start.ViewModels;

namespace Plugin.WaitLaserFinish.ViewModels
{
    [Category("激光工具")]
    [DisplayName("等待激光结束")]
    [ModuleImageName("Delay")]
    [Serializable]
    public class WaitLaserFinishViewModel : ModuleBase
    {
        [NonSerialized]
        private AutoResetEvent m_finishLaserSignal = new AutoResetEvent(false);

        /// <summary>本轮等待是否被「停止项目」打断。跨线程写，用 volatile。</summary>
        [NonSerialized]
        private volatile bool m_aborted;

        private int _waitTimeOut = 60000;
        /// <summary>
        /// 等待超时(ms)。
        /// <para>
        /// 原来的 <c>WaitOne()</c> 没有超时：只要 <see cref="ILaserDevice.MarkEnd"/> 不来
        /// （打标失败、设备掉线、虚拟激光被拒），流程线程就永久阻塞，只能人工点停止。
        /// 超时兜底不是「猜」结果，而是让失败可见、流程能继续往 NG 分支走。
        /// </para>
        /// </summary>
        [Category("激光工具")]
        [DisplayName("等待超时(ms)")]
        [Description("超过该时间仍未收到打标结束回调，判定 NG 并结束等待。默认 60000，请按实际打标耗时留足余量。")]
        public int WaitTimeOut
        {
            // 旧方案反序列化后字段为 0（BinaryFormatter 不走 setter），读的时候兜回默认值，
            // 否则界面上显示 0、实际却按 60 秒跑，两边不一致更难查。
            get { return _waitTimeOut > 0 ? _waitTimeOut : 60000; }
            set { Set(ref _waitTimeOut, value > 0 ? value : 60000); }
        }

        public override bool ExeModule()
        {
            Stopwatch.Restart();
            m_aborted = false;
            try
            {
                if (m_finishLaserSignal == null)
                    m_finishLaserSignal = new AutoResetEvent(false);
                m_finishLaserSignal.Reset();

                // 旧 .vm 方案里没有 WaitTimeOut 这个字段，BinaryFormatter 反序列化不会走属性 setter，
                // 字段取到的是 0；属性 getter 已兜回默认值，这里读属性而不是读字段。
                int timeOut = WaitTimeOut;

                bool signaled = m_finishLaserSignal.WaitOne(timeOut);

                // 被「停止项目」打断时 OnProjStop 已经置过 NG；
                // 这里必须直接返回，否则会把 NG 覆盖成 OK（停止后显示成功）。
                if (m_aborted)
                    return false;

                if (!signaled)
                {
                    ChangeModuleRunStatus(eRunStatus.NG);
                    Logger.AddLog(
                        $"等待激光结束超时（{timeOut}ms）：未收到打标结束回调。"
                            + "请检查激光器是否已连接、图档是否已加载，以及「触发激光」是否返回成功。",
                        eMsgType.Warn);
                    return false;
                }

                ChangeModuleRunStatus(eRunStatus.OK);
                return true;
            }
            catch (Exception ex)
            {
                ChangeModuleRunStatus(eRunStatus.NG);
                Logger.GetExceptionMsg(ex);
                return false;
            }
        }

        public ObservableCollection<ILaserDevice> LaserModels { get; set; } =
            LaserSetViewModel.Ins.LaserModels;

        ILaserDevice _SelectedLaserModel;

        public ILaserDevice SelectedLaserModel
        {
            get => _SelectedLaserModel;
            set
            {
                _SelectedLaserModel = value;
                _SelectedLaserModel.MarkEnd -= OnLaserMarkEnd;
                _SelectedLaserModel.MarkEnd += OnLaserMarkEnd;
                RaisePropertyChanged();
            }
        }

        public WaitLaserFinishViewModel()
        {
            EventMgr.Ins.GetEvent<ProjStopEvent>().Subscribe(OnProjStop, true);
        }

        /// <summary>
        /// 反序列化后补订阅 <see cref="ILaserDevice.MarkEnd"/>。
        /// <para>
        /// 订阅写在 <see cref="SelectedLaserModel"/> 的 setter 里，而 BinaryFormatter 反序列化是直接写
        /// <c>_SelectedLaserModel</c> 字段、不走 setter —— 打开方案后订阅就丢了，
        /// 「等待激光结束」永远等不到回调，只能等满超时判 NG。这里补一次（先减后加，避免重复订阅）。
        /// </para>
        /// </summary>
        [OnDeserialized]
        internal void OnDeserializedMethod(StreamingContext context)
        {
            if (_SelectedLaserModel == null)
                return;

            _SelectedLaserModel.MarkEnd -= OnLaserMarkEnd;
            _SelectedLaserModel.MarkEnd += OnLaserMarkEnd;
        }

        private void OnProjStop()
        {
            // 停止项目必须立刻释放等待线程，不能再按 IsMarking 判断：
            // MarkEnd 丢失（打标失败、设备掉线、虚拟激光被拒）时 IsMarking 可能已是 false，
            // 按旧判断就不放行，人工停止形同虚设，要等满超时才走。
            m_aborted = true;
            StopWaitLaserFinsihSignal();
            ChangeModuleRunStatus(eRunStatus.NG);
        }

        /// <summary>
        /// 激光结束
        /// </summary>
        /// <param name="obj"></param>
        private void OnLaserMarkEnd(int obj)
        {
            if (m_finishLaserSignal == null)
                m_finishLaserSignal = new AutoResetEvent(false);
            m_finishLaserSignal.Set(); //停止阻塞
        }

        /// <summary>
        /// 停止等待激光结束信号
        /// </summary>
        public void StopWaitLaserFinsihSignal()
        {
            lock (this)
            {
                if (m_finishLaserSignal == null)
                    m_finishLaserSignal = new AutoResetEvent(false);
                m_finishLaserSignal.Set(); //停止阻塞 当项目停止的时候 停止阻塞
            }
        }
    }
}