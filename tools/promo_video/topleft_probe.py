"""探测左上角齿轮按钮及其下拉菜单。"""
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
r = W.BoundingRectangle
print("窗口", r)

# 左上角 200px 内所有控件
cands = []


def walk(c, d=0):
    if d > 9:
        return
    try:
        rr = c.BoundingRectangle
        if rr.left < r.left + 220 and rr.top < r.top + 100:
            try:
                aid = c.AutomationId
            except Exception:
                aid = "?"
            cands.append((c, c.Name, c.ControlType, aid, rr))
    except Exception:
        pass
    for ch in c.GetChildren():
        walk(ch, d + 1)


walk(W)
for c, name, ct, aid, rr in cands:
    print(f"[{ct}] {name[:35]!r} id={aid!r} {rr}")

# 点击最左上的"系统"齿轮按钮
target = None
for c, name, ct, aid, rr in cands:
    if name == "系统" and ct == 50010:
        target = c
        break
if not target:
    for c, name, ct, aid, rr in cands:
        if ct in (50000, 50010) and rr.left < r.left + 80:
            target = c
            break

print("\n目标:", target.Name if target else None, target.BoundingRectangle if target else None)
if target:
    for label, fn in [
        ("Invoke", lambda: target.GetInvokePattern().Invoke()),
        ("Legacy", lambda: target.GetLegacyIAccessiblePattern().DoDefaultAction()),
        ("Click", lambda: target.Click()),
    ]:
        try:
            fn()
            time.sleep(1.5)
            print(label, "成功")
            ImageGrab.grab(all_screens=True).save(os.path.join(OUT, "gearmenu_" + label + ".png"))
            # 列出新出现的菜单项
            names = set()

            def wn(cc, d=0):
                if d > 10:
                    return
                try:
                    if cc.Name:
                        names.add(cc.Name)
                except Exception:
                    pass
                for ch in cc.GetChildren():
                    wn(ch, d + 1)

            wn(W)
            hits = [n for n in names if any(k in n for k in ("主题", "语言", "换肤", "偏好", "设置", "外观"))]
            print("  菜单命中:", hits)
            break
        except Exception as e:
            print(label, "失败", str(e)[:60])

p.terminate()
