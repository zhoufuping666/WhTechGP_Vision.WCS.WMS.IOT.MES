using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class Program
{
    private const string Product = "WhTechGP.Vision";
    private const string PrivateKeyFile = "license-private-key.xml";

    private sealed class Payload
    {
        public string Product { get; set; }
        public string Customer { get; set; }
        public string Machine { get; set; }
        public DateTime IssuedUtc { get; set; }
        public DateTime ExpiresUtc { get; set; }
        public string Features { get; set; }
        public string Nonce { get; set; }
    }

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--generate") return Generate();

        if (args.Length < 3)
        {
            Console.WriteLine("用法：");
            Console.WriteLine("  --generate                                  生成 RSA 密钥对");
            Console.WriteLine("  <机器码> <客户名> <天数> [功能掩码]            签发授权令牌");
            Console.WriteLine("私钥文件：" + PrivateKeyFile + "（严禁随发布包分发）");
            return 1;
        }

        try
        {
            if (!int.TryParse(args[2], out var days) || days <= 0)
                throw new ArgumentException("天数必须是正整数。");

            using var rsa = RSA.Create();
            rsa.FromXmlString(File.ReadAllText(PrivateKeyFile));

            var payload = new Payload
            {
                Product = Product,
                Customer = args[1],
                Machine = args[0],
                IssuedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(days),
                Features = args.Length >= 4 ? args[3] : "full",
                Nonce = Guid.NewGuid().ToString("N"),
            };

            var body = B64Url(JsonSerializer.SerializeToUtf8Bytes(payload));
            var signature = B64Url(rsa.SignData(Encoding.UTF8.GetBytes("v1." + body), HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1));
            Console.WriteLine("v1." + body + "." + signature);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("签发失败：" + ex.Message);
            return 2;
        }
    }

    private static int Generate()
    {
        if (File.Exists(PrivateKeyFile))
        {
            Console.Error.WriteLine("私钥已存在，未覆盖：" + PrivateKeyFile);
            return 1;
        }

        using var rsa = RSA.Create(2048);
        File.WriteAllText(PrivateKeyFile, rsa.ToXmlString(true), Encoding.UTF8);
        File.WriteAllText("license-public-key.xml", rsa.ToXmlString(false), Encoding.UTF8);
        Console.WriteLine("已生成：" + PrivateKeyFile + " / license-public-key.xml");
        Console.WriteLine("把 license-public-key.xml 的内容填进 LicenseToken.PublicKeyXml；私钥留在签发机。");
        return 0;
    }

    private static string B64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
