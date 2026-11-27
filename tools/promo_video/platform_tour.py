"""平台功能界面巡览录制：真实 GUI 逐页打开系统管理各功能页并抓帧。

用法：python platform_tour.py <输出mp4> [每页秒数] [fps]
"""
import ctypes
import ctypes.wintypes as wt
import json
import os
import shutil
import subprocess
import sys
import time

import cv2
import numpy as np
from PIL import ImageGrab

import uiautomation as auto

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
CFG = os.path.join(RT, "ConfigFile", "SystemConfig.json")
CFG_BAK = CFG + ".promo_bak"
OUT = os.path.join(ROOT, "tools", "promo_video", "recordings")
os.makedirs(OUT, exist_ok=True)

HWND_TOPMOST, HWND_NOTOPMOST = -1, -2
SWP_NOSIZE, SWP_NOMOVE, SWP_SHOWWINDOW = 0x0001, 0x0002, 0x0040

u = ctypes.WinDLL("user32", use_last_error=True)
try:
    u.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
except Exception:
    try:
        u.SetProcessDPIAware()
    except Exception:
        pass


def log(msg):
    print(f"{time.strftime('%H:%M:%S')} {msg}", flush=True)


def find_hwnd(keyword):
    res = []

    @ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
    def cb(h, l):
        if not u.IsWindowVisible(h):
            return True
        n = u.GetWindowTextLengthW(h)
        if n == 0:
            return True
        b = ctypes.create_unicode_buffer(n + 1)
        u.GetWindowTextW(h, b, n + 1)
        if keyword in b.value:
            res.append(h)
        return True

    u.EnumWindows(cb, 0)
    return res[0] if res else None


def win_rect(hwnd):
    r = wt.RECT()
    u.GetWindowRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom


def collect_nav_items(root, out, depth=0, win_left=0):
    """收集左侧导航项（列表项类型 50024），按 y 坐标排序。
    坐标是绝对屏幕像素，窗口在副屏 left≈2590，需用相对窗口坐标判断。"""
    if depth > 9:
        return
    try:
        r = root.BoundingRectangle
        if (root.ControlType == 50024 and root.Name
                and 0 < r.left - win_left < 310 and (r.right - r.left) > 200):
            out.append(root)
    except Exception:
        pass
    for c in root.GetChildren():
        collect_nav_items(c, out, depth + 1, win_left)


def main():
    out = sys.argv[1]
    per_page = int(sys.argv[2]) if len(sys.argv) > 2 else 3
    fps = int(sys.argv[3]) if len(sys.argv) > 3 else 10

    # 用默认配置（不自动加载方案）
    if not os.path.exists(CFG_BAK):
        shutil.copy2(CFG, CFG_BAK)
    cfg = json.load(open(CFG, encoding="utf-8-sig"))
    cfg["SolutionAutoLoad"] = False
    cfg["SolutionAutoRun"] = False
    with open(CFG, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False)
    log("配置关闭自动加载（展示平台原生首页）")

    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    time.sleep(1.5)
    proc = subprocess.Popen([EXE, "--autologin"], cwd=RT)
    log(f"GUI PID={proc.pid}")

    hwnd = None
    deadline = time.time() + 90
    while time.time() < deadline:
        hwnd = find_hwnd("WhTech 通用插件式软件开发平台")
        if hwnd:
            break
        time.sleep(0.5)
    if not hwnd:
        log("未找到主窗口")
        return
    log(f"主窗口 {hex(hwnd)} {win_rect(hwnd)}")
    time.sleep(6)

    u.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_SHOWWINDOW)
    u.SetForegroundWindow(hwnd)
    time.sleep(1)

    W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")
    wl, wt_, wr, wb = win_rect(hwnd)
    items = []
    collect_nav_items(W, items, win_left=wl)
    # 去重、排序
    seen = set()
    uniq = []
    for it in items:
        if it.Name in seen:
            continue
        seen.add(it.Name)
        uniq.append(it)
    uniq.sort(key=lambda x: x.BoundingRectangle.top)
    log("导航项: " + ", ".join(f"{it.Name}@{it.BoundingRectangle.top}" for it in uniq))

    l, t, r, b = win_rect(hwnd)
    l = max(l, 0); t = max(t, 0); r = min(r, 4719); b = min(b, 1599)
    vw, vh = r - l, b - t
    vw -= vw % 2; vh -= vh % 2
    log(f"录制区域 ({l},{t}) {vw}x{vh}")

    writer = cv2.VideoWriter(out, cv2.VideoWriter_fourcc(*"mp4v"), fps, (vw, vh))
    if not writer.isOpened():
        log("VideoWriter 失败")
        return

    def grab_write(n):
        for _ in range(n):
            loop_t = time.time()
            if proc.poll() is not None:
                return False
            try:
                arr = np.array(ImageGrab.grab(bbox=(l, t, l + vw, t + vh),
                                              all_screens=True).convert("RGB"))
                writer.write(cv2.cvtColor(arr, cv2.COLOR_RGB2BGR))
            except Exception as e:
                log("抓帧失败 " + str(e)[:50])
            dt = time.time() - loop_t
            if dt < 1.0 / fps:
                time.sleep(1.0 / fps - dt)
        return True

    # 首页先录
    log("录: 首页")
    grab_write(per_page * fps)

    # 逐页点击
    for it in uniq:
        name = it.Name
        if name == "首页":
            continue
        log("点击: " + name)
        ok = False
        for label, fn in [
            ("SelectionItem", lambda: it.GetSelectionItemPattern().Select()),
            ("Legacy", lambda: it.GetLegacyIAccessiblePattern().DoDefaultAction()),
            ("Click", lambda: it.Click()),
        ]:
            try:
                fn()
                ok = True
                break
            except Exception as e:
                log(f"  {label} 失败 {str(e)[:50]}")
        time.sleep(2.5)
        # 从状态栏确认当前页
        page = ""
        for c in W.GetChildren():
            if c.Name.startswith("当前页面"):
                page = c.Name
        log(f"  当前: {page}")
        grab_write(per_page * fps)

    writer.release()
    log(f"录制完成 {out} 大小={os.path.getsize(out)}")

    u.SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE)
    if os.path.exists(CFG_BAK):
        shutil.copy2(CFG_BAK, CFG)
    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    log("完成")


if __name__ == "__main__":
    main()
