using System;

namespace WhTechGP.Tools.VisionAtlas
{
    /// <summary>
    /// 视觉测试图集工具。
    /// <para>用法：</para>
    /// <list type="bullet">
    /// <item><c>dotnet run --project tools/WhTechGP.Tools.VisionAtlas -- gen</c>：重新生成图集与 manifest.json</item>
    /// <item><c>dotnet run --project tools/WhTechGP.Tools.VisionAtlas -- test</c>：用图集跑算子验证（默认）</item>
    /// </list>
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            var command = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "test";

            switch (command)
            {
                case "gen":
                    return AtlasGenerator.Run();
                case "test":
                    return OperatorTests.Run();
                case "real":
                    return RealTests.Run();
                case "probe":
                    return RealProbe.Run();
                case "-h":
                case "--help":
                case "help":
                    Console.WriteLine("用法: VisionAtlas [gen|test]");
                    Console.WriteLine("  gen   重新生成 testdata/vision-atlas 图集与 manifest.json");
                    Console.WriteLine("  test  按图集跑算子验证，输出 PASS/FAIL 与插件覆盖盘点");
                    return 0;
                default:
                    Console.Error.WriteLine($"未知命令：{command}（可用：gen / test）");
                    return 2;
            }
        }
    }
}
