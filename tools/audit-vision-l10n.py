#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""巡检视觉插件 XAML 里的 {lex:Loc} 键是否都能取到词条。

视觉键统一带 Vision. 前缀，由平台的 GpLocalizationProvider 按前缀路由到
插件自己的 resx；历史键（Dock_Log 等）解析时会剥掉前缀再查一次，这里同样处理。

用法：python tools/audit-vision-l10n.py
"""
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VISION = ROOT / "plugins" / "Vision"
RESX = VISION / "WhTechGP.VisionHost" / "Localization" / "Resource.resx"
RESX_EN = VISION / "WhTechGP.VisionHost" / "Localization" / "Resource.en.resx"

PREFIX = "Vision."
loc_re = re.compile(r"\{lex:Loc\s+(?:Key\s*=\s*)?([A-Za-z0-9_.\-]+)\}")


def collect_keys():
    hits = {}
    for path in VISION.rglob("*.xaml"):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        text = path.read_text(encoding="utf-8-sig", errors="ignore")
        for m in loc_re.finditer(text):
            key = m.group(1).strip()
            hits.setdefault(key, set()).add(str(path.relative_to(ROOT)))
    return hits


def load_resx(path):
    data = {}
    for node in ET.parse(path).getroot().findall("data"):
        val = node.find("value")
        data[node.get("name")] = (val.text or "") if val is not None else ""
    return data


def resolve(table, key):
    if key in table:
        return table[key]
    if key.startswith(PREFIX):
        return table.get(key[len(PREFIX):])
    return None


def main():
    keys = collect_keys()
    zh = load_resx(RESX)
    en = load_resx(RESX_EN)

    unprefixed = sorted(k for k in keys if not k.startswith(PREFIX))
    missing_zh = sorted(k for k in keys if resolve(zh, k) is None)
    missing_en = sorted(k for k in keys if resolve(en, k) is None)
    empty = sorted(k for k in keys if resolve(zh, k) is not None and not (resolve(zh, k) or "").strip())

    print(f"XAML 中 lex:Loc 键：{len(keys)} 个")
    print(f"未加 Vision. 前缀：{len(unprefixed)}")
    for k in unprefixed:
        print(f"  [no-prefix] {k} <- {', '.join(sorted(keys[k])[:2])}")
    print(f"中文词条缺失：{len(missing_zh)}")
    for k in missing_zh:
        print(f"  [zh] {k} <- {', '.join(sorted(keys[k])[:2])}")
    print(f"英文词条缺失：{len(missing_en)}")
    for k in missing_en:
        print(f"  [en] {k}")
    print(f"中文值为空：{len(empty)}")
    for k in empty:
        print(f"  [empty] {k}")

    return 1 if (unprefixed or missing_zh or empty) else 0


if __name__ == "__main__":
    sys.exit(main())
