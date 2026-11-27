using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 登录窗口 ViewModel。
/// <para>
/// 「记住我」在本平台的含义是<b>记住账号</b>（不落盘密码）：登录前先把上次的账号回填、
/// 光标直接落在密码框，现场每天登录几十次时能省掉一次输入。
/// 勾选状态与账号一起写在本地偏好里；取消勾选立即清除，不给「我以为没记住」留余地。
/// </para>
/// </summary>
public partial class LoginViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly ILanguageService _languageService;
    private readonly IPreferenceService? _preferences;
    private readonly IThemeService? _themeService;
    private readonly IBrandingService _branding;

    [ObservableProperty]
    private string _userName = "admin";

    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private string _errorMessage = "";

    [ObservableProperty]
    private bool _isLoading;

    /// <summary>是否记住账号。</summary>
    [ObservableProperty]
    private bool _rememberMe = true;

    /// <summary>登录页也跟随上次的深色模式选择（外观偏好在登录前就已经生效）。</summary>
    [ObservableProperty]
    private bool _isDarkMode;

    /// <summary>平台名称（登录页左上角与欢迎语用）。配置覆盖优先，留空则走多语言资源。</summary>
    public string AppTitle => string.IsNullOrWhiteSpace(_branding.ProductName)
        ? L("AppTitle")
        : _branding.ProductName!;

    /// <summary>品牌 Logo 图标键（PackIconKind 名称）。</summary>
    public string LogoIconKind => _branding.LogoIconKind;

    /// <summary>品牌 Logo 渐变画刷（由配置色构造）。</summary>
    public System.Windows.Media.Brush LogoBrush => _branding.CreateLogoBrush();

    /// <summary>版本信息。</summary>
    public string VersionText => string.Format(L("About.VersionFormat"), CurrentVersion);

    private static string CurrentVersion
        => Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>登录成功后触发（由窗口订阅以关闭自身）。</summary>
    public event Action? LoginSucceeded;

    public LoginViewModel(
        IAuthService authService,
        ILanguageService languageService,
        IBrandingService branding,
        IPreferenceService? preferences = null,
        IThemeService? themeService = null)
    {
        _authService = authService;
        _languageService = languageService;
        _branding = branding;
        _preferences = preferences;
        _themeService = themeService;

        if (_themeService is not null)
            _isDarkMode = _themeService.CurrentTheme.IsDark;

        RestoreRemembered();
    }

    private string L(string key) => _languageService.GetString(key);

    /// <summary>回填上次记住的账号。</summary>
    private void RestoreRemembered()
    {
        if (_preferences is null) return;

        var remember = _preferences.Get(PreferenceKeys.RememberMe, true);
        var last = _preferences.GetString(PreferenceKeys.LastUserName);

        RememberMe = remember;

        if (remember && !string.IsNullOrWhiteSpace(last))
            UserName = last!;
    }

    partial void OnRememberMeChanged(bool value)
    {
        if (_preferences is null) return;

        _preferences.Set(PreferenceKeys.RememberMe, value);

        // 取消勾选即清除历史账号：否则下次启动仍会把账号填回来，与用户预期相反
        if (!value) _preferences.Remove(PreferenceKeys.LastUserName);
    }

    partial void OnIsDarkModeChanged(bool value) => _themeService?.SetDarkMode(value);

    [RelayCommand]
    private void ToggleDarkMode() => IsDarkMode = !IsDarkMode;

    /// <summary>「忘记密码？」提示：账号统一由管理员维护，不提供自助找回。</summary>
    public void ShowForgotPasswordHint() => ErrorMessage = L("Login.ForgotHint");

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = L("Login.InputRequired");
            return;
        }

        IsLoading = true;
        ErrorMessage = "";

        try
        {
            var result = await _authService.LoginAsync(UserName, Password);
            if (result.Success)
            {
                if (_preferences is not null)
                {
                    if (RememberMe) _preferences.Set(PreferenceKeys.LastUserName, UserName);
                    else _preferences.Remove(PreferenceKeys.LastUserName);
                }

                LoginSucceeded?.Invoke();
            }
            else
            {
                ErrorMessage = result.Message;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = L("Login.Failed") + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
