import bpy,json,os
from pathlib import Path
root=str(Path(__file__).resolve().parent)
bpy.ops.import_scene.gltf(filepath=root+'/Models/RoundedOak_High.glb')
objects=[o for o in bpy.context.selected_objects if o.type=='MESH']
summary={'blender':bpy.app.version_string,'objects':[{'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'dimensions':list(o.dimensions),'materials':[m.name for m in o.data.materials]} for o in objects],'images':[{'name':i.name,'size':list(i.size),'packed':bool(i.packed_file)} for i in bpy.data.images if i.type=='IMAGE']}
with open(root+'/Models/source-inspection.json','w') as f:json.dump(summary,f,indent=2)
for o in bpy.context.scene.objects:
 if o not in objects:o.hide_render=True;o.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=root+'/Models/RoundedOak_source.blend')
print('JRC_SOURCE_INSPECTED '+json.dumps(summary))
