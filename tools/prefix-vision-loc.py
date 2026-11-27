#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""视觉插件本地化改造（一次性脚本，可重复执行且幂等）：

1) 删除 XAML 上的 lex:ResxLocalizationProvider.DefaultAssembly / DefaultDictionary
   —— 这两个附加属性会改写 ResxLocalizationProvider 单例的全局回退程序集，
      视觉页面一加载，平台的词条解析就被改到 VM.Start，界面出现 "Key: Logout"。
2) 把 {lex:Loc Xxx} / {lex:Loc Key=Xxx} 统一加上 Vision. 前缀，
      交给平台的 GpLocalizationProvider 按前缀路由到视觉自己的 resx。
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VISION = ROOT / "plugins" / "Vision"

ATTR_RE = re.compile(
    r"\s*lex:ResxLocalizationProvider\.Default(?:Assembly|Dictionary)\s*=\s*\"[^\"]*\"")
KEY_RE = re.compile(r"\{lex:Loc\s+(?:Key\s*=\s*)?([A-Za-z0-9_.\-]+)\}")


def rewrite(text: str):
    text, n_attr = ATTR_RE.subn("", text)

    def repl(m):
        head, key = m.group(0)[: m.start(1) - m.start(0)], m.group(1)
        body = m.group(0)
        key_pos = m.start(1) - m.start(0)
        if key.lower().startswith("vision."):
            return body
        return body[:key_pos] + "Vision." + key + body[key_pos + len(key):]

    text, n_key = KEY_RE.subn(repl, text)
    return text, n_attr, n_key


def main():
    files = 0
    attrs = 0
    keys = 0
    for path in VISION.rglob("*.xaml"):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        raw = path.read_text(encoding="utf-8-sig")
        new, n_attr, n_key = rewrite(raw)
        if new != raw:
            path.write_text(new, encoding="utf-8-sig")
            files += 1
            attrs += n_attr
            keys += n_key
    print(f"改写文件 {files} 个，删除全局属性 {attrs} 处，加前缀键 {keys} 处")


if __name__ == "__main__":
    main()
