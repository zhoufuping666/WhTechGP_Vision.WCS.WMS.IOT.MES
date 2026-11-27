"""逐个点击顶栏右侧按钮，找偏好设置（含主题/语言）入口。"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

import uiautomation as auto

RT = r"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows"
subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
time.sleep(1)
p = subprocess.Popen([os.path.join(RT, "WhTechGP.Presentation.exe"), "--autologin"], cwd=RT)
time.sleep(14)

W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")


def find_top_buttons():
    btns = []

    def walk(c, d=0):
        if d > 9:
            return
        try:
            r = c.BoundingRectangle
            if c.ControlType == 50000 and r.top < 160 and 4300 < r.left < 4570:
                btns.append(c)
        except Exception:
            pass
        for ch in c.GetChildren():
            walk(ch, d + 1)

    walk(W)
    return btns


def all_names():
    names = set()

    def walk(c, d=0):
        if d > 10:
            return
        try:
            if c.Name:
                names.add(c.Name)
        except Exception:
            pass
        for ch in c.GetChildren():
            walk(ch, d + 1)

    walk(W)
    return names


btns = find_top_buttons()
print("顶栏按钮数", len(btns))
for i, b in enumerate(btns):
    print(f"\n=== 按钮{i} {b.BoundingRectangle} ===")
    for label, fn in [
        ("Invoke", lambda: b.GetInvokePattern().Invoke()),
        ("Legacy", lambda: b.GetLegacyIAccessiblePattern().DoDefaultAction()),
        ("Click", lambda: b.Click()),
    ]:
        try:
            fn()
            time.sleep(1.2)
            names = all_names()
            hits = [n for n in names if any(k in n for k in ("主题", "语言", "换肤", "外观", "偏好"))]
            print(f"  {label}: 命中 {hits[:8]}")
            if hits:
                print("  >>> 找到入口，按钮索引", i, "方式", label)
                p.terminate()
                raise SystemExit
        except SystemExit:
            raise
        except Exception as e:
            print(f"  {label} 失败 {str(e)[:60]}")

p.terminate()
