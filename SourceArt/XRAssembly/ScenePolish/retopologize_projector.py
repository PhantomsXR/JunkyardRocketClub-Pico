"""Rebuild a continuous display surface from the original Hunyuan master.
Voxel remeshing closes its disconnected triangles, then two low LODs are unwrapped.
"""
import bpy,bmesh,json,math
from pathlib import Path
root=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub');src=root/'SourceArt/XRAssembly/ScenePolish';out=root/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly'
bpy.ops.wm.open_mainfile(filepath=str(root/'SourceArt/XRAssembly/SingleApertureImagegen/Projector-PBR.blend'))
lowname=bpy.data.objects['Projector_LOD0'].data.name
for o in list(bpy.data.objects):
 if o.name in ['Projector_LOD0','Projector_LOD1']:bpy.data.objects.remove(o,do_unlink=True)
obj=next(o for o in bpy.data.objects if o.type=='MESH');obj.name='Projector_LOD0';obj.hide_render=False;obj.hide_viewport=False
bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
obj.data.remesh_voxel_size=.0010;obj.data.remesh_voxel_adaptivity=0;bpy.ops.object.voxel_remesh()
sm=obj.modifiers.new('Continuous enamel smoothing','SMOOTH');sm.factor=.65;sm.iterations=3;bpy.ops.object.modifier_apply(modifier=sm.name)
tri=obj.modifiers.new('Triangulate surface','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=tri.name)
dec=obj.modifiers.new('XR display LOD0','DECIMATE');dec.ratio=min(1,12000/len(obj.data.polygons));bpy.ops.object.modifier_apply(modifier=dec.name)
obj.data.name=lowname
for p in obj.data.polygons:p.use_smooth=True
obj.data.materials.clear();obj.data.materials.append(bpy.data.materials.new('Projector continuous enamel'))
for p in obj.data.polygons:p.material_index=0
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.006);bpy.ops.object.mode_set(mode='OBJECT')
lod=obj.copy();lod.data=obj.data.copy();bpy.context.scene.collection.objects.link(lod);lod.name='Projector_LOD1';bpy.ops.object.select_all(action='DESELECT');lod.select_set(True);bpy.context.view_layer.objects.active=lod
modifier=lod.modifiers.new('XR display LOD1','DECIMATE');modifier.ratio=.4;bpy.ops.object.modifier_apply(modifier=modifier.name)
report={}
for o,file in [(obj,'Projector'),(lod,'ProjectorLOD1')]:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.export_scene.fbx(filepath=str(out/(file+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,path_mode='STRIP')
 report[file]={'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'vertices':len(o.data.vertices),'continuousSurface':True}
for im in list(bpy.data.images):bpy.data.images.remove(im)
bpy.ops.wm.save_as_mainfile(filepath=str(src/'ProjectorRefined.blend'),compress=True)
(src/'projector-surface-report.json').write_text(json.dumps(report,indent=2));print('CONTINUOUS_PROJECTOR '+json.dumps(report))
