# v3: 帯なし・文字溶け込み型（消しかけ演出）/ v4: Before/After 型
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import os

SRC = r"C:\vrc-pro\ToolDevWorkspace\Repos\passive-filter\Documentation~\marketing\sources"
OUT = r"C:\vrc-pro\ToolDevWorkspace\.work\thumb_compose\out"
FONT = r"C:\vrc-pro\ToolDevWorkspace\Repos\sebanne-dev-knowledge-base\assets\fonts\ZenMaruGothic"
W = H = 2048
INK = (86, 62, 110, 255)        # 濃紫（本文インク）
PINK = (240, 130, 190, 255)

def gradient_bg(top=(238, 232, 250), bot=(255, 246, 250)):
    base = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(base)
    for y in range(H):
        t = y / H
        d.line([(0, y), (W, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(top, bot)))
    return base.convert("RGBA")

def soft_text(canvas, xy, text, font, fill, stroke=14, anchor="la", shadow=True):
    """白フチ + ぼかし影で絵に溶け込ませる文字"""
    if shadow:
        sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        ImageDraw.Draw(sh).text((xy[0] + 8, xy[1] + 14), text, font=font,
                                fill=(120, 90, 140, 110), anchor=anchor,
                                stroke_width=stroke, stroke_fill=(120, 90, 140, 110))
        canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(12)))
    ImageDraw.Draw(canvas).text(xy, text, font=font, fill=fill, anchor=anchor,
                                stroke_width=stroke, stroke_fill=(255, 255, 255, 255))

def checker(size, cell=40):
    img = Image.new("RGBA", size, (255, 255, 255, 255))
    d = ImageDraw.Draw(img)
    for yy in range(0, size[1], cell):
        for xx in range(0, size[0], cell):
            if (xx // cell + yy // cell) % 2 == 0:
                d.rectangle([xx, yy, xx + cell - 1, yy + cell - 1], fill=(208, 208, 214, 255))
    return img

def sparkle(draw, cx, cy, r, color=(255, 255, 255, 235)):
    draw.polygon([(cx, cy - r), (cx + r * 0.28, cy - r * 0.28), (cx + r, cy),
                  (cx + r * 0.28, cy + r * 0.28), (cx, cy + r), (cx - r * 0.28, cy + r * 0.28),
                  (cx - r, cy), (cx - r * 0.28, cy - r * 0.28)], fill=color)

def load_char(name):
    img = Image.open(os.path.join(SRC, name)).convert("RGBA")
    return img.resize((W, H), Image.LANCZOS) if img.size != (W, H) else img

# ---------- v3: 消しかけ + 文字溶け込み ----------
def v3(src_name, out_name):
    char = load_char(src_name)
    canvas = gradient_bg()
    alpha = char.split()[3]
    # 消し領域: 羽根の右上 45%（境界を少し下げて面積拡大）
    poly = Image.new("L", (W, H), 0)
    ImageDraw.Draw(poly).polygon([(1150, 40), (1980, 40), (1980, 1300), (1330, 540)], fill=255)
    poly = poly.filter(ImageFilter.GaussianBlur(22))
    mask = Image.new("L", (W, H), 0)
    mask.paste(poly, (0, 0), alpha)
    canvas.paste(checker((W, H)), (0, 0), mask)
    char_alpha = Image.composite(Image.new("L", (W, H), 0), alpha, mask.point(lambda v: 255 if v > 96 else 0))
    char.putalpha(char_alpha)
    canvas.alpha_composite(char)
    d = ImageDraw.Draw(canvas)
    for cx, cy, r in [(1300, 360, 24), (1610, 300, 32), (1500, 720, 20), (1750, 560, 16), (1420, 180, 18)]:
        sparkle(d, cx, cy, r)
    # 文字: 左上にキャッチ 2 行 / 下にタイトル（帯なし・白フチ）
    f_catch = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), 108)
    f_title = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), 190)
    f_ver = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Bold.ttf"), 64)
    soft_text(canvas, (120, 150), "出しっぱなしギミック、", f_catch, INK)
    soft_text(canvas, (170, 310), "ビルド時に自動でOFFへ", f_catch, PINK)
    soft_text(canvas, (W // 2, 1880), "Passive Filter", f_title, INK, stroke=18, anchor="mm")
    canvas.convert("RGB").save(os.path.join(OUT, out_name), quality=95)
    print("saved", out_name)

# ---------- v4: Before / After ----------
def v4(before_name, after_name, out_name):
    canvas = gradient_bg()
    bef = load_char(before_name).resize((1450, 1450), Image.LANCZOS)
    aft = load_char(after_name).resize((1450, 1450), Image.LANCZOS)
    # 左: Before（羽根あり・白目）/ 右: After（羽根なし・にっこり）
    canvas.alpha_composite(bef, (-330, 320))
    canvas.alpha_composite(aft, (940, 320))
    d = ImageDraw.Draw(canvas)
    # 中央の矢印（丸みのある太矢印）
    ax, ay = W // 2 - 30, 1050
    arrow = Image.new("RGBA", (360, 240), (0, 0, 0, 0))
    ad = ImageDraw.Draw(arrow)
    ad.rounded_rectangle([0, 70, 220, 170], radius=40, fill=PINK)
    ad.polygon([(210, 20), (360, 120), (210, 220)], fill=PINK)
    sh = arrow.filter(ImageFilter.GaussianBlur(10))
    canvas.alpha_composite(sh, (ax - 140 + 6, ay - 120 + 12))
    canvas.alpha_composite(arrow, (ax - 140, ay - 120))
    f_catch = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), 104)
    f_title = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), 180)
    f_lab = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Bold.ttf"), 76)
    soft_text(canvas, (W // 2, 200), "他人視点で「出っぱなし」、", f_catch, INK, anchor="mm")
    soft_text(canvas, (W // 2, 360), "ビルド時に自動でOFFへ", f_catch, PINK, anchor="mm")
    soft_text(canvas, (330, 560), "ビルド前", f_lab, (200, 80, 120, 255), anchor="mm", stroke=10)
    soft_text(canvas, (1720, 560), "ビルド後", f_lab, (90, 140, 200, 255), anchor="mm", stroke=10)
    soft_text(canvas, (W // 2, 1880), "Passive Filter", f_title, INK, stroke=18, anchor="mm")
    canvas.convert("RGB").save(os.path.join(OUT, out_name), quality=95)
    print("saved", out_name)

v3("20260716_191408_2048x2048.png", "draft_v3_blend.png")
v4("20260716_191408_2048x2048.png", "20260716_191428_2048x2048.png", "draft_v4_beforeafter.png")
