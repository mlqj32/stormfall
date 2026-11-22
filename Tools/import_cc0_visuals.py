"""Download verified CC0 sources and prepare PBR maps / meshoptimizer LODs for Unity."""
from pathlib import Path
import concurrent.futures, ctypes, hashlib, json, struct, sys, os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / 'Validation/VisualOverhaul'
sys.path.insert(0, str(CACHE / 'tooldeps'))
import numpy as np
import requests
from PIL import Image
import meshoptimizer as mo
from meshoptimizer._loader import lib
# The Python wheel omits this signature; declare the upstream meshoptimizer 0.23 ABI.
lib.meshopt_simplifyWithAttributes.argtypes=[ctypes.POINTER(ctypes.c_uint),ctypes.POINTER(ctypes.c_uint),ctypes.c_size_t,ctypes.POINTER(ctypes.c_float),ctypes.c_size_t,ctypes.c_size_t,ctypes.POINTER(ctypes.c_float),ctypes.c_size_t,ctypes.POINTER(ctypes.c_float),ctypes.c_size_t,ctypes.POINTER(ctypes.c_ubyte),ctypes.c_size_t,ctypes.c_float,ctypes.c_uint,ctypes.POINTER(ctypes.c_float)]
lib.meshopt_simplifyWithAttributes.restype=ctypes.c_size_t

OUT = ROOT / 'Assets/Art/VisualOverhaul'
OUT.mkdir(parents=True, exist_ok=True)
session = requests.Session()
session.headers['User-Agent'] = 'StormfallCC0AssetIntegration/1.0'
catalog = json.loads((CACHE/'polyhaven.json').read_text())
credits = []

def metadata(key):
    path = CACHE/(key+'.json')
    if not path.exists():
        r=session.get('https://api.polyhaven.com/files/'+key,timeout=45);r.raise_for_status();path.write_text(json.dumps(r.json()))
    return json.loads(path.read_text())

def download(entry):
    url=entry['url']; assert url.startswith('https://dl.polyhaven.org/file/ph-assets/')
    file=CACHE/'downloads'/url.split('/')[-1];file.parent.mkdir(exist_ok=True)
    if not file.exists() or hashlib.md5(file.read_bytes()).hexdigest()!=entry['md5']:
        response=session.get(url,timeout=120);response.raise_for_status()
        assert hashlib.md5(response.content).hexdigest()==entry['md5'],url
        file.write_bytes(response.content)
    return file

def map_file(data,key,res):
    formats=data[key][res]
    return download(formats.get('jpg',formats.get('png')))

def credit(key):
    a=catalog[key]
    credits.append({'id':key,'name':a['name'],'source':'https://polyhaven.com/a/'+key,'license':'CC0-1.0','license_url':'https://polyhaven.com/license','authors':a.get('authors',{})})

def make_maps(folder,stem,diff,normal,arm,alpha=None,height=None):
    folder.mkdir(parents=True,exist_ok=True)
    if all((folder/(stem+'_'+kind+'.png')).exists() for kind in ('Color','Normal','Mask')):return
    color=Image.open(diff).convert('RGBA');size=color.size
    if alpha: color.putalpha(Image.open(alpha).convert('L').resize(size,Image.Resampling.LANCZOS))
    color.save(folder/(stem+'_Color.png'),compress_level=3)
    Image.open(normal).convert('RGB').resize(size).save(folder/(stem+'_Normal.png'),compress_level=3)
    packed=Image.open(arm).convert('RGB').resize(size);ao,rough,metal=packed.split()
    disp=Image.open(height).convert('L').resize(size) if height else Image.new('L',size,128)
    smooth=rough.point(lambda v:255-v)
    Image.merge('RGBA',(metal,ao,disp,smooth)).save(folder/(stem+'_Mask.png'),compress_level=3)

TEXTURES={'grass_ground':('2k',3),'leafy_grass':('2k',2),'forest_floor':('2k',3),'dry_ground_rocks':('2k',4),'coast_sand_01':('2k',4),'rock_face_03':('2k',3),
          'red_brick':('4k',2.4),'worn_plaster_wall':('4k',3),'clay_roof_tiles':('4k',2),'weathered_brown_planks':('4k',2),
          'bark_brown_02':('2k',2),'asphalt_02':('2k',4)}

def texture_asset(item):
    key,(res,meters)=item;data=metadata(key)
    maps={kind:map_file(data,kind,res) for kind in ('Diffuse','nor_gl','arm')}
    height=map_file(data,'Displacement','2k') if 'Displacement' in data else None
    make_maps(OUT/'Textures'/key,key,maps['Diffuse'],maps['nor_gl'],maps['arm'],height=height)
    print('PBR_READY',key,res,flush=True)
    return {'id':key,'meters':meters,'resolution':int(res[0])*1024}

def accessor(document,index,buffers):
    a=document['accessors'][index];v=document['bufferViews'][a['bufferView']]
    dtype={5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']];cols={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
    offset=v.get('byteOffset',0)+a.get('byteOffset',0);step=v.get('byteStride',np.dtype(dtype).itemsize*cols)
    return np.ndarray((a['count'],cols),dtype,buffer=buffers[v['buffer']],offset=offset,strides=(step,np.dtype(dtype).itemsize)).copy()


def leaf_cards(pos,normals,uv,indices,budget,lod):
    # These authored island trees use 21 vertices / 24 triangles per individual leaf.
    # Fit each entire leaf to its original UV rectangle, then distribute retained
    # leaves across the whole crown. Never prune arbitrary triangles off tiny leaves.
    assert len(pos)%21==0 and np.all(np.ptp(indices.reshape(-1,3)//21,axis=1)==0)
    leaves=len(pos)//21
    count=min(leaves,max(500,budget//2))
    chosen=np.sort(np.random.default_rng(771).choice(leaves,count,replace=False))
    p=pos.reshape(-1,21,3)[chosen];coords=uv.reshape(-1,21,2)[chosen]
    low=coords.min(axis=1);high=coords.max(axis=1)
    corners=np.stack((low,np.stack((high[:,0],low[:,1]),axis=1),high,np.stack((low[:,0],high[:,1]),axis=1)),axis=1)
    design=np.concatenate((coords,np.ones((count,21,1),np.float32)),axis=2)
    fit=np.linalg.pinv(design)@p
    vertices=np.concatenate((corners,np.ones((count,4,1),np.float32)),axis=2)@fit
    center=p.mean(axis=1,keepdims=True)
    # Preserve projected leaf area at lower LODs; a fixed seed makes builds reproducible.
    coverage=min(3.5,np.sqrt(leaves/count))
    vertices=center+(vertices-center)*coverage
    normal=normals.reshape(-1,21,3)[chosen].mean(axis=1)
    normal/=np.maximum(np.linalg.norm(normal,axis=1,keepdims=True),1e-6)
    normal=np.repeat(normal[:,None,:],4,axis=1)
    triangles=(np.arange(count,dtype=np.uint32)[:,None]*4+np.array([0,1,2,0,2,3],np.uint32)).ravel()
    return vertices.reshape(-1,3),normal.reshape(-1,3),corners.reshape(-1,2),triangles

def model_asset(key,height,budgets):
    data=metadata(key);entry=data['gltf']['2k']['gltf'];doc=json.loads(download(entry).read_text())
    includes=entry['include'];buffers=[download(includes[b['uri']]).read_bytes() for b in doc['buffers']]
    folder=OUT/'Models'/key;folder.mkdir(parents=True,exist_ok=True)
    materials=[]
    for i,m in enumerate(doc['materials']):
        def texture(index):
            image=doc['images'][doc['textures'][index]['source']]['uri'];return download(includes[image])
        pbr=m['pbrMetallicRoughness'];diff=texture(pbr['baseColorTexture']['index']);normal=texture(m['normalTexture']['index']);arm=texture(pbr['metallicRoughnessTexture']['index'])
        name=m.get('name',str(i));prefix=name.removeprefix(key).strip('_')
        alpha_key=(prefix+'_alpha') if prefix else ('Alpha' if 'Alpha' in data else None)
        alpha=map_file(data,alpha_key,'2k') if alpha_key in data else None
        stem=f'material_{i}';make_maps(folder,stem,diff,normal,arm,alpha)
        materials.append({'stem':stem,'name':name,'cutout':bool(alpha)})
    # Source glTF models are Y-up, with identity root TRS in the selected assets.
    for node in doc['nodes']:
        assert node.get('rotation',[0,0,0,1])==[0,0,0,1] and node.get('scale',[1,1,1])==[1,1,1],(key,node)
    # Ground-cover packs contain multiple alternatives; use the first authored variant.
    mesh=doc['meshes'][0];raw=[]
    for primitive in mesh['primitives']:
        pos=accessor(doc,primitive['attributes']['POSITION'],buffers).astype(np.float32)
        norm=accessor(doc,primitive['attributes']['NORMAL'],buffers).astype(np.float32)
        uv=accessor(doc,primitive['attributes']['TEXCOORD_0'],buffers).astype(np.float32)
        ind=accessor(doc,primitive['indices'],buffers).astype(np.uint32).ravel()
        raw.append((pos,norm,uv,ind,primitive['material']))
    minimum=min(float(v[0][:,1].min()) for v in raw);maximum=max(float(v[0][:,1].max()) for v in raw);scale=height/(maximum-minimum)
    lods=[]
    for lod,budget in enumerate(budgets):
        parts=[]
        for part,(original,norm,uv,indices,mat) in enumerate(raw):
            pos=original.copy();pos[:,1]-=minimum;pos*=scale;pos[:,2]*=-1
            normals=norm.copy();normals[:,2]*=-1;coords=uv.copy();coords[:,1]=1-coords[:,1]
            target=max(36,int(budget*(.60 if materials[mat]['cutout'] else .40)/max(1,sum(m['cutout']==materials[mat]['cutout'] for m in materials))))*3
            if key.startswith('island_tree_') and materials[mat]['cutout']:
                pos,normals,coords,result=leaf_cards(pos,normals,coords,indices,[60000,14000,3000][lod],lod)
                count=len(result)
            else:
                result=np.empty(len(indices),np.uint32)
                attributes=np.ascontiguousarray(np.concatenate((normals,coords),axis=1),dtype=np.float32)
                count=mo.simplify_with_attributes(result,indices,pos,attributes,np.array([.02,.02,.02,.1,.1],np.float32),target_index_count=min(target,len(indices)),target_error=.04 if lod==0 else .15,options=mo.SIMPLIFY_PRUNE)
                if count>target*2:
                    count=mo.simplify(result,indices,pos,target_index_count=min(target,len(indices)),target_error=.08 if lod==0 else .2,options=mo.SIMPLIFY_PRUNE)
            simplified=result[:count].reshape(-1,3)[:,[0,2,1]].copy()
            used,remap=np.unique(simplified,return_inverse=True)
            verts=np.concatenate((pos[used],normals[used],coords[used]),axis=1).astype('<f4')
            name=f'lod{lod}_part{part}.bytes'
            with (folder/name).open('wb') as stream:
                stream.write(struct.pack('<ii',len(used),count));stream.write(verts.tobytes());stream.write(remap.astype('<u4').tobytes())
            parts.append({'file':name,'material':mat,'vertices':len(used),'triangles':count//3})
        lods.append({'parts':parts});print('MODEL_LOD',key,lod,sum(p['triangles'] for p in parts),flush=True)
    record={'id':key,'height':height,'materials':materials,'lods':lods}
    (folder/'model.json').write_text(json.dumps(record,indent=2))
    return record

if __name__=='__main__':
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        textures=list(pool.map(texture_asset,TEXTURES.items()))
    for key in TEXTURES:credit(key)
    models=[]
    for key,height,budget in [('island_tree_01',8.5,[32000,9000,2200]),('island_tree_02',9,[32000,9000,2200]),('quiver_tree_01',4.5,[18000,5000,1500]),('grass_medium_01',.55,[1000,400,180]),('fern_02',.65,[2000,700,200]),('shrub_01',1.1,[5000,1500,500]),('wooden_crate_01',.8,[3000,800,300])]:
        models.append(model_asset(key,height,budget));credit(key)
    sky='kloofendal_48d_partly_cloudy_puresky';source=download(metadata(sky)['hdri']['4k']['hdr']);(OUT/'Sky').mkdir(exist_ok=True);(OUT/'Sky/Daylight.hdr').write_bytes(source.read_bytes());credit(sky)
    (OUT/'catalog.json').write_text(json.dumps({'textures':textures,'models':[{'id':m['id']} for m in models]},indent=2))
    (OUT/'LICENSES.json').write_text(json.dumps(credits,ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'README.md').write_text('# CC0 environment assets\n\nSources: Poly Haven, https://polyhaven.com/license (CC0 1.0). Author and asset URLs are recorded in LICENSES.json.\n\nOriginal downloads are MD5-verified against the source API. Runtime textures pack metallic/occlusion/height/smoothness in RGBA. Vegetation meshes are adapted to Unity coordinates and reduced with meshoptimizer; source photos and UVs are retained. No runtime network requests.\n',encoding='utf-8')
    print('CC0_IMPORT_COMPLETE',len(textures),'surfaces',len(models),'models',flush=True)
