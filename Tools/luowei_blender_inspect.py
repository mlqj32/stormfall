import bpy,json
from pathlib import Path
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='D:/Unity/project/Stormfall/SourceAssets/LuoWei/Original/LuoWei_Source.fbx', use_image_search=False)
root=Path('D:/Unity/project/Stormfall/Validation/LuoWeiImport')
rows=[]
for obj in bpy.context.scene.objects:
    rows.append({'name':obj.name,'type':obj.type,'location':list(obj.location),'rotation':list(obj.rotation_euler),'scale':list(obj.scale),'bounds':[list(obj.matrix_world@Vector(v)) for v in obj.bound_box]})
    if obj.type=='MESH':
        bpy.context.view_layer.objects.active=obj;obj.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        rows[-1]['localBounds']=[list(v) for v in obj.bound_box]
(root/'blender-inspection.json').write_text(json.dumps(rows,indent=2))
print(json.dumps(rows))
for img in bpy.data.images:print('IMAGE',img.name,list(img.size),img.filepath)

