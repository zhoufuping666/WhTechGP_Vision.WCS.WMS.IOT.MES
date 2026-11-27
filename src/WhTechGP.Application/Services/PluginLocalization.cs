using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using WPFLocalizeExtension.Providers;

namespace WhTechGP.Application.Services
{
    /// <summary>
    /// 插件自带的本地化词条来源。
    /// <para>
    /// 插件把词条放在自己的资源里（各自程序集、各自 resx），平台按「键前缀」路由到对应来源：
    /// 视觉域的键统一以 <c>Vision.</c> 开头，因此永远不会和平台自己的键撞名。
    /// </para>
    /// </summary>
    public interface IPluginStringSource
    {
        /// <summary>键前缀。约定以点结尾，例如 <c>Vision.</c>。</summary>
        string KeyPrefix { get; }

        /// <summary>按当前语言取词条；取不到返回 null。</summary>
        string? Resolve(string key, CultureInfo culture);
    }

    /// <summary>
    /// 插件本地化词条注册表。
    /// <para>
    /// 背景：WPFLocalizeExtension 的 <c>ResxLocalizationProvider.DefaultAssembly/DefaultDictionary</c>
    /// 附加属性不是「元素局部」设置，而是直接改写单例的 <c>FallbackAssembly/FallbackDictionary</c>
    /// （见其 DefaultAssemblyChanged 实现）。也就是说：只要视觉插件把这两个属性写在某个 UserControl 上，
    /// 全平台的词条解析就被改到 VM.Start 的 Resource 上，平台自身的键（如 Logout）随即解析失败，
    /// 界面上会显示成 <c>Key: Logout</c> 这种裸键名。
    /// </para>
    /// <para>
    /// 正确做法：视觉 XAML 不再碰那两个全局属性，所有视觉键加 <c>Vision.</c> 前缀；
    /// 平台默认 provider 先查这里注册的插件来源，查不到才回落到平台自身的 Strings 资源。
    /// 这样平台与插件各管各的词条，互不干扰。
    /// </para>
    /// </summary>
    public static class PluginLocalization
    {
        private static readonly List<IPluginStringSource> Sources = new();
        private static readonly object SyncRoot = new();

        /// <summary>已注册来源数量（诊断用）。</summary>
        public static int SourceCount
        {
            get
            {
                lock (SyncRoot) return Sources.Count;
            }
        }

        /// <summary>注册插件词条来源；同前缀重复注册时后注册的覆盖先注册的。</summary>
        public static void Register(IPluginStringSource source)
        {
            if (source is null || string.IsNullOrWhiteSpace(source.KeyPrefix)) return;
            lock (SyncRoot)
            {
                Sources.RemoveAll(s => string.Equals(s.KeyPrefix, source.KeyPrefix, StringComparison.OrdinalIgnoreCase));
                Sources.Add(source);
            }
        }

        /// <summary>按前缀路由取词条。</summary>
        public static bool TryResolve(string key, CultureInfo culture, out string? text)
        {
            text = null;
            if (string.IsNullOrWhiteSpace(key)) return false;

            IPluginStringSource? hit = null;
            lock (SyncRoot)
            {
                foreach (var source in Sources)
                {
                    if (key.StartsWith(source.KeyPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        // 前缀越长越精确，取最长匹配
                        if (hit is null || source.KeyPrefix.Length > hit.KeyPrefix.Length) hit = source;
                    }
                }
            }

            if (hit is null) return false;

            try
            {
                text = hit.Resolve(key, culture ?? CultureInfo.CurrentUICulture);
            }
            catch
            {
                text = null;
            }

            return !string.IsNullOrEmpty(text);
        }
    }

    /// <summary>
    /// 平台默认本地化 provider：先按前缀查插件词条，其余仍走平台自己的 Strings 资源。
    /// <para>
    /// 继承 <see cref="ResxLocalizationProvider"/> 是为了原封不动保留其能力
    /// （资源管理器缓存、可用语言列表、ProviderChanged 通知），平台既有页面行为不变。
    /// </para>
    /// </summary>
    public sealed class GpLocalizationProvider : ResxLocalizationProvider
    {
        public override object GetLocalizedObject(string key, DependencyObject target, CultureInfo culture)
        {
            // 传入的 key 是「程序集:字典:键」的完全限定形式
            //（如 WhTechGP.Presentation:WhTechGP.Presentation.Strings:Vision.Dock_Tool），
            // 插件路由必须只看最后那段真正的键名。
            var rawKey = key ?? string.Empty;
            try
            {
                ParseKey(rawKey, out _, out _, out var bareKey);
                if (!string.IsNullOrEmpty(bareKey)) rawKey = bareKey;
            }
            catch
            {
                // 解析失败就按原样匹配（插件键本身不带冒号，仍然能命中）
            }

            if (PluginLocalization.TryResolve(rawKey, culture, out var text) && !string.IsNullOrEmpty(text))
                return text!;

            try
            {
                return base.GetLocalizedObject(key, target, culture);
            }
            catch (Exception ex)
            {
                // 单条词条解析异常不应该让界面崩，交给上层显示裸键名并通过自检暴露
                System.Diagnostics.Debug.WriteLine($"本地化解析失败 {key}：{ex.Message}");
                return null!;
            }
        }
    }
}
