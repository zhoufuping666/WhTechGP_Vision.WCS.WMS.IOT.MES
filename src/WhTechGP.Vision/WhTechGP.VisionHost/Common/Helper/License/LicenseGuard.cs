using System;
using System.Windows.Threading;
using WhTechGP.Core.Licensing;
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

        /// <summary>试用模式下的剩余天数；正式授权返回 0。</summary>
        public static int TrialDaysLeft { get; private set; }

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
                TrialDaysLeft = 0;
                DenyReason = string.Empty;
                return;
            }

            // 下载安装日起 15 天免费试用：由 WhTechGP.Core 统一判定，
            // 平台登录闸门与视觉流程闸门共用同一份安装锚点，避免两处口径走散。
            var trial = TrialLicense.Check();
            if (trial.Status == TrialStatus.Active)
            {
                IsActivated = true;
                Mode = "Trial";
                TrialDaysLeft = trial.DaysLeft;
                DenyReason = string.Empty;
                return;
            }
            if (trial.Status == TrialStatus.Licensed)
            {
                // 平台已识别到有效令牌，但令牌细节由 LicenseToken 给出更精确的模式名
                IsActivated = true;
                Mode = "Signed:" + trial.Customer;
                TrialDaysLeft = 0;
                DenyReason = string.Empty;
                return;
            }

            // 旧注册码 / 调试模式无法在此重算（依赖 UI 里的旧机器码算法），保持既有结论
            if (Mode == "Legacy" || Mode == "Debug") return;

            IsActivated = false;
            Mode = "None";
            DenyReason = string.IsNullOrWhiteSpace(trial.Reason)
                ? (string.IsNullOrWhiteSpace(error) ? "未检测到有效授权。" : error)
                : trial.Reason;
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
