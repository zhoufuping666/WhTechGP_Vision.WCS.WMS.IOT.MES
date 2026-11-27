# -*- coding: utf-8 -*-
"""
演示素材分析器
==============
遍历 demo-assets/real/<类别>/ 下的真实照片，自动检测每类应用所需的几何特征，
生成规范化仿真图到 demo-assets/sim/<类别>/，并输出 roi-config.json 供 C# 端
DemoFlowBuilder 批量创建 .vm 方案使用。

坐标系约定（与平台一致）：
- ROI 矩形: row1/col1(左上), row2/col2(右下)
- 圆: cx=col, cy=row, r=radius
"""
import os
import json
import cv2
import numpy as np

REAL = r'D:/WorkBuddy/WhTechGP/demo-assets/real'
SIM = r'D:/WorkBuddy/WhTechGP/demo-assets/sim'
CFG = r'D:/WorkBuddy/WhTechGP/demo-assets/roi-config.json'

CATEGORIES = [
    '01_template_match', '02_circle_measure', '03_line_measure',
    '04_rect_measure', '05_qrcode', '06_blob_count',
    '07_defect', '08_pipe_wall', '09_mark', '10_calibration',
]

EXTS = ('.png', '.jpg', '.jpeg', '.bmp', '.tif', '.tiff')


def imread(path):
    """中文路径安全读取。"""
    data = np.fromfile(path, dtype=np.uint8)
    img = cv2.imdecode(data, cv2.IMREAD_COLOR)
    return img


def normalize(img, max_side=1600):
    h, w = img.shape[:2]
    if max(h, w) > max_side:
        scale = max_side / max(h, w)
        img = cv2.resize(img, (int(w * scale), int(h * scale)), interpolation=cv2.INTER_AREA)
    return img


def find_circles(gray, want=2):
    """多轮 Hough 找圆，返回显著圆列表 [{cx,cy,r}]。"""
    h, w = gray.shape
    blur = cv2.GaussianBlur(gray, (5, 5), 1.2)
    best = []
    for p2 in (60, 45, 35, 28, 22, 18):
        cs = cv2.HoughCircles(
            blur, cv2.HOUGH_GRADIENT, dp=1.2,
            minDist=max(h, w) / 20,
            param1=120, param2=p2,
            minRadius=max(8, min(h, w) // 30),
            maxRadius=min(h, w) // 2,
        )
        if cs is None:
            continue
        cs = np.round(cs[0]).astype(int).tolist()
        # 按半径从大到小，两两距离过滤
        cs.sort(key=lambda c: -c[2])
        picked = []
        for c in cs:
            if all((c[0] - p[0]) ** 2 + (c[1] - p[1]) ** 2 > (max(c[2], p[2]) * 0.6) ** 2 for p in picked):
                picked.append(c)
            if len(picked) >= want:
                break
        if len(picked) >= want:
            best = picked
            break
        if not best:
            best = picked
    return [{'cx': int(c[0]), 'cy': int(c[1]), 'r': int(c[2])} for c in best[:want]]


def detect_concentric(gray):
    """检测同心环形目标（垫片/管口）：外圆用最大轮廓，内圆用径向灰度跃变。

    返回 [外圆, 内圆]，两者强制同心。比 Hough 更适合"环形件"场景。
    """
    h, w = gray.shape
    otsu, bw = cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
    cnts, _ = cv2.findContours(bw, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    if not cnts:
        return find_circles(gray, want=2)
    c = max(cnts, key=cv2.contourArea)
    if cv2.contourArea(c) < h * w * 0.01:
        return find_circles(gray, want=2)
    (cx, cy), R = cv2.minEnclosingCircle(c)
    maxr = min(R * 1.15, min(cx, cy, h - cy, w - cx) * 0.98)
    if maxr < 10:
        return find_circles(gray, want=2)

    inner_rs, outer_rs = [], []
    for a in np.linspace(0, 2 * np.pi, 180, endpoint=False):
        rs = np.arange(2.0, maxr, 0.5)
        xs = np.clip((cx + rs * np.cos(a)).astype(int), 0, w - 1)
        ys = np.clip((cy + rs * np.sin(a)).astype(int), 0, h - 1)
        vals = gray[ys, xs].astype(np.float32)
        if len(vals) < 6:
            continue
        # 1D 平滑
        ker = np.ones(5, np.float32) / 5
        sv = np.convolve(vals, ker, mode='same')
        d = np.diff(sv)
        pos = np.where(d > 18)[0]
        neg = np.where(d < -18)[0]
        if len(pos):
            inner_rs.append(rs[pos[0]])
        if len(neg):
            outer_rs.append(rs[neg[-1]])

    ir = float(np.median(inner_rs)) if len(inner_rs) >= 8 else R * 0.62
    orr = float(np.median(outer_rs)) if len(outer_rs) >= 8 else R
    if ir >= orr * 0.95:
        ir = orr * 0.62
    if orr < 8:
        return find_circles(gray, want=2)
    return [
        {'cx': int(round(cx)), 'cy': int(round(cy)), 'r': int(round(orr))},
        {'cx': int(round(cx)), 'cy': int(round(cy)), 'r': int(round(ir))},
    ]


def find_rect(gray):
    """找最大近似矩形轮廓，返回 row1/col1/row2/col2。"""
    h, w = gray.shape
    edges = cv2.Canny(cv2.GaussianBlur(gray, (5, 5), 1), 40, 120)
    contours, _ = cv2.findContours(edges, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    best = None
    best_area = 0
    for c in contours:
        area = cv2.contourArea(c)
        if area < (h * w) * 0.02:
            continue
        peri = cv2.arcLength(c, True)
        approx = cv2.approxPolyDP(c, 0.03 * peri, True)
        if len(approx) == 4:
            x, y, bw, bh = cv2.boundingRect(approx)
            if area > best_area:
                best_area = area
                best = (x, y, x + bw, y + bh)
    if best is None:
        # 退化：取中央 60% 区域
        x1, y1 = int(w * 0.2), int(h * 0.2)
        return {'row1': y1, 'col1': x1, 'row2': int(h * 0.8), 'col2': int(w * 0.8)}
    x1, y1, x2, y2 = best
    return {'row1': int(y1), 'col1': int(x1), 'row2': int(y2), 'col2': int(x2)}


def find_qr(gray):
    """用 QRCodeDetector 定位二维码。"""
    det = cv2.QRCodeDetector()
    ok, pts = det.detect(gray)
    if ok and pts is not None:
        pts = pts.reshape(-1, 2)
        ys, xs = pts[:, 1], pts[:, 0]
        return {
            'row1': int(max(0, ys.min() - 5)), 'col1': int(max(0, xs.min() - 5)),
            'row2': int(ys.max() + 5), 'col2': int(xs.max() + 5),
        }
    return find_rect(gray)


def find_line(gray):
    """找最长直线，返回端点。"""
    h, w = gray.shape
    edges = cv2.Canny(cv2.GaussianBlur(gray, (5, 5), 1), 50, 150)
    lines = cv2.HoughLinesP(edges, 1, np.pi / 180, threshold=60,
                            minLineLength=min(h, w) // 4, maxLineGap=20)
    if lines is None:
        return {'x1': int(w * 0.2), 'y1': int(h * 0.5), 'x2': int(w * 0.8), 'y2': int(h * 0.5)}
    segs = lines.reshape(-1, 4)
    best = max(segs, key=lambda l: (l[2] - l[0]) ** 2 + (l[3] - l[1]) ** 2)
    return {'x1': int(best[0]), 'y1': int(best[1]), 'x2': int(best[2]), 'y2': int(best[3])}


def count_blobs(gray):
    """二值化后统计连通域，给出 Otsu 阈值与目标极性。

    polarity='bright' 表示目标比背景亮（阈值取 otsu~255）；
    polarity='dark'   表示目标比背景暗（阈值取 0~otsu）。
    """
    otsu, bw = cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
    n, lab, stats, cent = cv2.connectedComponentsWithStats(bw, 8)
    areas = [int(stats[i, cv2.CC_STAT_AREA]) for i in range(1, n)]
    total = gray.shape[0] * gray.shape[1]
    blobs = [a for a in areas if total * 0.001 < a < total * 0.4]
    bright_ratio = float((bw > 0).sum()) / total
    polarity = 'bright' if bright_ratio < 0.5 else 'dark'
    return {'count': len(blobs), 'otsu': int(otsu), 'polarity': polarity,
            'areas': sorted(blobs, reverse=True)[:20]}


def central_region(gray, frac=0.35):
    """取图像中央区域作为模板 ROI。"""
    h, w = gray.shape
    r = int(min(h, w) * frac / 2)
    cy, cx = h // 2, w // 2
    return {'row1': cy - r, 'col1': cx - r, 'row2': cy + r, 'col2': cx + r}


def salient_region(gray):
    """在图像内滑动窗口，选角点响应最密集的方形窗口作为模板 ROI。

    模板匹配需要"特征足够且尺寸适中"的模板。用整块高响应连通域会得到
    过大的竖条，自匹配也命中不了；用角点密度选窗更稳。
    """
    h, w = gray.shape
    side = int(min(h, w) * 0.28)
    side = max(64, min(side, 420))
    if side >= min(h, w):
        return central_region(gray)
    # Harris 角点响应
    g = np.float32(gray)
    har = cv2.cornerHarris(g, 2, 3, 0.04)
    har = cv2.dilate(har, None)
    step = max(8, side // 4)
    margin = int(side * 0.12)
    ys = range(margin, max(margin + 1, h - side - margin + 1), step)
    xs = range(margin, max(margin + 1, w - side - margin + 1), step)
    best = (-1e18, margin, margin)
    for y in ys:
        for x in xs:
            s = float(har[y:y + side, x:x + side].sum())
            if s > best[0]:
                best = (s, x, y)
    _, x, y = best
    return {'row1': int(y), 'col1': int(x), 'row2': int(y + side), 'col2': int(x + side)}


def analyze_one(path, category):
    img = imread(path)
    if img is None:
        return None
    img = normalize(img)
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    h, w = gray.shape

    rec = {
        'name': os.path.splitext(os.path.basename(path))[0],
        'source': path,
        'width': w, 'height': h,
        'category': category,
    }

    if category in ('02_circle_measure', '08_pipe_wall'):
        rec['circles'] = detect_concentric(gray)
    elif category == '03_line_measure':
        rec['line'] = find_line(gray)
    elif category == '04_rect_measure':
        rec['rect'] = find_rect(gray)
    elif category == '05_qrcode':
        rec['qr'] = find_qr(gray)
    elif category == '06_blob_count':
        rec['blob'] = count_blobs(gray)
    elif category == '07_defect':
        rec['defect'] = salient_region(gray)
        rec['blob'] = count_blobs(gray)
    else:  # 01_template_match, 09_mark, 10_calibration
        rec['template'] = salient_region(gray)
        rec['search'] = {'row1': 0, 'col1': 0, 'row2': h, 'col2': w}
    return rec


def save_sim(rec):
    """保存规范化仿真图和模板裁剪图到 sim/<类别>/。"""
    img = imread(rec['source'])
    img = normalize(img)
    d = os.path.join(SIM, rec['category'])
    os.makedirs(d, exist_ok=True)
    out = os.path.join(d, rec['name'] + '.png')
    ok, buf = cv2.imencode('.png', img)
    if ok:
        buf.tofile(out)
    rec['simPath'] = out

    # 模板裁剪图：供 C# 端直接构造 CvShapeModel（绕开 EdgesSubPix domain 问题）
    roi = None
    if 'template' in rec:
        roi = rec['template']
    elif 'qr' in rec:
        roi = rec['qr']
    elif 'defect' in rec:
        roi = rec['defect']
    if roi:
        r1, c1 = max(0, roi['row1']), max(0, roi['col1'])
        r2, c2 = min(img.shape[0], roi['row2']), min(img.shape[1], roi['col2'])
        if c2 - c1 > 10 and r2 - r1 > 10:
            crop = img[r1:r2, c1:c2]
            ok, buf = cv2.imencode('.png', crop)
            if ok:
                tpl = os.path.join(d, rec['name'] + '_tpl.png')
                buf.tofile(tpl)
                rec['tplPath'] = tpl


def main():
    cfg = {}
    for cat in CATEGORIES:
        src_dir = os.path.join(REAL, cat)
        entries = []
        if os.path.isdir(src_dir):
            files = [os.path.join(src_dir, f) for f in sorted(os.listdir(src_dir))
                     if f.lower().endswith(EXTS)]
            for f in files:
                rec = analyze_one(f, cat)
                if rec is None:
                    print('SKIP', f)
                    continue
                save_sim(rec)
                entries.append(rec)
                print('OK', cat, rec['name'], rec['width'], 'x', rec['height'],
                      'circles=', len(rec.get('circles', [])))
        else:
            print('MISSING DIR', src_dir)
        cfg[cat] = entries

    os.makedirs(os.path.dirname(CFG), exist_ok=True)
    with open(CFG, 'w', encoding='utf-8') as fp:
        json.dump(cfg, fp, ensure_ascii=False, indent=2)
    print('CFG ->', CFG)


if __name__ == '__main__':
    main()
