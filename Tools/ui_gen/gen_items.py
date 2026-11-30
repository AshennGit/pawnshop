"""
《边境补给站》商品图标生成脚本（与 gen_ui.py 的类别图标同一线框风格）。

- 128×128，白色线框 + 少量实心细节，Unity 中着色。
- 文件名 item_<商品Id>.png，SampleDataGenerator 会按 Id 自动挂到 ItemDefinitionSO.icon。

用法：python gen_items.py [输出目录]
"""
import math
import os
import sys

from PIL import Image, ImageDraw

from gen_ui import Canvas, WHITE, chamfer_poly, gray, load_font, nine_slice, panel_sub, tint, PALETTE

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "_Project", "Art", "Items")
PREVIEW_PATH = os.path.join(HERE, "preview_items.png")

SIZE = 128
S = 7  # 主描边宽度（与 64px 类别图标的 4px 比例接近）


def canvas():
    return Canvas(SIZE, SIZE)


def closed(pts):
    return pts + [pts[0]]


def rotate(pts, deg, cx=64, cy=64):
    r = math.radians(deg)
    cos, sin = math.cos(r), math.sin(r)
    return [(cx + (x - cx) * cos - (y - cy) * sin, cy + (x - cx) * sin + (y - cy) * cos) for x, y in pts]


def star(cx, cy, r_out, r_in, points=4, rot=-90):
    pts = []
    for i in range(points * 2):
        r = r_out if i % 2 == 0 else r_in
        a = math.radians(rot + i * 180 / points)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def arc_pts(cx, cy, r, a0, a1, n=24):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


# ---------------------------------------------------------------- 补给

def ration():
    """压缩口粮：两端锯齿封口的包装条。"""
    c = canvas()
    top, bot = 42, 86
    left_zig = [(22, top)] + [(16 if i % 2 else 22, top + i * 5.5) for i in range(1, 8)] + [(22, bot)]
    right_zig = [(106, bot)] + [(112 if i % 2 else 106, bot - i * 5.5) for i in range(1, 8)] + [(106, top)]
    c.line(closed(left_zig + right_zig), S)
    c.rect(46, top, 82, bot, gray(1, 0.25))    # 中间半透明标签区
    c.line([(46, top), (46, bot)], 3)
    c.line([(82, top), (82, bot)], 3)
    c.rect(54, 54, 74, 58, WHITE)
    c.rect(54, 64, 70, 68, WHITE)
    c.rect(54, 74, 66, 78, WHITE)
    return c.result()


def water_filter():
    """净水滤芯：带端盖和滤网纹的圆柱，中间一滴水。"""
    c = canvas()
    c.line(closed(chamfer_poly(40, 26, 88, 102, (4, 4, 4, 4))), S)
    c.rect(34, 18, 94, 28, WHITE)              # 上端盖
    c.rect(34, 100, 94, 110, WHITE)            # 下端盖
    for y in (40, 88):
        c.line([(46, y), (82, y)], 3)
    # 水滴：圆 + 三角
    c.ellipse(64, 70, 11, fill=WHITE)
    c.polygon([(64, 47), (74.5, 66), (53.5, 66)], WHITE)
    return c.result()


def fuel_cell():
    """燃料电池：电池外形 + 闪电。"""
    c = canvas()
    c.line(closed(chamfer_poly(32, 30, 96, 108, (6, 6, 6, 6))), S)
    c.rect(44, 18, 58, 30, WHITE)
    c.rect(70, 18, 84, 30, WHITE)
    bolt = [(70, 42), (50, 72), (63, 72), (56, 98), (80, 62), (66, 62), (74, 42)]
    c.polygon(bolt, WHITE)
    return c.result()


# ---------------------------------------------------------------- 武器

def pulse_pistol():
    """旧式脉冲手枪：侧视，枪口有发射环。"""
    c = canvas()
    body = [(14, 44), (94, 44), (100, 50), (100, 64), (62, 64), (58, 72),
            (66, 104), (44, 108), (38, 72), (30, 64), (14, 64)]
    c.line(closed(body), S)
    c.rect(66, 50, 88, 58, WHITE)              # 能量槽
    c.line(arc_pts(58, 76, 10, 0, 120), 4)     # 扳机护圈
    for x in (106, 114):                        # 发射环
        c.line([(x, 46), (x, 62)], 4)
    c.line([(46, 80), (54, 100)], 3)            # 握把纹
    return c.result()


def alloy_blade():
    """合金战刀：斜放，刀身带血槽，握把有缠绳纹。"""
    c = canvas()
    blade = [(30, 0), (38, 0), (40, 64), (34, 72), (28, 64)]
    handle_top, handle_bot = 78, 112
    shapes = [
        (closed(blade), S),
        ([(34, 8), (34, 60)], 3),                      # 血槽
        ([(18, 74), (50, 74)], S),                     # 护手
        (closed([(29, handle_top), (39, handle_top), (39, handle_bot), (29, handle_bot)]), 5),
    ]
    for pts, w in shapes:
        c.line(rotate([(x + 30, y + 8) for x, y in pts], 40), w)
    for y in (86, 94, 102):                            # 缠绳
        c.line(rotate([(59, y + 8), (69, y + 2 + 8)], 40), 3)
    pommel = rotate([(64, 124)], 40)[0]
    c.ellipse(pommel[0], pommel[1], 6, fill=WHITE)
    return c.result()


# ---------------------------------------------------------------- 科技

def nav_chip():
    """导航芯片：芯片 + 中央罗盘星。"""
    c = canvas()
    c.line(closed(chamfer_poly(30, 30, 98, 98, (8, 8, 8, 8))), S)
    c.polygon(star(64, 64, 22, 6), WHITE)
    c.ellipse(64, 64, 4, fill=gray(0.2))
    for p in (44, 64, 84):
        c.line([(p, 12), (p, 30)], 5)
        c.line([(p, 98), (p, 116)], 5)
        c.line([(12, p), (30, p)], 5)
        c.line([(98, p), (116, p)], 5)
    return c.result()


def drone_core():
    """损坏的无人机核心：球形核心 + 断裂的旋翼臂 + 裂纹。"""
    c = canvas()
    c.ellipse(64, 64, 32, outline=WHITE, width=S)
    c.ellipse(64, 64, 12, fill=WHITE)
    c.line([(30, 30), (18, 18)], S)             # 完好的臂
    c.ellipse(14, 14, 8, outline=WHITE, width=4)
    c.line([(98, 98), (106, 106)], S)           # 断臂
    c.line([(98, 30), (104, 24)], S)
    c.line([(30, 98), (22, 106)], S)
    c.line([(74, 34), (80, 46), (72, 52), (84, 62)], 4)  # 裂纹
    return c.result()


# ---------------------------------------------------------------- 医疗

def med_gel():
    """急救凝胶：挤压软管 + 十字。"""
    c = canvas()
    tube = [(36, 34), (92, 34), (84, 110), (44, 110)]
    c.line(closed(tube), S)
    c.rect(48, 14, 80, 34, WHITE)               # 盖子
    c.line([(40, 102), (88, 102)], 4)           # 封口压痕
    c.rect(59, 52, 69, 86, WHITE)
    c.rect(47, 64, 81, 74, WHITE)
    return c.result()


def rad_shot():
    """抗辐射针剂：斜放的注射器 + 辐射标记。"""
    c = canvas()
    parts = [
        (closed([(54, 30), (74, 30), (74, 86), (54, 86)]), S),   # 针筒
        ([(64, 86), (64, 120)], 4),                               # 针头
        ([(64, 30), (64, 10)], 5),                                # 推杆
        ([(52, 8), (76, 8)], S),                                  # 推柄
        ([(46, 30), (82, 30)], S),                                # 指托
    ]
    for pts, w in parts:
        c.line(rotate(pts, -40), w)
    for y in (46, 58, 70):                                        # 刻度
        c.line(rotate([(60, y), (68, y)], -40), 3)
    # 右上角的辐射三叶标记
    cx, cy = 100, 28
    for a in (-90, 30, 150):
        blade = [(cx, cy)] + arc_pts(cx, cy, 16, a - 30, a + 30, 8)
        c.polygon(blade, WHITE)
    c.ellipse(cx, cy, 6, fill=(0, 0, 0, 0))
    c.ellipse(cx, cy, 3.5, fill=WHITE)
    return c.result()


# ---------------------------------------------------------------- 古物

def pocket_watch():
    """旧纪元怀表：表盘刻度 + 表冠吊环 + 链条。"""
    c = canvas()
    cx, cy, r = 64, 72, 38
    c.ellipse(cx, cy, r, outline=WHITE, width=S)
    for i in range(12):
        a = math.radians(i * 30)
        inner = r - (12 if i % 3 == 0 else 8)
        c.line([(cx + inner * math.cos(a), cy + inner * math.sin(a)),
                (cx + (r - 5) * math.cos(a), cy + (r - 5) * math.sin(a))], 4 if i % 3 == 0 else 2.5)
    c.line([(cx, cy), (cx, cy - 22)], 4)
    c.line([(cx, cy), (cx + 14, cy + 8)], 4)
    c.ellipse(cx, cy, 4, fill=WHITE)
    c.rect(58, 26, 70, 34, WHITE)               # 表冠
    c.ellipse(64, 18, 8, outline=WHITE, width=4)  # 吊环
    c.line(arc_pts(92, 18, 22, 180, 100, 10), 3)  # 链条
    for x, y in arc_pts(92, 18, 22, 100, 40, 4):
        c.ellipse(x, y, 2.5, fill=WHITE)
    return c.result()


def star_chart():
    """星图残片：撕裂边缘的残片 + 星座连线 + 轨道虚线。"""
    c = canvas()
    shard = [(18, 22), (96, 14), (112, 40), (104, 60), (114, 80), (100, 112),
             (70, 104), (52, 116), (30, 102), (14, 70)]
    c.line(closed(shard), S)
    stars = [(38, 44), (60, 36), (78, 56), (66, 80), (88, 88)]
    c.line(stars, 2.5)
    for i, (x, y) in enumerate(stars):
        c.polygon(star(x, y, 8 if i in (1, 3) else 5.5, 2.2), WHITE)
    for i in range(0, 12, 2):                   # 轨道虚线
        seg = arc_pts(40, 90, 22, 200 + i * 12, 200 + (i + 1) * 12, 3)
        c.line(seg, 2.5)
    return c.result()


def old_coin():
    """古代硬币：外圆内方 + 环形纹饰。"""
    c = canvas()
    c.ellipse(64, 64, 44, outline=WHITE, width=S)
    c.ellipse(64, 64, 32, outline=WHITE, width=3)
    c.line(closed([(54, 54), (74, 54), (74, 74), (54, 74)]), 5)
    for a in (-90, 0, 90, 180):
        x = 64 + 26 * math.cos(math.radians(a + 45))
        y = 64 + 26 * math.sin(math.radians(a + 45))
        c.ellipse(x, y, 4, fill=WHITE)
    for i in range(16):                         # 边缘磨损刻痕
        a = math.radians(i * 22.5)
        c.line([(64 + 38 * math.cos(a), 64 + 38 * math.sin(a)),
                (64 + 41 * math.cos(a), 64 + 41 * math.sin(a))], 2)
    return c.result()


# ---------------------------------------------------------------- 彩蛋

def shirahara_token():
    """白原一春的信物：系着绳圈的小鱼挂坠（「一条...鱼？」）。"""
    c = canvas()
    # 鱼身：上下两段弧线围成的梭形，鱼头朝左
    upper = arc_pts(64, 98, 50, 222, 318)
    lower = arc_pts(64, 30, 50, 42, 138)
    body = upper + lower
    c.line(closed(body), S)
    # 鱼尾：身后的燕尾
    tail_root = (101, 64)
    c.line(closed([tail_root, (118, 48), (112, 64), (118, 80)]), S)
    c.line([(96, 64), tail_root], S)
    # 鱼眼和鳃
    c.ellipse(40, 60, 5, fill=WHITE)
    c.line(arc_pts(40, 64, 16, -40, 40, 8), 3)
    # 鳞片：三道小弧
    for x in (62, 74, 86):
        c.line(arc_pts(x - 10, 64, 10, -50, 50, 8), 3)
    # 挂绳：鱼背上的绳圈
    c.ellipse(64, 22, 9, outline=WHITE, width=4)
    c.line([(64, 31), (64, 48)], 4)
    return c.result()


ITEMS = [
    ("ration", "压缩口粮", "Supplies", ration),
    ("water_filter", "净水滤芯", "Supplies", water_filter),
    ("fuel_cell", "燃料电池", "Supplies", fuel_cell),
    ("pulse_pistol", "旧式脉冲手枪", "Weapon", pulse_pistol),
    ("alloy_blade", "合金战刀", "Weapon", alloy_blade),
    ("nav_chip", "导航芯片", "Tech", nav_chip),
    ("drone_core", "损坏的无人机核心", "Tech", drone_core),
    ("med_gel", "急救凝胶", "Medical", med_gel),
    ("rad_shot", "抗辐射针剂", "Medical", rad_shot),
    ("pocket_watch", "旧纪元怀表", "Relic", pocket_watch),
    ("star_chart", "星图残片", "Relic", star_chart),
    ("old_coin", "古代硬币", "Relic", old_coin),
    ("shirahara_token", "白原一春的信物", "Relic", shirahara_token),
]


def build_preview(images):
    cols, cell_w, cell_h = 4, 300, 230
    rows = math.ceil(len(images) / cols)
    W, H = cols * cell_w + 40, rows * cell_h + 110
    sheet = Image.new("RGBA", (W, H), PALETTE["bg"] + (255,))
    d = ImageDraw.Draw(sheet)
    f_title, f_text, f_small = load_font(26, True), load_font(18), load_font(13)
    d.text((24, 20), "边境补给站 · 商品图标预览", font=f_title, fill=PALETTE["neutral"])
    d.text((24, 58), "卡片内为 128px 原尺寸（青色着色），右下为 48px 缩小效果（仓库列表用）", font=f_small, fill=(120, 130, 140))

    card_src, card_border = panel_sub()
    for i, (item_id, name, category, img) in enumerate(images):
        x = 20 + (i % cols) * cell_w
        y = 95 + (i // cols) * cell_h
        card = nine_slice(card_src, card_border, cell_w - 20, cell_h - 20)
        sheet.alpha_composite(tint(card, PALETTE["neutral"]), (x, y))
        color = PALETTE["accent"] if category == "Relic" else PALETTE["primary"]
        sheet.alpha_composite(tint(img, color), (x + 20, y + 20))
        small = img.convert("RGBa").resize((48, 48), Image.LANCZOS).convert("RGBA")
        sheet.alpha_composite(tint(small, color), (x + cell_w - 90, y + cell_h - 95))
        d.text((x + 160, y + 30), name, font=f_text, fill=PALETTE["neutral"])
        d.text((x + 160, y + 58), item_id, font=f_small, fill=(110, 120, 130))
        d.text((x + 160, y + 78), category, font=f_small, fill=(110, 120, 130))
    return sheet


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    images = []
    for item_id, name, category, fn in ITEMS:
        img = fn()
        img.save(os.path.join(OUT_DIR, f"item_{item_id}.png"))
        images.append((item_id, name, category, img))
    build_preview(images).convert("RGB").save(PREVIEW_PATH)
    print(f"generated {len(images)} item icons -> {os.path.abspath(OUT_DIR)}")


if __name__ == "__main__":
    main()
