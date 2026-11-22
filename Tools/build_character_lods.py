"""Simplify exported skinned meshes with bounded geometry/UV/normal/skin error.

Requires the same meshoptimizer wheel used by import_cc0_visuals.py. Run the
CharacterLodBuild.Export Unity method first and CharacterLodBuild.Import after.
"""
from pathlib import Path
import ctypes
import os
import struct
import sys

os.environ['OPENBLAS_NUM_THREADS'] = '1'
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'Validation/VisualOverhaul/tooldeps'))
import numpy as np
import meshoptimizer as mo
from meshoptimizer._loader import lib

lib.meshopt_simplifyWithAttributes.argtypes = [ctypes.POINTER(ctypes.c_uint), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t, ctypes.POINTER(ctypes.c_float), ctypes.c_size_t, ctypes.c_size_t, ctypes.POINTER(ctypes.c_float), ctypes.c_size_t, ctypes.POINTER(ctypes.c_float), ctypes.c_size_t, ctypes.POINTER(ctypes.c_ubyte), ctypes.c_size_t, ctypes.c_float, ctypes.c_uint, ctypes.POINTER(ctypes.c_float)]
lib.meshopt_simplifyWithAttributes.restype = ctypes.c_size_t
folder = ROOT / 'Validation/Performance60/NativeClosure/MeshExchange'
report = []
for path in sorted(folder.glob('*.bin')):
    selected = next((arg.split('=', 1)[1] for arg in sys.argv if arg.startswith('--mesh=')), None)
    if selected and path.stem != selected:
        continue
    if '--missing-only' in sys.argv and all((folder / f'{path.stem}-{level}.lod').exists() for level in (1, 2)):
        continue
    with path.open('rb') as stream:
        vertices, subs = struct.unpack('<ii', stream.read(8))
        data = np.frombuffer(stream.read(vertices * 16 * 4), '<f4').reshape(vertices, 16).copy()
        indices = []
        for _ in range(subs):
            count, = struct.unpack('<i', stream.read(4))
            indices.append(np.frombuffer(stream.read(count * 4), '<u4').copy())
    positions = np.ascontiguousarray(data[:, :3])
    # Lock triangles crossing an influence-set boundary. Within a set, penalize
    # changes in its four weights. Bone IDs are never treated as numeric distances.
    locks = np.zeros(vertices, np.uint8)
    bone_sets = data[:, 8:12].astype(np.int32)
    bone_sets[data[:, 12:16] == 0] = -1
    for sub in indices:
        triangles = sub.reshape(-1, 3)
        keys = bone_sets[triangles]
        crossing = np.any(keys[:, 0] != keys[:, 1], axis=1) | np.any(keys[:, 0] != keys[:, 2], axis=1)
        locks[triangles[crossing].ravel()] = 1
    attributes = np.ascontiguousarray(np.concatenate((data[:, 3:8], data[:, 12:16]), axis=1))
    weights = np.array([.03] * 3 + [.2] * 2 + [.25] * 4, np.float32)
    for level, ratio, error in [(1, .4, .005), (2, .12, .018)]:
        output = []
        for sub in indices:
            result = np.empty_like(sub)
            count = mo.simplify_with_attributes(result, sub, positions, attributes, weights,
                target_index_count=max(3, int(len(sub) * ratio) // 3 * 3), target_error=error, vertex_lock=locks)
            output.append(result[:count])
        with (folder / f'{path.stem}-{level}.lod').open('wb') as stream:
            stream.write(struct.pack('<i', subs))
            for sub in output:
                stream.write(struct.pack('<i', len(sub)))
                stream.write(sub.astype('<u4').tobytes())
        report.append(f'{path.stem} LOD{level} triangles={sum(map(len, output))//3}/{sum(map(len, indices))//3} errorLimit={error}')
(folder / 'simplify-report.txt').write_text('\n'.join(report))
print('\n'.join(report))
