"""
《边境补给站》第一批 UI 素材生成脚本。

约定：
- 全部输出为白色 / 灰度 RGBA，颜色在 Unity 中用 Image.color 着色（乘法），一套素材可配任意主题色。
- 以 SS 倍尺寸绘制后缩小，实现抗锯齿。
- 可拉伸素材同时输出 9-slice 边距到 ui_slices.json，由 Unity 端的 AssetPostprocessor 自动应用。
  边距顺序与 Unity Sprite.border 一致：[left, bottom, right, top]。

用法：python gen_ui.py [输出目录]
"""
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

SS = 4  # 超采样倍数
HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "_Project", "Art", "UI")
PREVIEW_PATH = os.path.join(HERE, "preview.png")

WHITE = (255, 255, 255, 255)


def gray(level, alpha=1.0):
    v = int(round(255 * level))
    return (v, v, v, int(round(255 * alpha)))


# ---------------------------------------------------------------- 基础几何

def chamfer_poly(x0, y0, x1, y1, cuts):
    """切角矩形多边形。cuts = (左上, 右上, 右下, 左下) 的切角长度。"""
    tl, tr, br, bl = cuts
    pts = []
    pts += [(x0, y0 + tl), (x0 + tl, y0)] if tl else [(x0, y0)]
    pts += [(x1 - tr, y0), (x1, y0 + tr)] if tr else [(x1, y0)]
    pts += [(x1, y1 - br), (x1 - br, y1)] if br else [(x1, y1)]
    pts += [(x0 + bl, y1), (x0, y1 - bl)] if bl else [(x0, y1)]
    return pts


def inset_cuts(cuts, t):
    # 切角边向内平移 t 后，切角长度大约减少 t*(√2-1)
    k = t * (math.sqrt(2) - 1)
    return tuple(max(0.0, c - k) if c else 0 for c in cuts)


class Canvas:
    """在 SS 倍画布上用「逻辑像素」坐标作画，最后缩小输出。"""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def s(self, v):
        return v * SS

    def pts(self, points):
        return [(x * SS, y * SS) for x, y in points]

    def polygon(self, points, fill):
        self.d.polygon(self.pts(points), fill=fill)

    def line(self, points, width, fill=WHITE):
        self.d.line(self.pts(points), fill=fill, width=max(1, int(round(width * SS))), joint="curve")

    def rect(self, x0, y0, x1, y1, fill):
        self.d.rectangle([x0 * SS, y0 * SS, x1 * SS - 1, y1 * SS - 1], fill=fill)

    def ellipse(self, cx, cy, r, fill=None, outline=None, width=0):
        box = [(cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS]
        self.d.ellipse(box, fill=fill, outline=outline, width=int(round(width * SS)))

    def framed_shape(self, cuts, border, fill, border_color=WHITE, margin=0):
        """切角面板：外轮廓填边框色，内缩 border 后填充色。"""
        x0, y0, x1, y1 = margin, margin, self.w - margin, self.h - margin
        self.polygon(chamfer_poly(x0, y0, x1, y1, cuts), border_color)
        if border > 0:
            self.polygon(chamfer_poly(x0 + border, y0 + border, x1 - border, y1 - border, inset_cuts(cuts, border)), fill)

    def result(self):
        # 预乘 alpha 后再缩小，避免透明边缘出现黑边
        small = self.img.convert("RGBa").resize((self.w, self.h), Image.LANCZOS)
        return small.convert("RGBA")


# ---------------------------------------------------------------- 素材定义
# 每个函数返回 (Image, 9-slice 边距或 None)

def panel_main():
    w = h = 128
    c = Canvas(w, h)
    cuts = (20, 0, 20, 0)
    c.framed_shape(cuts, 2, gray(0.16, 0.92))
    # 切角旁的加粗装饰条
    c.rect(26, 2, 52, 5, WHITE)
    c.rect(w - 52, h - 5, w - 26, h - 2, WHITE)
    c.rect(2, 26, 5, 40, WHITE)
    c.rect(w - 5, h - 40, w - 2, h - 26, WHITE)
    return c.result(), [56, 56, 56, 56]


def panel_sub():
    w = h = 96
    c = Canvas(w, h)
    c.framed_shape((12, 0, 0, 0), 1.5, gray(0.2, 0.85), border_color=gray(0.65))
    c.rect(1.5, h - 4, 18, h - 1.5, WHITE)  # 左下角的亮条
    return c.result(), [22, 22, 22, 22]


def panel_tooltip():
    w = h = 64
    c = Canvas(w, h)
    c.framed_shape((6, 6, 6, 6), 1, gray(0.08, 0.95))
    return c.result(), [10, 10, 10, 10]


def button_primary():
    w, h = 160, 56
    c = Canvas(w, h)
    c.framed_shape((14, 0, 14, 0), 2, gray(0.5))
    c.rect(8, h - 12, 11, h - 6, WHITE)  # 左下小刻度
    return c.result(), [24, 18, 24, 18]


def button_outline():
    w, h = 160, 56
    c = Canvas(w, h)
    c.framed_shape((14, 0, 14, 0), 2, gray(0.15, 0.55))
    return c.result(), [24, 18, 24, 18]


def input_field():
    w, h = 160, 48
    c = Canvas(w, h)
    c.framed_shape((0, 0, 8, 0), 1, gray(0.1, 0.85), border_color=gray(0.45))
    c.rect(0, h - 2.5, w - 8, h, WHITE)  # 加粗下划线
    c.rect(0, 0, 3, h, WHITE)            # 左侧竖条
    return c.result(), [14, 14, 14, 14]


def tag():
    w, h = 64, 28
    c = Canvas(w, h)
    c.polygon(chamfer_poly(0, 0, w, h, (8, 0, 0, 8)), WHITE)
    return c.result(), [12, 8, 8, 8]


def divider():
    w, h = 256, 8
    c = Canvas(w, h)
    # 两端渐隐的细线
    for x in range(w):
        t = x / (w - 1)
        a = min(1.0, min(t, 1 - t) / 0.2)
        c.rect(x, 3, x + 1, 5, (255, 255, 255, int(255 * a)))
    return c.result(), None


def progress_bg():
    w, h = 128, 24
    c = Canvas(w, h)
    c.framed_shape((6, 0, 6, 0), 1.5, gray(0.1, 0.6))
    return c.result(), [10, 8, 10, 8]


def progress_fill():
    w, h = 128, 24
    c = Canvas(w, h)
    c.polygon(chamfer_poly(0, 0, w, h, (6, 0, 6, 0)), WHITE)
    return c.result(), [10, 8, 10, 8]


def window_frame():
    """顾客窗口：四角括号 + 半透明细框，中间镂空。"""
    w, h = 256, 320
    c = Canvas(w, h)
    thin = gray(1, 0.3)
    c.rect(0, 0, w, 1, thin)
    c.rect(0, h - 1, w, h, thin)
    c.rect(0, 0, 1, h, thin)
    c.rect(w - 1, 0, w, h, thin)
    L, T = 40, 3
    for (x, y, sx, sy) in [(0, 0, 1, 1), (w, 0, -1, 1), (0, h, 1, -1), (w, h, -1, -1)]:
        xs = sorted([x, x + sx * L]); ys = sorted([y, y + sy * T])
        c.rect(xs[0], ys[0], xs[1], ys[1], WHITE)
        xs = sorted([x, x + sx * T]); ys = sorted([y, y + sy * L])
        c.rect(xs[0], ys[0], xs[1], ys[1], WHITE)
    return c.result(), [48, 48, 48, 48]


def silhouette():
    """顾客立绘占位：半身剪影（兜帽 + 肩甲），之后叠全息投影 Shader。"""
    w, h = 256, 320
    c = Canvas(w, h)
    body = gray(1, 0.9)
    # 肩膀与躯干
    c.polygon([(28, 320), (40, 236), (84, 206), (172, 206), (216, 236), (228, 320)], body)
    # 肩甲
    c.polygon([(34, 250), (52, 214), (96, 204), (88, 236)], WHITE)
    c.polygon([(222, 250), (204, 214), (160, 204), (168, 236)], WHITE)
    # 脖子
    c.rect(108, 170, 148, 214, body)
    # 兜帽 + 头
    c.polygon([(70, 150), (78, 86), (128, 52), (178, 86), (186, 150), (160, 196), (96, 196)], body)
    c.ellipse(128, 128, 40, fill=gray(0.35, 0.95))   # 兜帽下的阴影脸
    c.rect(100, 120, 156, 128, gray(1, 0.9))           # 护目镜光带
    return c.result(), None


# ---------------- 图标：64×64 线框风，描边约 4px

ICON = 64
STROKE = 4


def icon_canvas():
    return Canvas(ICON, ICON)


def icon_supplies():
    c = icon_canvas()
    pts = chamfer_poly(10, 14, 54, 54, (4, 4, 4, 4))
    c.line(pts + [pts[0]], STROKE)
    c.line([(10, 26), (54, 26)], STROKE)        # 箱盖
    c.rect(26, 34, 38, 44, WHITE)               # 标签
    c.line([(24, 14), (24, 8), (40, 8), (40, 14)], 3)  # 提手
    return c.result(), None


def icon_weapon():
    c = icon_canvas()
    # 斜放的刀：刀身多边形 + 护手 + 握把
    blade = [(52, 8), (56, 12), (26, 42), (20, 40), (22, 36)]
    c.line(blade + [blade[0]], 3.5)
    c.line([(16, 34), (30, 48)], STROKE)        # 护手
    c.line([(22, 42), (10, 54)], 5)             # 握把
    return c.result(), None


def icon_tech():
    c = icon_canvas()
    body = chamfer_poly(16, 16, 48, 48, (4, 4, 4, 4))
    c.line(body + [body[0]], STROKE)
    c.rect(26, 26, 38, 38, WHITE)
    for p in (24, 32, 40):
        c.line([(p, 6), (p, 16)], 3)
        c.line([(p, 48), (p, 58)], 3)
        c.line([(6, p), (16, p)], 3)
        c.line([(48, p), (58, p)], 3)
    return c.result(), None


def icon_medical():
    c = icon_canvas()
    hexagon = [(32 + 26 * math.cos(math.radians(a)), 32 + 26 * math.sin(math.radians(a))) for a in range(-90, 270, 60)]
    c.line(hexagon + [hexagon[0]], STROKE)
    c.rect(28, 18, 36, 46, WHITE)
    c.rect(18, 28, 46, 36, WHITE)
    return c.result(), None


def icon_relic():
    c = icon_canvas()
    # 宝石：上梯形 + 下三角，带切面线
    top = [(20, 14), (44, 14), (56, 26), (8, 26)]
    c.line(top + [top[0]], STROKE)
    c.line([(8, 26), (32, 56), (56, 26)], STROKE)
    c.line([(24, 26), (32, 56), (40, 26)], 2.5)
    c.line([(20, 14), (24, 26)], 2.5)
    c.line([(44, 14), (40, 26)], 2.5)
    return c.result(), None


def icon_money():
    c = icon_canvas()
    c.ellipse(32, 32, 26, outline=WHITE, width=STROKE)
    c.ellipse(32, 32, 18, outline=WHITE, width=2)
    diamond = [(32, 20), (42, 32), (32, 44), (22, 32)]
    c.polygon(diamond, WHITE)
    return c.result(), None


def icon_time():
    c = icon_canvas()
    c.ellipse(32, 34, 24, outline=WHITE, width=STROKE)
    c.line([(32, 34), (32, 20)], STROKE)
    c.line([(32, 34), (42, 40)], STROKE)
    c.rect(28, 4, 36, 8, WHITE)    # 表冠
    c.line([(32, 8), (32, 10)], 3)
    return c.result(), None


def icon_appraise():
    c = icon_canvas()
    c.ellipse(27, 27, 18, outline=WHITE, width=STROKE)
    c.line([(40, 40), (56, 56)], 6)
    c.line([(16, 27), (38, 27)], 2)  # 镜片中的扫描线
    c.line([(20, 21), (34, 21)], 1.5)
    c.line([(20, 33), (34, 33)], 1.5)
    return c.result(), None


def icon_music():
    """音符（两个连在一起的八分音符 ♫）：实心符头 + 符干 + 粗符杠。"""
    c = icon_canvas()
    for hx, hy in ((19, 48), (45, 42)):
        # 稍微压扁、略倾斜的符头：用多边形近似椭圆
        head = [(hx + 9 * math.cos(t) * math.cos(-0.35) - 6.5 * math.sin(t) * math.sin(-0.35),
                 hy + 9 * math.cos(t) * math.sin(-0.35) + 6.5 * math.sin(t) * math.cos(-0.35))
                for t in [i * math.pi / 18 for i in range(36)]]
        c.polygon(head, WHITE)
    c.line([(26.5, 46), (26.5, 14)], STROKE)   # 左符干
    c.line([(52.5, 40), (52.5, 8)], STROKE)    # 右符干
    c.polygon([(24.5, 12), (54.5, 5), (54.5, 13), (24.5, 20)], WHITE)  # 符杠
    return c.result(), None


ASSETS = {
    "ui_panel_main": panel_main,
    "ui_panel_sub": panel_sub,
    "ui_panel_tooltip": panel_tooltip,
    "ui_button_primary": button_primary,
    "ui_button_outline": button_outline,
    "ui_input_field": input_field,
    "ui_tag": tag,
    "ui_divider": divider,
    "ui_progress_bg": progress_bg,
    "ui_progress_fill": progress_fill,
    "ui_window_frame": window_frame,
    "icon_cat_supplies": icon_supplies,
    "icon_cat_weapon": icon_weapon,
    "icon_cat_tech": icon_tech,
    "icon_cat_medical": icon_medical,
    "icon_cat_relic": icon_relic,
    "icon_money": icon_money,
    "icon_time": icon_time,
    "icon_appraise": icon_appraise,
    "icon_music": icon_music,
    "ui_silhouette": silhouette,
}


# ---------------------------------------------------------------- 预览图

PALETTE = {
    "bg": (11, 16, 21),
    "primary": (79, 209, 232),   # 青
    "accent": (242, 165, 65),    # 琥珀
    "neutral": (190, 200, 210),
    "danger": (232, 90, 79),
}


def tint(img, rgb):
    r, g, b, a = img.split()
    r = r.point(lambda v: v * rgb[0] // 255)
    g = g.point(lambda v: v * rgb[1] // 255)
    b = b.point(lambda v: v * rgb[2] // 255)
    return Image.merge("RGBA", (r, g, b, a))


def nine_slice(img, border, w, h):
    """模拟 Unity Image.Type = Sliced 的拉伸效果，用于验证边距是否正确。"""
    if border is None:
        return img.resize((w, h), Image.LANCZOS)
    l, b, r, t = border
    sw, sh = img.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    xs_src = [0, l, sw - r, sw]
    ys_src = [0, t, sh - b, sh]
    xs_dst = [0, l, w - r, w]
    ys_dst = [0, t, h - b, h]
    for i in range(3):
        for j in range(3):
            box = (xs_src[i], ys_src[j], xs_src[i + 1], ys_src[j + 1])
            size = (xs_dst[i + 1] - xs_dst[i], ys_dst[j + 1] - ys_dst[j])
            if size[0] <= 0 or size[1] <= 0 or box[2] <= box[0] or box[3] <= box[1]:
                continue
            out.alpha_composite(img.crop(box).resize(size, Image.BILINEAR), (xs_dst[i], ys_dst[j]))
    return out


def load_font(size, bold=False):
    for name in (("msyhbd.ttc" if bold else "msyh.ttc"), "simhei.ttf"):
        try:
            return ImageFont.truetype(os.path.join("C:/Windows/Fonts", name), size)
        except OSError:
            continue
    return ImageFont.load_default()


def build_preview(images):
    W, H = 1280, 1400
    sheet = Image.new("RGBA", (W, H), PALETTE["bg"] + (255,))
    d = ImageDraw.Draw(sheet)
    f_title, f_text, f_small = load_font(26, True), load_font(18), load_font(13)
    P, A, N = PALETTE["primary"], PALETTE["accent"], PALETTE["neutral"]

    def put(name, color, x, y, w=None, h=None):
        img, border = images[name]
        if w is not None:
            img = nine_slice(img, border, w, h)
        sheet.alpha_composite(tint(img, color), (x, y))

    d.text((30, 20), "边境补给站 · UI 素材预览（第一批）", font=f_title, fill=N)
    d.text((30, 58), "全部素材为白色 / 灰度，下面是在 Unity 中着色 + 9-slice 拉伸后的效果模拟", font=f_small, fill=(120, 130, 140))

    # ---- 左：模拟的营业界面
    put("ui_panel_main", P, 30, 90, 700, 500)
    put("ui_tag", A, 30, 90, 160, 34)
    d.text((48, 95), "白天 · 营业", font=f_text, fill=(20, 20, 20))
    put("icon_money", A, 520, 96)
    d.text((588, 112), "1,240", font=f_title, fill=A)

    put("ui_window_frame", P, 60, 150, 240, 300)
    d.text((118, 285), "[ 顾客立绘 ]", font=f_text, fill=(90, 110, 120))
    d.text((80, 460), "拾荒者 · 想卖：旧纪元怀表", font=f_small, fill=N)

    put("ui_panel_sub", N, 330, 150, 370, 170)
    d.text((350, 165), "旧纪元怀表", font=f_text, fill=N)
    put("icon_cat_relic", A, 630, 160)
    d.text((350, 200), "标准市价 612", font=f_small, fill=N)
    d.text((350, 222), "尚未鉴定：真伪和品质未知", font=f_small, fill=(150, 160, 170))
    put("ui_button_outline", P, 350, 255, 160, 48)
    put("icon_appraise", P, 354, 255, 48, 48)
    d.text((404, 268), "鉴定 30分", font=f_small, fill=P)

    d.text((330, 340), "对方要价：480　（微微皱眉）", font=f_text, fill=N)
    put("ui_input_field", N, 330, 380, 200, 46)
    d.text((348, 392), "320", font=f_text, fill=N)
    put("ui_button_primary", P, 545, 378, 150, 50)
    d.text((598, 392), "报价", font=f_text, fill=(15, 25, 30))
    put("ui_button_outline", A, 330, 440, 170, 48)
    d.text((370, 452), "接受 480", font=f_text, fill=A)
    put("ui_button_outline", PALETTE["danger"], 515, 440, 180, 48)
    d.text((585, 452), "送客", font=f_text, fill=PALETTE["danger"])

    put("ui_divider", P, 60, 510, 640, 8)
    put("icon_time", N, 60, 528, 40, 40)
    put("ui_progress_bg", N, 110, 537, 420, 22)
    put("ui_progress_fill", P, 110, 537, 290, 22)
    d.text((545, 535), "剩余 310 分钟", font=f_small, fill=N)

    # ---- 右：提示框 + 类别图标
    put("ui_panel_tooltip", N, 770, 90, 470, 120)
    d.text((790, 105), "提示框 ui_panel_tooltip", font=f_text, fill=N)
    d.text((790, 140), "鉴定会消耗时间，但能看出真伪和品质。", font=f_small, fill=(150, 160, 170))

    d.text((770, 240), "类别图标", font=f_text, fill=N)
    cats = [("icon_cat_supplies", "补给"), ("icon_cat_weapon", "武器"), ("icon_cat_tech", "科技"),
            ("icon_cat_medical", "医疗"), ("icon_cat_relic", "古物")]
    for i, (name, label) in enumerate(cats):
        x = 770 + i * 94
        put("ui_panel_sub", N, x, 275, 84, 104)
        put(name, P, x + 10, 285)
        d.text((x + 24, 352), label, font=f_small, fill=N)

    d.text((770, 410), "其他图标", font=f_text, fill=N)
    for i, name in enumerate(["icon_money", "icon_time", "icon_appraise"]):
        put(name, A, 770 + i * 94 + 10, 445)

    # ---- 底部：原始素材一览（中性灰底，看清灰度层次）
    d.text((30, 620), "原始素材（未着色，原尺寸）", font=f_text, fill=N)
    x, y, row_h = 30, 655, 0
    for name, (img, border) in images.items():
        if x + img.width > W - 30:
            x, y = 30, y + row_h + 30
            row_h = 0
        d.rectangle([x - 2, y - 2, x + img.width + 1, y + img.height + 1], fill=(28, 34, 40))
        sheet.alpha_composite(img, (x, y))
        d.text((x, y + img.height + 3), name.replace("ui_", "").replace("icon_", "i_"), font=f_small, fill=(110, 120, 130))
        x += img.width + 24
        row_h = max(row_h, img.height)

    return sheet.crop((0, 0, W, min(H, y + row_h + 30))) if y + row_h + 30 < H else sheet


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    images, slices = {}, {}
    for name, fn in ASSETS.items():
        img, border = fn()
        images[name] = (img, border)
        img.save(os.path.join(OUT_DIR, name + ".png"))
        if border:
            slices[name] = border

    with open(os.path.join(OUT_DIR, "ui_slices.json"), "w", encoding="utf-8") as f:
        json.dump({"slices": [{"name": k, "border": v} for k, v in slices.items()]}, f, ensure_ascii=False, indent=2)

    build_preview(images).convert("RGB").save(PREVIEW_PATH)
    print(f"生成 {len(images)} 张素材 -> {os.path.abspath(OUT_DIR)}")
    print(f"预览图 -> {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
