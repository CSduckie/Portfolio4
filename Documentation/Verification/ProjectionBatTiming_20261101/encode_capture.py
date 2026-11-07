import json
from pathlib import Path
from PIL import Image

folder = Path(__file__).resolve().parent
records = json.loads((folder / 'RecordedImpact.json').read_text(encoding='utf-8-sig'))
frames = [Image.open(folder / f'Impact_{row["index"]:02d}.png').convert('RGB') for row in records]
durations = [max(20, round((records[i + 1]['elapsed'] - row['elapsed']) * 1000))
             for i, row in enumerate(records[:-1])] + [650]
durations[0] += 250
frames[0].save(folder / 'Projection03_BatImpact.gif', save_all=True,
               append_images=frames[1:], duration=durations, loop=0, optimize=False)
print(folder / 'Projection03_BatImpact.gif')
