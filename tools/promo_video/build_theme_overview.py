"""把各主题的整窗离屏快照拼成一张总览图（取证 / 宣传用）。

先跑 shot_themes.py 出各主题快照，再跑本脚本：
    python shot_themes.py
    python build_theme_overview.py
"""
import os

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.join(HERE, "probe", "themes")

# 与 ThemeService.CreateBuiltInThemes 顺序一致：默认主题在前，后 10 套对齐配色方案文档。
THEMES = [
    ("SnowAzure", "00 雪白蔚蓝（默认 · 蓝栏白底）", "#2E86DE", "#FFFFFF"),
    ("GraphiteCyan", "01 石墨电光青", "#38D9E6", "#171C22"),
    ("CoolLime", "02 冷灰青柠", "#C4E85A", "#202427"),
    ("MistyIris", "03 雾白鸢尾", "#6554C0", "#F3F5F8"),
    ("CharcoalSky", "04 炭灰晴空", "#66B5FF", "#1D2025"),
    ("IceJade", "05 冰白湖绿", "#087F8C", "#F1F7F6"),
    ("InkOrchid", "06 墨灰兰花", "#C69AF4", "#211F26"),
    ("SilverCobalt", "07 银白钴蓝", "#315FD6", "#F4F6FA"),
    ("TitanMint", "08 钛灰薄荷", "#62DDB0", "#202625"),
    ("NightBerry", "09 夜灰冰莓", "#E7A0D2", "#242127"),
    ("PorcelainPeacock", "10 瓷白孔雀", "#007F9E", "#F5F7F9"),
]


def font(size, bold=False):
    candidates = (
        ["C:/Windows/Fonts/msyhbd.ttc", "C:/Windows/Fonts/msyh.ttc"]
        if bold
        else ["C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"]
    )
    for path in candidates:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except OSError:
                pass
    return ImageFont.load_default()


def main():
    shots = []
    for key, name, accent, bg in THEMES:
        path = os.path.join(BASE, key, "Shell.系统管理.expanded.png")
        if not os.path.exists(path):
            print("[跳过]", key, "没有快照")
            continue
        im = Image.open(path).convert("RGB").crop((0, 68, Image.open(path).width, Image.open(path).height))
        width = 980
        im = im.resize((width, int(im.height * width / im.width)), Image.LANCZOS)
        shots.append((im, name, accent, bg))

    pad, title_h = 24, 44
    columns = 2
    rows = (len(shots) + columns - 1) // columns
    cell_h = max(shot[0].height for shot in shots) + title_h + 10
    width = 980 * columns + pad * (columns + 1)
    height = 96 + rows * cell_h + pad * (rows + 1)

    canvas = Image.new("RGB", (width, height), (246, 247, 249))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, width, 80], fill=(23, 28, 34))
    draw.text(
        (pad, 22),
        "WhTechGP 插件式开发平台 · 11 套主题（00 默认蓝栏白底 + 01~10 与配色方案文档一致）",
        font=font(28),
        fill=(240, 244, 247),
    )

    for idx, (im, name, accent, bg) in enumerate(shots):
        row, col = divmod(idx, columns)
        x = pad + col * (980 + pad)
        y = 96 + row * (cell_h + pad)
        draw.text((x, y + 4), name, font=font(23, True), fill=(30, 33, 38))
        cx = x + int(draw.textlength(name, font=font(23, True))) + 16
        for i, color in enumerate((accent, bg)):
            draw.rectangle([cx + i * 42, y + 4, cx + i * 42 + 30, y + 26], fill=color, outline=(190, 194, 200))
        draw.text((cx + 84 + 8, y + 6), f"强调 {accent}   底 {bg}", font=font(17), fill=(110, 116, 124))
        canvas.paste(im, (x, y + title_h))

    out = os.path.join(BASE, "11themes_overview.png")
    canvas.save(out, quality=93)
    print(out, canvas.size)


if __name__ == "__main__":
    main()
