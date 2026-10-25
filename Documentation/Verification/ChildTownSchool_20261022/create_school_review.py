"""Arrange unchanged Unity captures with an emphasized school view."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parent
font_path = "C:/Windows/Fonts/msyh.ttc"
font = lambda size: ImageFont.truetype(font_path, size)
width, margin, gap = 2400, 40, 32
main_width, side_width = 1512, 776
background, ink, secondary = "#F3F0E8", "#294B49", "#65786F"

def scaled(filename, target_width):
    with Image.open(folder / filename) as source:
        target = (target_width, round(source.height * target_width / source.width))
        return source.convert("RGB").resize(target, Image.Resampling.LANCZOS)

school = scaled("01_School.png", main_width)
market = scaled("02_Market.png", side_width)
houses = scaled("03_Houses.png", side_width)
label_y, image_y = 162, 216
second_label_y = image_y + market.height + 28
second_image_y = second_label_y + 54
height = max(image_y + school.height, second_image_y + houses.height) + 36
sheet = Image.new("RGB", (width, height), background)
draw = ImageDraw.Draw(sheet)
draw.text((margin, 30), "学校与小镇 · 本轮更新", font=font(52), fill=ink)
draw.text((margin + 2, 104), "Unity 实际截图", font=font(27), fill=secondary)
draw.text((margin + 2, label_y), "新学校", font=font(34), fill=ink)
sheet.paste(school, (margin, image_y))
right_x = margin + main_width + gap
draw.text((right_x + 2, label_y), "新增商店", font=font(32), fill=ink)
sheet.paste(market, (right_x, image_y))
draw.text((right_x + 2, second_label_y), "住宅底座对齐", font=font(32), fill=ink)
sheet.paste(houses, (right_x, second_image_y))
output = folder / "School_Town_Review.png"
sheet.save(output)
print(f"{output}\n{sheet.width} x {sheet.height}; {output.stat().st_size} bytes")
