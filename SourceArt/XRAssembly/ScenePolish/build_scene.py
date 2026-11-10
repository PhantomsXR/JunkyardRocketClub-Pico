"""Deterministic, metre-authored Unity set dressing. Blender 5.2, no external downloads."""
import bpy, math, random, json
from pathlib import Path
from mathutils import Vector
random.seed(42)
ROOT=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub')
OUT=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly'
SRC=ROOT/'SourceArt/XRAssembly/ScenePolish'
bpy.ops.wm.read_factory_settings(use_empty=True)
roles={}
for name,color,metal,rough in [
 ('Oak',(.42,.24,.115),0,.38),('EdgeWood',(.20,.105,.05),0,.4),('TealEnamel',(.022,.14,.13),.45,.30),
 ('Brass',(.59,.40,.17),.8,.28),('Sand',(.50,.40,.25),0,.9),('Moss',(.18,.25,.085),0,.94),
 ('PineDark',(.035,.105,.065),0,.9),('PineLight',(.09,.19,.10),0,.83),('Stone',(.29,.30,.25),0,.9),
 ('Cedar',(.42,.21,.085),0,.65),('Roof',(.16,.19,.17),.25,.58),('Ivory',(.75,.70,.51),0,.42),
 ('WarmGlass',(1,.50,.13),0,.3),('Ink',(.025,.045,.043),.2,.46),('Panel',(.20,.14,.085),0,.72)]:
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 roles[name]=m

def finish(o,name,mat):
 o.name=name;o.data.materials.append(roles[mat]);return o

def box(name,p,s,mat,bevel=0):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  m=o.modifiers.new('Machined edge','BEVEL');m.width=bevel;m.segments=3
  bpy.ops.object.modifier_apply(modifier=m.name)
  m=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');bpy.ops.object.modifier_apply(modifier=m.name)
 return finish(o,name,mat)

def cyl(name,p,r,depth,mat,n=32):
 bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=depth,location=p);o=bpy.context.object
 for f in o.data.polygons:f.use_smooth=abs(f.normal.z)<.8
 return finish(o,name,mat)

def ellipsoid(name,p,s,mat,sub=1):
 bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=p);o=bpy.context.object;o.scale=s
 for f in o.data.polygons:f.use_smooth=True
 return finish(o,name,mat)

def ring(name,rx,ry,z,width,mat,center=(0,0)):
 n=128;v=[];f=[]
 for r in [0,1]:
  for i in range(n):
   a=i*math.tau/n;v.append((center[0]+(rx-width*r)*math.cos(a),center[1]+(ry-width*r)*math.sin(a),z))
 for i in range(n):j=(i+1)%n;f.append((i,j,n+j,n+i))
 me=bpy.data.meshes.new(name);me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);return finish(o,name,mat)

def beam(name,a,b,width,mat):
 a,b=Vector(a),Vector(b);o=box(name,(a+b)*.5,(width,width,(b-a).length),mat, width*.12);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o

def export(name):
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
 # Static draw calls are bounded by finish; all objects share an identity root.
 for role in roles:
  members=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.data.materials and o.data.materials[0].name==role]
  if not members:continue
  bpy.ops.object.select_all(action='DESELECT')
  for o in members:o.select_set(True)
  bpy.context.view_layer.objects.active=members[0];bpy.ops.object.join();o=bpy.context.object;o.name=role
  bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 bpy.ops.object.select_all(action='SELECT')
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,path_mode='STRIP',add_leaf_bones=False)
 tris=sum(len(p.vertices)-2 for o in bpy.context.scene.objects if o.type=='MESH' for p in o.data.polygons)
 report[name]={'triangles':tris,'materialMeshes':len([o for o in bpy.context.scene.objects if o.type=='MESH'])}
 for o in list(bpy.context.scene.objects):bpy.data.objects.remove(o,do_unlink=True)

report={}
# A warm walnut/oak desk with an inset brass pinstripe and enamel skirt.
box('Solid oak cap',(0,.45,1.009),(1.28,1.20,.066),'Oak',.055)
box('Inset enamel apron',(0,.45,.958),(1.22,1.14,.070),'TealEnamel',.04)
box('Thin brass reveal',(0,.45,.995),(1.265,1.185,.009),'Brass',.05)
# Cap sits above the reveal, preserving the established 1.0425 m surface.
box('Oak upper face',(0,.45,1.021),(1.28,1.20,.043),'Oak',.05)
for x in [-.50,.50]:
 for y in [.04,.92]:
  box('Tapered inset leg',(x,y,.49),(.055,.055,.94),'TealEnamel',.008)
  box('Brass foot',(x,y,.032),(.057,.057,.05),'Brass',.008)
# Tool bay detail and a discreet plate, clear of interaction targets.
box('Nameplate brass',(-.28,-.146,1.043),(.29,.056,.004),'Brass',.007)
box('Plate ivory inset',(-.28,-.146,1.046),(.276,.045,.003),'Ivory',.005)
export('RefinedWorktable')

# Local miniature coordinates, z is elevation, +y points to the far shore.
tray=cyl('Landscape plinth',(0,0,-.009),1,.035,'EdgeWood',128);tray.scale=(.59,.345,1)
ring('Bronze landscape rim',.584,.339,.010,.005,'Brass')
n=160;v=[];faces=[]
for j in range(7):
 q=j/6
 for i in range(n):
  a=i*math.tau/n
  wave=1+.035*math.sin(a*7)+.020*math.cos(a*11)
  rx=(.432+q*.143)*wave;ry=(.226+q*.103)*wave
  h=.018+math.sin(q*math.pi*.8)*(.028+.014*math.sin(a*3)**2)+.006*math.sin(a*9)*q
  v.append((math.cos(a)*rx,math.sin(a)*ry,h))
for j in range(6):
 for i in range(n):a=j*n+i;b=j*n+(i+1)%n;faces.append((a,a+n,b+n,b))
me=bpy.data.meshes.new('Sculpted banks');me.from_pydata(v,[],faces);me.update();o=bpy.data.objects.new('Sculpted banks',me);bpy.context.collection.objects.link(o);o.data.materials.append(roles['Sand']);o.data.materials.append(roles['Moss'])
for p in me.polygons:p.use_smooth=True;p.material_index=0 if p.index<n*2 else 1
# Join by first finish would lose the second material unless kept as a separate material mesh.
# This mesh retains both its material indices during join/export.
# Landing peninsula, smooth and low, rather than a raised cylinder.
ellipsoid('Launch peninsula',(.29,.17,.030),(.137,.105,.042),'Moss',3)
pad=cyl('Concrete launch footing',(.29,.17,.072),.079,.012,'Stone',64)
cyl('Teal launch surface',(.29,.17,.080),.070,.005,'TealEnamel',64)
ring('Launch brass inlay',.061,.061,.083,.0015,'Brass',(.29,.17))
for j in range(12):
 a=j*math.tau/12
 o=box('Pad radial division',(.29+math.cos(a)*.072,.17+math.sin(a)*.072,.079),(.008,.0015,.0015),'Ivory',.0002);o.rotation_euler.z=a
# Shore boulders: uneven smooth silhouettes, multiple mineral sizes, no regular sphere necklace.
for i in range(85):
 a=i*2.399963;rad=random.uniform(.98,1.10)
 x=math.cos(a)*.449*rad;y=math.sin(a)*.241*rad
 if x>.17 and y>.09:continue
 s=random.uniform(.009,.027);o=ellipsoid('Rounded granite',(x,y,.020+s*.2),(s*1.3,s,s*.72),'Stone',2);o.rotation_euler=(random.random(),random.random(),a)
# Pines have irregular branch skirts and separated foliage lobes.
def pine(x,y,h):
 cyl('Pine trunk',(x,y,.042+h*.30),h*.022,h*.6,'Cedar',8)
 vertices=[];faces=[]
 for j in range(6):
  z=.042+h*(.25+j*.116);radius=h*(.235-j*.027)
  base=len(vertices);n=11
  vertices.append((x,y,z+h*.27))
  for k in range(n):
   a=k*math.tau/n+j*.67;r=radius*random.uniform(.84,1.14)
   vertices.append((x+math.cos(a)*r,y+math.sin(a)*r,z+random.uniform(-.012,.008)*h))
  vertices.append((x,y,z+h*.045))
  for k in range(n):
   faces.append((base,base+1+k,base+1+(k+1)%n));faces.append((base+n+1,base+1+(k+1)%n,base+1+k))
 me=bpy.data.meshes.new('Irregular spruce branch skirts');me.from_pydata(vertices,[],faces);me.update();o=bpy.data.objects.new('Spruce foliage',me);bpy.context.collection.objects.link(o);finish(o,'Spruce foliage','PineDark');o.data.materials.append(roles['PineLight'])
 for f in me.polygons:f.use_smooth=True;f.material_index=1 if random.random()<.3 else 0

for i in range(34):
 a=i*2.399963;x=math.cos(a)*random.uniform(.505,.555);y=math.sin(a)*random.uniform(.281,.307)
 if x<-.24 and y<-.055 or x>.16 and y>.08:continue
 pine(x,y,random.uniform(.065,.145))
# Tufts and moss pebbles on the bank; sparse enough to keep the launch reference legible.
for i in range(130):
 a=random.uniform(0,math.tau);x=math.cos(a)*random.uniform(.477,.565);y=math.sin(a)*random.uniform(.269,.310)
 if x<-.26 and y<-.02 or x>.17 and y>.1:continue
 ellipsoid('Moss cushion',(x,y,.046),(.008,.006,.006),'Moss',1)
 for k in range(2):
  beam('Bank sedge',(x,y,.048),(x+random.uniform(-.004,.004),y+random.uniform(-.004,.004),.057+random.random()*.008),.0011,'PineLight')
# Cedar boathouse, 20 cm wide. Real roof slope, lap boards, door, panes and small porch.
cx,cy=-.365,-.14
box('Cabin foundation',(cx,cy,.049),(.205,.130,.020),'Stone',.005)
box('Cabin walls',(cx,cy,.100),(.190,.115,.095),'Cedar',.003)
for j in range(9):
 z=.061+j*.010
 box('Front lap siding',(cx,cy-.059,z),(.19,.003,.0025),'Oak',.0005)
for sx in [-1,1]:
 for sy in [-1,1]:box('Cabin corner trim',(cx+sx*.094,cy+sy*.057,.102),(.006,.006,.10),'Ivory',.001)
# Two sloping roof planes, aligned with the cabin long axis.
for side in [-1,1]:
 o=box('Standing seam roof',(cx,cy+side*.037,.164),(.221,.088,.006),'Roof',.002);o.rotation_euler.x=side*math.radians(-32)
 for j in range(12):
  x=cx-.103+j*.0185
  beam('Roof raised seam',(x,cy,.187),(x,cy+side*.074,.141),.0014,'Brass')
box('Door recess',(cx+.037,cy-.060,.091),(.035,.004,.061),'Ink',.001)
box('Door cedar panel',(cx+.037,cy-.063,.091),(.030,.003,.056),'TealEnamel',.001)
ellipsoid('Door knob',(cx+.046,cy-.066,.090),(.002,.002,.002),'Brass',1)
for x in [cx-.052,cx+.066]:
 box('Window frame',(x,cy-.062,.117),(.036,.006,.033),'Ivory',.001)
 box('Amber window',(x,cy-.066,.117),(.029,.003,.026),'WarmGlass',.0005)
 box('Window mullion',(x,cy-.069,.117),(.002,.002,.026),'Cedar')
 box('Window crossbar',(x,cy-.069,.117),(.029,.002,.002),'Cedar')
box('Porch deck',(cx,cy-.092,.054),(.218,.060,.010),'Oak',.002)
for j in range(15):box('Porch board seam',(cx-.102+j*.014,cy-.092,.060),(.001,.056,.001),'EdgeWood')
for x in [cx-.097,cx+.097]:beam('Porch support',(x,cy-.112,.060),(x,cy-.112,.141),.005,'Cedar')
for j in range(10):box('Dock board',(-.23+j*.010,-.15,.040),(.009,.054,.006),'Oak',.0006)
for x in [-.235,-.135]:
 for y in [-.178,-.122]:cyl('Dock piling',(x,y,.032),.0035,.044,'Cedar',8)
# Small weather vane/launch pennant.
cyl('Pennant pole',(.37,.20,.125),.0015,.098,'Brass',10)
me=bpy.data.meshes.new('Launch pennant');me.from_pydata([(.37,.20,.174),(.402,.20,.166),(.37,.20,.157)],[],[(0,1,2)]);me.update();o=bpy.data.objects.new('Launch pennant',me);bpy.context.collection.objects.link(o);finish(o,'Launch pennant','Ivory')
export('RefinedLakeside')

# Workshop enclosure. Window openings are geometry, not a flat background painting.
for j in range(19):box('Floor plank',(-2.2+j*.24,.35,-.035),(.237,4.6,.06),'Oak',.004)
# Back wall has a broad window from x=-1.55 to +1.55, elevations 1.0 to 2.15.
box('Rear lower panel',(0,2.28,.48),(4.5,.09,.96),'Panel',.01)
box('Rear header',(0,2.28,2.43),(4.5,.09,.55),'Panel',.01)
for x in [-1.92,1.92]:box('Rear pier',(x,2.28,1.56),(.66,.09,1.24),'Panel',.01)
for x in [-1.58,0,1.58]:box('Window vertical frame',(x,2.22,1.59),(.065,.10,1.20),'Cedar',.006)
for z in [1.0,2.17]:box('Window horizontal frame',(0,2.22,z),(3.23,.10,.07),'Cedar',.006)
box('Window sill',(0,2.17,.96),(3.38,.25,.06),'Oak',.01)
for x in [-2.15,2.15]:
 box('Corner beam',(x,2.2,1.38),(.13,.13,2.76),'Cedar',.01)
 box('Side wainscot',(x,.35,.48),(.10,3.8,.96),'Panel',.008)
 box('Side rail',(x,.35,.99),(.14,3.8,.055),'Oak',.008)
 box('Side top beam',(x,.35,2.58),(.15,3.8,.17),'Cedar',.012)
for x in [-1.8,-1.2,-.6,0,.6,1.2,1.8]:box('Wall battens',(x,2.213,.47),(.023,.025,.91),'Cedar',.003)
# Modest ceiling rafters, no hanging props above the interaction/flight volume.
for y in [-1.3,.3,1.9]:box('Ceiling rafter',(0,y,2.70),(4.4,.13,.16),'Cedar',.01)
# Ground plane closes the garden view beneath the trees.
box('Garden beyond windows',(0,7,-.08),(18,12,.12),'Moss',.01)
# Windows look onto volumetric evergreen silhouettes beyond the room.
for i in range(11):
 x=-4.0+i*.80;y=7.0+random.uniform(-.6,.6);h=random.uniform(1.5,2.7)
 pine(x,y,h)
# Decorative shelf, closed boxes, a small lamp outside hand reach.
box('Rear shelf',(1.20,2.04,1.05),(.65,.31,.045),'Oak',.008)
for i in range(3):box('Shelf crate',(.99+i*.18,2.06,1.16),(.14,.16,.18),'Cedar',.007)
export('RefinedWorkshopRoom')
(SRC/'asset-report.json').write_text(json.dumps(report,indent=2))
# Keep all exported source meshes in one editable blend for further art passes.
for name in report:bpy.ops.import_scene.fbx(filepath=str(OUT/(name+'.fbx')))
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'ScenePolish.blend'))
print('SCENE_POLISH_COMPLETE '+json.dumps(report))
