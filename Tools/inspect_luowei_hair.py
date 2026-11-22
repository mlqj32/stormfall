"""Isolated head/albedo diagnostics, no scene or source asset changes."""
from pathlib import Path
import bpy,json,sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
ROOT=Path('D:/Unity/project/Stormfall')
sys.path.insert(0,str(ROOT/'Tools'))
from luowei_preview import studio
OUT=ROOT/'Validation/LuoWeiImport/HairPatch';OUT.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'SourceAssets/LuoWei/LuoWei_Rigged.blend'))
obj=bpy.data.objects['LuoWei_Body'];rig=bpy.data.objects['LuoWei_Rig']
suffix=''
if '-hairCandidate' in sys.argv:
    suffix='-candidate';candidate=bpy.data.images.load(str(OUT/'candidate.png'))
    for mat in obj.data.materials:
        for node in mat.node_tree.nodes:
            if node.type=='TEX_IMAGE' and node.image and node.image.name.endswith('_0'):node.image=candidate
for o in list(bpy.data.objects):
    if o.type in {'CAMERA','LIGHT'}:bpy.data.objects.remove(o,do_unlink=True)
for o in bpy.data.objects:
    if o.type=='MESH':o.hide_render=o!=obj
cam=studio();center=rig.data.bones['Head'].head_local.z+.07
cam.data.ortho_scale=.62;cam.location=(0,-3,center);cam.rotation_euler=(Vector((0,0,center))-cam.location).to_track_quat('-Z','Y').to_euler()
scene=bpy.context.scene;scene.render.resolution_x=scene.render.resolution_y=640;scene.eevee.taa_render_samples=4
mesh=obj.data;mesh.calc_loop_triangles();triangles=list(mesh.loop_triangles)
tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[t.vertices for t in triangles],all_triangles=True)
samples=[]
for px,py in [(214,242),(213,265),(212,290),(220,320),(228,342),(225,270),(232,300),(208,280),(242,280)]:
    x=(px/640-.5)*.62;z=center+(.5-py/640)*.62
    hit,normal,index,distance=tree.ray_cast(Vector((x,-3,z)),Vector((0,1,0)))
    if hit is None:continue
    tri=triangles[index];points=[mesh.vertices[i].co for i in tri.vertices];uvs=[Vector((*mesh.uv_layers.active.data[i].uv,0)) for i in tri.loops]
    uv=barycentric_transform(hit,*points,*uvs)
    samples.append(dict(pixel=[px,py],hit=list(hit),uv=list(uv),component=[mesh.attributes['source_component'].data[i].value for i in tri.vertices],face=tri.polygon_index))
(OUT/'surface-samples.json').write_text(json.dumps(samples,indent=2))
scene.render.filepath=str(OUT/('head-lit'+suffix+'.png'));bpy.ops.render.render(write_still=True)
for mat in obj.data.materials:
    nodes=mat.node_tree.nodes;out=next(n for n in nodes if n.type=='OUTPUT_MATERIAL')
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED');color=bs.inputs['Base Color']
    emission=nodes.new('ShaderNodeEmission')
    if color.links:mat.node_tree.links.new(color.links[0].from_socket,emission.inputs[0])
    else:emission.inputs[0].default_value=color.default_value
    mat.node_tree.links.new(emission.outputs[0],out.inputs['Surface'])
scene.render.filepath=str(OUT/('head-albedo'+suffix+'.png'));bpy.ops.render.render(write_still=True)
(OUT/'camera.json').write_text(json.dumps({'centerZ':center,'ortho':.62,'resolution':640}))
print('HEAD_DIAGNOSTIC_DONE',center)
