"""Inspect actual Unity camera captures; never synthesize game evidence."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[1]
evidence = root / 'Validation/Optics'
shots = evidence / 'Runs/Graphics/Validation/Optics/Graphics'
results = []
for path in sorted(shots.glob('catalog-*.png')):
    # Camera screenshot uses top-down image coordinates. This window surrounds
    # the real green target, just above/right of the centre dot, inside the lens.
    pixels = np.asarray(Image.open(path))[390:448, 810:860, :].astype(float)
    mask = (pixels[:, :, 1] > 150) & (pixels[:, :, 1] > pixels[:, :, 0] * 1.5) & (pixels[:, :, 1] > pixels[:, :, 2] * 1.5)
    yy, xx = np.where(mask)
    width = int(np.ptp(xx) + 1) if len(xx) else 0
    passed = 11 <= width <= 15 and len(xx) >= 100
    results.append({'image': path.name, 'visible_target_pixels': len(xx), 'width': width, 'pass': bool(passed)})
assert len(results) == 68, f'Expected both reflex sights on 34 compatible guns, got {len(results)}'
(evidence / 'catalog-image-audit.json').write_text(json.dumps(results, indent=2), encoding='utf-8')
assert all(row['pass'] for row in results), [row for row in results if not row['pass']]

names = ['RedDot', 'Holographic', 'X2', 'X3', 'X4', 'X6', 'X8', 'VSS', 'Win94']
labels = ['红点 · 1×', '全息 · 1×', '2 倍镜', '3 倍镜', '4 倍镜', '6 倍镜', '8 倍镜', 'VSS · 内置 4×', 'Win94 · 内置 2.7×']
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 21)
canvas = Image.new('RGB', (1602, 1050), '#17212b')
draw = ImageDraw.Draw(canvas)
draw.text((14, 6), 'Unity 实际相机截图 · 中央人物为 15 米外敌方测试目标，绿块在 30 米外 · 同一位置与朝向', font=font, fill='white')
for i, (name, label) in enumerate(zip(names, labels)):
    x, y = (i % 3) * 534, 42 + (i // 3) * 336
    draw.text((x + 12, y + 3), label, font=font, fill='#f2cb82')
    canvas.paste(Image.open(shots / f'FPS-{name}.png').resize((534, 300), Image.Resampling.LANCZOS), (x, y + 36))
canvas.save(evidence / 'all-optics.png')
print(f'CATALOG_IMAGE_PASS checks={len(results)} failures=0')
