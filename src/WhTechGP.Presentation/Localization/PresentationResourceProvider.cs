using System.Globalization;
using System.Resources;
using WhTechGP.Application.Services;

namespace WhTechGP.Presentation.Localization;

/// <summary>
/// 宿主资源提供器：把 WhTechGP.Presentation 的 Strings.resx 暴露给平台的多语言服务。
/// <para>
/// 为什么需要这一层：<see cref="ILanguageService.GetString"/> 供 ViewModel 与菜单名取词使用，
/// 但 WhTechGP.Application 不能反向引用宿主（会形成循环依赖），因此由宿主把资源「注册」进去。
/// 插件只要实现同样的接口，就能带上自己的语言包，随主程序一键切换。
/// </para>
/// </summary>
public sealed class PresentationResourceProvider : ResxResourceProvider
{
    private static readonly ResourceManager Manager =
        new("WhTechGP.Presentation.Strings", typeof(PresentationResourceProvider).Assembly);

    protected override ResourceManager ResourceManager => Manager;
}
