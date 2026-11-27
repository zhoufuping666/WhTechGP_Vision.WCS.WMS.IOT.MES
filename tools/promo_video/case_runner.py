"""单个案例：改配置 → 启动 GUI → 切到视觉工作台 → 自动加载方案 → 抓图验证。

用法：python case_runner.py <vm文件名> [标签]
例：  python case_runner.py 07_defect_scratch_01.vm case07
"""
import ctypes
import ctypes.wintypes as wt
import json
import os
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
OUT = os.path.join(ROOT, "tools", "promo_video", "probe")
os.makedirs(OUT, exist_ok=True)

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


def grab_window(hwnd, path):
    l, t, r, b = win_rect(hwnd)
    full = ImageGrab.grab(all_screens=True)
    img = full.crop((max(l, 0), max(t, 0), min(r, 4720), min(b, 1600)))
    img.save(path)
    return img


def uia_find(name, root=None, depth=0):
    root = root or W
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


def uia_state():
    """从状态栏读取当前页面。"""
    texts = []
    for c in W.GetChildren():
        if c.Name.startswith("当前页面"):
            texts.append(c.Name)
    return texts


def main():
    global W
    vm = sys.argv[1]
    tag = sys.argv[2] if len(sys.argv) > 2 else "case"
    vm_path = os.path.join(SCHEMES, vm)
    if not os.path.exists(vm_path):
        log("方案不存在: " + vm_path)
        return

    # 备份配置
    if not os.path.exists(CFG_BAK):
        import shutil
        shutil.copy2(CFG, CFG_BAK)
        log("已备份配置")

    # 修改配置
    cfg = json.load(open(CFG, encoding="utf-8-sig"))
    cfg["SolutionAutoLoad"] = True
    cfg["SolutionAutoRun"] = True
    cfg["SolutionPathText"] = vm_path
    cfg["CompanyName"] = "WhTech"
    cfg["ComputerName"] = "WhTech"
    with open(CFG, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False)
    log(f"配置自动加载: {vm}")

    # 启动 GUI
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
    time.sleep(8)  # 等方案加载 + 启动运行

    W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")
    log("状态: " + str(uia_state()))

    # 切到机器视觉
    tab = uia_find("机器视觉")
    if tab:
        try:
            tab.GetSelectionItemPattern().Select()
            log("已切到机器视觉")
        except Exception as e:
            log("切换失败: " + str(e)[:80])
    time.sleep(5)

    p = os.path.join(OUT, f"{tag}_loaded.png")
    grab_window(hwnd, p)
    log("截图: " + p)

    # 保持 GUI 运行供后续录屏/观察
    log("GUI 保持运行中，PID=" + str(proc.pid))


if __name__ == "__main__":
    main()
