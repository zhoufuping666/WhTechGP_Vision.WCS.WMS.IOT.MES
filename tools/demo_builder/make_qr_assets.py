# -*- coding: utf-8 -*-
"""合成工业标签二维码演示图（高清可识别，带真实质感）。

原网图三张二维码均不可用：一张中间被水印压住、一张 QR 仅 60px、一张严重模糊。
本脚本用 OpenCV 编码器生成真实可解的 QR，再合成到带纹理/光照/噪声的工业标签场景中，
既保证识别率，又保留真实拍摄观感。
"""
import os
import numpy as np
import cv2

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "demo-assets", "sim", "05_qrcode")
OUT = os.path.abspath(OUT)


def make_qr(text, scale=8, border=4):
    enc = cv2.QRCodeEncoder_create()
    qr = enc.encode(text)
    qr = cv2.resize(qr, (qr.shape[1] * scale, qr.shape[0] * scale), interpolation=cv2.INTER_NEAREST)
    qr = cv2.copyMakeBorder(qr, border * scale, border * scale, border * scale, border * scale,
                            cv2.BORDER_CONSTANT, value=255)
    return qr


def put_cn(img, text, org, size, color=(30, 30, 30), thick=1):
    """中文用 PIL 更好，这里统一用英文/数字，避免字体缺失。"""
    cv2.putText(img, text, org, cv2.FONT_HERSHEY_DUPLEX, size, color, thick, cv2.LINE_AA)


def paper_texture(h, w, base=238, noise=5):
    img = np.full((h, w), base, np.uint8)
    n = np.random.normal(0, noise, (h, w)).astype(np.int16)
    return np.clip(img.astype(np.int16) + n, 0, 255).astype(np.uint8)


def metal_background(h, w):
    """粗糙金属/工作台背景：低频渐变 + 高频噪声 + 细划痕。"""
    base = np.random.normal(150, 8, (h // 8 + 1, w // 8 + 1)).astype(np.uint8)
    bg = cv2.resize(base, (w, h), interpolation=cv2.INTER_CUBIC)
    grain = np.random.normal(0, 9, (h, w))
    bg = np.clip(bg.astype(np.float32) + grain, 0, 255).astype(np.uint8)
    for _ in range(12):
        x1, y1 = np.random.randint(0, w), np.random.randint(0, h)
        x2, y2 = x1 + np.random.randint(-200, 200), y1 + np.random.randint(-60, 60)
        cv2.line(bg, (x1, y1), (x2, y2), int(np.random.randint(120, 175)), 1, cv2.LINE_AA)
    return bg


def shade(img, cx, cy, strength=0.35, radius_scale=1.2):
    """加径向光照衰减，模拟现场单侧照明。"""
    h, w = img.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - cx) / (w * radius_scale)) ** 2 + ((yy - cy) / (h * radius_scale)) ** 2)
    mask = np.clip(1.0 - strength * d, 0.55, 1.0)
    return np.clip(img.astype(np.float32) * mask[..., None], 0, 255).astype(np.uint8)


def paste(dst, src, x, y):
    h, w = src.shape[:2]
    dst[y:y + h, x:x + w] = src
    return dst


def build_label(text, part_no, w=900, h=560, qr_scale=7, rotate=0.0):
    bg = metal_background(h, w)
    bg = cv2.cvtColor(bg, cv2.COLOR_GRAY2BGR)

    # 标签纸
    lw, lh = 620, 380
    label = paper_texture(lh, lw, base=243, noise=4)
    label = cv2.cvtColor(label, cv2.COLOR_GRAY2BGR)

    qr = make_qr(text, scale=qr_scale, border=3)
    qh, qw = qr.shape[:2]
    qr_bgr = cv2.cvtColor(qr, cv2.COLOR_GRAY2BGR)
    # 轻微印刷不均
    qr_bgr = np.clip(qr_bgr.astype(np.float32) * np.random.uniform(0.95, 1.0), 0, 255).astype(np.uint8)

    px, py = 40, (lh - qh) // 2
    label = paste(label, qr_bgr, px, py)

    tx = px + qw + 40
    put_cn(label, "WhTech", (tx, 95), 1.5, (35, 35, 35), 2)
    cv2.line(label, (tx, 118), (lw - 45, 118), (70, 70, 70), 2)
    put_cn(label, "PART NO.", (tx, 165), 0.62, (95, 95, 95), 1)
    put_cn(label, part_no, (tx, 212), 1.25, (25, 25, 25), 2)
    put_cn(label, "SN", (tx, 262), 0.62, (95, 95, 95), 1)
    put_cn(label, "2026-11-26-A017", (tx, 300), 0.85, (25, 25, 25), 1)
    put_cn(label, "MADE IN CHINA", (tx, 348), 0.55, (110, 110, 110), 1)

    # 标签边缘阴影：宽边距 + 大半径高斯，避免出现硬质黑框
    M = 28
    mask = np.zeros((lh + M * 2, lw + M * 2), np.uint8)
    mask[M:M + lh, M:M + lw] = 255
    shadow = cv2.GaussianBlur(mask, (0, 0), 11).astype(np.float32) / 255.0
    ox, oy = (w - lw) // 2, (h - lh) // 2
    region = bg[oy - M:oy + lh + M, ox - M:ox + lw + M].astype(np.float32)
    region *= (1.0 - 0.30 * (1.0 - shadow))[..., None]
    bg[oy - M:oy + lh + M, ox - M:ox + lw + M] = np.clip(region, 0, 255).astype(np.uint8)

    bg = paste(bg, label, ox, oy)

    canvas = shade(bg, w * 0.45, h * 0.40, 0.30, 1.35)
    if abs(rotate) > 1e-6:
        m = cv2.getRotationMatrix2D((w / 2, h / 2), rotate, 1.0)
        canvas = cv2.warpAffine(canvas, m, (w, h), flags=cv2.INTER_LINEAR,
                                borderMode=cv2.BORDER_REPLICATE)
    return canvas, (ox + px, oy + py, ox + px + qw, oy + py + qh)


def build_closeup(text, w=760, h=700, qr_scale=9):
    """近景手持扫描：QR 占满画面、轻微透视与模糊。"""
    bg = metal_background(h, w)
    bg = cv2.cvtColor(bg, cv2.COLOR_GRAY2BGR)
    qr = make_qr(text, scale=qr_scale, border=4)
    qh, qw = qr.shape[:2]
    # 白底贴纸
    pad = 46
    card = np.full((qh + pad * 2, qw + pad * 2, 3), 240, np.uint8)
    card = np.clip(card.astype(np.float32) + np.random.normal(0, 5, card.shape), 0, 255).astype(np.uint8)
    card[pad:pad + qh, pad:pad + qw] = cv2.cvtColor(qr, cv2.COLOR_GRAY2BGR)

    ox, oy = (w - card.shape[1]) // 2, (h - card.shape[0]) // 2
    canvas = paste(bg, card, ox, oy)
    canvas = shade(canvas, w * 0.42, h * 0.38, 0.28, 1.25)
    # 轻微运动模糊 + 噪声（手持场景）
    canvas = cv2.GaussianBlur(canvas, (3, 3), 0.6)
    canvas = np.clip(canvas.astype(np.float32) + np.random.normal(0, 3.5, canvas.shape), 0, 255).astype(np.uint8)
    return canvas, (ox + pad, oy + pad, ox + pad + qw, oy + pad + qh)


def save(name, img):
    p = os.path.join(OUT, name)
    ok, buf = cv2.imencode(".png", img)
    buf.tofile(p)
    print("写出", p, img.shape)


def verify(name, img):
    d = cv2.QRCodeDetector()
    txt, pts, _ = d.detectAndDecode(img)
    print(f"  校验 {name}: {txt!r}")
    return txt


def main():
    os.makedirs(OUT, exist_ok=True)
    cv2.setRNGSeed(20261126)

    jobs = [
        ("qr_label.png", lambda: build_label("WHTECH-PN-T0549-SN20261126001", "T0549", 900, 560, 7, 0.0)),
        ("qr_code_01.png", lambda: build_label("WHTECH-PN-A1234-SN20261126A017", "A1234", 820, 520, 6, -1.8)),
        ("qr_crop.png", lambda: build_closeup("WHTECH-PN-B7788-SN20261126B092", 760, 700, 9)),
    ]

    recs = {}
    for name, fn in jobs:
        img, bbox = fn()
        save(name, img)
        txt = verify(name, img)
        recs[name] = {"text": txt, "qr": bbox, "width": int(img.shape[1]), "height": int(img.shape[0])}

    import json
    meta = os.path.join(OUT, "_qr_meta.json")
    with open(meta, "w", encoding="utf-8") as f:
        json.dump(recs, f, ensure_ascii=False, indent=1)
    print("写出", meta)

    return recs


if __name__ == "__main__":
    main()
