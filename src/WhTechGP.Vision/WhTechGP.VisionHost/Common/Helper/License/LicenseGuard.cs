using System;
using System.Windows.Threading;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Common.RightControl;
using VM.Start.PersistentData;

namespace VM.Start.Common.Helper
{
    /// <summary>
    /// 授权状态守卫。只判定并下发「能不能跑」，不负责关闭宿主进程。
    /// <para>签名令牌优先；旧版注册码由 EncryptionView 校验后显式标记为 Legacy。</para>
    /// </summary>
    public static class LicenseGuard
    {
        private static DispatcherTimer _monitor;

        public static bool IsActivated { get; private set; }
        public static string Mode { get; private set; } = "None";
        public static string DenyReason { get; private set; } = string.Empty;

        static LicenseGuard()
        {
            Refresh();
        }

        public static void Refresh()
        {
            var token = SystemConfig.Ins?.LicenseToken;
            string error = string.Empty;
            if (!string.IsNullOrWhiteSpace(token)
                && LicenseToken.TryVerify(token, out var payload, out error))
            {
                IsActivated = true;
                Mode = "Signed:" + payload.Customer;
                DenyReason = string.Empty;
                return;
            }

            // 旧注册码 / 调试模式无法在此重算（依赖 UI 里的旧机器码算法），保持既有结论
            if (Mode == "Legacy" || Mode == "Debug") return;

            IsActivated = false;
            Mode = "None";
            DenyReason = string.IsNullOrWhiteSpace(error) ? "未检测到有效授权。" : error;
        }

        public static void MarkLegacyActivated()
        {
            IsActivated = true;
            Mode = "Legacy";
            DenyReason = string.Empty;
        }

        public static void MarkDebugActivated()
        {
            IsActivated = true;
            Mode = "Debug";
            DenyReason = string.Empty;
        }

        public static void Deny(string reason)
        {
            IsActivated = false;
            Mode = "Denied";
            DenyReason = reason ?? "授权无效。";
            ApplyRunRights(false);
            try
            {
                Logger.AddLog("授权失效：" + DenyReason + "（已禁用流程运行，宿主保持运行）", eMsgType.Alarm);
            }
            catch
            {
            }
        }

        /// <summary>启动定时复核；授权被篡改/过期后立即禁用运行，但不退出程序。</summary>
        public static void StartMonitor()
        {
            if (_monitor != null) return;
            _monitor = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
            _monitor.Tick += (_, __) =>
            {
                Refresh();
                if (!IsActivated) Deny(DenyReason);
                else ApplyRunRights(true);
            };
            _monitor.Start();
        }

        private static void ApplyRunRights(bool active)
        {
            try
            {
                global::VM.Start.Common.RightControl.RightControl.Ins.RunOnce = active;
                global::VM.Start.Common.RightControl.RightControl.Ins.RunCycle = active;
                // Stop 始终保留，避免运行中失去停止手段
                global::VM.Start.Common.RightControl.RightControl.Ins.Stop = true;
            }
            catch
            {
            }
        }
    }
}
