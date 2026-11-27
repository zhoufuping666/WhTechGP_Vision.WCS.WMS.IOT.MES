"""逐个点击顶栏按钮并抓图，人工确认哪个打开偏好设置浮层。"""
import os
import subprocess
import time

import uiautomation as auto
from PIL import ImageGrab

RT = r"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows"
OUT = r"D:\WorkBuddy\WhTechGP\tools\promo_video\probe"
subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
time.sleep(1)
p = subprocess.Popen([os.path.join(RT, "WhTechGP.Presentation.exe"), "--autologin"], cwd=RT)
time.sleep(14)

W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")

btns = []


def walk(c, d=0):
    if d > 9:
        return
    try:
        r = c.BoundingRectangle
        if c.ControlType == 50000 and r.top < 160 and 4380 < r.left < 4570:
            btns.append(c)
    except Exception:
        pass
    for ch in c.GetChildren():
        walk(ch, d + 1)


walk(W)
print("按钮数", len(btns))
for i, b in enumerate(btns):
    print(i, b.BoundingRectangle, repr(b.Name))
    try:
        b.GetInvokePattern().Invoke()
        time.sleep(1)
        img = ImageGrab.grab(all_screens=True)
        img.save(os.path.join(OUT, f"pref_btn_{i}.png"))
    except Exception as e:
        print("  invoke 失败", str(e)[:50])

p.terminate()
