"""常驻 GUI 会话：启动平台 → 自动登录 → 置前最大化 → 进入视觉工作台。
保持进程存活，供外部脚本分步截图/操作/录屏。

用法：python gui_session.py [存活秒数，默认 900]
状态写在 tools/promo_video/session.txt
"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

from PIL import ImageGrab

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
OUT = os.path.join(ROOT, "tools", "promo_video", "probe")
os.makedirs(OUT, exist_ok=True)
STATE = os.path.join(ROOT, "tools", "promo_video", "session.txt")

user32 = ctypes.WinDLL("user32", use_last_error=True)
try:
    user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
except Exception:
    try:
        user32.SetProcessDPIAware()
    except Exception:
        pass

SW_MAXIMIZE = 3
SW_RESTORE = 9


def log(msg):
    line = f"{time.strftime('%H:%M:%S')} {msg}"
    print(line, flush=True)
    with open(STATE, "a", encoding="utf-8") as f:
        f.write(line + "\n")


def find_windows():
    result = []

    @ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
    def enum_proc(hwnd, lparam):
        if not user32.IsWindowVisible(hwnd):
            return True
        n = user32.GetWindowTextLengthW(hwnd)
        if n == 0:
            return True
        buf = ctypes.create_unicode_buffer(n + 1)
        user32.GetWindowTextW(hwnd, buf, n + 1)
        result.append((hwnd, buf.value))
        return True

    user32.EnumWindows(enum_proc, 0)
    return result


def main():
    alive = int(sys.argv[1]) if len(sys.argv) > 1 else 900
    open(STATE, "w", encoding="utf-8").close()
    log("=== 启动常驻 GUI 会话 ===")
    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    time.sleep(1)

    env = os.environ.copy()
    env["FLOWCOMPARE_SHOW_WINDOW"] = "0"
    proc = subprocess.Popen([EXE, "--autologin"], cwd=RT, env=env)
    log(f"GUI PID={proc.pid}")

    # 等主窗口
    hwnd = None
    deadline = time.time() + 90
    while time.time() < deadline:
        for h, title in find_windows():
            if "WhTech Universal Platform" in title:
                hwnd = h
                break
        if hwnd:
            break
        time.sleep(0.5)
    if not hwnd:
        log("未找到主窗口，退出")
        return

    log(f"主窗口 hwnd={hex(hwnd)}")
    user32.ShowWindow(hwnd, SW_RESTORE)
    time.sleep(0.5)
    user32.ShowWindow(hwnd, SW_MAXIMIZE)
    user32.SetForegroundWindow(hwnd)
    time.sleep(3)

    img = ImageGrab.grab()
    img.save(os.path.join(OUT, "10_main_window.png"))
    log("已抓主窗口最大化图 10_main_window.png")

    # 保持存活
    log(f"进入保持阶段 {alive} 秒")
    end = time.time() + alive
    while time.time() < end:
        if proc.poll() is not None:
            log(f"GUI 意外退出，code={proc.returncode}")
            break
        time.sleep(2)
    log("会话结束")


if __name__ == "__main__":
    main()
