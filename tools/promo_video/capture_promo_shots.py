"""为推广视频后台抓取离屏界面素材（不依赖显示器/PrintWindow）。

素材全部走 GP.Presentation 自带的 --shot-shell / --shot-ui：
  * --shot-shell  渲染主框架整窗（各模块展开/折叠 + 主题/语言下拉）
  * --shot-ui     渲染单个页面（首页 / 角色权限 / 插件管理 / 登录页）
  * 主题与语言通过临时改写 preferences.json 指定，抓完恢复原值。

输出：tools/promo_video/promo_shots/<主题Key>[_<语言>]/*.png
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
PREF = os.path.join(os.environ["APPDATA"], "WhTechGP", "preferences.json")
PV = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(PV, "promo_shots")

# 视频里要展示的主题：默认蓝栏白底 + 10 套文档配色里的代表
SCENES = [
    # (主题Key, 语言, 深色, 输出子目录, 说明)
    ("SnowAzure", "zh-CN", False, "SnowAzure_zh", "默认·雪白蔚蓝（蓝栏白底）"),
    ("GraphiteCyan", "zh-CN", True, "GraphiteCyan_zh", "石墨电光青·深色"),
    ("CoolLime", "zh-CN", True, "CoolLime_zh", "冷灰青柠·深色"),
    ("IceJade", "zh-CN", False, "IceJade_zh", "冰白湖绿·浅色"),
    ("NightBerry", "zh-CN", True, "NightBerry_zh", "夜灰冰莓·深色"),
    ("SnowAzure", "en-US", False, "SnowAzure_en", "默认主题·英文"),
    ("SnowAzure", "ja-JP", False, "SnowAzure_ja", "默认主题·日文"),
    # 折叠态整窗（默认主题，突出蓝栏）
    ("SnowAzure", "zh-CN", False, "SnowAzure_collapsed", "默认主题·侧栏折叠"),
]

SHELL_PAGES = [
    "WhTechGP.Presentation.Views.HomeView:1280x800",
    "WhTechGP.Presentation.Views.RoleManagementView:1280x800",
    "WhTechGP.Presentation.Views.PluginManagerView:1280x800",
    "WhTechGP.Presentation.Views.SystemMonitorView:1280x800",
    "WhTechGP.Presentation.Views.BackupView:1280x800",
    "WhTechGP.Presentation.Views.LogViewerView:1280x800",
    "WhTechGP.Presentation.Views.LoginWindow:1280x800",
]


def read_pref():
    if os.path.exists(PREF):
        try:
            with open(PREF, encoding="utf-8") as f:
                return json.load(f)
        except Exception:
            pass
    return {}


def write_pref(data):
    os.makedirs(os.path.dirname(PREF), exist_ok=True)
    with open(PREF, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)


def set_scene(key, lang, dark):
    d = read_pref()
    d.update({
        "login.lastUserName": "admin",
        "ui.fontScale": "1.00",
        "ui.language": lang,
        "ui.theme": key,
        "ui.theme.isDark": "True" if dark else "False",
    })
    write_pref(d)


def run(args, timeout=300):
    return subprocess.run([EXE] + args, cwd=RT, capture_output=True, timeout=timeout)


def grab_shell(out, size="1280x800"):
    proc = run(["--shot-shell", "--shot-out=" + out, "--shot-size=" + size])
    return proc.returncode, [f for f in os.listdir(out) if f.endswith(".png")] if os.path.isdir(out) else []


def grab_pages(out):
    proc = run(["--shot-ui", "--shot-out=" + out] + SHELL_PAGES)
    return proc.returncode, [f for f in os.listdir(out) if f.endswith(".png")] if os.path.isdir(out) else []


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="只抓指定子目录（逗号分隔），用于失败重抓")
    args = ap.parse_args()
    only = {s.strip() for s in args.only.split(",") if s.strip()}

    backup = read_pref()
    os.makedirs(OUT, exist_ok=True)
    done, failed = [], []

    try:
        for key, lang, dark, sub, desc in SCENES:
            if only and sub not in only:
                continue
            out = os.path.join(OUT, sub)
            os.makedirs(out, exist_ok=True)
            set_scene(key, lang, dark)
            t0 = time.time()
            code, files = grab_shell(out)
            ok = code == 0 and len(files) >= 2
            print(f"[{'通过' if ok else '失败'}] {sub}（{desc}）：{len(files)} 张 / {time.time()-t0:.1f}s" + ("" if ok else f" exit={code}"))
            (done if ok else failed).append(sub)

        # 页面级快照：用默认主题（中文）
        if not only or "pages" in only:
            out = os.path.join(OUT, "pages")
            os.makedirs(out, exist_ok=True)
            set_scene("SnowAzure", "zh-CN", False)
            t0 = time.time()
            code, files = grab_pages(out)
            ok = code == 0 and len(files) >= 3
            print(f"[{'通过' if ok else '失败'}] pages（单页/登录页）：{len(files)} 张 / {time.time()-t0:.1f}s" + ("" if ok else f" exit={code}"))
            (done if ok else failed).append("pages")
    finally:
        write_pref(backup)
        print("已恢复原偏好：", backup.get("ui.theme"), backup.get("ui.language"), backup.get("ui.theme.isDark"))

    print(f"完成：{len(done)} 成功 / {len(failed)} 失败" + (f"：{','.join(failed)}" if failed else ""))
    return 0 if not failed else 1


if __name__ == "__main__":
    sys.exit(main())
