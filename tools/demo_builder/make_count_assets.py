# -*- coding: utf-8 -*-
"""合成「零件托盘计数」演示图：规则阵列 + 足够间距，保证连通域计数与真值一致。

替换原因：原 nut_array 中相邻零件阴影相连，连通域被合并成 18 个（真值 20），
计数演示会出现“软件少数”的硬伤。本脚本保证零件两两分离。
"""
import os
import numpy as np
import cv2

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..",
                                   "demo-assets", "sim", "06_blob_count"))


def hex_nut(size=52, hole=20, thickness=8):
    """返回单个六角螺母的灰度图（亮环 + 暗孔 + 右侧高光 + 下侧阴影）。"""
    s = size * 2 + 8
    img = np.zeros((s, s), np.uint8)
    cx = cy = s // 2
    pts = []
    for i in range(6):
        a = np.deg2rad(60 * i + 30)
        pts.append([int(cx + size * np.cos(a)), int(cy + size * np.sin(a))])
    pts = np.array(pts, np.int32)
    cv2.fillPoly(img, [pts], 178)
    # 顶面浅色内圈，形成金属层次
    inner = (pts - np.array([cx, cy])) * 0.78 + np.array([cx, cy])
    cv2.fillPoly(img, [inner.astype(np.int32)], 205)
    # 中心孔
    cv2.circle(img, (cx, cy), hole, 30, -1, cv2.LINE_AA)
    # 左上高光
    cv2.ellipse(img, (cx - size // 3, cy - size // 3), (size // 3, size // 5),
                -30, 0, 360, 232, -1, cv2.LINE_AA)
    # 右下阴影
    cv2.ellipse(img, (cx + size // 3, cy + size // 3), (size // 3, size // 5),
                -30, 0, 360, 150, -1, cv2.LINE_AA)
    return img


def main(rows=4, cols=5, out_name="nut_array.png"):
    cell_w, cell_h = 260, 240
    W, H = cols * cell_w, rows * cell_h
    bg = np.full((H, W), 46, np.uint8)
    bg = np.clip(bg.astype(np.float32) + np.random.normal(0, 4.5, (H, W)), 0, 255).astype(np.uint8)
    canvas = cv2.cvtColor(bg, cv2.COLOR_GRAY2BGR)

    rng = np.random.default_rng(20261126)
    centers = []
    for r in range(rows):
        for c in range(cols):
            cx = int((c + 0.5) * cell_w + rng.integers(-8, 9))
            cy = int((r + 0.5) * cell_h + rng.integers(-8, 9))
            nut = hex_nut(size=int(rng.integers(46, 54)), hole=int(rng.integers(18, 23)))
            ang = float(rng.uniform(-20, 20))
            M = cv2.getRotationMatrix2D((nut.shape[1] / 2, nut.shape[0] / 2), ang, 1.0)
            nut = cv2.warpAffine(nut, M, (nut.shape[1], nut.shape[0]),
                                 flags=cv2.INTER_LINEAR, borderValue=0)
            h, w = nut.shape
            x0, y0 = cx - w // 2, cy - h // 2
            roi = canvas[y0:y0 + h, x0:x0 + w]
            mask = nut > 0
            # 零件带轻微投影，但只落在背景上，不影响本体连通性
            shadow = cv2.GaussianBlur((nut > 0).astype(np.float32), (0, 0), 9)
            roi[:] = np.clip(roi.astype(np.float32) * (1 - 0.35 * shadow[..., None]), 0, 255).astype(np.uint8)
            roi[mask] = cv2.cvtColor(nut, cv2.COLOR_GRAY2BGR)[mask]
            centers.append((cx, cy))

    canvas = np.clip(canvas.astype(np.float32) + np.random.normal(0, 3, canvas.shape), 0, 255).astype(np.uint8)
    path = os.path.join(OUT, out_name)
    cv2.imencode(".png", canvas)[1].tofile(path)
    print("写出", path, canvas.shape, "零件数", len(centers))
    return path, len(centers)


if __name__ == "__main__":
    main()
