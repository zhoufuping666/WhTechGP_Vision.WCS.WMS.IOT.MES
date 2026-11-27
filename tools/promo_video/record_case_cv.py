"""一体化录制（OpenCV 逐帧抓屏）：启动GUI→自动加载方案→切视觉→置顶→ImageGrab逐帧→mp4。
所有操作在同一进程内，避免 GUI 子进程被回收。

用法：python record_case_cv.py <vm> <输出mp4> <录制秒数> [标签] [fps]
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
SCHEMES = os.path.join(ROOT, "demo-assets", "demo-schemes")
OUT = os.path.join(ROOT, "tools", "promo_video", "recordings")
os.makedirs(OUT, exist_ok=True)

HWND_TOPMOST = -1
HWND_NOTOPMOST = -2
SWP_NOSIZE = 0x0001
SWP_NOMOVE = 0x0002
SWP_SHOWWINDOW = 0x0040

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


def uia_find(name, root, depth=0):
    if depth > 8:
        return None
    try:
        if root.Name == name:
            return root
    except Exception:
        pass
    for c in root.GetChildren():
        r = uia_find(name, c, depth + 1)
        if r:
            return r
    return None


def main():
    vm = sys.argv[1]
    out = sys.argv[2]
    seconds = int(sys.argv[3]) if len(sys.argv) > 3 else 20
    tag = sys.argv[4] if len(sys.argv) > 4 else "case"
    fps = int(sys.argv[5]) if len(sys.argv) > 5 else 10
    settle = int(sys.argv[6]) if len(sys.argv) > 6 else 4
    vm_path = os.path.join(SCHEMES, vm)
    assert os.path.exists(vm_path), vm_path

    if not os.path.exists(CFG_BAK):
        shutil.copy2(CFG, CFG_BAK)

    cfg = json.load(open(CFG, encoding="utf-8-sig"))
    cfg["SolutionAutoLoad"] = True
    cfg["SolutionAutoRun"] = True
    cfg["SolutionPathText"] = vm_path
    cfg["CompanyName"] = "WhTech"
    cfg["ComputerName"] = "WhTech"
    with open(CFG, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False)
    log(f"配置自动加载 {vm}")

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
    time.sleep(8)

    W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")
    tab = uia_find("机器视觉", W)
    if tab:
        try:
            tab.GetSelectionItemPattern().Select()
            log("已切到机器视觉")
        except Exception as e:
            log("切换失败 " + str(e)[:60])
    time.sleep(settle)

    # 置顶 + 前台
    u.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_SHOWWINDOW)
    u.SetForegroundWindow(hwnd)
    time.sleep(1.5)

    l, t, r, b = win_rect(hwnd)
    l = max(l, 0); t = max(t, 0); r = min(r, 4719); b = min(b, 1599)
    vw, vh = r - l, b - t
    vw -= vw % 2; vh -= vh % 2
    log(f"录制区域 ({l},{t}) {vw}x{vh} fps={fps} 时长={seconds}s")

    # 先抓预览
    full = ImageGrab.grab(all_screens=True)
    full.crop((l, t, l + vw, t + vh)).save(os.path.join(OUT, f"{tag}_preview.png"))

    writer = cv2.VideoWriter(out, cv2.VideoWriter_fourcc(*"mp4v"), fps, (vw, vh))
    if not writer.isOpened():
        log("VideoWriter 打开失败")
        return

    n = 0
    t0 = time.time()
    target = seconds
    while time.time() - t0 < target:
        loop_t = time.time()
        if proc.poll() is not None:
            log("GUI 意外退出")
            break
        try:
            frame = np.array(ImageGrab.grab(bbox=(l, t, l + vw, t + vh), all_screens=True).convert("RGB"))
            writer.write(cv2.cvtColor(frame, cv2.COLOR_RGB2BGR))
            n += 1
        except Exception as e:
            log("抓帧失败: " + str(e)[:60])
        # 控制帧率
        dt = time.time() - loop_t
        if dt < 1.0 / fps:
            time.sleep(1.0 / fps - dt)

    writer.release()
    log(f"录制完成: {out} 帧数={n} 大小={os.path.getsize(out) if os.path.exists(out) else 0}")

    u.SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE)
    if os.path.exists(CFG_BAK):
        shutil.copy2(CFG_BAK, CFG)
        log("配置已恢复")
    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    log("GUI 已关闭")


if __name__ == "__main__":
    main()
