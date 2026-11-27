"""探测主题/语言切换入口控件。"""
import ctypes
import ctypes.wintypes as wt
import json
import os
import subprocess
import time

import uiautomation as auto

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
CFG = os.path.join(RT, "ConfigFile", "SystemConfig.json")

subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
time.sleep(1)
p = subprocess.Popen([EXE, "--autologin"], cwd=RT)
time.sleep(14)

W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")
print("W", W.Exists(2, 2))

seen = set()


def walk(c, d=0):
    if d > 8:
        return
    try:
        name = c.Name
        if name and name not in seen:
            seen.add(name)
            r = c.BoundingRectangle
            # 只打印顶栏区域（y < 120 绝对坐标，窗口 top≈24）
            if r.top < 160:
                print("  " * d + f"[{c.ControlType}] {name[:40]!r} {r}")
    except Exception:
        pass
    for ch in c.GetChildren():
        walk(ch, d + 1)


walk(W)
print("--- 所有名字含主题/语言/设置/偏好 ---")
for name in seen:
    if any(k in name for k in ("主题", "语言", "设置", "偏好", "外观", "切换")):
        print(" ", name)

p.terminate()
