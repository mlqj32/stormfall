"""Render the exported, measured vehicle plans without game-state access."""
from pathlib import Path
import csv
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[1]
evidence = root / 'Validation/Vehicles'
image = Image.new('RGB', (1480, 1830), '#111b27')
draw = ImageDraw.Draw(image)
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 22)
small = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 17)
draw.text((30, 18), '载具分布验证 · 种子 61203 · 灰线为道路，黄点为可驾驶车辆', font=font, fill='white')
draw.text((30, 54), '左右使用当前地形：左为原固定 50 辆规则，右为新增分散刷新规则；沙漠已修复水下城镇。', font=small, fill='#bbcadb')
for m, name in enumerate(('海岛', '沙漠', '雨林')):
    folder = evidence / f'Runs/Logic/Map{m}/Validation/Vehicles/Map{m}'
    def read(filename):
        with (folder / filename).open(encoding='utf-8-sig') as source:
            return list(csv.DictReader(source))
    roads = read('roads.csv')
    for col, filename in enumerate(('old-vehicles.csv', 'vehicles.csv')):
        cars = read(filename)
        left, top, size = 70 + col * 730, 145 + m * 555, 490
        def xy(row):
            return left + (float(row['x']) + 4000) / 8000 * size, top + (4000 - float(row['z'])) / 8000 * size
        draw.text((left, top - 37), f'{name} · {"原规则" if col == 0 else "新规则"} · {len(cars)} 辆', font=font, fill='white')
        draw.rectangle((left, top, left + size, top + size), outline='#536579')
        for step in range(1, 8):
            pos = step / 8 * size
            draw.line((left + pos, top, left + pos, top + size), fill='#223142')
            draw.line((left, top + pos, left + size, top + pos), fill='#223142')
        for a, b in zip(roads, roads[1:]):
            if a['road'] == b['road']:
                draw.line((*xy(a), *xy(b)), fill='#7f91a4', width=1)
        for car in cars:
            x, y = xy(car)
            draw.ellipse((x - 3, y - 3, x + 3, y + 3), fill='#ffcf60')
draw.text((70, 1790), '每格 1 km；仅展示刷新位置，不代表任意方向均可通行。偏远无路地区仍需先步行接近路网。', font=small, fill='#bbcadb')
image.save(evidence / 'coverage-comparison.png')
print(evidence / 'coverage-comparison.png')
