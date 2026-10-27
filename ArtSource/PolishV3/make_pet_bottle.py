import bpy,math,os,json
from pathlib import Path
ROOT=str(Path(__file__).resolve().parents[2]);OUT=ROOT+'/JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Polish';SRC=ROOT+'/ArtSource/PolishV3/Models'
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=8;scene.cycles.device='CPU'
for obj in scene.objects:obj.hide_render=True;obj.hide_set(True)
def smooth(t):t=max(0,min(1,t));return t*t*(3-2*t)
def radius(t):
 if t<.09:return .30+.04*smooth(t/.09)
 if t<.30:return .34+.66*smooth((t-.09)/.21)
 if t>.91:return 1-.22*smooth((t-.91)/.09)
 return 1

def bottle(name,sides,rows,detail):
 vertices=[];uv=[];faces=[]
 for row in range(rows+1):
  t=row/rows;r=radius(t)
  if detail:
   for band in [.34,.39,.84,.89]:r+=.0055*math.exp(-((t-band)/.006)**2)
  for col in range(sides+1):
   a=col/sides*math.tau;vertices.append((r*math.cos(a),r*math.sin(a),t-.5));uv.append((col/sides,t*.90))
 for row in range(rows):
  for col in range(sides):
   a=row*(sides+1)+col;b=a+1;c=a+sides+1;d=c+1;faces.append((a,b,d,c))
 center=len(vertices);vertices.append((0,0,.477));uv.append((.95,.95))
 for col in range(sides):faces.append((rows*(sides+1)+col,rows*(sides+1)+col+1,center))
 mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.uv_layers.new(name='ProductionUV')
 for poly in mesh.polygons:
  poly.use_smooth=True
  for i in poly.loop_indices:mesh.uv_layers.active.data[i].uv=uv[mesh.loops[i].vertex_index]
 obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);return obj
high=bottle('PET_HIGH_moulded',192,128,True);low=bottle('PETBottle',64,36,False)
for obj in [high,low]:obj.hide_render=False;obj.hide_set(False)
mat=bpy.data.materials.new('PET_BakeTarget');mat.use_nodes=True;high.data.materials.append(mat);low.data.materials.append(mat)
image=bpy.data.images.new('PET_Moulding_Normal',width=1024,height=1024,alpha=False);image.colorspace_settings.name='Non-Color';node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;mat.node_tree.nodes.active=node
bpy.ops.object.select_all(action='DESELECT');high.select_set(True);low.select_set(True);bpy.context.view_layer.objects.active=low
scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.015;scene.render.bake.max_ray_distance=.035;scene.render.bake.margin=8
bpy.ops.object.bake(type='NORMAL');image.filepath_raw=OUT+'/PET_Normal.png';image.file_format='PNG';image.save()
high.hide_render=True;high.hide_set(True);bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
bpy.ops.export_scene.fbx(filepath=OUT+'/PETBottle.fbx',use_selection=True,object_types={'MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',bake_space_transform=True,path_mode='STRIP')
image.pack()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=SRC+'/PETBottle_high_low_baked.blend')
with open(SRC+'/pet-bake-report.json','w') as f:json.dump({'highTriangles':sum(len(p.vertices)-2 for p in high.data.polygons),'lowTriangles':sum(len(p.vertices)-2 for p in low.data.polygons),'normalMap':'1024x1024 tangent, selected-to-active, moulded ribs','dimensions':'normalized shell, Unity scales only appearance to catalogue height and radius'},f,indent=2)
print('JRC_PET_READY',flush=True)
