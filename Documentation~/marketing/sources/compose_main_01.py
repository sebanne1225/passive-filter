# v5+: Before/After 改良版 — ラベル撤去 / アバター拡大 / 消しゴム付き矢印「消すと…?」演出
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import math, os, sys

SRC = r"C:\vrc-pro\ToolDevWorkspace\Repos\passive-filter\Documentation~\marketing\sources"
OUT = r"C:\vrc-pro\ToolDevWorkspace\.work\thumb_compose\out"
FONT = r"C:\vrc-pro\ToolDevWorkspace\Repos\sebanne-dev-knowledge-base\assets\fonts\ZenMaruGothic"
W = H = 2048
INK = (86, 62, 110, 255)
PINK = (238, 120, 185, 255)
PINK_DK = (120, 60, 100, 255)

P = dict(  # 調整パラメータ（イテレーションで書き換え）
    char_size=1700,
    bef_x=-470, bef_y=250,
    aft_x=735, aft_y=250,
    arrow_cx=1130, arrow_cy=1075, arrow_scale=1.0,
    eraser_scale=0.78,
    title_y=1855, title_size=170,
    catch_y1=165, catch_y2=330, catch_size=104,
)

def gradient_bg(top=(238, 232, 250), bot=(255, 246, 250)):
    base = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(base)
    for y in range(H):
        t = y / H
        d.line([(0, y), (W, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(top, bot)))
    return base.convert("RGBA")

def soft_text(canvas, xy, text, font, fill, stroke=14, anchor="la"):
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((xy[0] + 8, xy[1] + 14), text, font=font,
                            fill=(120, 90, 140, 110), anchor=anchor,
                            stroke_width=stroke, stroke_fill=(120, 90, 140, 110))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(12)))
    ImageDraw.Draw(canvas).text(xy, text, font=font, fill=fill, anchor=anchor,
                                stroke_width=stroke, stroke_fill=(255, 255, 255, 255))

def load_char(name, size):
    img = Image.open(os.path.join(SRC, name)).convert("RGBA")
    return img.resize((size, size), Image.LANCZOS)

def eraser_arrow(scale_a=1.0, scale_e=0.8):
    """消しゴムが矢印の上で「消してる途中」→ 消しカス + …? の演出ユニット"""
    uw, uh = int(760 * scale_a), int(640 * scale_a)
    unit = Image.new("RGBA", (uw, uh), (0, 0, 0, 0))
    d = ImageDraw.Draw(unit)
    cy = int(uh * 0.72)
    # --- 矢印本体 ---
    body_w, body_h = int(340 * scale_a), int(120 * scale_a)
    bx0 = int(30 * scale_a)
    d.rounded_rectangle([bx0, cy - body_h // 2, bx0 + body_w, cy + body_h // 2],
                        radius=int(46 * scale_a), fill=PINK)
    hx = bx0 + body_w
    d.polygon([(hx - 10, cy - int(120 * scale_a)), (hx + int(180 * scale_a), cy),
               (hx - 10, cy + int(120 * scale_a))], fill=PINK)
    # --- 消しゴム（矢印の尻尾側の上に、消してる角度で） ---
    es = int(300 * scale_e)
    er = Image.new("RGBA", (es, int(es * 0.6)), (0, 0, 0, 0))
    ed = ImageDraw.Draw(er)
    ew, eh = er.size
    ed.rounded_rectangle([0, 0, ew - 1, eh - 1], radius=eh // 4, fill=(245, 150, 200, 255),
                         outline=PINK_DK, width=5)
    ed.rectangle([int(ew * 0.60), 3, ew - 4, eh - 4], fill=(252, 248, 252, 255))
    ed.rounded_rectangle([0, 0, ew - 1, eh - 1], radius=eh // 4, outline=PINK_DK, width=5)
    er = er.rotate(-38, expand=True, resample=Image.BICUBIC)
    ex, ey = int(20 * scale_a), int(cy - er.size[1] * 0.92)
    # 消しゴムの影
    esh = er.split()[3].point(lambda v: int(v * 0.25))
    shim = Image.new("RGBA", er.size, (120, 90, 140, 255)); shim.putalpha(esh)
    unit.alpha_composite(shim.filter(ImageFilter.GaussianBlur(6)), (ex + 6, ey + 12))
    unit.alpha_composite(er, (ex, ey))
    return unit

def compose(out_name, catch_center=True):
    canvas = gradient_bg()
    bef = load_char("20260716_191408_2048x2048.png", P["char_size"])
    aft = load_char("20260716_191428_2048x2048.png", P["char_size"])
    canvas.alpha_composite(bef, (P["bef_x"], P["bef_y"]))
    canvas.alpha_composite(aft, (P["aft_x"], P["aft_y"]))
    # 消しゴム付き矢印 + …?
    unit = eraser_arrow(P["arrow_scale"], P["eraser_scale"])
    ux = P["arrow_cx"] - unit.size[0] // 2
    uy = P["arrow_cy"] - unit.size[1] // 2
    canvas.alpha_composite(unit, (ux, uy))
    # キャッチ + タイトル
    f_catch = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), P["catch_size"])
    f_title = ImageFont.truetype(os.path.join(FONT, "ZenMaruGothic-Black.ttf"), P["title_size"])
    if catch_center:
        soft_text(canvas, (W // 2, P["catch_y1"]), "他人視点で「出っぱなし」、", f_catch, INK, anchor="mm")
        soft_text(canvas, (W // 2, P["catch_y2"]), "ビルド時に自動でOFFへ", f_catch, PINK, anchor="mm")
    else:
        soft_text(canvas, (110, P["catch_y1"] - 50), "他人視点で「出っぱなし」、", f_catch, INK)
        soft_text(canvas, (160, P["catch_y2"] - 50), "ビルド時に自動でOFFへ", f_catch, PINK)
    soft_text(canvas, (W // 2, P["title_y"]), "Passive Filter", f_title, INK, stroke=18, anchor="mm")
    canvas.convert("RGB").save(os.path.join(OUT, out_name), quality=95)
    print("saved", out_name)

if __name__ == "__main__":
    compose("draft_v9.png")
