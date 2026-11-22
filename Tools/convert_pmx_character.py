"""Read PMX data only; export a small, explicit Unity import interchange."""
from pathlib import Path
import argparse, struct, json, shutil, sys

sys.stdout.reconfigure(encoding='utf-8')
parser = argparse.ArgumentParser()
parser.add_argument('source', type=Path)
parser.add_argument('output', type=Path)
args = parser.parse_args()
data = args.source.read_bytes()
assert data[:4] == b'PMX '
offset = 9 + data[8]
header = list(data[9:offset])
encoding = 'utf-16-le' if header[0] == 0 else 'utf-8'

def read(fmt):
    global offset
    result = struct.unpack_from('<' + fmt, data, offset)
    offset += struct.calcsize('<' + fmt)
    return result[0] if len(result) == 1 else list(result)

def skip(size):
    global offset
    offset += size
    assert offset <= len(data)

def text():
    global offset
    size = read('i')
    assert 0 <= size <= len(data) - offset
    result = data[offset:offset + size].decode(encoding)
    offset += size
    return result

def index(slot):
    return read({1: 'B' if slot == 2 else 'b', 2: 'H' if slot == 2 else 'h', 4: 'i'}[header[slot]])

title, english, comment, english_comment = [text() for _ in range(4)]
vertices = []
for _ in range(read('i')):
    position, normal, uv = read('3f'), read('3f'), read('2f')
    skip(header[1] * 16)
    kind = read('B')
    ids, weights = [0]*4, [0.0]*4
    if kind == 0:
        ids[0] = index(5); weights[0] = 1
    elif kind in (1, 3):
        ids[:2] = [index(5), index(5)]; weights[0] = read('f'); weights[1] = 1-weights[0]
        if kind == 3: skip(36)  # SDEF becomes bounded four-weight linear skinning.
    elif kind in (2, 4):
        ids = [index(5) for _ in range(4)]; weights = read('4f')
    else: raise ValueError('Unknown deform type ' + str(kind))
    skip(4)
    vertices.append((position, normal, uv, ids, weights))
indices = [index(2) for _ in range(read('i'))]
textures = [text() for _ in range(read('i'))]
materials, starts = [], 0
for _ in range(read('i')):
    name, _ = text(), text()
    diffuse = read('4f'); skip(12+4+12)
    flags = read('B'); skip(16+4)
    texture, sphere = index(3), index(3); skip(1)
    shared = read('B'); skip(1 if shared else header[3]); text(); count = read('i')
    materials.append(dict(name=name, diffuse=diffuse, flags=flags, texture=textures[texture] if texture >= 0 else '', start=starts, count=count))
    starts += count
assert starts == len(indices)
bones = []
for _ in range(read('i')):
    name, english_name = text(), text()
    position, parent = read('3f'), index(5); skip(4); flags = read('H')
    skip(header[5] if flags & 1 else 12)
    grant, amount = -1, 0
    if flags & 0x300: grant, amount = index(5), read('f')
    if flags & 0x400: skip(12)
    if flags & 0x800: skip(24)
    if flags & 0x2000: skip(4)
    if flags & 0x20:
        skip(header[5]+8)
        for _ in range(read('i')):
            skip(header[5]); limit = read('B')
            if limit: skip(24)
    bones.append(dict(name=name, english=english_name, position=position, parent=parent, grant=grant, grantWeight=amount, flags=flags))
morphs = []
for _ in range(read('i')):
    name, _ = text(), text(); skip(1); kind, count = read('B'), read('i')
    changes = []
    for _ in range(count):
        if kind == 1: changes.append((index(2), read('3f')))
        elif kind == 0 or kind == 9: skip(header[6]+4)
        elif kind == 2: skip(header[5]+28)
        elif 3 <= kind <= 7: skip(header[2]+16)
        elif kind == 8: skip(header[4]+1+112)
        elif kind == 10: skip(header[7]+1+24)
        else: raise ValueError('Unknown morph type ' + str(kind))
    if changes: morphs.append((name, changes))

args.output.mkdir(parents=True, exist_ok=True)
usage = [0.0]*len(bones)
with (args.output/'mesh.bytes').open('wb') as out:
    def write(fmt, *values): out.write(struct.pack('<'+fmt, *values))
    write('i', len(vertices))
    for position, normal, uv, ids, weights in vertices:
        # Append-only duplicate deform bones should follow their animated source.
        for j, bone in enumerate(ids):
            if weights[j] == 0 or bone < 0: ids[j] = 0; continue
            definition = bones[bone]
            if definition['grant'] >= 0 and abs(definition['grantWeight']-1) < 1e-5 and definition['name'].endswith('D'):
                ids[j] = definition['grant']
            usage[ids[j]] += weights[j]
        write('8f4i4f', *(position+normal+uv+ids+weights))
    write('i', len(materials))
    for material in materials:
        subset = indices[material['start']:material['start']+material['count']]
        write('i', len(subset));write(str(len(subset))+'i', *subset)
    write('i', len(morphs))
    for name, changes in morphs:
        encoded = name.encode('utf-8');write('i',len(encoded));out.write(encoded);write('i',len(changes))
        for vertex, delta in changes: write('i3f', vertex, *delta)
for bone, weight in zip(bones,usage): bone['influence'] = weight
metadata = dict(name=title, source=str(args.source), bones=bones, materials=materials, morphCount=len(morphs), vertices=len(vertices), triangles=len(indices)//3)
(args.output/'source.json').write_text(json.dumps(metadata,ensure_ascii=False,indent=2),encoding='utf-8')
for texture in textures:
    source = (args.source.parent/texture.replace('\\','/')).resolve()
    assert source.is_relative_to(args.source.parent.resolve()) and source.is_file(), source
    target = args.output/texture.replace('\\','/')
    target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
(args.output/'original-terms.txt').write_text(comment,encoding='utf-8')
print(f'Converted {title}: {len(vertices)} vertices, {len(bones)} bones, {len(morphs)} vertex morphs; no source scripts executed.')
