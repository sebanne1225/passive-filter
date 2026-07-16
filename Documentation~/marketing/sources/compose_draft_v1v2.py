# Passive Filter BOOTH サムネ A案「消しかけ途中型」ドラフト生成
# 素材: 羽根ON 透過PNG → 羽根の一部をチェッカー柄(=透明の暗喩)に置換 + 消しゴムカーソル + タイトル帯
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import os

SRC = r"C:\vrc-pro\ToolDevWorkspace\Repos\passive-filter\Documentation~\marketing\sources"
OUT = r"C:\vrc-pro\ToolDevWorkspace\.work\thumb_compose\out"
FONT = r"C:\vrc-pro\ToolDevWorkspace\Repos\sebanne-dev-knowledge-base\assets\fonts\ZenMaruGothic"
os.makedirs(OUT, exist_ok=True)

W = H = 2048

def gradient_bg():
    base = Image.new("RGB", (W, H))
    top = (244, 240, 252)   # 薄ラベンダー
    bot = (255, 248, 252)   # 薄ピンク白
    for y in range(H):
        t = y / H
        c = tuple(int(a + (b - a) * t) for a, b in zip(top, bot))
        ImageDraw.Draw(base).line([(0, y), (W, y)], fill=c)
    return base.convert("RGBA")

def checker(size, cell=40):
    img = Image.new("RGBA", size, (255, 255, 255, 255))
    d = ImageDraw.Draw(img)
    for yy in range(0, size[1], cell):
        for xx in range(0, size[0], cell):
            if (xx // cell + yy // cell) % 2 == 0:
                d.rectangle([xx, yy, xx + cell - 1, yy + cell - 1], fill=(208, 208, 214, 255))
    return img

def erase_mask(char_alpha):
    """消す領域: 羽根の右上側を斜めに横断する多角形(フェザー付き) ∩ キャラの不透明部"""
    poly = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(poly)
    # 羽根の右上を斜めに割る(左下が境界線)。羽根領域: x~1050-1800, y~80-1250
    d.polygon([(1180, 60), (1900, 60), (1900, 1150), (1420, 620)], fill=255)
    poly = poly.filter(ImageFilter.GaussianBlur(24))
    mask = Image.new("L", (W, H), 0)
    mask.paste(poly, (0, 0), char_alpha)  # キャラ画素にのみ効かせる
    return mask

def eraser_icon(scale=1.0, angle=-35):
    """消しゴムアイコン(ピンク本体+白帯)"""
    s = int(340 * scale)
    icon = Image.new("RGBA", (s, int(s * 0.62)), (0, 0, 0, 0))
    d = ImageDraw.Draw(icon)
    w, h = icon.size
    r = h // 4
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=r, fill=(240, 130, 190, 255),
                        outline=(120, 60, 100, 255), width=6)
    d.rectangle([int(w * 0.62), 4, w - 5, h - 5], fill=(250, 245, 250, 255))
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=r, outline=(120, 60, 100, 255), width=6)
    return icon.rotate(angle, expand=True, resample=Image.BICUBIC)

def sparkle(draw, cx, cy, r, color=(255, 255, 255, 230)):
    draw.polygon([(cx, cy - r), (cx + r * 0.28, cy - r * 0.28), (cx + r, cy),
                  (cx + r * 0.28, cy + r * 0.28), (cx, cy + r), (cx - r * 0.28, cy + r * 0.28),
                  (cx - r, cy), (cx - r * 0.28, cy - r * 0.28)], fill=color)

def title_band(canvas):
    d = ImageDraw.Draw(canvas)
    band_top = H - 360
    # 白帯 + 上端にピンクのライン
    d.rectangle([0, band_top, W, H], fill=(255, 255, 255, 242))
    d.rectangle([0, band_top, W, band_top + 10], fill=(240, 130, 190, 255))
    f_big = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), 170)
    f_sub = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Bold.ttf"), 78)
    d.text((W // 2, band_top + 130), "Passive Filter", font=f_big, fill=(70, 55, 90, 255), anchor="mm")
    d.text((W // 2, band_top + 275), "出しっぱなしギミック、ビルド時に自動でOFFへ",
           font=f_sub, fill=(150, 90, 150, 255), anchor="mm")

def compose(src_name, out_name):
    char = Image.open(os.path.join(SRC, src_name)).convert("RGBA")
    if char.size != (W, H):
        char = char.resize((W, H), Image.LANCZOS)
    canvas = gradient_bg()
    alpha = char.split()[3]
    mask = erase_mask(alpha)
    # 消し領域にチェッカー(透明の暗喩)を敷く
    canvas.paste(checker((W, H)), (0, 0), mask)
    # キャラは消し領域の alpha を落として合成
    char_alpha = Image.composite(Image.new("L", (W, H), 0), alpha, mask.point(lambda v: 255 if v > 96 else 0))
    char.putalpha(char_alpha)
    canvas.alpha_composite(char)
    # 消しゴムカーソル(境界線上)
    ic = eraser_icon()
    canvas.alpha_composite(ic, (1330, 480))
    # キラ粒
    d = ImageDraw.Draw(canvas)
    for cx, cy, r in [(1290, 380, 26), (1560, 300, 34), (1470, 760, 22), (1680, 620, 18)]:
        sparkle(d, cx, cy, r)
    title_band(canvas)
    canvas.convert("RGB").save(os.path.join(OUT, out_name), quality=95)
    print("saved", out_name)

compose("20260716_191408_2048x2048.png", "draft_v1_shirome.png")   # 白目版
compose("20260716_191256_2048x2048.png", "draft_v2_normal.png")    # 普通目版
