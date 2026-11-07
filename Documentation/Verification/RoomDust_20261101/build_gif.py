from pathlib import Path
import json
from PIL import Image

folder = Path(__file__).parent
record = json.loads((folder / 'Frames/Recording.json').read_text())
paths = sorted((folder / 'Frames').glob('*.png'))
frames = []
for path in paths:
    with Image.open(path) as source:
        frames.append(source.convert('RGB').resize((1280, 720), Image.Resampling.LANCZOS))
palette = frames[len(frames) // 2].quantize(colors=256, method=Image.Quantize.MEDIANCUT)
indexed = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
output = folder / 'RoomDust_Preview.gif'
indexed[0].save(output, save_all=True, append_images=indexed[1:], duration=round(record['duration'] * 1000 / len(indexed)), loop=0, optimize=False, disposal=1)
print(json.dumps({'path': str(output), 'frames': len(frames), 'bytes': output.stat().st_size}))
