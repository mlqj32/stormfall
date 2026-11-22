"""Verify guns against saved Tencent catalogue entries and official update text."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
evidence = root / 'Validation/Arsenal40'
official = {x['id']: x for x in json.loads((evidence / 'Sources/official-weapons.json').read_text(encoding='utf-8'))}
extra = {x['name']: x for x in json.loads((evidence / 'Sources/supplemental-weapons.json').read_text(encoding='utf-8'))}
source = (root / 'Assets/Scripts/StormTypes.cs').read_text(encoding='utf-8')
guns = [line for line in source.splitlines() if 'new Weapon("' in line]
assert len(guns) == 40
calibers = {'Seven62': '7.62mm', 'Five56': '5.56mm', 'Nine9': '9mm',
            'ACP45': '.45口径', 'Shell12': '12号口径', 'Magnum300': '马格南'}
names, ids = set(), set()
for line in guns:
    name = re.search(r'new Weapon\("([^"]+)"', line)[1]
    ammo = re.search(r'ammunition=AmmoType\.(\w+)', line)[1]
    assert name not in names
    names.add(name)
    identifier = re.search(r'officialId="([^"]+)"', line)
    if identifier:
        identifier = identifier[1]
        assert identifier not in ids and identifier in official
        ids.add(identifier)
        assert official[identifier]['name'] == name
        assert official[identifier]['ammo'] == calibers[ammo]
    else:
        entry = extra[name]
        assert re.search(r'officialSource="([^"]+)"', line)[1] == entry['source']
        assert calibers[ammo] == entry['ammo']
        assert int(line.split(',')[6]) == entry['capacity']
        raw = (evidence / 'Sources' / entry['snapshot']).read_bytes()
        try:
            snapshot = raw.decode('utf-8')
        except UnicodeDecodeError:
            snapshot = raw.decode('gb18030')
        assert name + '狙击枪' in snapshot
        assert '10发容量的7.62毫米可拆卸弹匣' in snapshot
        assert entry['quote'] in re.sub('<[^>]+>', '', snapshot)
assert len(ids) == 39 and len(names) == 40
result = 'OFFICIAL_SOURCE_PASS guns=40 catalogue=39 official_update=1 names=40 calibers=40\n'
(evidence / 'official-validation.txt').write_text(result, encoding='utf-8')
print(result, end='')
