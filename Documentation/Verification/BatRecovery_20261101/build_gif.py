import json
from pathlib import Path
from PIL import Image
folder=Path(__file__).resolve().parent/'After'
record=json.loads((folder/'Recording.json').read_text(encoding='utf-8-sig'))
assert record['complete'] and record['attacks']==4 and record['played']==4
frames=[]
durations=[]
rows=record['frames']
for i,row in enumerate(rows):
    with Image.open(row['file']) as source:
        frame=source.convert('RGB')
        frame.thumbnail((1100,700),Image.Resampling.LANCZOS)
        frames.append(frame.copy())
    seconds=rows[i+1]['time']-row['time'] if i+1<len(rows) else .8
    durations.append(max(20,round(seconds*100)*10))
palette=frames[len(frames)//2].quantize(colors=256,method=Image.Quantize.MEDIANCUT)
images=[frame.quantize(palette=palette,dither=Image.Dither.NONE) for frame in frames]
path=folder.parent/'BatRecovery_Fixed.gif'
images[0].save(path,save_all=True,append_images=images[1:],duration=durations,loop=0,disposal=1,optimize=True)
print(json.dumps({'gif':str(path),'frames':len(frames),'attacks':record['played']}))
