using System.Globalization;

namespace WhTechGP.Application.Models;

/// <summary>
/// 支持的语言定义。
/// </summary>
public class LanguageDefinition
{
    /// <summary>语言代码（如 zh-CN）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>语言选择器中显示的本地化名称。</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>该语言自己的写法（如「日本語」），切到该语言时也可看懂。</summary>
    public string NativeName { get; set; } = string.Empty;

    /// <summary>可选的标志符号（Emoji），让语言选择器更容易辨认。</summary>
    public string? Flag { get; set; }

    /// <summary>是否从右向左书写（阿拉伯语、希伯来语），布局需要镜像。</summary>
    public bool IsRightToLeft { get; set; }

    public CultureInfo Culture => new(Code);

    /// <summary>语言选择器显示文本：优先「本地名 + 标志」。</summary>
    public string ListDisplay =>
        string.IsNullOrWhiteSpace(Flag)
            ? NativeName
            : $"{Flag} {NativeName}";
}
