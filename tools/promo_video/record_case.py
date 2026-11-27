"""一体化录制单个案例：启动GUI→自动加载方案→切视觉→置顶→ffmpeg录屏→停止。
所有操作在同一进程内，避免 GUI 子进程被回收。

用法：python record_case.py <vm> <输出mp4> <录制秒数> [标签]
"""
import ctypes
import ctypes.wintypes as wt
import json
import os
import shutil
import subprocess
import sys
import time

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
FFMPEG = r"D:\Program Files\JianyingPro\11.7.7.14759\ffmpeg.exe"

HWND_TOPMOST = -1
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
    time.sleep(4)

    # 置顶 + 确保窗口在最前
    u.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_SHOWWINDOW)
    u.SetForegroundWindow(hwnd)
    time.sleep(1.5)

    l, t, r, b = win_rect(hwnd)
    # gdigrab 区域必须在虚拟屏内
    l = max(l, 0); t = max(t, 0); r = min(r, 4719); b = min(b, 1599)
    vw, vh = r - l, b - t
    # 调整为偶数（h264 要求）
    vw -= vw % 2; vh -= vh % 2
    log(f"录制区域 ({l},{t}) {vw}x{vh}")

    # 先抓一张确认画面
    full = ImageGrab.grab(all_screens=True)
    full.crop((l, t, l + vw, t + vh)).save(os.path.join(OUT, f"{tag}_preview.png"))

    cmd = [FFMPEG, "-y", "-f", "gdigrab", "-framerate", "15",
           "-draw_mouse", "0", "-offset_x", str(l), "-offset_y", str(t),
           "-video_size", f"{vw}x{vh}", "-i", "desktop",
           "-t", str(seconds), "-c:v", "h264_mf", "-b:v", "4M", out]
    log("启动录制: " + " ".join(cmd[:8]))
    rec = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)

    # 录制中：每隔几秒记录统计条变化
    t0 = time.time()
    while time.time() - t0 < seconds + 2:
        time.sleep(3)
        if proc.poll() is not None:
            log("GUI 意外退出")
            break
    try:
        rec.wait(timeout=30)
    except subprocess.TimeoutExpired:
        rec.terminate()
    err = rec.stderr.read().decode("utf-8", errors="replace") if rec.stderr else ""
    if "Error" in err:
        log("ffmpeg 错误: " + err[-300:])
    log(f"录制完成: {out} ({os.path.getsize(out) if os.path.exists(out) else 0} 字节)")

    # 取消置顶，恢复配置
    u.SetWindowPos(hwnd, -2, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE)  # HWND_NOTOPMOST
    if os.path.exists(CFG_BAK):
        shutil.copy2(CFG_BAK, CFG)
        log("配置已恢复")
    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    log("GUI 已关闭")


if __name__ == "__main__":
    main()
