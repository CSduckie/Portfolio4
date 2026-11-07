import json
from pathlib import Path
from PIL import Image

root = Path('Assets/_MirrorOfLife/Art/UI/Icons/ThirdParty/Kenney/InputPrompts/KeyboardMouse')
rows = {}
for path in sorted(root.glob('*.png')):
    with Image.open(path) as image:
        alpha = image.convert('RGBA').getchannel('A')
        bounds = alpha.getbbox()
        if bounds is None:
            raise RuntimeError(f'Empty icon: {path}')
        left, top, right, bottom = bounds
        left, top = max(0, left - 1), max(0, top - 1)
        right, bottom = min(image.width, right + 1), min(image.height, bottom + 1)
        rows[path.stem] = {
            'path': path.as_posix(),
            'x': left, 'y': image.height - bottom,
            'width': right - left, 'height': bottom - top,
        }
output = Path('Documentation/Verification/IconHudIntegration_20261031/ControlBounds.json')
output.write_text(json.dumps(rows, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'count': len(rows), 'e': rows['keyboard_e_outline'], 'space': rows['keyboard_space_outline']}))
