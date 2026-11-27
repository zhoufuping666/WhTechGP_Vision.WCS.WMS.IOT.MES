"""把视觉域的 9 个 MetroWindow 功能页转换为可嵌入 GP TabPage 的 UserControl。

只改「承载方式」：XAML 主体（Grid/控件/绑定/触发器）、ViewModel、事件处理代码全部原样保留。
删除的仅是窗口外壳专有内容：标题栏图标文字（LeftWindowCommands）、
以及窗口尺寸/位置属性（嵌入面板后由 GP 决定）。
"""
import re
from pathlib import Path

ROOT = Path(r"D:\WorkBuddy\WhTechGP\src\WhTechGP.Vision\WhTechGP.VisionHost")
NAMES = [
    "SolutionListView", "GlobalVarView", "SystemParamView", "CanvasSetView",
    "CameraSetView", "CommunicationSetView", "HardwareConfigView",
    "UIDesignView", "LaserSetView",
]

# 根元素上「窗口外壳」专用属性；UserControl 无这些属性或不应在面板中生效
WINDOW_ATTRS = [
    "Title", "Height", "Width", "AllowsTransparency", "ResizeMode",
    "WindowStartupLocation", "NonActiveGlowBrush", "ShowTitleBar",
    "ShowIconOnTitleBar", "Topmost", "Icon", "SizeToContent", "WindowStyle",
    "GlowBrush", "BorderThickness", "BorderBrush", "TitleForeground",
    "EnableWindowsFormsInterop",
]

changed = []
for name in NAMES:
    xaml = ROOT / "Views" / f"{name}.xaml"
    cs = ROOT / "Views" / f"{name}.xaml.cs"
    s = xaml.read_text(encoding="utf-8-sig")

    # 幂等：已转换过就跳过
    if "<vc:VisionPaneUserControl" in s:
        print(f"SKIP (already converted) {name}")
        continue

    m = re.search(r"<mah:MetroWindow\b[^>]*>", s, re.S)
    if not m:
        print(f"!! root MetroWindow not found: {name}")
        continue
    head = m.group(0)

    # 删掉标题栏装饰块（仅文字图标，无业务逻辑）
    s2 = re.sub(
        r"<mah:MetroWindow\.LeftWindowCommands>.*?</mah:MetroWindow\.LeftWindowCommands>\s*",
        "", s, flags=re.S)
    s2 = re.sub(
        r"<mah:MetroWindow\.RightWindowCommands>.*?</mah:MetroWindow\.RightWindowCommands>\s*",
        "", s2, flags=re.S)
    if s2 == s:
        print(f"   note: no LeftWindowCommands block in {name}")

    # 重解析根元素（删块不影响根元素本身）
    m = re.search(r"<mah:MetroWindow\b[^>]*>", s2, re.S)
    head = m.group(0)
    attrs = head[len("<mah:MetroWindow"):-1]
    for attr in WINDOW_ATTRS:
        # 仅匹配根元素上的独立属性，避免误伤 MinWidth / MaxHeight 等
        attrs = re.sub(rf'\s+(?:mah:)?{attr}\s*=\s*"[^"]*"', "", attrs)
    # 命名空间声明：VisionPaneUserControl 位于 VM.Start.Vision
    if 'xmlns:vc=' not in attrs:
        attrs += '\n    xmlns:vc="clr-namespace:VM.Start.Vision"'
    new_head = "<vc:VisionPaneUserControl" + attrs + ">"
    s2 = s2[:m.start()] + new_head + s2[m.end():]
    s2 = s2.replace("</mah:MetroWindow>", "</vc:VisionPaneUserControl>")
    s2 = s2.replace("<Window.Resources>", "<vc:VisionPaneUserControl.Resources>")
    s2 = s2.replace("</Window.Resources>", "</vc:VisionPaneUserControl.Resources>")
    s2 = s2.replace("<FrameworkElement.Resources>", "<vc:VisionPaneUserControl.Resources>")
    s2 = s2.replace("</FrameworkElement.Resources>", "</vc:VisionPaneUserControl.Resources>")
    xaml.write_text("\ufeff" + s2.lstrip("\ufeff"), encoding="utf-8")

    # 代码后台：只改基类，方法体保持原样
    t = cs.read_text(encoding="utf-8-sig")
    t2 = re.sub(rf"(class\s+{name}\s*:\s*)MetroWindow", r"\1VisionPaneUserControl", t)
    if "using VM.Start.Vision;" not in t2:
        # 插到最后一个 using 之后
        idx = t2.rfind("\nusing ")
        if idx >= 0:
            end = t2.find("\n", idx + 1)
            t2 = t2[:end] + "\nusing VM.Start.Vision;" + t2[end:]
        else:
            t2 = "using VM.Start.Vision;\n" + t2
    cs.write_text("\ufeff" + t2.lstrip("\ufeff"), encoding="utf-8")
    changed.append(name)
    print(f"CONVERTED {name}")

print(f"\n总计转换 {len(changed)} 个功能页")
