#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把视觉视图里「只适合深色底」的硬编码前景色换成 GP 语义色。

背景：原版视觉界面挂在 MahApps 深色皮肤上，白字/浅灰字随处可见。插件平台换成
浅色主题后这些字就消失在白底上（用户反馈「标签文字没显示出来」）。这里按
「语义」替换，跟随 Gp.Brush.* 一键换肤，而不是写死另一种颜色。

只改「工作台 + 设置页」里受主题影响的文本；登录/授权等独立深色弹窗保持原样。
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
HOST = ROOT / "plugins" / "Vision" / "WhTechGP.VisionHost"

# 文件 -> [(旧片段, 新片段)]
RULES = {
    "Views/Dock/ProcessView.xaml": [
        ('<Run Text="{Binding ModuleNo}" Foreground="White"/>',
         '<Run Text="{Binding ModuleNo}" Foreground="{DynamicResource Gp.Brush.TextPrimary}"/>'),
        ('<Run Text="." Foreground="White"/>',
         '<Run Text="." Foreground="{DynamicResource Gp.Brush.TextPrimary}"/>'),
        ('<Run Text="{Binding DisplayName}" Foreground="White"/>',
         '<Run Text="{Binding DisplayName}" Foreground="{DynamicResource Gp.Brush.TextPrimary}"/>'),
        ('Foreground="Yellow"', 'Foreground="{DynamicResource Gp.Brush.Warning}"'),
        ('Foreground="LightGray"', 'Foreground="{DynamicResource Gp.Brush.TextSecondary}"'),
    ],
    "Views/SystemParamView.xaml": [
        ('<TextBlock Foreground="White">',
         '<TextBlock Foreground="{DynamicResource Gp.Brush.TextPrimary}">'),
    ],
    "Views/CommunicationSetView.xaml": [
        ('Foreground="Lime"', 'Foreground="{DynamicResource Gp.Brush.Success}"'),
    ],
    "Views/GlobalVarView.xaml": [
        ('Foreground="#DDD"', 'Foreground="{DynamicResource Gp.Brush.TextSecondary}"'),
    ],
    "Views/HardwareConfigView.xaml": [
        ('Foreground="Black"', 'Foreground="{DynamicResource Gp.Brush.TextPrimary}"'),
    ],
}

# 面板级 Run 隐式样式：原来是给深色底写的白色，浅色主题下等于隐形
PANEL_RES = "Vision/VisionResources.xaml"
RUN_OLD = """    <Style TargetType="Run">
        <Setter Property="Foreground" Value="White" />
    </Style>"""
RUN_NEW = """    <!-- 原版给深色工具栏写的白字；插件平台浅色主题下必须跟随语义文本色，
         否则 TextBlock 里用 <Run> 拼的文案会整段白字白底看不见 -->
    <Style TargetType="Run">
        <Setter Property="Foreground" Value="{DynamicResource Gp.Brush.TextPrimary}" />
    </Style>"""


def main():
    changed = 0
    for rel, rules in RULES.items():
        path = HOST / rel
        text = path.read_text(encoding="utf-8-sig")
        original = text
        for old, new in rules:
            if old in text:
                text = text.replace(old, new)
        if text != original:
            path.write_text(text, encoding="utf-8-sig")
            changed += 1
            print(f"已改 {rel}")

    path = HOST / PANEL_RES
    text = path.read_text(encoding="utf-8-sig")
    if RUN_OLD in text:
        path.write_text(text.replace(RUN_OLD, RUN_NEW), encoding="utf-8-sig")
        print(f"已改 {PANEL_RES}")
    print(f"共改动 {changed + 1} 个文件")


if __name__ == "__main__":
    main()
