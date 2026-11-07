"""Encode the actual GameView frames, preserving their measured timing."""
import json
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parent
record = json.loads((root / 'Recording.json').read_text(encoding='utf-8-sig'))
assert record['complete'] and record['englishKeyObserved'] and record['interactionAccepted'], record
frames, durations = [], []
samples = record['frames']
for i, sample in enumerate(samples):
    with Image.open(sample['file']) as image:
        image = image.convert('RGB')
        image.thumbnail((1100, 700), Image.Resampling.LANCZOS)
        frames.append(image.copy())
    seconds = samples[i + 1]['time'] - sample['time'] if i + 1 < len(samples) else 1.2
    durations.append(max(20, round(seconds * 100) * 10))
# A shared palette prevents stationary scenery flickering between frames.
palette = frames[len(frames) // 2].quantize(colors=256, method=Image.Quantize.MEDIANCUT)
indexed = [image.quantize(palette=palette, dither=Image.Dither.NONE) for image in frames]
out = root / 'F10_English_BossSmoking.gif'
indexed[0].save(out, save_all=True, append_images=indexed[1:], duration=durations, loop=0, disposal=1, optimize=True)
print(json.dumps({'gif': str(out), 'frames':len(frames), 'seconds':sum(durations)/1000, 'bytes':out.stat().st_size}))
