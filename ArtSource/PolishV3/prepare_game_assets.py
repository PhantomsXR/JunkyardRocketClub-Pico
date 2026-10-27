import bpy, math, os, json
import numpy as np
from mathutils import Vector
from pathlib import Path
ROOT=str(Path(__file__).resolve().parents[2])
SRC=ROOT+'/ArtSource/PolishV3/Models'
OUT=ROOT+'/JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Polish'
os.makedirs(OUT+'/Nature',exist_ok=True)
os.makedirs(ROOT+'/ArtSource/PolishV3/Textures',exist_ok=True)
scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=8
scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.075;scene.render.bake.max_ray_distance=.16;scene.render.bake.margin=12
high=bpy.data.objects.get('node_0')
assert high and high.type=='MESH'
world=high.matrix_world.copy();high.parent=None;high.matrix_world=world
bpy.ops.object.select_all(action='DESELECT');high.hide_set(False);high.hide_render=False;high.select_set(True);bpy.context.view_layer.objects.active=high
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
lo=Vector((min(v.co.x for v in high.data.vertices),min(v.co.y for v in high.data.vertices),min(v.co.z for v in high.data.vertices)))
hi=Vector((max(v.co.x for v in high.data.vertices),max(v.co.y for v in high.data.vertices),max(v.co.z for v in high.data.vertices)))
scale=3.0/(hi.z-lo.z)
for v in high.data.vertices:v.co=(v.co-Vector(((lo.x+hi.x)*.5,(lo.y+hi.y)*.5,lo.z)))*scale
high.location=(0,0,0);high.name='RoundedOak_HIGH_50000'
for polygon in high.data.polygons:polygon.use_smooth=True
low=high.copy();low.data=high.data.copy();bpy.context.collection.objects.link(low);low.name='RoundedOak_LOD0'
bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
remesh=low.modifiers.new('Close generation seams','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.026;remesh.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=remesh.name)
smooth=low.modifiers.new('Round organic silhouette','SMOOTH');smooth.factor=.25;smooth.iterations=3;bpy.ops.object.modifier_apply(modifier=smooth.name)
triangles=sum(len(p.vertices)-2 for p in low.data.polygons)
mod=low.modifiers.new('Game mesh 8k triangles','DECIMATE');mod.ratio=min(1,8000/triangles);mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
while low.data.uv_layers:low.data.uv_layers.remove(low.data.uv_layers[0])
uv=low.data.uv_layers.new(name='ProductionUV');uv.active_render=True
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.003,scale_to_bounds=True);bpy.ops.object.mode_set(mode='OBJECT')
mat=bpy.data.materials.new('RoundedOak_Baked_PBR');mat.use_nodes=True;low.data.materials.clear();low.data.materials.append(mat)
textures={}
for name,kind,colorspace in [('Oak_BaseColor','DIFFUSE','sRGB'),('Oak_Normal','NORMAL','Non-Color'),('Oak_Roughness','ROUGHNESS','Non-Color'),('Oak_AO','AO','Non-Color')]:
 image=bpy.data.images.new(name,width=2048,height=2048,alpha=False);image.colorspace_settings.name=colorspace
 node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;mat.node_tree.nodes.active=node
 bpy.ops.object.select_all(action='DESELECT');high.select_set(True);low.select_set(True);bpy.context.view_layer.objects.active=low
 scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True
 bpy.ops.object.bake(type=kind)
 if name=='Oak_BaseColor':
  pixels=np.array(image.pixels[:],dtype=np.float32).reshape((-1,4));green=(pixels[:,1]>pixels[:,0]*.92)&(pixels[:,1]>pixels[:,2]*1.15);pixels[green,0]*=.57;pixels[green,1]*=.86;pixels[green,2]*=.50;image.pixels.foreach_set(pixels.ravel())
 image.filepath_raw=(ROOT+'/ArtSource/PolishV3/Textures/' if name in ['Oak_Roughness','Oak_AO'] else OUT+'/Nature/')+name+'.png';image.file_format='PNG';image.save();textures[name]=image
 print('JRC_BAKED '+name,flush=True)
rough=np.array(textures['Oak_Roughness'].pixels[:],dtype=np.float32).reshape((-1,4));ao=np.array(textures['Oak_AO'].pixels[:],dtype=np.float32).reshape((-1,4));packed=np.zeros_like(rough);packed[:,1]=ao[:,0];packed[:,3]=1-rough[:,0]
image=bpy.data.images.new('Oak_Mask',width=2048,height=2048,alpha=True);image.colorspace_settings.name='Non-Color';image.pixels.foreach_set(packed.ravel());image.filepath_raw=OUT+'/Nature/Oak_Mask.png';image.file_format='PNG';image.save()
bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');color=mat.node_tree.nodes.new('ShaderNodeTexImage');color.image=textures['Oak_BaseColor'];mat.node_tree.links.new(color.outputs['Color'],bsdf.inputs['Base Color'])
normal=mat.node_tree.nodes.new('ShaderNodeTexImage');normal.image=textures['Oak_Normal'];normalmap=mat.node_tree.nodes.new('ShaderNodeNormalMap');mat.node_tree.links.new(normal.outputs['Color'],normalmap.inputs['Color']);mat.node_tree.links.new(normalmap.outputs['Normal'],bsdf.inputs['Normal']);bsdf.inputs['Roughness'].default_value=.72
high.hide_render=True;high.hide_set(True)
counts={}
for index,ratio in [(0,1),(1,.32),(2,.10)]:
 obj=low if index==0 else low.copy()
 if index:obj.data=low.data.copy();bpy.context.collection.objects.link(obj);obj.name='RoundedOak_LOD'+str(index)
 bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
 if index:
  mod=obj.modifiers.new('Distance LOD','DECIMATE');mod.ratio=ratio;mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 counts[obj.name]=sum(len(p.vertices)-2 for p in obj.data.polygons)
 bpy.ops.export_scene.fbx(filepath=OUT+'/Nature/RoundedOak_LOD'+str(index)+'.fbx',use_selection=True,object_types={'MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_mesh_modifiers=True,path_mode='STRIP')
 if index:obj.hide_render=True;obj.hide_set(True)
for texture in textures.values():texture.pack()
image.pack()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=SRC+'/RoundedOak_retopology_baked.blend')
with open(SRC+'/bake-report.json','w') as f:json.dump({'sourceTriangles':50000,'lodTriangles':counts,'textures':'2048 x 2048 base color, tangent normal, roughness, AO, packed metallic/AO/smoothness','normalConvention':'OpenGL tangent, MikkTSpace','bake':'Cycles selected-to-active, diffuse color only, no direct/indirect lighting','blender':bpy.app.version_string},f,indent=2)
print('JRC_ASSETS_READY '+json.dumps(counts),flush=True)
