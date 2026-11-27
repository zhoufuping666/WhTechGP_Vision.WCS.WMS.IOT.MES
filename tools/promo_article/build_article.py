"""生成微信公众号推广长图（一组 JPG + 合并长图）。

内容：WhTech 通用插件式开发平台 + 机器视觉子系统。
素材复用 tools/promo_video 下已验证的界面/案例截图与公众号二维码。
"""
import os

import cv2
from PIL import Image, ImageDraw, ImageFont

ROOT = r"D:\WorkBuddy\WhTechGP"
PV = os.path.join(ROOT, "tools", "promo_video")
PROBE = os.path.join(PV, "probe")
ASSETS = os.path.join(PV, "assets")
OUT = os.path.join(ROOT, "tools", "promo_article", "output")
os.makedirs(OUT, exist_ok=True)

W = 1080
FONT_REG = r"C:\Windows\Fonts\msyh.ttc"
FONT_BOLD = r"C:\Windows\Fonts\msyhbd.ttc"
FONT_LIGHT = r"C:\Windows\Fonts\msyhl.ttc"

BLUE = (18, 118, 214)
NAVY = (16, 42, 74)
DARK = (24, 38, 58)
LIGHT = (226, 238, 252)
GREY = (96, 114, 136)
BG = (245, 247, 251)
WHITE = (255, 255, 255)
GREEN = (67, 160, 71)
ORANGE = (230, 145, 20)
RED = (198, 40, 40)

IMG_HOME = os.path.join(PROBE, "art_home_welcome.png")
IMG_VISION = os.path.join(PROBE, "art_vision_clean.png")
IMG_CASE1 = os.path.join(PROBE, "case1_article.png")
IMG_CASE2 = os.path.join(PROBE, "case2_article.png")
IMG_QR = os.path.join(ASSETS, "qr_wenhua.png")


def font(size, bold=False, light=False):
    path = FONT_BOLD if bold else (FONT_LIGHT if light else FONT_REG)
    return ImageFont.truetype(path, size)


def gradient(size, c1, c2, vertical=True):
    w, h = size
    arr = Image.new("RGB", size)
    d = ImageDraw.Draw(arr)
    if vertical:
        for y in range(h):
            t = y / max(h - 1, 1)
            col = tuple(int(c1[i] * (1 - t) + c2[i] * t) for i in range(3))
            d.line([(0, y), (w, y)], fill=col)
    else:
        for x in range(w):
            t = x / max(w - 1, 1)
            col = tuple(int(c1[i] * (1 - t) + c2[i] * t) for i in range(3))
            d.line([(x, 0), (x, h)], fill=col)
    return arr


def card(d, box, fill=WHITE, outline=None, radius=18, width=2):
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def wrap_text(d, text, f, max_w):
    lines, cur = [], ""
    for ch in text:
        if ch == "\n":
            if cur:
                lines.append(cur)
                cur = ""
            continue
        trial = cur + ch
        if d.textlength(trial, font=f) > max_w and cur:
            lines.append(cur)
            cur = ch
        else:
            cur = trial
    if cur:
        lines.append(cur)
    return lines


def draw_paragraph(d, xy, text, f, fill, max_w, gap=10):
    x, y = xy
    for line in wrap_text(d, text, f, max_w):
        d.text((x, y), line, font=f, fill=fill)
        y += f.size + gap
    return y


def fit_crop(im, box):
    x0, y0, x1, y1 = box
    bw, bh = x1 - x0, y1 - y0
    iw, ih = im.size
    scale = max(bw / iw, bh / ih)
    nw, nh = int(iw * scale), int(ih * scale)
    im = im.resize((nw, nh), Image.LANCZOS)
    left, top = (nw - bw) // 2, (nh - bh) // 2
    return im.crop((left, top, left + bw, top + bh))


def paste_photo(base, path, box, radius=18):
    x0, y0, x1, y1 = box
    im = Image.open(path).convert("RGB")
    im = fit_crop(im, box)
    mask = Image.new("L", (x1 - x0, y1 - y0), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([0, 0, x1 - x0 - 1, y1 - y0 - 1], radius=radius, fill=255)
    base.paste(im, (x0, y0), mask)


def section_header(d, idx, label, dark=False):
    fg = WHITE if dark else NAVY
    sub = LIGHT if dark else GREY
    d.text((60, 42), "WhTech", font=font(28, bold=True), fill=fg)
    d.text((60, 78), "通用插件式开发平台", font=font(16), fill=sub)
    tag = f"{idx} / {label}"
    tw = d.textlength(tag, font=font(18, bold=True))
    d.rounded_rectangle([W - 60 - tw - 32, 46, W - 60, 86], radius=20,
                        fill=BLUE if not dark else (30, 90, 150))
    d.text((W - 60 - tw - 16, 53), tag, font=font(18, bold=True), fill=WHITE)


def stat_card(d, box, num, label, dark=True):
    card(d, box, fill=(20, 60, 104) if dark else WHITE,
         outline=(40, 100, 160) if dark else LIGHT, radius=16)
    x0, y0, x1, y1 = box
    d.text((x0 + 28, y0 + 28), num, font=font(44, bold=True), fill=WHITE if dark else BLUE)
    d.text((x0 + 30, y0 + 92), label, font=font(20), fill=LIGHT if dark else GREY)


def make_cover():
    h = 1500
    im = gradient((W, h), (10, 26, 48), (16, 62, 108))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 10], fill=BLUE)
    d.text((70, 92), "WHTECH · INDUSTRIAL VISION", font=font(22, bold=True), fill=LIGHT)
    d.text((70, 198), "WhTech", font=font(92, bold=True), fill=WHITE)
    d.text((70, 318), "通用插件式开发平台", font=font(54, bold=True), fill=LIGHT)
    d.text((70, 412), "带视觉子系统的插件式开发底座", font=font(34), fill=(176, 204, 232))
    d.line([(70, 492), (1010, 492)], fill=BLUE, width=4)
    d.text((70, 526), "插件化架构 · 可视化检测流程 · 配置化交付",
           font=font(26), fill=(176, 204, 232))

    stats = [
        ("26 / 26", "行业方案实测通过"),
        ("10 类", "典型视觉应用场景"),
        ("< 100 ms", "单模块平均节拍"),
        ("8 种", "界面语言实时切换"),
    ]
    for i, (num, label) in enumerate(stats):
        col, row = i % 2, i // 2
        stat_card(d, (70 + col * 500, 640 + row * 240, 530 + col * 500, 840 + row * 240), num, label)

    d.text((70, 1230), "一套底座，既可快速搭建业务管理系统，", font=font(30), fill=LIGHT)
    d.text((70, 1280), "也可直接承载工厂视觉检测与流程管控。", font=font(30), fill=LIGHT)
    d.text((70, 1370), "让检测更智能 · 让交付更简单", font=font(36, bold=True), fill=WHITE)
    d.text((70, 1430), "插件化 · 可视化流程 · 工业级稳定", font=font(18), fill=(150, 180, 210))
    return im


def make_platform():
    h = 1720
    im = Image.new("RGB", (W, h), BG)
    d = ImageDraw.Draw(im)
    section_header(d, "01", "平台底座")
    d.text((60, 124), "一个底座，承载工业软件的通用能力", font=font(44, bold=True), fill=NAVY)
    d.text((60, 190), "插件化内核让业务模块即插即用，平台能力一次建设、多项目复用。",
           font=font(22), fill=GREY)
    paste_photo(im, IMG_HOME, (60, 250, 1020, 790), radius=18)
    d.text((60, 812), "平台首页 · 系统管理与已加载插件一目了然", font=font(18), fill=GREY)

    cards = [
        ("插件化架构", "业务模块独立加载、独立启停，系统扩展不改底座。"),
        ("声明式页面", "菜单与页面配置驱动，新增功能不必重写框架代码。"),
        ("设备通信层", "状态机、重连、粘包处理、超时控制统一沉淀。"),
        ("平台级服务", "告警、审计、调度、单据号等能力开箱即用。"),
        ("多数据库方言", "MySQL / SQL Server / SQLite 业务代码零改动。"),
        ("稳定性加固", "权限、异常、日志与自检体系贯穿全链路。"),
    ]
    for i, (title, desc) in enumerate(cards):
        col, row = i % 3, i // 3
        x0 = 60 + col * 330
        y0 = 870 + row * 300
        card(d, (x0, y0, x0 + 310, y0 + 270), fill=WHITE, outline=LIGHT)
        d.ellipse([x0 + 24, y0 + 26, x0 + 74, y0 + 76], fill=BLUE)
        d.text((x0 + 38, y0 + 35), str(i + 1), font=font(26, bold=True), fill=WHITE)
        d.text((x0 + 24, y0 + 100), title, font=font(26, bold=True), fill=NAVY)
        draw_paragraph(d, (x0 + 24, y0 + 150), desc, font(18), GREY, 262, gap=6)

    card(d, (60, 1510, 1020, 1640), fill=(232, 242, 254), outline=BLUE, radius=16)
    d.text((86, 1542), "79 个工程 + 22 个解决方案文件夹；功能页面全点击级验证。",
           font=font(24, bold=True), fill=NAVY)
    return im


def make_vision():
    h = 1780
    im = Image.new("RGB", (W, h), BG)
    d = ImageDraw.Draw(im)
    section_header(d, "02", "视觉子系统")
    d.text((60, 124), "把检测流程，变成可配置的流水线", font=font(44, bold=True), fill=NAVY)
    d.text((60, 190), "采集 → 预处理 → 测量 / 识别 → 判定 → 输出，模块拖拽编排，参数可视化配置。",
           font=font(22), fill=GREY)
    paste_photo(im, IMG_VISION, (60, 250, 1020, 790), radius=18)
    d.text((60, 812), "视觉工作台 · 工具箱、流程栏、图像区三栏协同", font=font(18), fill=GREY)

    features = [
        ("可视化流程编排", "三级检测流程，模块拖拽连接，改流程不改代码。"),
        ("算法模块插件化", "Blob、模板匹配、圆测量、二维码等模块按工程加载。"),
        ("设备统一适配", "相机、光源、运动、激光等硬件通过配置接入。"),
        ("真假机无缝切换", "无硬件也能完整演练，现场只换配置不换流程。"),
        ("授权闸门 + 审计", "签名令牌校验，单模块执行同样受控，运行留痕。"),
        ("多语言 / 多主题", "8 种语言实时切换，6+ 套主题整站换肤。"),
    ]
    for i, (title, desc) in enumerate(features):
        col, row = i % 2, i // 2
        x0 = 60 + col * 500
        y0 = 870 + row * 250
        card(d, (x0, y0, x0 + 470, y0 + 220), fill=WHITE, outline=LIGHT)
        d.rectangle([x0, y0, x0 + 8, y0 + 220], fill=BLUE)
        d.text((x0 + 30, y0 + 30), title, font=font(26, bold=True), fill=NAVY)
        draw_paragraph(d, (x0 + 30, y0 + 84), desc, font(18), GREY, 410, gap=6)

    card(d, (60, 1650, 1020, 1740), fill=NAVY, radius=16)
    d.text((86, 1676), "三级检测流程 · 26 个行业方案实测通过 · 模块平均节拍 < 100ms",
           font=font(24, bold=True), fill=WHITE)
    return im


def case_block(d, im, im_path, y0, tag, title, desc, metrics):
    paste_photo(im, im_path, (60, y0, 1020, y0 + 600), radius=18)
    d.text((60, y0 + 614), tag, font=font(18, bold=True), fill=BLUE)
    d.text((60, y0 + 646), title, font=font(30, bold=True), fill=NAVY)
    draw_paragraph(d, (60, y0 + 692), desc, font(19), GREY, 940, gap=6)
    x = 60
    for label, value in metrics:
        card(d, (x, y0 + 770, x + 290, y0 + 846), fill=(232, 242, 254), outline=BLUE, radius=12)
        d.text((x + 18, y0 + 782), label, font=font(16), fill=GREY)
        d.text((x + 18, y0 + 808), value, font=font(24, bold=True), fill=BLUE)
        x += 310


def make_cases():
    h = 2000
    im = Image.new("RGB", (W, h), BG)
    d = ImageDraw.Draw(im)
    section_header(d, "03", "实测案例")
    d.text((60, 124), "两个最复杂案例，跑通真实场景", font=font(44, bold=True), fill=NAVY)
    d.text((60, 190), "画面来自真实方案运行录屏，非示意图。", font=font(22), fill=GREY)

    case_block(
        d, im, IMG_CASE1, 250, "CASE 01", "金属表面划痕缺陷检测",
        "实拍金属一侧强光一侧暗；自适应二值化压平光照，连通域一次标记提取缺陷。",
        [("缺陷面积", "3651 px"), ("检出耗时", "26 ms"), ("流程层级", "3 级")],
    )
    case_block(
        d, im, IMG_CASE2, 1120, "CASE 02", "圆管端面内外径测量",
        "1024×768 实拍管口阵列；边缘亚像素提取，内外径同步输出，壁厚可算。",
        [("外径", "635.55 px"), ("内径", "188.04 px"), ("测量耗时", "22 ms")],
    )
    return im


def make_delivery():
    h = 1620
    im = Image.new("RGB", (W, h), BG)
    d = ImageDraw.Draw(im)
    section_header(d, "04", "交付优势")
    d.text((60, 124), "交付更稳，是因为把“变量”都配置化了", font=font(44, bold=True), fill=NAVY)
    d.text((60, 190), "现场常见问题在平台层统一解决，项目只处理业务差异。",
           font=font(22), fill=GREY)

    items = [
        ("配置化", "菜单、模块、品牌、数据库参数不再硬编码，换项目只改配置。"),
        ("安全可控", "SQL 参数化 + 标识符白名单；签名授权令牌，单模块执行也校验。"),
        ("界面能力", "8 语言实时切换、6+ 主题整站换肤，深色模式与字号缩放齐备。"),
        ("可追溯", "运行日志、审计、备份、告警、单据号全链路留痕。"),
    ]
    for i, (title, desc) in enumerate(items):
        col, row = i % 2, i // 2
        x0 = 60 + col * 500
        y0 = 260 + row * 310
        card(d, (x0, y0, x0 + 470, y0 + 280), fill=WHITE, outline=LIGHT)
        d.rounded_rectangle([x0 + 24, y0 + 24, x0 + 84, y0 + 84], radius=16, fill=BLUE)
        d.text((x0 + 40, y0 + 34), str(i + 1), font=font(28, bold=True), fill=WHITE)
        d.text((x0 + 24, y0 + 108), title, font=font(28, bold=True), fill=NAVY)
        draw_paragraph(d, (x0 + 24, y0 + 158), desc, font(18), GREY, 420, gap=6)

    d.text((60, 920), "现场交付三件事", font=font(30, bold=True), fill=NAVY)
    steps = [
        "现场读取机器码，签发对应授权令牌；",
        "DemoImages 拷到软件目录 ConfigFile；",
        "pluginsDir 指向 bin/<配置>/Plugins。",
    ]
    for i, s in enumerate(steps):
        y = 980 + i * 56
        d.ellipse([64, y + 6, 88, y + 30], fill=BLUE)
        d.text((104, y), s, font=font(22), fill=DARK)

    card(d, (60, 1190, 1020, 1340), fill=(232, 242, 254), outline=BLUE, radius=16)
    d.text((86, 1220), "交付判断", font=font(22, bold=True), fill=BLUE)
    d.text((86, 1256), "软件本身具备交付能力；真机相机 / PLC / 轴卡 / 激光握手需现场联调。",
           font=font(22), fill=NAVY)
    d.text((86, 1560), "WhTech · 让检测更智能，让交付更简单", font=font(18), fill=GREY)
    return im


def make_qr():
    h = 1250
    im = gradient((W, h), (16, 54, 96), (10, 24, 44))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 10], fill=BLUE)
    d.rectangle([0, h - 10, W, h], fill=BLUE)
    tw = d.textlength("扫码关注公众号", font=font(56, bold=True))
    d.text(((W - tw) // 2, 170), "扫码关注公众号", font=font(56, bold=True), fill=WHITE)
    tw2 = d.textlength("获取方案演示、产品资料与现场交付支持", font=font(24))
    d.text(((W - tw2) // 2, 258), "获取方案演示、产品资料与现场交付支持", font=font(24), fill=LIGHT)

    card(d, (290, 350, 790, 960), fill=WHITE, outline=BLUE, radius=24, width=3)
    qr = Image.open(IMG_QR).convert("RGB").resize((420, 420), Image.LANCZOS)
    im.paste(qr, (330, 410))
    d = ImageDraw.Draw(im)
    tw3 = d.textlength("雯桦科技公众号", font=font(26, bold=True))
    d.text(((W - tw3) // 2, 856), "雯桦科技公众号", font=font(26, bold=True), fill=NAVY)

    d.text(((W - d.textlength("WhTech 通用插件式开发平台 · 机器视觉子系统", font=font(20))) // 2, 1080),
           "WhTech 通用插件式开发平台 · 机器视觉子系统", font=font(20), fill=(160, 190, 220))
    d.text(((W - d.textlength("插件化 · 可视化流程 · 工业级稳定", font=font(18))) // 2, 1130),
           "插件化 · 可视化流程 · 工业级稳定", font=font(18), fill=(130, 160, 195))
    return im


def main():
    slices = [
        ("01_封面.jpg", make_cover()),
        ("02_平台底座.jpg", make_platform()),
        ("03_视觉子系统.jpg", make_vision()),
        ("04_实测案例.jpg", make_cases()),
        ("05_交付优势.jpg", make_delivery()),
        ("06_公众号二维码.jpg", make_qr()),
    ]
    for name, im in slices:
        path = os.path.join(OUT, name)
        im.save(path, quality=92, subsampling=0)
        print("saved", path, im.size)

    total_h = sum(im.height for _, im in slices)
    long_im = Image.new("RGB", (W, total_h), WHITE)
    y = 0
    for _, im in slices:
        long_im.paste(im, (0, y))
        y += im.height
    long_path = os.path.join(OUT, "WhTechGP_公众号推广长图.jpg")
    long_im.save(long_path, quality=90, subsampling=0)
    print("saved", long_path, long_im.size)


if __name__ == "__main__":
    main()
