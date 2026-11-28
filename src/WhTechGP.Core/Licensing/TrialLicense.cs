using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WhTechGP.Core.Licensing
{
    /// <summary>试用/授权状态。</summary>
    public enum TrialStatus
    {
        /// <summary>在 15 天试用期内。</summary>
        Active,
        /// <summary>试用期已结束且没有有效授权码。</summary>
        Expired,
        /// <summary>已输入并验证通过正式授权码。</summary>
        Licensed
    }

    /// <summary>授权判定结果。</summary>
    public sealed class TrialCheckResult
    {
        public TrialStatus Status { get; set; }
        public int DaysLeft { get; set; }
        public DateTime InstallUtc { get; set; }
        public DateTime ExpireUtc { get; set; }
        public string MachineCode { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;

        public bool IsAllowed => Status != TrialStatus.Expired;
    }

    /// <summary>
    /// 全平台 15 天试用闸门。
    /// <para>
    /// 安装日采用多锚点取最早值：程序目录隐藏锚点、LocalAppData 锚点、主 EXE 文件创建时间。
    /// 锚点带 HMAC，改本地时间或删单个锚点都无法把试用期重新计时。
    /// 正式授权仍走原有 RSA 签名令牌，公钥与视觉子系统内置公钥一致。
    /// </para>
    /// </summary>
    public static class TrialLicense
    {
        /// <summary>免费试用天数。</summary>
        public const int TrialDays = 15;

        private const string Product = "WhTechGP.Vision";
        private const string AnchorFileName = ".whtechgp-trial";
        private const string AnchorSecret = "WhTechGP|Trial|Anchor|v3|2026";
        private const string LocalAnchorSubPath = @"WhTechGP\Trial";

        // 与 VM.Start.Common.Helper.LicenseToken 中的公钥完全一致，只含公钥。
        private const string PublicKeyXml = @"<RSAKeyValue><Modulus>pX7+D5oE+uAh7SkE8HQskpAQxkwqdftYLPXxjMv43GU8tuQ7y+XL1WyghPcdB5iVDpEyKqW8jSotf4/5N/BaMokeKXWpyCGRVgz5NxmvXtvqcI7J4Q6eEpt47u2SP41nicVFPhWHFGC1jm68tkUOFoasvKbbgClksBLnVf0wc2s5j2f7ITzZ4xFQljzwJJ1Bk3bl13mhLU7bjNMW5eAR6sSAJPY14VMh8QTvZB7XjUfkQcu557eaPNorSYLgmeUlFZfEd1+tYkBwyXyASsYUWqpacNccx5d8/uXhn8PPIIHdF/oRPvArkBcm2hotWG7PkFdK51N8oyyBuG0nm6bhpQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        private static readonly object Sync = new object();
        private static string _machineCode;

        /// <summary>与视觉子系统 MachineFingerprint.Value 保持同构。</summary>
        public static string MachineCode
        {
            get
            {
                if (_machineCode == null) _machineCode = ComputeMachineCode();
                return _machineCode;
            }
        }

        /// <summary>系统配置文件路径（与视觉子系统 FilePaths.SystemConfig 一致）。</summary>
        public static string SystemConfigPath
        {
            get
            {
                var dir = Directory.GetCurrentDirectory();
                if (!Directory.Exists(Path.Combine(dir, "ConfigFile")))
                    dir = AppContext.BaseDirectory;
                return Path.Combine(dir, "ConfigFile", "SystemConfig.json");
            }
        }

        /// <summary>当前是否处于平台管理的 15 天试用期内。</summary>
        public static bool IsManagedTrial => Check().Status == TrialStatus.Active;

        /// <summary>检查试用/授权状态。任何异常都按「未放行」处理。</summary>
        public static TrialCheckResult Check()
        {
            lock (Sync)
            {
                var result = new TrialCheckResult
                {
                    MachineCode = MachineCode,
                    Status = TrialStatus.Expired,
                    DaysLeft = 0,
                };

                try
                {
                    var token = ReadLicenseToken();
                    if (!string.IsNullOrWhiteSpace(token)
                        && TryVerifyToken(token, out var customer, out var expiresUtc, out _))
                    {
                        result.Status = TrialStatus.Licensed;
                        result.Customer = customer;
                        result.ExpireUtc = expiresUtc;
                        result.Reason = "已激活";
                        return result;
                    }

                    var installUtc = ResolveInstallUtc();
                    var elapsed = DateTime.UtcNow - installUtc;
                    result.InstallUtc = installUtc;
                    result.ExpireUtc = installUtc.AddDays(TrialDays);

                    if (elapsed.TotalDays < 0)
                    {
                        // 系统时间被调到安装日之前：不奖励，按第 1 天处理。
                        result.Status = TrialStatus.Active;
                        result.DaysLeft = TrialDays;
                        result.Reason = "系统时间异常，按试用期首日处理";
                        return result;
                    }

                    if (elapsed.TotalDays < TrialDays)
                    {
                        result.Status = TrialStatus.Active;
                        result.DaysLeft = Math.Max(1, TrialDays - (int)Math.Floor(elapsed.TotalDays));
                        result.Reason = "免费试用中";
                        return result;
                    }

                    result.Reason = $"免费试用 {TrialDays} 天已结束，请输入正式授权码。";
                    return result;
                }
                catch (Exception ex)
                {
                    result.Reason = "授权状态校验失败：" + ex.Message;
                    return result;
                }
            }
        }

        /// <summary>验证并写入正式授权码，写入后立即可用。</summary>
        public static bool TryActivate(string code, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(code))
            {
                error = "请输入授权码。";
                return false;
            }

            if (!TryVerifyToken(code.Trim(), out var customer, out _, out error))
                return false;

            lock (Sync)
            {
                try
                {
                    var path = SystemConfigPath;
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                    JsonObject root;
                    if (File.Exists(path) && new FileInfo(path).Length > 0)
                    {
                        var text = File.ReadAllText(path);
                        root = string.IsNullOrWhiteSpace(text) ? new JsonObject() : JsonNode.Parse(text) as JsonObject;
                        if (root == null) root = new JsonObject();
                    }
                    else
                    {
                        root = new JsonObject();
                    }

                    root["LicenseToken"] = code.Trim();
                    File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
                    return true;
                }
                catch (Exception ex)
                {
                    error = "写入授权码失败：" + ex.Message;
                    return false;
                }
            }
        }

        private static DateTime ResolveInstallUtc()
        {
            var now = DateTime.UtcNow;
            var machine = MachineCode;
            var candidates = new System.Collections.Generic.List<DateTime>();

            var localAnchor = ReadSignedAnchor(LocalAnchorPath(), machine);
            if (localAnchor.HasValue) candidates.Add(localAnchor.Value);

            var appAnchor = ReadSignedAnchor(Path.Combine(Directory.GetCurrentDirectory(), "ConfigFile", AnchorFileName), machine);
            if (appAnchor.HasValue) candidates.Add(appAnchor.Value);

            try
            {
                var exe = System.Reflection.Assembly.GetEntryAssembly()?.Location;
                if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
                {
                    var created = File.GetCreationTimeUtc(exe);
                    if (created > new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc) && created <= now.AddDays(1))
                        candidates.Add(created);
                }
            }
            catch
            {
                // 文件时间戳不可用时继续用其它锚点
            }

            if (candidates.Count == 0) candidates.Add(now);

            // 多锚点取最早值：删掉其中一个锚点不会把试用期重新计时。
            var install = candidates.Min();
            if (install > now.AddDays(1)) install = now;

            // 首次运行时补齐两个锚点；已有锚点也用更早的值重写，防止单一锚点被删。
            WriteSignedAnchor(LocalAnchorPath(), install, machine);
            WriteSignedAnchor(Path.Combine(Directory.GetCurrentDirectory(), "ConfigFile", AnchorFileName), install, machine);
            return install;
        }

        private static string LocalAnchorPath()
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                AppContext.BaseDirectory + "|" + MachineCode))).Substring(0, 16);
            return Path.Combine(root, LocalAnchorSubPath, key + ".bin");
        }

        private static DateTime? ReadSignedAnchor(string path, string machine)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var text = File.ReadAllText(path, Encoding.UTF8).Trim();
                var parts = text.Split('.');
                if (parts.Length != 2) return null;

                var payloadBytes = FromBase64Url(parts[0]);
                var sig = FromBase64Url(parts[1]);
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(AnchorSecret));
                if (!CryptographicOperations.FixedTimeEquals(hmac.ComputeHash(payloadBytes), sig)) return null;

                var payload = Encoding.UTF8.GetString(payloadBytes).Split('|');
                if (payload.Length != 3 || !string.Equals(payload[1], machine, StringComparison.OrdinalIgnoreCase)) return null;
                if (!long.TryParse(payload[0], out var ticks)) return null;
                return new DateTime(ticks, DateTimeKind.Utc);
            }
            catch
            {
                return null;
            }
        }

        private static void WriteSignedAnchor(string path, DateTime installUtc, string machine)
        {
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var payload = Encoding.UTF8.GetBytes($"{installUtc.Ticks}|{machine}|1");
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(AnchorSecret));
                var text = ToBase64Url(payload) + "." + ToBase64Url(hmac.ComputeHash(payload));
                File.WriteAllText(path, text, Encoding.UTF8);
                try { File.SetAttributes(path, FileAttributes.Hidden); } catch { }
            }
            catch
            {
                // 锚点写失败不影响本次判定，仍有其它锚点可用
            }
        }

        private static string ReadLicenseToken()
        {
            try
            {
                var path = SystemConfigPath;
                if (!File.Exists(path) || new FileInfo(path).Length == 0) return string.Empty;
                var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                return node?["LicenseToken"]?.GetValue<string>() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool TryVerifyToken(string token, out string customer, out DateTime expiresUtc, out string error)
        {
            customer = string.Empty;
            expiresUtc = DateTime.MinValue;
            error = string.Empty;
            try
            {
                var parts = token.Trim().Split('.');
                if (parts.Length != 3 || parts[0] != "v1")
                {
                    error = "授权码格式不正确。";
                    return false;
                }

                using var rsa = RSA.Create();
                rsa.FromXmlString(PublicKeyXml);
                var signed = Encoding.UTF8.GetBytes("v1." + parts[1]);
                if (!rsa.VerifyData(signed, FromBase64Url(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                {
                    error = "授权码签名校验失败。";
                    return false;
                }

                using var doc = JsonDocument.Parse(FromBase64Url(parts[1]));
                var root = doc.RootElement;
                if (!root.TryGetProperty("Product", out var product) || product.GetString() != Product)
                {
                    error = "授权产品不匹配。";
                    return false;
                }
                if (!root.TryGetProperty("Machine", out var machine)
                    || !string.Equals(machine.GetString(), MachineCode, StringComparison.OrdinalIgnoreCase))
                {
                    error = "授权机器不匹配。";
                    return false;
                }
                if (!root.TryGetProperty("IssuedUtc", out var issued) || issued.GetDateTime() > DateTime.UtcNow.AddMinutes(5))
                {
                    error = "授权签发时间异常。";
                    return false;
                }
                if (!root.TryGetProperty("ExpiresUtc", out var expires) || expires.GetDateTime() <= DateTime.UtcNow)
                {
                    error = "授权已过期。";
                    return false;
                }
                if (!root.TryGetProperty("Features", out var features) || string.IsNullOrWhiteSpace(features.GetString())
                    || !root.TryGetProperty("Nonce", out var nonce) || string.IsNullOrWhiteSpace(nonce.GetString()))
                {
                    error = "授权内容不完整。";
                    return false;
                }

                customer = root.TryGetProperty("Customer", out var c) ? c.GetString() ?? string.Empty : string.Empty;
                expiresUtc = expires.GetDateTime();
                return true;
            }
            catch (Exception ex)
            {
                error = "授权校验异常：" + ex.Message;
                return false;
            }
        }

        private static string ComputeMachineCode()
        {
            var parts = new[]
            {
                SafeQuery("Win32_Processor", "ProcessorId"),
                SafeQuery("Win32_DiskDrive", "SerialNumber"),
                SafeQueryMac(),
            };
            var raw = string.Join("|", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(Normalize));
            if (string.IsNullOrWhiteSpace(raw)) raw = Normalize(Environment.MachineName);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
            return "WG-" + string.Concat(hash.Take(12).Select(b => b.ToString("X2")));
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
            catch { }
            return string.Empty;
        }

        private static string SafeQueryMac()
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
            catch { }
            return string.Empty;
        }

        private static string ToBase64Url(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] FromBase64Url(string text)
        {
            var s = (text ?? string.Empty).Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }
    }
}
