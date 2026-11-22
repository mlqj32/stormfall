"""Create a reversible rigged derivative, preserve atlas/face, export Unity FBX."""
import bpy,bmesh,json,sys,math,subprocess
from pathlib import Path
import numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
ROOT=Path('D:/Unity/project/Stormfall');sys.path.insert(0,str(ROOT/'Tools'))
from luowei_preview import studio,render
OUT=ROOT/'Validation/LuoWeiImport';ART=ROOT/'Assets/Art/LuoWei';SOURCE=ROOT/'SourceAssets/LuoWei'
ART.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(SOURCE/'Original/LuoWei_Source.fbx'),use_image_search=False)
obj=next(o for o in bpy.context.scene.objects if o.type=='MESH');obj.name='LuoWei_Body';obj.rotation_euler=(0,0,0);obj.scale=(1,1,1)
data=np.load(OUT/'rig-input.npz');vertices=data['vertices'];weights=data['weights'];labels=data['component'];defs=json.loads((OUT/'rig-bones.json').read_text())
assert len(obj.data.vertices)==len(vertices)
raw=np.load(OUT/'source-mesh.npz')['vertices']
assert max((Vector(raw[v.index])-v.co).length for v in obj.data.vertices)<.00001

# Explicitly expose the target/rest deformation; no opaque automatic heat solve.
transforms=[]
for b in defs:
    h=Vector(b['sourceHead']);t=Vector(b['sourceTail']);th=Vector(b['head']);tt=Vector(b['tail'])
    direction=t-h;target=tt-th;rot=direction.rotation_difference(target).to_matrix()
    # Stretch only along the source segment to make the crossed legs symmetric.
    unit=np.asarray(direction.normalized());stretch=np.eye(3)+(target.length/direction.length-1)*np.outer(unit,unit)
    linear=np.asarray(rot)@stretch;translation=np.asarray(th)-linear@np.asarray(h)
    transforms.append((linear,translation))
# A direction-only rotation leaves the source palm roll and cupped fingers
# embedded in the bind mesh. Use complete palm frames and fit each finger.
hand_frames=json.loads((OUT/'hand-frames.json').read_text())
for side in ['Left','Right']:
    fit=hand_frames[side];source_frame=np.array(fit['frame']);target_frame=np.array(fit['targetFrame']);scale=fit['scale']
    for i,b in enumerate(defs):
        if b['name']==side+'Hand':
            linear=target_frame@source_frame.T*scale
        elif b['name'].startswith(side) and any(f in b['name'] for f in ['Thumb','Index','Middle','Ring','Little']):
            axis=np.array(b['sourceTail'])-b['sourceHead'];length=np.linalg.norm(axis);axis/=length
            thumb=source_frame[:,1]-axis*np.dot(source_frame[:,1],axis);thumb/=np.linalg.norm(thumb)
            source_basis=np.column_stack((axis,thumb,np.cross(axis,thumb)))
            target=np.array(b['tail'])-b['head'];target_length=np.linalg.norm(target);target/=target_length
            across=target_frame[:,1]-target*np.dot(target_frame[:,1],target);across/=np.linalg.norm(across)
            target_basis=np.column_stack((target,across,np.cross(target,across)))
            linear=target_basis@np.diag([target_length/length,scale,scale])@source_basis.T
        else:continue
        transforms[i]=(linear,np.array(b['head'])-linear@b['sourceHead'])
posed=np.zeros_like(vertices)
for i,(linear,translation) in enumerate(transforms):posed+=(vertices@linear.T+translation)*weights[:,i,None]

# Fit the original cape in its naturally hanging pose, then unpose only the
# sides into the bind pose. This lets the cloth lift with the arm without
# replacing the actual cape surface with a thick cylindrical sleeve.
cape_vertices=0
for i in np.flatnonzero(labels==2):
    v=posed[i].copy();x,y,z=v
    if not (1.11<z<1.335 and abs(x)>.105):continue
    t=float(np.clip((abs(x)-.105)/.092,0,1));w=(t*t*(3-2*t))*.76
    if z>1.305:w*=max(0,(1.335-z)/.030)
    if w<.001:continue
    side='Left' if x>0 else 'Right';sign=1 if x>0 else -1
    arm=next(j for j,b in enumerate(defs) if b['name']==side+'UpperArm')
    chest=next(j for j,b in enumerate(defs) if b['name']=='Chest')
    pivot=np.array(defs[arm]['head'])
    rotation=np.array(Vector((sign,0,0)).rotation_difference(Vector((sign*.18,0,-1))).to_matrix())
    matrix=(1-w)*np.eye(3)+w*rotation
    posed[i]=np.linalg.solve(matrix,v-w*(pivot-rotation@pivot))
    weights[i]=0;weights[i,chest]=1-w;weights[i,arm]=w;cape_vertices+=1

# The two separate source buttons floated in front of the cape corners. Seat
# them on the white inner waist instead, inheriting the underlying blouse skin.
blouse_faces=[list(p.vertices) for p in obj.data.polygons if all(labels[i]==2 for i in p.vertices)]
blouse_tree=BVHTree.FromPolygons([Vector(v) for v in posed],blouse_faces)
button_report=[]
for component,x in [(6,-.045),(7,.045)]:
    ids=np.flatnonzero(labels==component);center=posed[ids].mean(axis=0)
    hit,normal,face_index,distance=blouse_tree.ray_cast(Vector((x,-.5,1.113)),Vector((0,1,0)),1)
    assert hit is not None,'Button must have a blouse surface behind it'
    local=(posed[ids]-center)*.90
    target=np.array((x,hit.y-float(local[:,1].max())-.0015,1.113))
    posed[ids]=target+local
    skin=weights[blouse_faces[face_index]].mean(axis=0)
    skin[np.argsort(skin)[:-4]]=0;skin/=skin.sum()
    weights[ids]=skin
    button_report.append(dict(component=component,center=target.tolist(),surface=list(hit),clearance=.0015,armInfluence=float(sum(skin[j] for j,b in enumerate(defs) if 'Arm' in b['name']))))
(OUT/'button-fit.json').write_text(json.dumps(button_report,indent=2))

for v in obj.data.vertices:v.co=posed[v.index]
for p in obj.data.polygons:p.use_smooth=True
source_component=obj.data.attributes.new('source_component','INT','POINT')
for i,c in enumerate(labels):source_component.data[i].value=int(c)
source_index=obj.data.attributes.new('source_index','INT','POINT')
for i,item in enumerate(source_index.data):item.value=i
bpy.context.view_layer.objects.active=obj
if obj.data.has_custom_normals:bpy.ops.mesh.customdata_custom_splitnormals_clear()
for i,b in enumerate(defs):
    group=obj.vertex_groups.new(name=b['name'])
    for index in np.flatnonzero(weights[:,i]>0):group.add([int(index)],float(weights[index,i]),'REPLACE')

# Keep the original handheld star in the editable source as a separate prop.
bpy.context.view_layer.objects.active=obj;obj.select_set(True)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='DESELECT');bpy.ops.object.mode_set(mode='OBJECT')
for v in obj.data.vertices:v.select=bool(labels[v.index]==26)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.separate(type='SELECTED');bpy.ops.object.mode_set(mode='OBJECT')
star=next(o for o in bpy.context.selected_objects if o!=obj);star.name='LuoWei_OptionalStar';star.hide_render=True;star.hide_set(True)

# Keep the original cape surface, front panels and collar as one connected
# garment. The previous duplicated upper-arm tubes made the jacket bulky and
# cutting away its original sides introduced ragged seams.
bpy.context.view_layer.objects.active=obj
bm=bmesh.new();bm.from_mesh(obj.data);component_layer=bm.verts.layers.int['source_component']
index_layer=bm.verts.layers.int['source_index']
uv_layer=bm.loops.layers.uv.active
source_color=next(i for i in bpy.data.images if i.name.endswith('_0'))
pixels=np.empty(len(source_color.pixels),dtype=np.float32);source_color.pixels.foreach_get(pixels)
for face in bm.faces:
    if {v[component_layer] for v in face.verts}!={2}:continue
    # Original side lining had large white patches from image projection.
    # Recolor these below the collar without deleting connected garment faces.
    # Use source positions, since these vertices have now been unposed.
    centers=np.mean([vertices[v[index_layer]] for v in face.verts],axis=0)
    if abs(centers[0])>.080 and 1.14<centers[2]<1.285:
        uv=sum((loop[uv_layer].uv for loop in face.loops),Vector((0,0)))/len(face.loops)
        pixel=(min(4095,max(0,int(uv.y*4096)))*4096+min(4095,max(0,int(uv.x*4096))))*4
        rgb=pixels[pixel:pixel+3]
        gold=rgb[1]-rgb[2]>.12 and 0<rgb[0]-rgb[1]<.16
        if not gold:
            for loop in face.loops:loop[uv_layer].uv=(.83973895,.72833471)
del pixels
remove=[f for f in bm.faces if {v[component_layer] for v in f.verts}.issubset({3,24})]
bmesh.ops.delete(bm,geom=remove,context='FACES')
loose=[v for v in bm.verts if not v.link_faces]
if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
bm.to_mesh(obj.data);bm.free()

armdata=bpy.data.armatures.new('LuoWei_Humanoid');rig=bpy.data.objects.new('LuoWei_Rig',armdata);bpy.context.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
for b in defs:
    bone=armdata.edit_bones.new(b['name']);bone.head=b['head'];bone.tail=b['tail']
    if b['parent']:bone.parent=armdata.edit_bones[b['parent']]
    bone.align_roll(Vector((0,-1,0)))
bpy.ops.object.mode_set(mode='OBJECT');obj.parent=rig
mod=obj.modifiers.new('LuoWei skin','ARMATURE');mod.object=rig;mod.use_deform_preserve_volume=False
obj.data.name='LuoWei_FullSkin'
for mat in obj.data.materials:
    mat.name='LuoWei_Illustration'
    bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    for inp,val in [('Metallic',0),('Roughness',.8)]:
        for link in list(bs.inputs[inp].links):mat.node_tree.links.remove(link)
        bs.inputs[inp].default_value=val
    for link in list(bs.inputs['Normal'].links):mat.node_tree.links.remove(link)
    # Preserve the original 4K illustration atlas; avoid generated metallic noise.
    color=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.endswith('_0'))
    color.filepath_raw=str(ART/'LuoWei_Color.png');color.file_format='PNG';color.save()

# The AI atlas projected skin/eyelash colours onto the left temple hair.
# Reapply this bounded repair whenever regenerating from the untouched FBX.
subprocess.run(['D:/DevTools/Python313/python.exe',str(ROOT/'Tools/luowei_hair_atlas.py'),str(ART/'LuoWei_Color.png'),str(ART/'LuoWei_Color.png')],check=True)
if color.packed_file:color.unpack(method='REMOVE')
color.reload()

# Continuous inner sleeves fit under the restored cape surface. The same mesh
# runs from shoulder to cuff, with smooth elbow and wrist weights.
fabric=bpy.data.materials.new('LuoWei_InnerSleeve');fabric.diffuse_color=(.91,.93,.98,1);fabric.use_nodes=True
fabric.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.91,.93,.98,1)
fabric.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.85
atlas=obj.data.materials[0];uv_name=obj.data.uv_layers.active.name
def smooth(a,b,x):
    t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def add_inner_sleeve(name,side,sign,sections,material):
    points=[];faces=[];skin=[];uvs=[];steps=32
    height=next(b['head'][2] for b in defs if b['name']==side+'UpperArm')
    for j,section in enumerate(sections):
        x,ry,rz=section[:3];x-=.025;drop=section[3] if len(section)>3 else 0
        for k in range(steps):
            angle=k*2*math.pi/steps
            fold=1+.018*math.cos(6*angle)*math.sin(j/(len(sections)-1)*math.pi)
            points.append((sign*x,math.cos(angle)*ry*fold,height+drop+math.sin(angle)*rz*fold))
            shoulder=smooth(.060,.180,x);elbow=smooth(.295,.385,x);hand=smooth(.520,.560,x)
            skin.append({'Chest':1-shoulder,side+'UpperArm':shoulder*(1-elbow),side+'LowerArm':shoulder*elbow*(1-hand),side+'Hand':shoulder*elbow*hand})
    for j in range(len(sections)-1):
        for k in range(steps):
            quad=(j*steps+k,j*steps+(k+1)%steps,(j+1)*steps+(k+1)%steps,(j+1)*steps+k)
            faces.append(quad if sign>0 else tuple(reversed(quad)))
            uvs.append((.83973895,.72833471))
    me=bpy.data.meshes.new(name);me.from_pydata(points,[],faces);me.materials.append(material);me.materials.append(atlas)
    layer=me.uv_layers.new(name=uv_name)
    for poly,uv in zip(me.polygons,uvs):
        poly.use_smooth=True
        # The original cape leaves a strip of upper sleeve exposed beside the
        # collar. Integrate a fitted pink shoulder insert in this same surface;
        # no extra tube, radius or shoulder width is added. Its lower edge sits
        # under the original cape hem, above the white puff sleeve.
        section=poly.index//steps
        if sections[section+1][0]<=.34:poly.material_index=1
        for loop in poly.loop_indices:layer.data[loop].uv=uv
    shell=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(shell)
    for bone in ['Chest',side+'UpperArm',side+'LowerArm',side+'Hand']:
        group=shell.vertex_groups.new(name=bone)
        for i,w in enumerate(skin):
            if w[bone]>.00001:group.add([i],w[bone],'REPLACE')
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);shell.select_set(True);bpy.context.view_layer.objects.active=obj;bpy.ops.object.join()
    return len(points)

for side,sign in [('Left',1),('Right',-1)]:
    add_inner_sleeve(side+' continuous inner sleeve',side,sign,[
        (.09,.030,.030),(.12,.031,.031),(.16,.032,.032),(.20,.033,.033),(.25,.034,.034),(.29,.035,.035),
        (.32,.036,.036),(.34,.038,.038),(.36,.040,.040),(.38,.043,.043),(.40,.047,.047),
        (.425,.050,.049),(.45,.053,.050),(.475,.053,.050),(.50,.048,.046),(.525,.038,.037),
        (.54,.027,.027),(.545,.026,.026),(.56,.026,.026),(.575,.025,.025),(.583,.024,.024)],fabric)

# Only the modified derivative is rendered/exported; the source FBX is intact.

cam=studio();render(cam,'rig-tpose-front',(0,-4,.9));render(cam,'rig-tpose-back',(0,4,.9))
lods=[]
for index,ratio in [(1,.50),(2,.22)]:
    lod=obj.copy();lod.data=obj.data.copy();lod.name='LuoWei_LOD'+str(index);bpy.context.collection.objects.link(lod)
    bpy.context.view_layer.objects.active=lod
    dec=lod.modifiers.new('Offline simplification','DECIMATE');dec.ratio=ratio;dec.use_collapse_triangulate=True
    bpy.ops.object.modifier_apply(modifier=dec.name)
    lod.hide_render=True;lod.hide_set(True);lods.append(lod)

# Save only one editable project and one FBX, with relative external texture paths.
bpy.context.preferences.filepaths.save_version=0
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'LuoWei_Rigged.blend'))
bpy.ops.object.select_all(action='DESELECT')
for item in [rig,obj]+lods:item.hide_set(False);item.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(ART/'LuoWei_Rigged.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=False,apply_unit_scale=True,axis_forward='-Z',axis_up='Y',path_mode='STRIP',use_mesh_modifiers=True)
for lod in lods:lod.hide_render=True
for side,sign in [('Left',1),('Right',-1)]:
    bone=rig.pose.bones[side+'UpperArm'];rest=bone.bone.matrix_local.to_quaternion();q=Vector((sign,0,0)).rotation_difference(Vector((sign*.18,0,-1)))
    bone.rotation_mode='QUATERNION';bone.rotation_quaternion=rest.inverted()@q@rest
render(cam,'rig-relaxed-front',(0,-4,.9));render(cam,'rig-relaxed-three-quarter',(2,-3,.9))
report={'bones':len(defs),'fullVertices':len(obj.data.vertices),'fullTriangles':sum(len(p.vertices)-2 for p in obj.data.polygons),'lodTriangles':[sum(len(p.vertices)-2 for p in lod.data.polygons) for lod in lods],'starExcluded':True,'originalAtlasPreserved':True}
(OUT/'rig-report.json').write_text(json.dumps(report,indent=2));print('LUOWEI_RIG_EXPORT',json.dumps(report))
