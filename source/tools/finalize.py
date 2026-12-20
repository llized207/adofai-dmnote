"""미리보기 합성 결과(.rgba + 글자 목록)를 PNG로. 어두운 체크 배경 위에 올려요."""
import json
import sys

from PIL import Image, ImageDraw, ImageFont

base = sys.argv[1]
w, h = map(int, open(base + ".size").read().split())
img = Image.frombytes("RGBA", (w, h), open(base + ".rgba", "rb").read())
texts = json.load(open(base + ".texts.json"))

# 글자 (Unity에서는 게임 기본 글꼴로 그려요. 여기선 비슷한 산세리프)
for t in texts:
    size = max(6, int(round(t["size"])))
    try:
        font = ImageFont.truetype("DejaVuSans-Bold.ttf" if t["bold"] else "DejaVuSans.ttf", size)
    except OSError:
        font = ImageFont.load_default()
    layer = Image.new("RGBA", (int(t["w"]) + 2, int(t["h"]) + 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    r, g, b, a = [int(round(c * 255)) for c in t["color"]]
    d.text((layer.width / 2, layer.height / 2), t["text"], font=font, fill=(r, g, b, a), anchor="mm")
    if t["rot"]:
        layer = layer.rotate(-t["rot"], resample=Image.BICUBIC, expand=True)
    cx = t["x"] + t["w"] / 2
    cy = t["y"] + t["h"] / 2
    img.alpha_composite(layer, (int(round(cx - layer.width / 2)), int(round(cy - layer.height / 2))))

# 체크 배경
pad = 16
bg = Image.new("RGBA", (w + pad * 2, h + pad * 2), (40, 42, 48, 255))
d = ImageDraw.Draw(bg)
for y in range(0, bg.height, 16):
    for x in range(0, bg.width, 16):
        if (x // 16 + y // 16) % 2:
            d.rectangle([x, y, x + 15, y + 15], fill=(52, 54, 60, 255))
bg.alpha_composite(img, (pad, pad))
bg.convert("RGB").save(base, "PNG")
print("저장:", base, bg.size)
