using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VM.Start.Common.Helper
{
    /// <summary>签名授权令牌的载荷。</summary>
    public sealed class LicensePayload
    {
        public string Product { get; set; }
        public string Customer { get; set; }
        public string Machine { get; set; }
        public DateTime IssuedUtc { get; set; }
        public DateTime ExpiresUtc { get; set; }
        public string Features { get; set; }
        public string Nonce { get; set; }
    }

    /// <summary>
    /// RSA-SHA256 签名授权令牌：v1.&lt;base64url(payload)&gt;.&lt;base64url(signature)&gt;。
    /// <para>
    /// 公钥内置在程序里，私钥只留在签发机（tools/WhTechGP.Tools.LicenseSigner）。
    /// 校验同时检查产品、机器指纹、签发时间、到期时间和随机数，改其中任何一项签名都会失败。
    /// </para>
    /// </summary>
    public static class LicenseToken
    {
        public const string Product = "WhTechGP.Vision";

        // 由 tools/WhTechGP.Tools.LicenseSigner --generate 生成，只含公钥
        private const string PublicKeyXml = @"<RSAKeyValue><Modulus>pX7+D5oE+uAh7SkE8HQskpAQxkwqdftYLPXxjMv43GU8tuQ7y+XL1WyghPcdB5iVDpEyKqW8jSotf4/5N/BaMokeKXWpyCGRVgz5NxmvXtvqcI7J4Q6eEpt47u2SP41nicVFPhWHFGC1jm68tkUOFoasvKbbgClksBLnVf0wc2s5j2f7ITzZ4xFQljzwJJ1Bk3bl13mhLU7bjNMW5eAR6sSAJPY14VMh8QTvZB7XjUfkQcu557eaPNorSYLgmeUlFZfEd1+tYkBwyXyASsYUWqpacNccx5d8/uXhn8PPIIHdF/oRPvArkBcm2hotWG7PkFdK51N8oyyBuG0nm6bhpQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        public static bool TryVerify(string token, out LicensePayload payload, out string error)
        {
            payload = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(token))
            {
                error = "授权码为空。";
                return false;
            }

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
                var signature = FromBase64Url(parts[2]);
                if (!rsa.VerifyData(signed, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                {
                    error = "授权码签名校验失败。";
                    return false;
                }

                payload = JsonSerializer.Deserialize<LicensePayload>(FromBase64Url(parts[1]));
                if (payload == null)
                {
                    error = "授权内容无法解析。";
                    return false;
                }
                if (!string.Equals(payload.Product, Product, StringComparison.Ordinal))
                {
                    error = "授权产品不匹配。";
                    return false;
                }
                if (!string.Equals(payload.Machine, MachineFingerprint.Value, StringComparison.OrdinalIgnoreCase))
                {
                    error = "授权机器不匹配。";
                    return false;
                }

                var now = DateTime.UtcNow;
                if (payload.IssuedUtc > now.AddMinutes(5))
                {
                    error = "授权签发时间异常。";
                    return false;
                }
                if (payload.ExpiresUtc <= now)
                {
                    error = "授权已过期。";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(payload.Features) || string.IsNullOrWhiteSpace(payload.Nonce))
                {
                    error = "授权内容不完整。";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "授权校验异常：" + ex.Message;
                payload = null;
                return false;
            }
        }

        /// <summary>供工具/自检调用：用私钥签发令牌。</summary>
        public static string Sign(LicensePayload payload, RSAParameters privateKey)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            var body = ToBase64Url(JsonSerializer.SerializeToUtf8Bytes(payload));
            using var rsa = RSA.Create();
            rsa.ImportParameters(privateKey);
            var signature = rsa.SignData(Encoding.UTF8.GetBytes("v1." + body), HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
            return "v1." + body + "." + ToBase64Url(signature);
        }

        private static string ToBase64Url(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] FromBase64Url(string text)
        {
            if (string.IsNullOrEmpty(text)) return Array.Empty<byte>();
            var s = text.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }
    }
}
