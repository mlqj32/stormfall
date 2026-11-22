"""Read-only FBX inventory and lightweight orthographic previews of the supplied model."""
import io, json, struct, zlib
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

SOURCE = Path(__file__).resolve().parents[1] / 'SourceAssets/LuoWei/Original/LuoWei_Source.fbx'
OUTPUT = Path(__file__).resolve().parents[1] / 'Validation/LuoWeiImport'
OUTPUT.mkdir(parents=True, exist_ok=True)
data = SOURCE.read_bytes()
offset = 27

def prop():
    global offset
    kind = chr(data[offset]); offset += 1
    if kind in 'YCFDIL':
        fmt = {'Y':'h','C':'?','F':'f','D':'d','I':'i','L':'q'}[kind]
        result = struct.unpack_from('<'+fmt,data,offset)[0]; offset += struct.calcsize(fmt)
        return result
    if kind in 'SR':
        count = struct.unpack_from('<I',data,offset)[0]; offset += 4
        result = data[offset:offset+count]; offset += count
        return result.decode('utf8',errors='replace') if kind == 'S' else result
    count, encoding, size = struct.unpack_from('<III',data,offset); offset += 12
    raw = data[offset:offset+size]; offset += size
    if encoding: raw = zlib.decompress(raw)
    return np.frombuffer(raw,dtype={'f':'<f4','d':'<f8','l':'<i8','i':'<i4','b':'u1','c':'u1'}[kind])

def node():
    global offset
    end, count, size = struct.unpack_from('<III',data,offset); offset += 12
    length = data[offset]; offset += 1
    if not end: return None
    name = data[offset:offset+length].decode(); offset += length
    values = [prop() for _ in range(count)]; children = []
    while offset < end:
        child = node()
        if child is None: break
        children.append(child)
    offset = end
    return (name,values,children)

nodes=[]
while offset < len(data)-13:
    item=node()
    if item is None:break
    nodes.append(item)
objects=next(n[2] for n in nodes if n[0]=='Objects')
geometry=next(n for n in objects if n[0]=='Geometry')
def child(n,name): return next(c for c in n[2] if c[0]==name)
vertices=child(geometry,'Vertices')[1][0].reshape(-1,3)
indices=child(geometry,'PolygonVertexIndex')[1][0].copy()
loops=[]; start=0
for end in np.flatnonzero(indices<0):
    for j in range(start+1,end): loops.append((start,j,j+1))
    start=end+1
loops=np.asarray(loops)
indices[indices<0]=-indices[indices<0]-1
faces=indices[loops]
uvlayer=child(geometry,'LayerElementUV')
uvs=child(uvlayer,'UV')[1][0].reshape(-1,2)
uvindices=child(uvlayer,'UVIndex')[1][0][loops]
for video in (n for n in objects if n[0]=='Video'):
    filename=Path(child(video,'Filename')[1][0]).name
    (OUTPUT/filename).write_bytes(child(video,'Content')[1][0])
texture=np.array(Image.open(OUTPUT/'Color.jpg').convert('RGB'))
texuv=uvs[uvindices].mean(axis=1)
color=texture[((1-texuv[:,1])*texture.shape[0]).astype(int).clip(0,texture.shape[0]-1),(texuv[:,0]*texture.shape[1]).astype(int).clip(0,texture.shape[1]-1)]
print('bounds',vertices.min(axis=0),vertices.max(axis=0),'vertices',len(vertices),'triangles',len(faces),'texture',texture.shape)
# The source vertex coordinates are Z-up. No source changes are made here.
panel=Image.new('RGB',(1500,1050),(32,38,49))
for view,(xaxis,depth,sign) in enumerate([(0,1,1),(1,0,1),(0,1,-1)]):
    image=Image.new('RGB',(500,1050),(32,38,49));draw=ImageDraw.Draw(image)
    h=np.ptp(vertices[:,2]); scale=920/h
    px=(vertices[:,xaxis]-(vertices[:,xaxis].min()+vertices[:,xaxis].max())/2)*scale*sign+250
    py=980-(vertices[:,2]-vertices[:,2].min())*scale
    order=np.argsort(vertices[faces,depth].mean(axis=1)*sign)
    for face in order:
        draw.polygon([(float(px[i]),float(py[i])) for i in faces[face]],fill=tuple(color[face]))
    draw.text((20,20),['Side A','Side','Side B'][view],fill='white');panel.paste(image,(view*500,0))
panel.save(OUTPUT/'source-overview.png')
np.savez_compressed(OUTPUT/'source-mesh.npz',vertices=vertices,faces=faces,uvs=uvs,uvindices=uvindices)
