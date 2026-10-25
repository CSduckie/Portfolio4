"""Compose complete Unity screenshots without painting or cropping them."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parent
font_path = "C:/Windows/Fonts/msyh.ttc"
font = lambda size: ImageFont.truetype(font_path, size)
width, margin, gap = 2600, 56, 32
card_width = (width - 2 * margin - gap) // 2
background, ink, secondary = "#F3F0E8", "#294B49", "#65786F"
views = [
    ("01_Left_Street.png", "01  左侧延伸街区"),
    ("02_Homes.png", "02  住宅与庭院"),
    ("03_Cafe.png", "03  咖啡店街道"),
    ("04_Park.png", "04  公园入口"),
    ("05_Gaps.png", "05  断路与浮岛"),
    ("06_School.png", "06  学校终点"),
]
cards = []
for filename, label in views:
    with Image.open(folder / filename) as source:
        size = (card_width, round(source.height * card_width / source.width))
        cards.append((source.convert("RGB").resize(size, Image.Resampling.LANCZOS), label))

grid_y = 180
row_heights = [max(cards[2 * row][0].height, cards[2 * row + 1][0].height) + 86 for row in range(3)]
height = grid_y + sum(row_heights) + 24
sheet = Image.new("RGB", (width, height), background)
draw = ImageDraw.Draw(sheet)
draw.text((margin, 36), "第一关 · 阳光小镇", font=font(54), fill=ink)
draw.text((margin + 2, 116), "Unity 实际截图  /  街道、住宅与远景", font=font(27), fill=secondary)
y = grid_y
for row in range(3):
    for column in range(2):
        picture, label = cards[row * 2 + column]
        x = margin + column * (card_width + gap)
        draw.text((x + 2, y), label, font=font(31), fill=ink)
        sheet.paste(picture, (x, y + 54))
    y += row_heights[row]

output = folder / "Town_Sunny_Overview.png"
sheet.save(output)
print(f"{output}\n{sheet.width} x {sheet.height}")
