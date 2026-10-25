"""Arrange unchanged Unity screenshots for area-by-area art review."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / 'Documentation/Verification/ChildCourtyardFull_20261022'
FONT = 'C:/Windows/Fonts/msyh.ttc'
font = lambda size: ImageFont.truetype(FONT, size)
width, margin, gap, card = 2800, 60, 40, 1320
photo_h = int(card * 1080 / 1920)
row_h = photo_h + 104
sheet = Image.new('RGB', (width, 200 + 3 * row_h + 110), '#F2EFE6')
draw = ImageDraw.Draw(sheet)
draw.text((margin, 44), '儿童阶段 · 全关卡第一版', font=font(54), fill='#365C61')
draw.text((margin, 124), '真实 Unity 侧视截图  /  既有关卡尺寸  /  庭院 → 浮岛 → 学校', font=font(28), fill='#637B7B')
rows = [
    ('Unity_01_Starting_Courtyard.png', '01  起步庭院', '第一组高低台阶与积木练习'),
    ('Unity_02_Block_Gallery.png', '02  积木回廊', '精确缺口与第一组开关'),
    ('Unity_03_Gallery_Descent.png', '03  高台与下行', '机关门、高平台与庭院出口'),
    ('Unity_04_Second_Gate.png', '04  出口机关', '悬浮开关、第二扇门与云园入口'),
    ('Unity_05_Cloud_Garden.png', '05  云间花园', '保留 4 米 / 8 米空隙的浮岛路线'),
    ('Unity_06_School_Entrance.png', '06  入学门前', '逐格台阶、学校入口与交付 NPC'),
]
for i, (file, title, sub) in enumerate(rows):
    x = margin + (i % 2) * (card + gap)
    y = 200 + (i // 2) * row_h
    source = Image.open(OUT / file).convert('RGB')
    source.thumbnail((card, photo_h), Image.Resampling.LANCZOS)
    sheet.paste(source, (x, y))
    draw.text((x, y + photo_h + 14), title, font=font(32), fill='#365C61')
    draw.text((x + 280, y + photo_h + 20), sub, font=font(23), fill='#637B7B')
draw.text((margin, sheet.height - 76), '可按区域编号提出修改；所有画面来自已导入的 Unity 场景。', font=font(28), fill='#637B7B')
sheet.save(OUT / 'Unity_FullLevel_Review_Sheet.png')
print(OUT / 'Unity_FullLevel_Review_Sheet.png')
