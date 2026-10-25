from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parent
font_path = 'C:/Windows/Fonts/msyh.ttc'
title_font = ImageFont.truetype(font_path, 52)
label_font = ImageFont.truetype(font_path, 29)
small_font = ImageFont.truetype(font_path, 23)
canvas = Image.new('RGB', (2480, 2180), '#f1efe7')
draw = ImageDraw.Draw(canvas)
draw.text((52, 32), '小镇 2D 场景 · 现有素材样板', font=title_font, fill='#264946')
draw.text((54, 106), 'PolygonTown 素材拼搭  /  Unity 实际截图  /  住宅街—街角商店—树荫广场', font=small_font, fill='#5b6f68')
overview = Image.open(folder / 'Town_Overview.png').convert('RGB').resize((2376, 495), Image.Resampling.LANCZOS)
canvas.paste(overview, (52, 160))
draw.text((54, 671), '全景 · 正交侧视，10°俯角', font=label_font, fill='#264946')
views = [
    ('Town_01_Homes.png', '01  住宅街', '暖米色与灰青色住宅、前院、白色栅栏'),
    ('Town_Hero.png', '02  街角商店', '咖啡馆、杂货店、遮阳伞与街道小物'),
    ('Town_03_Square.png', '03  树荫广场', '喷泉、长椅、树屋与远景地标'),
    ('Town_04_Pure_Side.png', '04  纯正侧视参考', '0°相机：查看转为严格 2D 侧视时的效果'),
]
for i, (filename, label, caption) in enumerate(views):
    x = 52 + (i % 2) * 1200
    y = 734 + (i // 2) * 718
    im = Image.open(folder / filename).convert('RGB').resize((1176, 662), Image.Resampling.LANCZOS)
    # Display frames are composed without repainting or modifying scene contents.
    canvas.paste(im, (x, y))
    draw.text((x + 6, y + 665), label + '  /  ' + caption, font=small_font, fill='#264946')
canvas.save(folder / 'Town_Review_Sheet.png')
