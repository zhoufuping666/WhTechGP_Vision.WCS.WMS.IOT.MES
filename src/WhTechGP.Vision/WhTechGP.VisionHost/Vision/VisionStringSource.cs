using System;
using System.Globalization;
using WhTechGP.Application.Services;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉域本地化词条来源：把插件自带 resx 交给平台默认 provider 按前缀解析。
    /// <para>
    /// 约定：视觉界面上的所有本地化键统一以 <c>Vision.</c> 开头。既有的历史键（<c>Dock_Log</c>、
    /// <c>Login_Login</c> 等）不必改 resx —— 解析时先按整键查，查不到再剥掉前缀按历史键再查一次，
    /// 因此 C# 里强类型资源（<c>Resource.Dock_Log</c>）完全不受影响。
    /// </para>
    /// <para>
    /// 这样做的目的：不再使用 <c>lex:ResxLocalizationProvider.DefaultAssembly</c>
    /// （它会改写全局回退程序集，导致平台自己的词条解析失败、界面上出现 "Key: Logout"）。
    /// </para>
    /// </summary>
    internal sealed class VisionStringSource : IPluginStringSource
    {
        /// <summary>视觉键前缀（含结尾的点）。</summary>
        public const string Prefix = "Vision.";

        public string KeyPrefix => Prefix;

        public string? Resolve(string key, CultureInfo culture)
        {
            var manager = VM.Start.Localization.Resource.ResourceManager;

            var value = Lookup(manager, key, culture);
            if (!string.IsNullOrEmpty(value)) return value;

            // 历史键：XAML 写了 Vision.Dock_Log，resx 里只有 Dock_Log
            if (key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                value = Lookup(manager, key.Substring(Prefix.Length), culture);

            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static string? Lookup(System.Resources.ResourceManager manager, string key, CultureInfo? culture)
        {
            try
            {
                var value = manager.GetString(key, culture ?? CultureInfo.CurrentUICulture);
                if (!string.IsNullOrEmpty(value)) return value;

                // 视觉域只维护 中文/英文 两套词条：其它语种先取英文，再退回中性资源
                var isChinese = (culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName
                    .Equals("zh", StringComparison.OrdinalIgnoreCase);
                if (!isChinese)
                {
                    value = manager.GetString(key, CultureInfo.GetCultureInfo("en"));
                    if (!string.IsNullOrEmpty(value)) return value;
                }

                return manager.GetString(key, CultureInfo.InvariantCulture);
            }
            catch
            {
                return null;
            }
        }
    }
}
