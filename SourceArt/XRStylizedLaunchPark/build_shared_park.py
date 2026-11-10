"""Four-shore cartoon arena, using the user's shared-lake reference composition.
No table/room. Uses the existing reusable Kenney parser and shared palette helpers.
"""
import ast
from pathlib import Path
p=Path(__file__).with_name('build_park.py');code=p.read_text();exec(code[:code.index('def outline')])
for node in ast.parse(code).body:
 if isinstance(node,ast.FunctionDef) and node.name in ['nature','ribbon','ring']:exec(ast.get_source_segment(code,node))
# One consistent warm, less saturated palette.
colors.update({'Meadow':(.43,.59,.39),'MeadowLight':(.60,.71,.47),'Mint':(.32,.56,.46),'Forest':(.20,.40,.35)})
for name,c in colors.items():mats[name].diffuse_color=(*c,1);mats[name].node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*c,1)
n=128;cx=cy=0

def outer(a):return (.59*math.cos(a)*(1+.026*math.sin(5*a)),.475*math.sin(a)*(1+.022*math.cos(7*a)))
def edge(a):return (.315*math.cos(a)*(1+.035*math.sin(3*a)),.238*math.sin(a)*(1+.035*math.cos(5*a)))
# No vertical soil/plinth walls: Unity supplies a low sloped, alpha-feathered
# meadow apron that descends from this surface to the real tabletop plane.
v=[(*outer(i*math.tau/n),.028) for i in range(n)]+[(edge(i*math.tau/n)[0]*1.07,edge(i*math.tau/n)[1]*1.07,.028) for i in range(n)]
mesh('Continuous shore with open central lake',v,[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],'Meadow',True)
v=[(edge(i*math.tau/n)[0]*r,edge(i*math.tau/n)[1]*r,z) for r,z in [(1.12,.030),(1.05,.032),(1,.027)] for i in range(n)]
mesh('Sandy lakeshore',v,[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(2) for i in range(n)],'Sand',True)
v=[(0,0,.029)]+[(*edge(i*math.tau/n),.029) for i in range(n)];water=mesh('Pond water',v,[(0,i+1,(i+1)%n+1) for i in range(n)],'Teal');parts.remove(water)
uv=water.data.uv_layers.new(name='Pond shoreline')
for poly in water.data.polygons:
 for li in poly.loop_indices:
  index=water.data.loops[li].vertex_index;a=(index-1)*math.tau/n;uv.data[li].uv=(.5,.5) if index==0 else (.5+.5*math.cos(a),.5+.5*math.sin(a))
# A continuous perimeter footpath links the four shore pads.
ribbon('Shared lakeside walking loop',[(.405*math.cos(i*math.tau/32),.315*math.sin(i*math.tau/32)) for i in range(33)],.025,'Sand',.034)
pads=[(0,-.355),(.435,0),(0,.355),(-.435,0)];pad_roles=['Coral','Teal','Butter','Mint']
pad_objects=[]
for index,(x,y) in enumerate(pads):
 start=len(parts)
 stone('Low launch shore '+str(index),(x,y,.032),(.106,.096,.024),'MeadowLight',2)
 cyl('Launch footing '+str(index),(x,y,.053),.087,.026,'Stone',64);cyl('Warm enamel plinth '+str(index),(x,y,.070),.084,.009,'Cream',64)
 cyl('Inset pad '+str(index),(x,y,.077),.076,.005,'Cream',64)
 ring('Seat colour perimeter '+str(index),x,y,.080,.074,.003,pad_roles[index]);ring('Pad inner ink ring '+str(index),x,y,.080,.061,.001,'Ink')
 a=index*math.pi/2;ca,sa=math.cos(a),math.sin(a)
 for j in range(12):
  b=j*math.tau/12;o=box('Launch rim division',(x+math.cos(b)*.082,y+math.sin(b)*.082,.077),(.006,.0025,.002),pad_roles[index],.0005);o.rotation_euler.z=b
 # Orient every pad's number to its own seated player.
 bpy.ops.object.text_add(location=(x-.010*sa,y+.010*ca,.0808));text=bpy.context.object;text.name='Launch seat '+str(index+1);text.data.body=str(index+1);text.data.align_x='CENTER';text.data.align_y='CENTER';text.data.size=.047;text.data.extrude=.0003;text.rotation_euler.z=a;bpy.ops.object.convert(target='MESH');add(bpy.context.object,'Launch number '+str(index+1),'Ink')
 # A restrained rocket silhouette on each pad.
 local=[(-.005,-.009),(.005,-.009),(.005,.008),(0,.016),(-.005,.008)]
 verts=[(x+u*ca-(v-.029)*sa,y+u*sa+(v-.029)*ca,.081) for u,v in local];mesh('Pad rocket stencil',verts,[(0,1,2,3,4)],'Ink')
 pad_objects.append(parts[start:])
# Export one reusable blank pad. Actual roster labels are authored by Unity;
# no four-seat geometry or numbers remain baked into the shared landscape.
module=[]
for original in pad_objects[0]:
 if original.name.startswith(('Launch number','Pad rocket stencil')):continue
 obj=original.copy();obj.data=original.data.copy();bpy.context.collection.objects.link(obj);obj.location.y+=.355;module.append(obj)
module_names=[o.name for o in module]
for role in colors:
 members=[bpy.data.objects[name] for name in module_names if name in bpy.data.objects and bpy.data.objects[name].data.materials[0]==mats[role]]
 if not members:continue
 bpy.ops.object.select_all(action='DESELECT')
 for obj in members:obj.select_set(True)
 bpy.context.view_layer.objects.active=members[0];bpy.ops.object.join();members[0].name='Pad · '+role
module=[o for o in bpy.context.scene.objects if o.name.startswith('Pad · ')]
bpy.ops.object.select_all(action='DESELECT')
for obj in module:obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(O/'PadModule.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,path_mode='STRIP',add_leaf_bones=False)
for obj in module:bpy.data.objects.remove(obj,do_unlink=True)
for group in pad_objects:
 for obj in group:parts.remove(obj);bpy.data.objects.remove(obj,do_unlink=True)
# Club hut is deliberately off the main player/flight axes, in the NE corner.
hx,hy=.285,.292
hut=code[code.index('# A purpose-built club hut'):code.index('# Timber jetty, small rowing boat')]
hut=hut.replace('hx,hy=-.31,.16','hx,hy=.285,.292');exec(hut)
# Deck reaches the water, with a small boat near its shore.
for i in range(10):box('Club waterside deck',(.18+i*.016,.184,.052),(.015,.105,.006),'Cedar',.001)
for x in [.185,.32]:
 for y in [.14,.23]:beam('Deck rounded post',(x,y,.026),(x,y,.077),.005,'Bark');cyl('Deck post cap',(x,y,.078),.0035,.002,'Cream',12)
# Bunting and warm festoon bulbs. These emissive ornaments add no realtime point lights.
for i in range(8):
 x=.18+i*.028;z=.188-.018*math.sin(i/7*math.pi)
 if i:beam('Festoon cord',(x-.028,.206,.188-.018*math.sin((i-1)/7*math.pi)),(x,.206,z),.0009,'Bark')
 stone('Warm festoon bulb',(x,.206,z-.003),(.003,.003,.004),'Glass',1)
 mesh('Pennant flag',[(x-.008,.208,z-.008),(x+.008,.208,z-.008),(x,.208,z-.025)],[(0,1,2)],'Coral' if i%2==0 else 'Cream')
# Lamp posts are geometry + emission, not a cluster of realtime lights.
for x,y in [(-.30,-.30),(.30,-.30),(.41,.16),(-.41,.16),(-.12,.39),(.15,-.39)]:
 cyl('Lamp stone foot',(x,y,.036),.007,.009,'Stone',16);beam('Lamp teal post',(x,y,.04),(x,y,.092),.003,'Teal');cyl('Warm lantern',(x,y,.095),.004,.010,'Glass',12);cyl('Lantern cap',(x,y,.102),.006,.004,'Teal',16)
# Grouped rocks, reeds and flowers leave direct sight lines open from every seat.
for i in range(38):
 a=i*2.39996;x,y=edge(a);r=random.uniform(1.04,1.11);scale=random.uniform(.008,.018)
 if x>.16 and y>.10:continue
 stone('Lakeshore rounded rock',(x*r,y*r,.034),(scale,scale*.72,scale*.7),'Stone',1)
# Trees and bushes are now separate licensed Stylized Tree Pack prefabs in Unity.
# Keep the ground export free of duplicate baked foliage.
# Grass blades are generated once by XRMeadowField and animated on the GPU.
for x,y in [(-.40,-.24),(-.38,-.22),(.43,-.20),(.40,-.22),(-.27,.32),(-.29,.34),(.10,-.39)]:nature('flower_yellowA',(x,y,.034),.023,'Mint',random.uniform(0,6.2))
# Boat sits below the deck. Hull is open, with two cream benches.
x,y=.175,.112;bn=32;v=[]
for z,rx,ry in [(.032,.039,.014),(.038,.043,.018),(.040,.038,.014)]:
 for i in range(bn):a=i*math.tau/bn;v.append((x+math.cos(a)*rx,y+math.sin(a)*ry,z))
mesh('Coral open rowboat',v,[(j*bn+i,j*bn+(i+1)%bn,(j+1)*bn+(i+1)%bn,(j+1)*bn+i) for j in range(2) for i in range(bn)],'Coral',True)
stone('Rowboat interior',(x,y,.035),(.036,.012,.0015),'Bark',2)
for dx in [-.015,.015]:box('Boat seat',(x+dx,y,.039),(.005,.026,.003),'Cream',.0007)
# Dynamic props are exported separately and driven with one low-frequency wind phase.
dynamics=[]
def dynamic(name,objects,pivot):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.select_set(True);parts.remove(o)
 bpy.context.view_layer.objects.active=objects[0]
 if len(objects)>1:bpy.ops.object.join()
 o=bpy.context.object;o.name=name;bpy.context.scene.cursor.location=pivot;bpy.ops.object.origin_set(type='ORIGIN_CURSOR');dynamics.append(o)
for index,(x,y) in enumerate([(.36,.195),(-.36,.20)]):
 beam('Windsock post',(x,y,.036),(x,y,.142),.003,'Cream');objects=[]
 for i in range(5):o=cyl('Wind fabric',(x-.012-i*.010,y,.142),.007-i*.0008,.011,'Coral' if i%2==0 else 'Cream',12);o.rotation_euler.y=math.pi/2;objects.append(o)
 dynamic('WindSock_'+str(index),objects,(x,y,.142))
# Add a simple water-surface lily group and a subtle animated boat motion anchor.
# Export, AO, provenance and editable source use the same reviewed pipeline.
# Shared export excludes dynamic props from the solids combination and emits a separate model.
rest=code[code.index('# Combine by finish.'):]
rest=rest.replace("if o.name not in bpy.data.objects:continue","if o.name not in bpy.data.objects:continue")
rest=rest.replace("o.type=='MESH' and o!=water","o.type=='MESH' and o!=water and o not in dynamics")
rest=rest.replace("PAD[0],PAD[2],PAD[1]","0,.081,-.355")
rest=rest.replace("'launchAnchor':[0,.081,-.355]","'launchAnchor':[0,.081,-.355],'launchPads':[[x,.081,y] for x,y in pads]")
# Give dynamic geometry its own FBX before the common report/source save.
marker="solids=[o for o in bpy.context.scene.objects if o.type=='MESH' and o!=water and o not in dynamics]\nreport="
insert="""bpy.ops.object.select_all(action='DESELECT')
for o in dynamics:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(O/'WindProps.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,path_mode='STRIP',add_leaf_bones=False)
"""
rest=rest.replace(marker,insert+marker)
exec(rest)
report.update({'padModule':'PadModule.fbx','rosterDriven':True,'grass':'Unity prebuilt blade mesh plus Interactive Meadow vertex shader','edge':'Unity-generated sloped alpha-feather apron; no extruded soil walls'})
(S/'asset-report.json').write_text(json.dumps(report,indent=2))
