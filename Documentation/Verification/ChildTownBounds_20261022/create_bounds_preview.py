"""Place two unchanged Unity screenshots side by side with external labels."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

folder = Path(__file__).resolve().parent
sheet = Image.new("RGB", (2560, 800), "#F3F0E8")
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 34)
margin, gap, card_width, image_y = 32, 24, 1236, 82
views = [
    ("03_Equal_Houses.png", "同地面住宅 · 屋顶等高"),
    ("04_Enlarged_School.png", "学校 · 主体放大40%"),
]
for index, (filename, label) in enumerate(views):
    x = margin + index * (card_width + gap)
    draw.text((x + 2, 24), label, font=font, fill="#294B49")
    with Image.open(folder / filename) as source:
        picture = ImageOps.contain(source.convert("RGB"), (card_width, 696), Image.Resampling.LANCZOS)
        sheet.paste(picture, (x + (card_width - picture.width) // 2, image_y))

output = folder / "Bounds_Houses_School.png"
sheet.save(output)
print(f"{output}\n{sheet.width} x {sheet.height}; {output.stat().st_size} bytes")
