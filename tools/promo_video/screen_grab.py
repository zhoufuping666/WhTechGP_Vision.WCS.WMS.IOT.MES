"""真实屏幕抓取（ImageGrab），支持双屏。窗口在副屏 x=2549..4731。"""
import ctypes
import ctypes.wintypes as wt
import os
import time

from PIL import ImageGrab

u = ctypes.WinDLL("user32", use_last_error=True)
try:
    u.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
except Exception:
    try:
        u.SetProcessDPIAware()
    except Exception:
        pass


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


def rect(hwnd):
    r = wt.RECT()
    u.GetWindowRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom


def grab_window(hwnd, path=None):
    """抓真实屏幕上的窗口区域（含 DWM 最新帧）。

    双屏坑：`ImageGrab.grab(all_screens=True)` 的坐标原点在**虚拟屏左上角**，
    而 GetWindowRect 返回的是**虚拟屏绝对坐标**（副屏可能是负值或 >主屏宽）。
    两者直接相减会裁到主屏上（表现为「截到的是一块黑屏 + 别的窗口」），
    所以要按 SM_XVIRTUALSCREEN 换算，并用实际位图尺寸/虚拟屏尺寸求得缩放。
    """
    SM_XVIRTUALSCREEN, SM_YVIRTUALSCREEN = 76, 77
    SM_CXVIRTUALSCREEN, SM_CYVIRTUALSCREEN = 78, 79

    l, t, r, b = rect(hwnd)
    vx = u.GetSystemMetrics(SM_XVIRTUALSCREEN)
    vy = u.GetSystemMetrics(SM_YVIRTUALSCREEN)

    full = ImageGrab.grab(all_screens=True)
    vw = u.GetSystemMetrics(SM_CXVIRTUALSCREEN) or full.width
    vh = u.GetSystemMetrics(SM_CYVIRTUALSCREEN) or full.height
    sx = full.width / vw
    sy = full.height / vh

    box = (
        int(round((l - vx) * sx)), int(round((t - vy) * sy)),
        int(round((r - vx) * sx)), int(round((b - vy) * sy)),
    )
    box = (
        max(0, min(box[0], full.width - 1)), max(0, min(box[1], full.height - 1)),
        max(1, min(box[2], full.width)), max(1, min(box[3], full.height)),
    )
    img = full.crop(box)
    if path:
        img.save(path)
    return img


if __name__ == "__main__":
    out = r"D:\WorkBuddy\WhTechGP\tools\promo_video\probe"
    full = ImageGrab.grab(all_screens=True)
    print("all_screens size", full.size)
    full.save(os.path.join(out, "50_full.png"))
    h = find_hwnd("WhTech 通用插件式软件开发平台")
    print("hwnd", hex(h) if h else None, "rect", rect(h) if h else None)
    if h:
        im = grab_window(h, os.path.join(out, "51_screen_window.png"))
        print("window crop", im.size)
