"""探测真实 GUI：自动登录 → 进入视觉子系统 → 抓主窗口截图。

产物：tools/promo_video/probe/*.png
"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

from PIL import ImageGrab

ROOT = r"D:\WorkBuddy\WhTechGP"
RT = os.path.join(ROOT, "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows")
EXE = os.path.join(RT, "WhTechGP.Presentation.exe")
OUT = os.path.join(ROOT, "tools", "promo_video", "probe")
os.makedirs(OUT, exist_ok=True)

user32 = ctypes.WinDLL("user32", use_last_error=True)
try:
    user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
except Exception:
    try:
        user32.SetProcessDPIAware()
    except Exception:
        pass


def list_windows():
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
        cls = ctypes.create_unicode_buffer(256)
        user32.GetClassNameW(hwnd, cls, 256)
        result.append((hwnd, buf.value, cls.value))
        return True

    user32.EnumWindows(enum_proc, 0)
    return result


def main():
    subprocess.run(["taskkill", "/F", "/IM", "WhTechGP.Presentation.exe"], capture_output=True)
    time.sleep(1)

    env = os.environ.copy()
    env["FLOWCOMPARE_SHOW_WINDOW"] = "0"
    proc = subprocess.Popen([EXE, "--autologin"], cwd=RT, env=env)
    print("启动 PID", proc.pid)

    # 等待主窗口出现
    deadline = time.time() + 90
    main_hwnd = None
    while time.time() < deadline:
        for hwnd, title, cls in list_windows():
            if ("WhTech" in title or "通用" in title or "平台" in title) and "Metro" in cls:
                main_hwnd = (hwnd, title, cls)
                break
        if main_hwnd:
            break
        time.sleep(0.5)

    print("主窗口:", main_hwnd)
    time.sleep(6)  # 等插件加载完

    # 抓全屏
    for i, tag in enumerate(["autologin"]):
        img = ImageGrab.grab()
        p = os.path.join(OUT, f"{i:02d}_{tag}.png")
        img.save(p)
        print("截图", p, img.size)

    print("--- 所有窗口 ---")
    for hwnd, title, cls in list_windows():
        if title.strip():
            print(hex(hwnd), repr(title), cls)

    # 保持运行供下一步操作
    print("保持 GUI 运行，PID", proc.pid)
    with open(os.path.join(OUT, "pid.txt"), "w") as f:
        f.write(str(proc.pid))


if __name__ == "__main__":
    main()
