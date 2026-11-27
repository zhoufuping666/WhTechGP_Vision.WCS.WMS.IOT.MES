# -*- coding: utf-8 -*-
"""把候选图片统一处理成 demo-assets/real/ 下的最终素材。
- 统一转 JPG/PNG，长边 <= 1600px
- 文件名 ASCII
- RGBA 合成到白底
- 记录来源信息到 sources.json 供清单使用
"""
import os, json
from PIL import Image, ImageOps

BASE = "D:/WorkBuddy/WhTechGP/demo-assets"
REAL = BASE + "/real"
WEB = BASE + "/web-download"
RAW = BASE + "/raw-web"
MV = "D:/WorkBuddy/VS2022MachineVision/TestFiles/Image"
DOCS = "D:/WorkBuddy/WhTechGP/docs/测试图片"

MAX_EDGE = 1600

# (src_path, dst_relpath, source_url, license, creator, note)
TASKS = [
    # 01 模板匹配定位
    (RAW + "/gears.jpg", "01_template_match/gear_01.jpg",
     "https://live.staticflickr.com/8452/7961186164_4c1ccda42b_b.jpg", "CC BY 2.0", "ccPixs.com", "本地已有(raw-web)，两个齿轮特写、白底干净"),
    (WEB + "/chip_die.jpg", "01_template_match/chip_01.jpg",
     "https://live.staticflickr.com/64/153056995_5ef8b01016_b.jpg", "CC BY-SA 2.0", "Ioan Sameli", "芯片裸片特写，背景为碎裂芯片、略杂"),

    # 02 圆孔/圆形尺寸测量
    (DOCS + "/圆孔1.png", "02_circle_measure/hole_01.jpg", "本地已有", "本地已有", "本地已有", "单垫圈黑底特写，原图183x175已放大"),
    (DOCS + "/圆孔3.png", "02_circle_measure/hole_02.jpg", "本地已有", "本地已有", "本地已有", "单垫圈黑底特写，原图较小已放大"),
    (DOCS + "/圆孔测量.png", "02_circle_measure/hole_measure.jpg", "本地已有", "本地已有", "本地已有", "7个螺母圆孔测量示例(带标注)"),

    # 03 边缘/直线测量
    (WEB + "/ruler_3cm.jpg", "03_line_measure/ruler_01.jpg",
     "https://live.staticflickr.com/65535/35974643001_25cb12e0b1_b.jpg", "CC BY 2.0", "wwarby", "三把尺子清晰直边、白底"),
    (WEB + "/ruler_mat.jpg", "03_line_measure/ruler_02_crop.jpg",
     "https://live.staticflickr.com/4154/4980945543_a559a76de9_b.jpg", "CC BY 2.0", "mechnine", "已裁切放大底部金属直尺区域"),

    # 04 矩形/轮廓测量
    (WEB + "/pcb_side_a.jpg", "04_rect_measure/pcb_01.jpg",
     "https://live.staticflickr.com/3276/5854441733_b7e09e84d5_b.jpg", "CC BY-SA 2.0", "JPC24M", "整块PCB近正对、矩形轮廓清晰"),
    (WEB + "/pcb_4layer.jpg", "04_rect_measure/pcb_corner_01.jpg",
     "https://live.staticflickr.com/8571/15826752433_078974e548_b.jpg", "CC BY-SA 2.0", "htomari", "PCB直角特写，两条直边清晰"),

    # 05 二维码识别
    (RAW + "/qr_label.jpg", "05_qrcode/qr_label.jpg", "本地已有", "本地已有", "本地已有", "原始标签图(二维码较小)"),
    (RAW + "/qr_label.jpg", "05_qrcode/qr_crop.png", "本地已有", "本地已有", "本地已有", "已裁切并放大二维码区域(最近邻)"),
    (WEB + "/qr_aaron.jpg", "05_qrcode/qr_code_01.jpg",
     "https://live.staticflickr.com/6124/6036239039_5cb05fb35c.jpg", "CC BY 2.0", "aaronparecki", "干净独立二维码、白底"),

    # 06 Blob 计数
    (WEB + "/screws.jpg", "06_blob_count/screws_01.jpg",
     "https://live.staticflickr.com/8329/8079455340_c08d286ce4_b.jpg", "CC BY 2.0", "Gemma Stiles", "多个螺丝散落、白底，部分虚焦"),
    (WEB + "/screws_happy.jpg", "06_blob_count/screws_02.jpg",
     "https://live.staticflickr.com/3915/14859226204_8c99b89aff_b.jpg", "Public Domain", "Mussi Katz", "多个螺栓/螺母排列，绿底"),

    # 07 缺陷/划痕检测
    (WEB + "/scratch_surface.jpg", "07_defect/scratch_01.jpg",
     "https://live.staticflickr.com/3399/3341425893_6582bfa9d9_b.jpg", "CC BY 2.0", "shaire productions", "金属表面多处划痕"),
    (WEB + "/scratched_metal.jpg", "07_defect/scratch_02.jpg",
     "https://live.staticflickr.com/4077/4747774811_f081dfdc86_b.jpg", "CC BY 2.0", "shortformvideo", "金属表面划痕与污点"),

    # 08 圆管端面
    (WEB + "/pipes.jpg", "08_pipe_wall/pipe_end_01.jpg",
     "https://live.staticflickr.com/7345/9290143742_d7ae7e8a9e_b.jpg", "CC BY 2.0", "Barta IV", "多个管口正对镜头、内外圆清晰(首选)"),
    (RAW + "/pipe_water.jpg", "08_pipe_wall/pipe_water.jpg", "本地已有", "本地已有", "本地已有", "水管阀门(非正对端面)，备用"),

    # 09 Mark 点定位（本地已有）
    (MV + "/Mark定位/1.bmp", "09_mark/mark_01.jpg", "本地已有", "本地已有", "本地已有", "方/三角/星/圆多种Mark"),
    (MV + "/Mark定位/2.bmp", "09_mark/mark_02.jpg", "本地已有", "本地已有", "本地已有", "多种Mark点"),
    (MV + "/Mark定位/3.bmp", "09_mark/mark_03.jpg", "本地已有", "本地已有", "本地已有", "多种Mark点"),

    # 10 标定板
    (MV + "/metal-parts/circle_plate_01.png", "10_calibration/circle_plate_01.jpg", "本地已有", "本地已有", "本地已有", "标准几何标定板(圆/十字/圆弧)"),
    (MV + "/metal-parts/circle_plate_02.png", "10_calibration/circle_plate_02.jpg", "本地已有", "本地已有", "本地已有", "标准几何标定板"),
    (WEB + "/checkerboard.jpg", "10_calibration/checkerboard_01.jpg",
     "https://live.staticflickr.com/8476/8098572022_7d129c67ed_b.jpg", "CC BY 2.0", "shaire productions", "黑白棋盘格图案"),
]

def to_rgb(im):
    if im.mode == "RGBA":
        bg = Image.new("RGB", im.size, (255, 255, 255))
        bg.paste(im, mask=im.split()[-1])
        return bg
    if im.mode == "P" and "transparency" in im.info:
        return im.convert("RGBA")
    return im.convert("RGB")

def save_std(im, dst, fmt="JPEG"):
    im = to_rgb(im)
    w, h = im.size
    scale = min(1.0, MAX_EDGE / max(w, h))
    if scale < 1.0:
        im = im.resize((int(w*scale), int(h*scale)), Image.LANCZOS)
    if fmt == "JPEG":
        im.save(dst, "JPEG", quality=92, subsampling=0)
    else:
        im.save(dst, fmt)
    return im.size

manifest = []
os.makedirs(REAL, exist_ok=True)
for src, dst_rel, url, lic, creator, note in TASKS:
    dst = os.path.join(REAL, dst_rel).replace("\\", "/")
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    try:
        # 特殊：二维码裁切放大
        if dst_rel == "05_qrcode/qr_crop.png":
            im = Image.open(src).convert("RGB")
            # 二维码位于标签左下角黑底白方块，约 (225,508)-(318,602)
            crop = im.crop((215, 500, 328, 612))
            crop = crop.resize((678, 672), Image.NEAREST)
            crop.save(dst, "PNG")
            size = crop.size
            note2 = note + "；裁切框(215,500,328,612)"
        # 特殊：金属直尺裁切放大
        elif dst_rel == "03_line_measure/ruler_02_crop.jpg":
            im = Image.open(src).convert("RGB")
            crop = im.crop((320, 600, 770, 700))
            crop = crop.resize((1350, 300), Image.LANCZOS)
            crop.save(dst, "JPEG", quality=92, subsampling=0)
            size = crop.size
            note2 = note + "；裁切框(320,600,770,700)"
        else:
            im = Image.open(src)
            size = save_std(im, dst)
            note2 = note
        manifest.append({
            "file": dst_rel.replace("\\", "/"), "url": url, "license": lic,
            "creator": creator, "note": note2, "size": list(size), "status": "ok"
        })
        print("OK  ", dst_rel, size)
    except Exception as e:
        manifest.append({"file": dst_rel, "status": "FAIL", "error": str(e)})
        print("FAIL", dst_rel, e)

with open(WEB + "/sources.json", "w", encoding="utf-8") as f:
    json.dump(manifest, f, ensure_ascii=False, indent=2)
print("TOTAL", len(manifest), "OK", sum(1 for m in manifest if m["status"]=="ok"))
