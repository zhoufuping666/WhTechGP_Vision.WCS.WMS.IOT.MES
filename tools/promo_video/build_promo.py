"""合成推广视频：片头 → 平台概览 → 精选界面 → 主题/语言切换 → 两案例实机录屏 → 能力总结 → 片尾。

纯 Python（PIL + OpenCV + numpy），无外部视频工具依赖。
平台界面素材全部来自后台离屏渲染（promo_shots/，--shot-shell / --shot-ui），
不依赖显示器状态；两个案例仍是实机检测录屏（那是真实检测过程，静态截图替代不了）。
输出：tools/promo_video/output/WhTechGP_机器视觉_推广介绍.mp4
"""
import os
import math
import glob

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = r"D:\WorkBuddy\WhTechGP"
PV = os.path.join(ROOT, "tools", "promo_video")
REC = os.path.join(PV, "recordings")
PROBE = os.path.join(PV, "probe")
SHOTS = os.path.join(PV, "promo_shots")
OUT = os.path.join(PV, "output")
os.makedirs(OUT, exist_ok=True)

W, H = 1280, 800
FPS = 12
FONT_REG = r"C:\Windows\Fonts\msyh.ttc"
FONT_BOLD = r"C:\Windows\Fonts\msyhbd.ttc"
FONT_LIGHT = r"C:\Windows\Fonts\msyhl.ttc"
QR_PATH = os.path.join(PV, "assets", "qr_wenhua.png")
_QR_IMG = None

# 平台品牌色（默认主题「雪白蔚蓝」#2E86DE；深色字幕底仍用深蓝以保证白字对比）
BLUE = (46, 134, 222)       # 强调蓝 / 蓝栏
NAVY = (16, 42, 74)         # 深蓝
GREEN = (67, 160, 71)
RED = (198, 40, 40)
ORANGE = (230, 145, 20)
WHITE = (255, 255, 255)
LIGHT = (226, 238, 252)
GREY = (120, 140, 165)
DARK = (24, 38, 58)


def _shot(subdir, name, fallback_dir=None):
    """取后台离屏素材；缺图时给同目录任一 png，避免视频合成中途崩掉。"""
    p = os.path.join(SHOTS, subdir, name)
    if os.path.exists(p):
        return p
    if fallback_dir:
        same = sorted(glob.glob(os.path.join(SHOTS, fallback_dir, "*.png")))
        if same:
            return same[0]
    raise FileNotFoundError(f"缺少后台离屏素材：{p}（先运行 capture_promo_shots.py）")


def font(size, bold=False, light=False):
    return ImageFont.truetype(FONT_BOLD if bold else (FONT_LIGHT if light else FONT_REG), size)


def pil2cv(im):
    return cv2.cvtColor(np.array(im.convert("RGB")), cv2.COLOR_RGB2BGR)


def cv2pil(arr):
    return Image.fromarray(cv2.cvtColor(arr, cv2.COLOR_BGR2RGB))


def load_bgr(path):
    """Windows 下 cv2.imread 读不了中文路径，统一走 PIL。"""
    return pil2cv(Image.open(path))


def _rounded_mask(size, radius=14):
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius=radius, fill=255)
    return mask


def _overlay_dropdown(base_bgr, drop_bgr, alpha, x=820, y=96):
    """把离屏渲染的下拉浮层淡入贴到整窗右上（字幕卡在左侧，互不遮挡）。"""
    if drop_bgr is None or alpha <= 0:
        return base_bgr
    alpha = min(1.0, alpha)
    base = cv2pil(base_bgr).convert("RGBA")
    drop = cv2pil(drop_bgr).convert("RGBA")
    # 等比缩放到宽 300 左右
    scale = 300 / drop.width
    drop = drop.resize((int(drop.width * scale), int(drop.height * scale)), Image.LANCZOS)
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    layer.paste(drop, (x, y), _rounded_mask(drop.size))
    base = Image.alpha_composite(base, layer)
    # 用整幅透明度混合实现淡入
    if alpha < 1:
        base = Image.blend(cv2pil(base_bgr).convert("RGBA"), base, alpha)
    return pil2cv(base)


def ease(t):
    return t * t * (3 - 2 * t)


def fade_between(frame_a, frame_b, t):
    """t 0..1 交叉淡化"""
    if t <= 0:
        return frame_a
    if t >= 1:
        return frame_b
    return cv2.addWeighted(frame_a, 1 - t, frame_b, t, 0)


def draw_gradient(size, c1, c2, vertical=True):
    """渐变背景"""
    w, h = size
    arr = np.zeros((h, w, 3), np.uint8)
    if vertical:
        for y in range(h):
            t = y / max(h - 1, 1)
            arr[y, :] = tuple(int(c1[i] * (1 - t) + c2[i] * t) for i in range(3))
    return arr


def draw_text_center(canvas, text, y, size, color, bold=False, alpha=1.0, x=None):
    """在 BGR numpy 画布中央画线文字"""
    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)
    f = font(size, bold=bold)
    bbox = d.textbbox((0, 0), text, font=f)
    tw = bbox[2] - bbox[0]
    px = (W - tw) // 2 if x is None else x
    a = int(255 * max(0, min(1, alpha)))
    d.text((px, y), text, font=f, fill=(color[0], color[1], color[2], a))
    return Image.alpha_composite(cv2pil(canvas).convert("RGBA"), overlay).convert("RGB")


# ---------- 帧生成器 ----------

def frame_intro(t, dur, idx):
    """片头 0-8s：品牌 + 标题 + 副标题，渐显 + 光晕"""
    bg = draw_gradient((W, H), (10, 24, 44), (16, 54, 96))
    im = Image.fromarray(bg).convert("RGBA")
    d = ImageDraw.Draw(im)
    # 装饰线
    a1 = int(255 * min(1, t / 0.6))
    d.rectangle([0, 0, W, 8], fill=(*BLUE, a1))
    d.rectangle([0, H - 8, W, H], fill=(*BLUE, a1))
    # 主标题渐显上浮
    ap = ease(min(1, t / 1.0))
    dy = int(40 * (1 - ap))
    f1 = font(66, bold=True)
    title = "WhTech 通用插件式开发平台"
    bb = d.textbbox((0, 0), title, font=f1)
    d.text(((W - (bb[2] - bb[0])) // 2, 210 + dy), title, font=f1, fill=(*WHITE, int(255 * ap)))
    # 副标题
    ap2 = ease(min(1, max(0, (t - 0.7) / 1.0)))
    dy2 = int(25 * (1 - ap2))
    f2 = font(40, bold=True)
    sub = "机器视觉子系统 · 智能检测解决方案"
    bb2 = d.textbbox((0, 0), sub, font=f2)
    d.text(((W - (bb2[2] - bb2[0])) // 2, 310 + dy2), sub, font=f2, fill=(*LIGHT, int(255 * ap2)))
    # 分隔线
    if t > 1.4:
        lw = int(260 * ease(min(1, (t - 1.4) / 0.8)))
        d.line([(W // 2 - lw, 392), (W // 2 + lw, 392)], fill=(*BLUE, 220), width=4)
    # 标语
    ap3 = ease(min(1, max(0, (t - 2.0) / 1.0)))
    f3 = font(26)
    sl = "插件化架构 · 三级检测流程 · 26 个行业方案实测通过"
    bb3 = d.textbbox((0, 0), sl, font=f3)
    d.text(((W - (bb3[2] - bb3[0])) // 2, 430), sl, font=f3, fill=(*GREY, int(255 * ap3)))
    # 品牌角标
    f4 = font(20, bold=True)
    d.text((50, H - 70), "WhTech", font=f4, fill=(*WHITE, 200))
    d.text((50, H - 42), "INDUSTRIAL VISION", font=font(13), fill=(*GREY, 180))
    return pil2cv(im)


def frame_overview(t, dur, idx):
    """平台概览：主界面欢迎页截图 + 六大能力字幕"""
    # 背景图：后台离屏渲染的默认主题整窗（显示器休眠也能出图）
    src = _shot("SnowAzure_zh", "Shell.系统管理.expanded.png")
    im = Image.open(src).convert("RGB")
    # 裁剪到 16:10 区域（去掉部分空白），再缩放
    iw, ih = im.size
    target_ar = W / H
    ch = int(iw / target_ar)
    top = int((ih - ch) * 0.18)
    im = im.crop((0, top, iw, top + ch)).resize((W, H), Image.LANCZOS)
    arr = np.array(im)
    # 暗化遮罩（突出字幕）
    arr = cv2.addWeighted(arr, 0.55, np.zeros_like(arr), 0, 45)
    im = cv2pil(arr).convert("RGBA")
    d = ImageDraw.Draw(im)
    # 顶部标题条
    d.rectangle([0, 0, W, 74], fill=(*NAVY, 235))
    d.text((36, 18), "平台核心能力", font=font(36, bold=True), fill=(*WHITE, 255))
    d.text((W - 250, 26), "通用底座 · 插件驱动", font=font(18), fill=(*LIGHT, 220))
    # 六张能力卡（2x3）
    cards = [
        ("插件化架构", "扫描 Plugin 目录加载业务模块"),
        ("RBAC 权限", "用户-角色-菜单三级权限模型"),
        ("多主题换肤", "11 套配色 · 蓝栏白底默认主题"),
        ("多语言", "中英日韩德俄一键切换"),
        ("Dapper + 仓储", "工作单元保证事务原子性"),
        ("MVVM", "CommunityToolkit.Mvvm 严格分层"),
    ]
    ap = ease(min(1, t / 1.2))
    for i, (name, desc) in enumerate(cards):
        col, row = i % 3, i // 3
        x0 = 60 + col * 395
        y0 = 120 + row * 250
        a = int(235 * ap)
        # 卡片背景
        d.rounded_rectangle([x0, y0, x0 + 365, y0 + 220], radius=16,
                            fill=(*WHITE, int(238 * ap)), outline=(*BLUE, int(120 * ap)), width=2)
        # 图标圆点
        d.ellipse([x0 + 24, y0 + 26, x0 + 70, y0 + 72], fill=(*BLUE, a))
        d.text((x0 + 32, y0 + 30), str(i + 1), font=font(28, bold=True), fill=(*WHITE, a))
        d.text((x0 + 88, y0 + 32), name, font=font(26, bold=True), fill=(*DARK, a))
        d.text((x0 + 26, y0 + 100), desc, font=font(18), fill=(*GREY, a))
        d.line([(x0 + 26, y0 + 88), (x0 + 339, y0 + 88)], fill=(*LIGHT, int(200 * ap)), width=2)
    return pil2cv(im)


VIDEO_FPS = {}


def load_case_video(path):
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS) or 10.0
    VIDEO_FPS[path] = fps
    frames = []
    while True:
        ret, fr = cap.read()
        if not ret:
            break
        frames.append(fr)
    cap.release()
    return frames


def sample_at(path, frames, sec):
    """按原始录屏秒数取帧（用于精选界面，避免依赖播放器时间轴）。"""
    if not frames:
        return np.zeros((H, W, 3), np.uint8)
    idx = int(sec * VIDEO_FPS.get(path, 10.0)) % len(frames)
    return fit_frame(frames[idx])


def fit_frame(fr, size=(W, H)):
    """等比缩放 + 居中裁剪到目标尺寸"""
    h, w = fr.shape[:2]
    ar = w / h
    tar = size[0] / size[1]
    if ar > tar:
        nw = int(h * tar)
        x0 = (w - nw) // 2
        fr = fr[:, x0:x0 + nw]
    else:
        nh = int(w / tar)
        y0 = (h - nh) // 2
        fr = fr[y0:y0 + nh, :]
    return cv2.resize(fr, size, interpolation=cv2.INTER_AREA)


def tour_frame(base_fr, page_name, page_index, total_pages, progress):
    """平台功能界面巡览帧：底图 + 顶部章节条 + 页面名角标 + 进度。"""
    im = cv2pil(base_fr).convert("RGBA")
    d = ImageDraw.Draw(im)
    # 顶部章节条
    d.rectangle([0, 0, W, 78], fill=(*NAVY, 220))
    d.text((30, 14), "插件平台 · 精选界面", font=font(32, bold=True), fill=(*WHITE, 255))
    d.text((W - 300, 26), f"{page_index + 1} / {total_pages}", font=font(20), fill=(*LIGHT, 230))
    # 页面名角标（左下）
    d.rounded_rectangle([24, H - 92, 24 + 280, H - 46], radius=12,
                        fill=(*BLUE, 235), outline=(*WHITE, 180), width=2)
    d.text((44, H - 84), page_name, font=font(26, bold=True), fill=(*WHITE, 255))
    # 进度条
    d.rectangle([0, H - 6, W, H], fill=(*DARK, 255))
    d.rectangle([0, H - 6, int(W * progress), H], fill=(*BLUE, 255))
    return pil2cv(im)


def theme_lang_frame(base_fr, t_local, dur, phase):
    """换肤/语言切换帧：底图已由 main() 按阶段选好离屏截图，这里只叠字幕。

    phase: 0~1 主题换肤 / 1~2 多语言 / 2~3 一键还原。
    字幕放左侧，避开右上角主题下拉弹层截图。
    """
    im = cv2pil(base_fr).convert("RGBA")
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([24, 96, 472, 306], radius=14,
                        fill=(*NAVY, 215), outline=(*BLUE, 160), width=2)
    d.text((46, 116), "右上角齿轮 · 偏好设置", font=font(26, bold=True), fill=(*WHITE, 255))
    if phase < 1:
        lines = ["主题一键换肤", "11 套配色 · 默认雪白蔚蓝（蓝栏白底）", "石墨电光青 / 冷灰青柠 / 冰白湖绿 …", "顶栏 / 侧栏 / 页面同步生效"]
    elif phase < 2:
        lines = ["语言一键切换", "简体中文 → English → 日本語", "菜单 / 页头 / 按钮即时刷新", "中英日韩德俄 7 种语言"]
    else:
        lines = ["一键还原", "雪白蔚蓝（默认）+ 简体中文", "外观变化与业务页面完全解耦"]
    for i, line in enumerate(lines):
        d.text((46, 160 + i * 38), line, font=font(19), fill=(*LIGHT, 245))
    d.rectangle([0, H - 78, W, H], fill=(*NAVY, 215))
    d.text((30, H - 60), "7 种界面语言 · 11 套主题 · 深色模式 / 字号均可实时调整",
           font=font(20), fill=(*WHITE, 240))
    d.rectangle([0, H - 6, W, H], fill=(*DARK, 255))
    d.rectangle([0, H - 6, int(W * max(0, min(1, t_local / dur))), H], fill=(*BLUE, 255))
    return pil2cv(im)


def case_frame(base_fr, t_local, title, subtitle, bullets, data_items, progress=None):
    """案例帧：底图 + 左侧字幕卡 + 数据角标"""
    im = cv2pil(base_fr).convert("RGBA")
    d = ImageDraw.Draw(im)
    # 顶部渐变遮罩
    d.rectangle([0, 0, W, 96], fill=(*NAVY, 210))
    d.text((30, 16), title, font=font(32, bold=True), fill=(*WHITE, 255))
    d.text((32, 60), subtitle, font=font(18), fill=(*LIGHT, 235))
    # 左侧字幕卡（半透明，下移避开顶部统计条）
    card_x, card_y = 30, 172
    d.rounded_rectangle([card_x, card_y, card_x + 400, card_y + 288], radius=14,
                        fill=(*NAVY, 205), outline=(*BLUE, 150), width=2)
    d.text((card_x + 22, card_y + 18), "检测流程", font=font(22, bold=True), fill=(*LIGHT, 255))
    for i, b in enumerate(bullets):
        y = card_y + 62 + i * 48
        d.ellipse([card_x + 22, y + 6, card_x + 36, y + 20], fill=(*GREEN, 255))
        d.text((card_x + 48, y), b, font=font(20), fill=(*WHITE, 255))
    # 数据角标（底部横条）
    bar_y = H - 108
    d.rectangle([0, bar_y, W, H], fill=(*NAVY, 215))
    x = 30
    for label, value, color in data_items:
        d.text((x, bar_y + 14), label, font=font(16), fill=(*LIGHT, 230))
        d.text((x, bar_y + 40), value, font=font(30, bold=True), fill=(*color, 255))
        x += 300
    # 进度条
    if progress is not None:
        d.rectangle([0, H - 6, W, H], fill=(*DARK, 255))
        d.rectangle([0, H - 6, int(W * progress), H], fill=(*BLUE, 255))
    return pil2cv(im)


def frame_summary(t, dur, idx):
    """能力总结"""
    bg = draw_gradient((W, H), (10, 24, 44), (16, 54, 96))
    im = Image.fromarray(bg).convert("RGBA")
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 8], fill=(*BLUE, 255))
    d.text((W // 2 - 240, 70), "现场交付能力", font=font(52, bold=True), fill=(*WHITE, 255))
    d.text((W // 2 - 170, 148), "已验证 · 可复制 · 可追溯", font=font(24), fill=(*LIGHT, 220))
    stats = [
        ("26/26", "行业方案实测通过"),
        ("10 类", "典型视觉应用场景"),
        ("< 100ms", "单模块平均节拍"),
        ("7 种语言", "11 套主题 · 运行时一键切换"),
    ]
    ap = ease(min(1, t / 1.0))
    for i, (num, label) in enumerate(stats):
        col, row = i % 2, i // 2
        x0 = 120 + col * 550
        y0 = 230 + row * 200
        d.rounded_rectangle([x0, y0, x0 + 480, y0 + 165], radius=18,
                            fill=(*NAVY, int(200 * ap)), outline=(*BLUE, int(150 * ap)), width=2)
        d.text((x0 + 30, y0 + 22), num, font=font(52, bold=True), fill=(*BLUE, int(255 * ap)))
        d.text((x0 + 32, y0 + 100), label, font=font(22), fill=(*WHITE, int(255 * ap)))
    d.text((W // 2 - 250, 670), "授权可控 · 日志审计 · 配置化管理 · 真假机无缝切换",
           font=font(22), fill=(*GREY, 230))
    return pil2cv(im)


def frame_outro(t, dur, idx):
    """片尾：左侧品牌信息，右侧公众号二维码（原图嵌入，不改动图案）。"""
    global _QR_IMG
    bg = draw_gradient((W, H), (16, 54, 96), (10, 24, 44))
    im = Image.fromarray(bg).convert("RGBA")
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 8], fill=(*BLUE, 255))
    d.rectangle([0, H - 8, W, H], fill=(*BLUE, 255))
    ap = ease(min(1, t / 0.8))

    # 左侧：品牌与能力
    d.text((70, 220), "WhTech", font=font(64, bold=True), fill=(*WHITE, int(255 * ap)))
    d.text((70, 312), "通用插件式开发平台", font=font(38, bold=True), fill=(*LIGHT, int(255 * ap)))
    d.text((70, 386), "让检测更智能 · 让交付更简单", font=font(24), fill=(*GREY, int(230 * ap)))
    d.text((70, 460), "机器视觉子系统", font=font(22, bold=True), fill=(*BLUE, int(220 * ap)))
    d.text((70, 506), "插件化 · 可视化流程 · 工业级稳定", font=font(18), fill=(*GREY, int(200 * ap)))

    # 右侧：公众号二维码卡片
    qx, qy, qs = 810, 196, 320
    card = [qx - 26, qy - 72, qx + qs + 26, qy + qs + 72]
    d.rounded_rectangle(card, radius=20, fill=(*WHITE, int(250 * ap)),
                        outline=(*BLUE, int(150 * ap)), width=3)
    head = "扫码关注公众号"
    f_head = font(24, bold=True)
    bb = d.textbbox((0, 0), head, font=f_head)
    d.text((qx + (qs - (bb[2] - bb[0])) // 2, qy - 58), head,
           font=f_head, fill=(*DARK, int(255 * ap)))
    if _QR_IMG is None:
        _QR_IMG = Image.open(QR_PATH).convert("RGBA")
    qr = _QR_IMG.resize((qs, qs), Image.LANCZOS)
    im.alpha_composite(qr, (qx, qy))
    foot = "获取方案与演示"
    f_foot = font(20)
    bb2 = d.textbbox((0, 0), foot, font=f_foot)
    d.text((qx + (qs - (bb2[2] - bb2[0])) // 2, qy + qs + 22), foot,
           font=f_foot, fill=(*GREY, int(240 * ap)))
    return pil2cv(im)


def main():
    out = os.path.join(OUT, "WhTechGP_机器视觉_推广介绍.mp4")
    writer = cv2.VideoWriter(out, cv2.VideoWriter_fourcc(*"mp4v"), FPS, (W, H))
    if not writer.isOpened():
        print("VideoWriter 失败")
        return

    # 时间轴（秒）
    T_INTRO = 8
    T_OVER = 10
    T_TOUR = 21
    T_THEME = 18
    TL_START, TL_END = 12.0, 40.0  # 用户录屏里真正展示齿轮菜单的区间
    T_CASE1 = 30
    T_CASE2 = 30
    T_SUM = 10
    T_OUT = 10
    total = T_INTRO + T_OVER + T_TOUR + T_THEME + T_CASE1 + T_CASE2 + T_SUM + T_OUT

    p_c1 = os.path.join(REC, "07_defect_raw.mp4")
    p_c2 = os.path.join(REC, "08_pipe_raw.mp4")
    p_ct = os.path.join(REC, "platform_tour_raw.mp4")
    p_tl = os.path.join(REC, "theme_lang_raw.mp4")
    c1 = load_case_video(p_c1)
    c2 = load_case_video(p_c2)
    ct = load_case_video(p_ct)
    tl = load_case_video(p_tl)
    print("案例帧数", len(c1), len(c2), "巡览帧数", len(ct), "主题/语言帧数", len(tl))
    # 精选界面：全部换成后台离屏渲染截图。页面级图是裸页面（白底卡片占满），
    # 直接铺满整屏太素，所以巡览以整窗图为主，穿插两张信息量大的业务页和登录页。
    TOUR_SCENES = [
        ("平台总览 · 雪白蔚蓝（默认）", _shot("SnowAzure_zh", "Shell.系统管理.expanded.png")),
        ("角色权限 · RBAC 三级模型", _shot("pages", "RoleManagementView.png")),
        ("插件管理 · 模块化加载", _shot("pages", "PluginManagerView.png")),
        ("数据备份 · 一键恢复", _shot("pages", "BackupView.png")),
        ("机器视觉 · 视觉工作台", _shot("SnowAzure_zh", "Shell.机器视觉.expanded.png")),
        ("登录页 · 蓝栏白底默认主题", _shot("pages", "LoginWindow.png")),
    ]
    # 换肤段按阶段展示：主题（4 套）→ 语言（中文/英文/日文）→ 还原默认
    THEME_STEPS = [
        ("SnowAzure_zh", "Shell.系统管理.expanded.png"),
        ("GraphiteCyan_zh", "Shell.系统管理.expanded.png"),
        ("CoolLime_zh", "Shell.系统管理.expanded.png"),
        ("NightBerry_zh", "Shell.系统管理.expanded.png"),
        ("SnowAzure_zh", "Shell.系统管理.expanded.png"),
        ("SnowAzure_en", "Shell.系统管理.expanded.png"),
        ("SnowAzure_ja", "Shell.系统管理.expanded.png"),
        ("SnowAzure_zh", "Shell.系统管理.expanded.png"),
    ]
    theme_frames = [fit_frame(load_bgr(_shot(sub, name, sub))) for sub, name in THEME_STEPS]
    # 偏好设置浮层里的下拉弹层是单独的小图（约 345x390），贴到整窗右上即可
    dropdown_theme = load_bgr(_shot("SnowAzure_zh", "Shell.Dropdown.主题.png"))
    dropdown_lang = load_bgr(_shot("SnowAzure_zh", "Shell.Dropdown.语言.png"))

    def sample(frames, tt, span):
        if not frames:
            return np.zeros((H, W, 3), np.uint8)
        # 循环取帧（让真实运行持续）
        idx = int((tt / span) * (len(frames) - 1)) % len(frames)
        return fit_frame(frames[idx])

    frame_no = 0
    for sec in range(total):
        for sub in range(FPS):
            t = sec + sub / FPS
            # 决策当前段
            if t < T_INTRO:
                fr = frame_intro(t, T_INTRO, frame_no)
            elif t < T_INTRO + T_OVER:
                fr = frame_overview(t - T_INTRO, T_OVER, frame_no)
            elif t < T_INTRO + T_OVER + T_TOUR:
                tt = t - T_INTRO - T_OVER
                per = T_TOUR / len(TOUR_SCENES)
                si = min(len(TOUR_SCENES) - 1, int(tt / per))
                name, path = TOUR_SCENES[si]
                base = fit_frame(load_bgr(path))
                fr = tour_frame(base, name, si, len(TOUR_SCENES), tt / T_TOUR)
            elif t < T_INTRO + T_OVER + T_TOUR + T_THEME:
                tt = t - T_INTRO - T_OVER - T_TOUR
                # 18s 分三段：0~7s 主题换肤、7~13s 语言切换、13~18s 还原默认
                if tt < 7:
                    idx = min(3, int(tt / 7 * 4))
                    base = theme_frames[idx]
                    # 末 1.2s 叠主题下拉（展示 11 套列表）
                    if tt > 5.8:
                        base = _overlay_dropdown(base, dropdown_theme, (tt - 5.8) / 1.2)
                    phase = 0.0
                elif tt < 13:
                    idx = 4 + min(2, int((tt - 7) / 6 * 3))
                    base = theme_frames[idx]
                    if tt > 11.0:
                        base = _overlay_dropdown(base, dropdown_lang, (tt - 11.0) / 1.0)
                    phase = 1.0
                else:
                    base = theme_frames[-1]
                    phase = 2.0
                fr = theme_lang_frame(base, tt, T_THEME, phase)
            elif t < T_INTRO + T_OVER + T_TOUR + T_THEME + T_CASE1:
                tt = t - T_INTRO - T_OVER - T_TOUR - T_THEME
                base = sample(c1, tt, T_CASE1)
                fr = case_frame(
                    base, tt,
                    "案例一 · 金属表面划痕缺陷检测",
                    "采集图像 → 预先处理（自适应二值化）→ Blob 缺陷提取",
                    ["实拍金属，一侧强光一侧暗", "自适应二值化压平光照", "连通域一次标记提取缺陷"],
                    [("缺陷面积", "3651 px", BLUE), ("检出耗时", "26 ms", GREEN), ("流程层级", "3 级", ORANGE)],
                    progress=tt / T_CASE1,
                )
            elif t < T_INTRO + T_OVER + T_TOUR + T_THEME + T_CASE1 + T_CASE2:
                tt = t - T_INTRO - T_OVER - T_TOUR - T_THEME - T_CASE1
                base = sample(c2, tt, T_CASE2)
                fr = case_frame(
                    base, tt,
                    "案例二 · 圆管端面内外径测量",
                    "采集图像 → 外圆测量 → 内圆测量（强制同心）",
                    ["1024×768 实拍管口阵列", "边缘亚像素提取", "内外径同步输出，壁厚可算"],
                    [("外径", "635.55 px", BLUE), ("内径", "188.04 px", GREEN), ("测量耗时", "22 ms", ORANGE)],
                    progress=tt / T_CASE2,
                )
            elif t < T_INTRO + T_OVER + T_TOUR + T_THEME + T_CASE1 + T_CASE2 + T_SUM:
                tt = t - T_INTRO - T_OVER - T_TOUR - T_THEME - T_CASE1 - T_CASE2
                fr = frame_summary(tt, T_SUM, frame_no)
            else:
                tt = t - T_INTRO - T_OVER - T_TOUR - T_THEME - T_CASE1 - T_CASE2 - T_SUM
                fr = frame_outro(tt, T_OUT, frame_no)

            writer.write(fr)
            frame_no += 1

    writer.release()
    print(f"输出: {out} 总时长={total}s 帧数={frame_no} 大小={os.path.getsize(out)}")


if __name__ == "__main__":
    main()
