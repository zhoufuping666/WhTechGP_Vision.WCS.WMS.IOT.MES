using System;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace VM.Start.Common.Helper
{
    /// <summary>
    /// 机器指纹：CPU + 硬盘 + 网卡，三项都取不到时退回机器名。
    /// <para>授权与流程文件加密共用同一份定义，避免两处算法走散。</para>
    /// </summary>
    public static class MachineFingerprint
    {
        private static string _value;

        public static string Value
        {
            get
            {
                if (_value == null) _value = Compute();
                return _value;
            }
        }

        /// <summary>界面展示用的短码（完整指纹不直接给客户）。</summary>
        public static string DisplayCode => Value.Length >= 20 ? Value.Substring(0, 20) : Value;

        private static string Compute()
        {
            var parts = new[]
            {
                SafeQuery("Win32_Processor", "ProcessorId"),
                SafeQuery("Win32_DiskDrive", "SerialNumber"),
                SafeQueryMAC(),
            };

            var raw = string.Join("|", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(Normalize));
            if (string.IsNullOrWhiteSpace(raw)) raw = Normalize(Environment.MachineName);

            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            var hex = string.Concat(hash.Select(b => b.ToString("X2")));
            return "WG-" + hex.Substring(0, 24);
        }

        private static string Normalize(string text)
            => new string((text ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        private static string SafeQuery(string className, string propertyName)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher($"SELECT {propertyName} FROM {className}");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var value = obj?[propertyName]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
                }
            }
            catch
            {
                // WMI 在部分精简系统/权限受限环境不可用，交给其它指纹项兜底
            }
            return string.Empty;
        }

        private static string SafeQueryMAC()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT MACAddress FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = True");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var value = obj?["MACAddress"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
                }
            }
            catch
            {
            }
            return string.Empty;
        }
    }
}
