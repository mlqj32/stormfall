"""Small single-character Blender preview; no game/world or path-tracing stress run."""
import bpy,math,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/Unity/project/Stormfall')
OUT=ROOT/'Validation/LuoWeiImport'

def studio():
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE_NEXT'
    scene.eevee.taa_render_samples=16
    scene.render.resolution_x=768;scene.render.resolution_y=1024;scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.20,.23,.28,1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value=.7
    scene.view_settings.view_transform='Standard'
    for loc,power,size in [((2,-3,4),180,4),((-2,-1,2),100,3),((0,2,3),160,3)]:
        d=bpy.data.lights.new('Softbox','AREA');d.energy=power;d.shape='DISK';d.size=size
        o=bpy.data.objects.new('Softbox',d);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.objects.new('PreviewCamera',bpy.data.cameras.new('PreviewCamera'));scene.collection.objects.link(cam);scene.camera=cam
    cam.data.type='ORTHO';cam.data.ortho_scale=2.12
    return cam

def render(cam,name,loc,target=(0,0,.88)):
    cam.location=loc;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    bpy.context.scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT/'SourceAssets/LuoWei/Original/LuoWei_Source.fbx'),use_image_search=False)
    obj=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    obj.rotation_euler=(0,0,0);obj.scale=(1,1,1)
    for v in obj.data.vertices:
        x,y,z=v.co;v.co=((y+.04)*1.72,-(x-.065)*1.72,(z+.49975586)*1.72)
    for p in obj.data.polygons:p.use_smooth=True
    for mat in obj.data.materials:
        bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        for inputname,val in [('Metallic',0),('Roughness',.8)]:
            for link in list(bs.inputs[inputname].links):mat.node_tree.links.remove(link)
            bs.inputs[inputname].default_value=val
        for link in list(bs.inputs['Normal'].links):mat.node_tree.links.remove(link)
    cam=studio();render(cam,'source-front',(0,-4,.9));render(cam,'source-three-quarter',(2,-3,.9));render(cam,'source-back',(0,4,.9))
