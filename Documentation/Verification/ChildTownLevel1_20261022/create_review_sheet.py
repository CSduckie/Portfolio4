"""Arrange unedited Unity screenshots, with labels outside every image."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parent
font_path = "C:/Windows/Fonts/msyh.ttc"
font = lambda size: ImageFont.truetype(font_path, size)
width, margin, gap = 2600, 56, 32
inner = width - 2 * margin
card_width = (inner - gap) // 2
background, ink, secondary = "#F1EFE7", "#294B49", "#60756E"

views = [
    ("01_Residential.png", "01  住宅台地"),
    ("02_Cafe_And_Gate.png", "02  咖啡店与积木槽"),
    ("03_Bookshop.png", "03  书店街"),
    ("04_Park_Gate.png", "04  公园开关门"),
    ("05_Broken_Path.png", "05  悬空断路"),
    ("06_School.png", "06  学校终点"),
]

def scaled(filename, target_width):
    with Image.open(folder / filename) as source:
        result = source.convert("RGB")
        return result.resize(
            (target_width, round(source.height * target_width / source.width)),
            Image.Resampling.LANCZOS,
        )

overview = scaled("00_Full_Route.png", inner)
cards = [(scaled(filename, card_width), label) for filename, label in views]
overview_y = 196
grid_y = overview_y + overview.height + 44
row_heights = [max(cards[2 * row][0].height, cards[2 * row + 1][0].height) + 82 for row in range(3)]
height = grid_y + sum(row_heights) + 32
sheet = Image.new("RGB", (width, height), background)
draw = ImageDraw.Draw(sheet)
draw.text((margin, 34), "第一关 · 小镇场景替换", font=font(52), fill=ink)
draw.text((margin + 2, 111), "Unity 实际截图  /  既有关卡结构  /  PolygonTown 素材", font=font(27), fill=secondary)
draw.text((margin + 2, 155), "全景", font=font(28), fill=ink)
sheet.paste(overview, (margin, overview_y))

y = grid_y
for row in range(3):
    for column in range(2):
        picture, label = cards[row * 2 + column]
        x = margin + column * (card_width + gap)
        draw.text((x + 2, y), label, font=font(31), fill=ink)
        sheet.paste(picture, (x, y + 52))
    y += row_heights[row]

output = folder / "Level1_Town_Review.png"
sheet.save(output)
print(f"{output}\n{sheet.width} x {sheet.height}")
