"""枚举顶栏按钮的 AutomationId / 名字 / 坐标。"""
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
r = W.BoundingRectangle
print("窗口", r)


def walk(c, d=0):
    if d > 10:
        return
    try:
        rr = c.BoundingRectangle
        # 顶栏 y 在窗口 top..top+80，x 在右侧 300px
        if rr.top < r.top + 80 and rr.left > r.right - 400:
            try:
                a_id = c.AutomationId
            except Exception:
                a_id = "?"
            print(f"{'  '*d}[{c.ControlType}] name={c.Name[:30]!r} id={a_id!r} rect={rr}")
    except Exception:
        pass
    for ch in c.GetChildren():
        walk(ch, d + 1)


walk(W)
p.terminate()
