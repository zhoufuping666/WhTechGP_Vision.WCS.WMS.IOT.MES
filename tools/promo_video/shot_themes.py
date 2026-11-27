"""按内置主题批量出「主框架离屏快照」，用于换肤后取证与文档配图。

为什么要离屏：本机 200% DPI + 显示器休眠时，PrintWindow 会返回纯白位图、
ImageGrab 会拿到黑屏，截图证据全废。程序自带 `--shot-shell` 无人值守模式，
走 RenderTargetBitmap 离屏渲染，不受显示器状态影响，所以这里统一用它。

用法示例：
    python shot_themes.py                      # 11 套主题，各自的原生明暗
    python shot_themes.py --mode opposite      # 10 套主题，明暗开关拨到与原生相反
    python shot_themes.py --themes IceJade,NightBerry
    python shot_themes.py --size 1600x1000
"""
import argparse
import json
import os
import subprocess
import sys
import time

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
PREF = os.path.join(os.environ["APPDATA"], "WhTechGP", "preferences.json")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "probe", "themes")

# Key -> (中文名, 是否深色主题)
THEMES = [
    ("SnowAzure", "雪白蔚蓝（蓝栏白底，默认）", False),
    ("GraphiteCyan", "石墨电光青", True),
    ("CoolLime", "冷灰青柠", True),
    ("MistyIris", "雾白鸢尾", False),
    ("CharcoalSky", "炭灰晴空", True),
    ("IceJade", "冰白湖绿", False),
    ("InkOrchid", "墨灰兰花", True),
    ("SilverCobalt", "银白钴蓝", False),
    ("TitanMint", "钛灰薄荷", True),
    ("NightBerry", "夜灰冰莓", True),
    ("PorcelainPeacock", "瓷白孔雀", False),
]


def set_pref(theme, is_dark, lang="zh-CN"):
    data = {}
    if os.path.exists(PREF):
        try:
            data = json.load(open(PREF, encoding="utf-8"))
        except Exception:
            data = {}
    data.update({
        "login.lastUserName": "admin",
        "ui.fontScale": "1.00",
        "ui.language": lang,
        "ui.theme": theme,
        "ui.theme.isDark": "True" if is_dark else "False",
    })
    os.makedirs(os.path.dirname(PREF), exist_ok=True)
    json.dump(data, open(PREF, "w", encoding="utf-8"), ensure_ascii=False, indent=2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--themes", default="")
    ap.add_argument("--mode", choices=["native", "opposite"], default="native")
    ap.add_argument("--lang", default="zh-CN")
    ap.add_argument("--size", default="1920x1200")
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--suffix", default="", help="输出目录后缀，如 opp")
    args = ap.parse_args()

    wanted = {k.strip() for k in args.themes.split(",") if k.strip()}
    rows = [t for t in THEMES if not wanted or t[0] in wanted]
    ok, fail = [], []

    for key, cn, native_dark in rows:
        is_dark = native_dark if args.mode == "native" else (not native_dark)
        tag = key + ("_" + args.suffix if args.suffix else "")
        out = os.path.join(args.out, tag)
        os.makedirs(out, exist_ok=True)

        set_pref(key, is_dark, args.lang)
        t0 = time.time()
        proc = subprocess.run(
            [EXE, "--shot-shell", "--shot-out=" + out, "--shot-size=" + args.size],
            cwd=RT, capture_output=True, timeout=300,
        )
        shots = [f for f in os.listdir(out) if f.endswith(".png")] if os.path.isdir(out) else []
        if proc.returncode == 0 and shots:
            ok.append(key)
            print(f"[通过] {key}（{cn}，深色={is_dark}）：{len(shots)} 张，{time.time()-t0:.1f}s")
        else:
            fail.append(key)
            print(f"[失败] {key}：exit={proc.returncode}，产出 {len(shots)} 张")

    print(f"完成：{len(ok)} 成功 / {len(fail)} 失败")
    return 0 if not fail else 1


if __name__ == "__main__":
    sys.exit(main())
