"""Compose unchanged Unity captures and a camera-pan preview animation."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parent
font_path = "C:/Windows/Fonts/msyh.ttc"
font = lambda size: ImageFont.truetype(font_path, size)
background, ink, secondary = "#F3F0E8", "#294B49", "#65786F"
views = [
    ("01_Left.png", "01  左侧街区"),
    ("02_Residential.png", "02  住宅与庭院"),
    ("03_Shops.png", "03  商店街"),
    ("04_Park.png", "04  公园入口"),
    ("05_Gaps.png", "05  断路与浮岛"),
    ("06_School.png", "06  学校终点"),
]
width, margin, gap = 2600, 56, 32
card_width = (width - 2 * margin - gap) // 2
cards = []
for filename, label in views:
    with Image.open(folder / filename) as source:
        size = (card_width, round(source.height * card_width / source.width))
        cards.append((source.convert("RGB").resize(size, Image.Resampling.LANCZOS), label))
grid_y = 180
row_heights = [max(cards[row * 2][0].height, cards[row * 2 + 1][0].height) + 86 for row in range(3)]
sheet = Image.new("RGB", (width, grid_y + sum(row_heights) + 24), background)
draw = ImageDraw.Draw(sheet)
draw.text((margin, 36), "第一关 · 小镇背景与视差", font=font(54), fill=ink)
draw.text((margin + 2, 116), "Unity 实际截图  /  住宅、店铺与远景层次", font=font(27), fill=secondary)
y = grid_y
for row in range(3):
    for column in range(2):
        picture, label = cards[row * 2 + column]
        x = margin + column * (card_width + gap)
        draw.text((x + 2, y), label, font=font(31), fill=ink)
        sheet.paste(picture, (x, y + 54))
    y += row_heights[row]
overview_path = folder / "Town_Parallax_Overview.png"
sheet.save(overview_path)

frames = []
for index in range(24):
    with Image.open(folder / f"Motion_{index:02d}.png") as source:
        if source.width * 9 != source.height * 16:
            raise ValueError(f"Motion_{index:02d} is not 16:9; do not crop it implicitly.")
        picture = source.convert("RGB").resize((960, 540), Image.Resampling.LANCZOS)
    frame = Image.new("RGB", (960, 580), background)
    ImageDraw.Draw(frame).text((18, 5), "Unity 镜头横移 · 背景视差", font=font(24), fill=ink)
    frame.paste(picture, (0, 40))
    frames.append(frame)

# A shared palette avoids frame-to-frame color shifts in the moving preview.
palette_samples = Image.new("RGB", (240 * 8, 145 * 3), background)
for index, frame in enumerate(frames):
    palette_samples.paste(frame.resize((240, 145), Image.Resampling.LANCZOS), ((index % 8) * 240, (index // 8) * 145))
palette = palette_samples.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
indexed = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
sequence = list(range(24)) + list(range(22, 0, -1))
durations = [250 if index in (0, 23) else 110 for index in sequence]
gif_path = folder / "Parallax_Preview.gif"
indexed[sequence[0]].save(
    gif_path,
    save_all=True,
    append_images=[indexed[index] for index in sequence[1:]],
    duration=durations,
    loop=0,
    disposal=2,
    optimize=False,
)

with Image.open(gif_path) as result:
    assert result.size == (960, 580)
    assert result.n_frames == len(sequence)
    assert result.info["loop"] == 0
    actual_duration = 0
    for index in range(result.n_frames):
        result.seek(index)
        actual_duration += result.info["duration"]
    assert actual_duration == sum(durations)
    print(f"GIF frames: {result.n_frames}; loop duration: {actual_duration} ms")
for path in [overview_path, gif_path]:
    with Image.open(path) as result:
        print(f"{path}\n{result.width} x {result.height}; {path.stat().st_size} bytes")
