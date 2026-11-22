"""Compare real Unity camera captures at identical poses and material settings."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[1] / 'Validation/DaylightSupplies'
before = root / 'Diagnostic/Validation/DaylightSupplies/Map0'
after = root / 'Runs/Graphics/Map0/Validation/DaylightSupplies/Map0'
metrics = []
for name in ['01-baseline', 'lod-1', 'lod-2']:
    a = np.asarray(Image.open(before / (name + '.png'))).astype(float)
    b = np.asarray(Image.open(after / (name + '.png'))).astype(float)
    old = float(a[345:480, 720:1000].mean())
    new = float(b[345:480, 720:1000].mean())
    sky = float(abs(a[20:200, 50:1550] - b[20:200, 50:1550]).mean())
    metrics.append({'view': name, 'facade_mean_srgb_before': old, 'facade_mean_srgb_after': new, 'sky_mean_absolute_difference': sky})
    assert new > old * 1.3 and new < 120, metrics[-1]
    assert sky < .5, metrics[-1]
(root / 'lighting-image-metrics.json').write_text(json.dumps(metrics, indent=2), encoding='utf-8')

font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 23)
canvas = Image.new('RGB', (1560, 600), '#18232d')
draw = ImageDraw.Draw(canvas)
draw.text((20, 9), '实际游戏建筑隔离测试 · 同一相机 / 同一材质 / 同一太阳 · 仅调整漫反射环境补光', font=font, fill='white')
for index, (folder, label) in enumerate([(before, '修复前：背光立面暗部挤在一起'), (after, '修复后：暗面保留砖墙、窗框与材质细节')]):
    x = index * 780
    draw.text((x + 16, 49), label, font=font, fill='#f2cc84')
    shot = Image.open(folder / '01-baseline.png').crop((540, 225, 1060, 570)).resize((780, 518), Image.Resampling.LANCZOS)
    canvas.paste(shot, (x, 82))
canvas.save(root / 'building-before-after.png')
print('DAYLIGHT_IMAGE_PASS: all three LOD facades improved; sky within 0.5/255')
