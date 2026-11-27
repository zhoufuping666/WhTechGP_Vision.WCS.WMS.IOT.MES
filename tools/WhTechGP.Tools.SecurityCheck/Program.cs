using System;
using System.IO;
using VM.Start.Common.Helper;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--machine")
        {
            Console.WriteLine(MachineFingerprint.Value);
            return 0;
        }

        if (args.Length == 2 && args[0] == "--verify")
        {
            var ok = LicenseToken.TryVerify(args[1], out var payload, out var error);
            Console.WriteLine(ok
                ? $"验证通过：{payload.Customer} / 到期 {payload.ExpiresUtc:yyyy-MM-dd} / {payload.Features}"
                : "验证失败：" + error);
            return ok ? 0 : 2;
        }

        if (args.Length == 2 && args[0] == "--flow-test")
        {
            try
            {
                var plain = File.ReadAllBytes(args[1]);
                var encrypted = FlowEncryptionService.Encrypt(plain);
                var decrypted = FlowEncryptionService.Decrypt(encrypted);
                var ok = plain.Length == decrypted.Length;
                for (int i = 0; ok && i < plain.Length; i++) ok = plain[i] == decrypted[i];
                Console.WriteLine($"流程加密往返：{(ok ? "通过" : "失败")}，明文 {plain.Length} 字节 / 密文 {encrypted.Length} 字节");
                return ok ? 0 : 3;
            }
            catch (Exception ex)
            {
                Console.WriteLine("流程加密往返异常：" + ex.Message);
                return 3;
            }
        }

        Console.WriteLine("用法：--machine | --verify <token> | --flow-test <file>");
        return 1;
    }
}
