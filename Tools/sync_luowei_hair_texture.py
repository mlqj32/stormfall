"""Sync the repaired external atlas into the sole editable Blender derivative."""
import bpy
from pathlib import Path
ROOT=Path('D:/Unity/project/Stormfall')
project=ROOT/'SourceAssets/LuoWei/LuoWei_Rigged.blend'
bpy.ops.wm.open_mainfile(filepath=str(project))
changed=0
for image in bpy.data.images:
    if image.name.endswith('_0'):
        if image.packed_file:image.unpack(method='REMOVE')
        image.filepath_raw=str(ROOT/'Assets/Art/LuoWei/LuoWei_Color.png')
        image.reload();image.pack();changed+=1
assert changed==1,changed
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(project))
print('HAIR_ATLAS_SYNC_PASS originalFbxUntouched=true')
