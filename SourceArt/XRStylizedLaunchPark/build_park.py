"""Art-directed miniature launch park. Blender Z-up metres, +Y = far shore.
Kenney Nature Kit meshes are read from the project's original ASCII FBX geometry;
only positions, polygon indices and material assignments are imported, then restyled.
Exports one mesh per shared finish, never runtime primitives or decorative colliders.
"""
import bpy, math, random, re, json, hashlib
from pathlib import Path
from mathutils import Vector
R=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub')
S=R/'SourceArt/XRStylizedLaunchPark'
O=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRLaunchPark'
N=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/ThirdParty/Kenney/nature'
O.mkdir(parents=True,exist_ok=True);S.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);random.seed(371)
# Deliberate shared palette: sage/mint foliage, sand, teal enamel, warm clay.
colors={
 'Meadow':(.47,.68,.38),'MeadowLight':(.61,.77,.46),'MeadowShade':(.34,.53,.35),
 'Mint':(.32,.64,.49),'Forest':(.20,.43,.38),'Butter':(.85,.76,.38),
 'Sand':(.84,.75,.56),'Clay':(.62,.43,.29),'Soil':(.41,.34,.28),
 'Stone':(.70,.74,.66),'Bark':(.43,.29,.20),'Cedar':(.73,.47,.29),
 'Cream':(.94,.88,.73),'Teal':(.13,.40,.40),'Coral':(.94,.39,.22),
 'Glass':(.96,.69,.32),'Ink':(.13,.24,.26)}
mats={}
for name,c in colors.items():
 m=bpy.data.materials.new(name);m.diffuse_color=(*c,1);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=.65
 mats[name]=m
parts=[];source_files=set()
def add(o,name,mat,smooth=False):
 o.name=name;o.data.materials.clear();o.data.materials.append(mats[mat])
 for f in o.data.polygons:f.use_smooth=smooth
 parts.append(o);return o

def mesh(name,v,f,mat,smooth=False):
 me=bpy.data.meshes.new(name);me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);return add(o,name,mat,smooth)
def box(name,p,scale,mat,bevel=.002):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  b=o.modifiers.new('Soft manufactured corners','BEVEL');b.width=bevel;b.segments=2;bpy.ops.object.modifier_apply(modifier=b.name)
  w=o.modifiers.new('Corner normals','WEIGHTED_NORMAL');bpy.ops.object.modifier_apply(modifier=w.name)
 return add(o,name,mat)
def cyl(name,p,r,h,mat,n=48):
 bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=h,location=p);o=bpy.context.object;add(o,name,mat)
 for f in o.data.polygons:f.use_smooth=abs(f.normal.z)<.5
 return o
def stone(name,p,scale,mat='Stone',sub=1):
 bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=p);o=bpy.context.object;o.scale=scale;return add(o,name,mat,True)
def beam(name,a,b,w,mat):
 a,b=Vector(a),Vector(b);o=box(name,(a+b)*.5,(w,w,(b-a).length),mat,min(w*.2,.002));o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o

def outline(a):
 # A sculpted island silhouette, not a regular display cylinder.
 return (.572*(1+.036*math.sin(3*a)+.017*math.cos(7*a))*math.cos(a),.325*(1+.045*math.cos(5*a))*math.sin(a))
def island():
 n=112;rings=[(-.052,.87),(-.047,.94),(-.028,1),(.006,1.015),(.021,1),(.029,.97)]
 for j,((za,ra),(zb,rb)) in enumerate(zip(rings,rings[1:])):
  v=[]
  for z,r in [(za,ra),(zb,rb)]:
   for i in range(n):
    x,y=outline(i*math.tau/n);v.append((x*r,y*r,z))
  f=[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
  mesh('Sculpted earth edge '+str(j),v,f,['Soil','Clay','Clay','Sand','Meadow'][j],True)
 # Flat working landscape, a raised rear berm, and a low front meadow.
 v=[(*outline(i*math.tau/n),.029) for i in range(n)]
 for i in range(n):
  a=i*math.tau/n;v.append((-.16+.255*math.cos(a)*(1+.07*math.sin(3*a))*1.07,-.055+.158*math.sin(a)*(1+.10*math.cos(2*a))*1.07,.029))
 mesh('Meadow island surface with real pond opening',v,[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],'Meadow',True)
 for x,y,s in [(-.40,.18,(.18,.12,.045)),(.36,.22,(.17,.10,.055)),(.03,.26,(.22,.09,.045))]:stone('Rolling rear meadow',(x,y,.028),s,'MeadowShade',2)
island()
# Pond, beach lip, and exact water mesh with shore UV distance.
cx,cy=-.16,-.055;n=112

def pond_edge(a):
 return (.255*math.cos(a)*(1+.07*math.sin(3*a)),.158*math.sin(a)*(1+.10*math.cos(2*a)))
v=[]
for scale,z in [(1.11,.030),(1.05,.032),(1,.027)]:
 for i in range(n):
  x,y=pond_edge(i*math.tau/n);v.append((cx+x*scale,cy+y*scale,z))
f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(2) for i in range(n)]
mesh('Warm sculpted pond beach',v,f,'Sand',True)
v=[(cx,cy,.029)];uv=[(.5,.5)]
for i in range(n):
 a=i*math.tau/n;x,y=pond_edge(a);v.append((cx+x,cy+y,.029));uv.append((math.cos(a)*.5+.5,math.sin(a)*.5+.5))
water=mesh('Pond water',v,[(0,i+1,(i+1)%n+1) for i in range(n)],'Teal')
layer=water.data.uv_layers.new(name='Pond shoreline')
for poly in water.data.polygons:
 for loop in poly.loop_indices:layer.data[loop].uv=uv[water.data.loops[loop].vertex_index]
parts.remove(water)
# Paths are curved continuous bands with hand-laid stepping stones near the hut.
def ribbon(name,points,width,mat,z=.034):
 curve=[]
 for j in range(len(points)-1):
  p0=Vector(points[max(0,j-1)]);p1=Vector(points[j]);p2=Vector(points[j+1]);p3=Vector(points[min(len(points)-1,j+2)])
  for k in range(8):
   t=k/8;curve.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t))
 curve.append(Vector(points[-1]));v=[]
 for i,p in enumerate(curve):
  d=(curve[min(i+1,len(curve)-1)]-curve[max(0,i-1)]).normalized();side=Vector((-d.y,d.x))*width*.5
  v.extend([(p.x+side.x,p.y+side.y,z),(p.x-side.x,p.y-side.y,z)])
 return mesh(name,v,[(i*2,i*2+1,i*2+3,i*2+2) for i in range(len(curve)-1)],mat)
ribbon('Curving launch path',[(.00,-.293),(.055,-.20),(.14,-.115),(.22,-.02),(.24,.11)],.043,'Sand')
ribbon('Clubhouse footpath',[(-.48,.11),(-.36,.12),(-.23,.14),(-.03,.16),(.23,.11)],.030,'Sand')
# Existing fixed launch position is explicitly re-authored here.
PAD=(.24,.11,.081)
stone('Launch grassy knoll',(.24,.11,.029),(.147,.117,.026),'MeadowLight',2)
cyl('Launch pad concrete',(.24,.11,.059),.094,.022,'Cream',64)
cyl('Launch pad chamfer',(.24,.11,.072),.088,.007,'Sand',64)
cyl('Launch pad enamel',(.24,.11,.077),.079,.005,'Teal',64)
# Inlaid perimeter and a central crosshair; no tall structures in the flight corridor.
def ring(name,x,y,z,r,width,mat,n=80):
 v=[]
 for q in [r,r-width]:
  v.extend([(x+math.cos(i*math.tau/n)*q,y+math.sin(i*math.tau/n)*q,z) for i in range(n)])
 return mesh(name,v,[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat)
ring('Ivory launch perimeter',.24,.11,.080,.069,.0018,'Cream')
box('Launch cross X',(.24,.11,.0803),(.035,.0025,.001),'Cream',.0005);box('Launch cross Y',(.24,.11,.0803),(.0025,.035,.001),'Cream',.0005)
for i in range(12):
 a=i*math.tau/12;o=box('Coral perimeter division',(.24+math.cos(a)*.084,.11+math.sin(a)*.084,.077),(.007,.003,.003),'Coral',.0006);o.rotation_euler.z=a
# Restyled original Kenney geometry. Y-up FBX -> Blender Z-up, normalized to metres.
def nature(name,p,height,leaf='Mint',yaw=0):
 text=(N/(name+'.fbx')).read_text();source_files.add(name+'.fbx')
 def array(key,typ):return [typ(v.strip()) for v in re.search(r'\b'+key+r':\s*\*\d+\s*\{\s*a:([^}]+)',text).group(1).split(',') if v.strip()]
 a=array('Vertices',float);vertices=[(a[i],-a[i+2],a[i+1]) for i in range(0,len(a),3)];inds=array('PolygonVertexIndex',int);faces=[];face=[]
 for i in inds:
  face.append(i if i>=0 else -i-1)
  if i<0:faces.append(tuple(face));face=[]
 names=re.findall(r'\bMaterial:\s*\d+,\s*"Material::([^"]+)"',text)
 try:mi=array('Materials',int)
 except:mi=[0]*len(faces)
 low=min(v[2] for v in vertices);high=max(v[2] for v in vertices);scale=height/(high-low)
 mx=(max(v[0] for v in vertices)+min(v[0] for v in vertices))*.5;my=(max(v[1] for v in vertices)+min(v[1] for v in vertices))*.5
 c,s=math.cos(yaw),math.sin(yaw);v=[]
 for x,y,z in vertices:
  x=(x-mx)*scale;y=(y-my)*scale;v.append((p[0]+x*c-y*s,p[1]+x*s+y*c,p[2]+(z-low)*scale))
 for index,material in enumerate(names or ['leafsGreen']):
  f=[f for j,f in enumerate(faces) if (mi[j] if j<len(mi) else 0)==index]
  if not f:continue
  role='Bark' if 'wood' in material.lower() else 'Stone' if 'stone' in material.lower() else 'Coral' if 'red' in material.lower() else 'Butter' if 'yellow' in material.lower() else leaf
  mesh('Kenney '+name+' '+material,v,f,role,False)
# Clustered composition, never an evenly spaced ring of trees.
for x,y,h,kind,leaf in [
 (-.48,.17,.28,'tree_oak','Mint'),(-.40,.27,.31,'tree_oak_dark','Forest'),(-.22,.27,.25,'tree_oak','MeadowLight'),(-.08,.285,.30,'tree_pineRoundC','Forest'),
 (.06,.28,.23,'tree_pineRoundC','Mint'),(.43,.22,.25,'tree_oak','Mint'),(.50,.12,.28,'tree_oak_dark','Forest'),(.49,-.08,.19,'tree_oak','MeadowLight'),
 (-.50,-.14,.21,'tree_oak','MeadowLight'),(-.42,-.23,.17,'tree_oak','Butter'),(.36,-.23,.19,'tree_pineRoundC','Mint')]:
 nature(kind,(x,y,.047),h,leaf,random.uniform(0,6.2))
for i in range(22):
 a=random.uniform(0,math.tau);x=.50*math.cos(a);y=.28*math.sin(a)
 if abs(x)<.18 and y<0:continue
 nature('plant_bush',(x,y,.033),random.uniform(.026,.042),random.choice(['Mint','MeadowLight','Forest']),random.uniform(0,6.2))
# Organic shoreline rocks in grouped sizes, mostly at the far and left banks.
for a in [.15,.35,.57,.69,1.2,1.35,1.5,2.15,2.25,2.5,2.7,3.15,3.35,3.5,4.1,4.25,4.7,5.05]:
 x,y=pond_edge(a);s=random.uniform(.010,.020);stone('Pond pebble',(cx+x*1.07,cy+y*1.07,.034),(s,s*.7,s*.55),'Stone',1)
# Selective flowers and grass, kept away from pad and interactive foreground.
for i in range(29):
 x,y=random.uniform(-.51,.48),random.uniform(-.25,.25)
 if ((x-cx)/.29)**2+((y-cy)/.19)**2<1.15 or (x-.24)**2+(y-.11)**2<.021:continue
 nature('grass_large',(x,y,.032),random.uniform(.012,.023),'MeadowShade',random.uniform(0,6.2))
for x,y in [(-.42,.09),(-.39,.10),(-.36,.10),(.36,.22),(.39,.23),(.38,-.19),(.40,-.18),(-.30,-.24)]:nature('flower_yellowA',(x,y,.034),.026,'Mint',random.uniform(0,6.2))
# A purpose-built club hut, softened edges and readable windows at miniature scale.
hx,hy=-.31,.16
box('Clubhouse stone footing',(hx,hy,.044),(.248,.166,.025),'Stone',.009)
box('Clubhouse cream wall',(hx,hy,.119),(.218,.137,.130),'Cream',.005)
for i in range(9):
 z=.064+i*.013
 box('Front cedar lap siding',(hx,hy-.071,z),(.224,.006,.009),'Cedar',.001)
 for side in [-1,1]:box('Side cedar lap siding',(hx+side*.112,hy,z),(.006,.145,.009),'Cedar',.001)
# Roof gables, with a double thickness softly bevelled roof.
for y in [hy-.074,hy+.074]:mesh('Cream gable',[ (hx-.115,y,.183),(hx+.115,y,.183),(hx,y,.242)],[(0,1,2)],'Cream')
for side in [-1,1]:
 v=[(hx,hy-.09,.244),(hx+side*.14,hy-.09,.180),(hx+side*.14,hy+.09,.180),(hx,hy+.09,.244)]
 roof=mesh('Teal folded roof',v,[(0,1,2,3)],'Teal');sol=roof.modifiers.new('Roof thickness','SOLIDIFY');sol.thickness=.008;bpy.context.view_layer.objects.active=roof;bpy.ops.object.modifier_apply(modifier=sol.name)
 b=roof.modifiers.new('Soft roof hems','BEVEL');b.width=.002;b.segments=2;bpy.ops.object.modifier_apply(modifier=b.name)
 for step in [.22,.44,.66,.88]:
  beam('Roof standing seam',(hx+side*.14*step,hy-.09,.244-.064*step+.002),(hx+side*.14*step,hy+.09,.244-.064*step+.002),.0018,'Forest')
beam('Roof ridge cap',(hx,hy-.095,.248),(hx,hy+.095,.248),.007,'Forest')
box('Clubhouse door',(hx+.053,hy-.076,.104),(.044,.006,.082),'Teal',.002)
cyl('Brass door knob',(hx+.069,hy-.081,.107),.002,.004,'Butter',12).rotation_euler.x=math.pi/2
for x in [hx-.054]:
 box('Window sill',(x,hy-.079,.122),(.061,.012,.008),'Cream',.001)
 box('Amber window panes',(x,hy-.076,.145),(.053,.004,.040),'Glass',.001)
 for dx,dz,sx,sz in [(-.029,0,.005,.050),(.029,0,.005,.050),(0,.024,.062,.005),(0,-.024,.062,.005),(0,0,.003,.048),(0,0,.057,.003)]:box('Ivory window frame',(x+dx,hy-.080,.145+dz),(sx,.004,sz),'Cream',.0005)
# Entry porch and one low bench, all part of the miniature landscape.
for i in range(8):box('Hut porch plank',(hx-.096+i*.0275,hy-.114,.055),(.025,.067,.006),'Cedar',.001)
for x in [hx-.105,hx+.105]:beam('Porch support',(x,hy-.14,.034),(x,hy-.14,.058),.009,'Bark')
for x in [hx-.13,hx+.13]:beam('Canopy post',(x,hy-.105,.055),(x,hy-.105,.171),.007,'Cream')
box('Doorstep',(hx+.053,hy-.158,.043),(.055,.026,.009),'Stone',.003)
# A quiet rocket badge in the front gable rather than a floating 3D label.
box('Club badge backing',(hx,hy-.077,.208),(.028,.004,.025),'Teal',.003)
rocket=mesh('Rocket club badge',[(hx-.003,hy-.080,.199),(hx+.003,hy-.080,.199),(hx+.003,hy-.080,.212),(hx,hy-.080,.217),(hx-.003,hy-.080,.212)],[(0,1,2,3,4)],'Cream')
# Timber jetty, small rowing boat, and a bench tell a lakeside story.
for j in range(9):box('Jetty timber plank',(-.416+j*.0145,-.078,.048),(.013,.071,.006),'Cedar',.001)
for x in [-.41,-.31]:
 for y in [-.103,-.053]:
  beam('Jetty rounded post',(x,y,.014),(x,y,.066),.006,'Bark');cyl('Jetty post cap',(x,y,.067),.004,.003,'Cream',10)
# Boat hull with an inset opening.
x,y=-.258,-.102;n=32;v=[]
for z,rx,ry in [(.032,.047,.017),(.038,.050,.020),(.041,.045,.016)]:
 for i in range(n):
  a=i*math.tau/n;v.append((x+math.cos(a)*rx,y+math.sin(a)*ry,z))
mesh('Coral rowing boat',v,[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(2) for i in range(n)],'Coral',True)
stone('Boat dark interior',(x,y,.036),(.043,.014,.0015),'Bark',2)
for dx in [-.016,.016]:box('Boat cream seat',(x+dx,y,.041),(.006,.029,.004),'Cream',.001)
beam('Boat oar',(x-.02,y-.03,.040),(x+.025,y+.018,.043),.002,'Cream')
# A bridge along the pond's rear bank.
for j in range(9):
 x=-.105+j*.015;z=.047+.011*math.sin(j/8*math.pi)
 box('Arched footbridge plank',(x,.116,z),(.014,.046,.005),'Cedar',.001)
for y in [.091,.141]:
 for x in [-.105,.015]:beam('Footbridge railing post',(x,y,.041),(x,y,.082),.004,'Cream')
 beam('Footbridge handrail',(-.107,y,.077),(.017,y,.077),.0035,'Cream')
# One windsock and small safety markers; flight's central vertical column stays clear.
wx,wy=.414,.020
cyl('Windsock base',(wx,wy,.044),.014,.008,'Stone',24)
beam('Windsock pole',(wx,wy,.045),(wx,wy,.196),.004,'Cream')
beam('Windsock arm',(wx,wy,.196),(wx-.038,wy,.196),.003,'Bark')
for i in range(5):
 o=cyl('Striped fabric windsock',(wx-.045-i*.012,wy,.191-i*.002),.010-i*.001,.013,'Coral' if i%2==0 else 'Cream',12);o.rotation_euler.y=math.pi/2
for x,y in [(.135,.194),(.345,.194),(.355,.018)]:
 cyl('Launch caution bollard',(x,y,.049),.005,.029,'Coral',12);cyl('Bollard cream cap',(x,y,.064),.0054,.003,'Cream',12)
# Small meadow mushrooms and fallen timber, deliberately sparse.
for x,y in [(-.48,-.06),(-.46,-.045),(.46,-.15)]:
 cyl('Mushroom stem',(x,y,.039),.0018,.012,'Cream',10);stone('Mushroom cap',(x,y,.046),(.008,.008,.003),'Coral',1)
# Combine by finish. Flat-shaded tree faces retain the resource's toy silhouette.
for o in parts[:]:
 if o.name not in bpy.data.objects:continue
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.select_set(False)
for role in colors:
 members=[o for o in bpy.context.scene.objects if o.type=='MESH' and o!=water and o.data.materials and o.data.materials[0]==mats[role]]
 if not members:continue
 bpy.ops.object.select_all(action='DESELECT')
 for o in members:o.select_set(True)
 bpy.context.view_layer.objects.active=members[0];bpy.ops.object.join();o=bpy.context.object;o.name='Park · '+role;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
# Bake shared contact AO to one atlas. Unity keeps the 16 flat colour finishes,
# using this atlas only for ambient occlusion: no photoreal colour/noise textures.
solids=[o for o in bpy.context.scene.objects if o.type=='MESH' and o!=water]
bpy.ops.object.select_all(action='DESELECT')
for o in solids:o.select_set(True)
bpy.context.view_layer.objects.active=solids[0]
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(70),island_margin=.006,area_weight=.3);bpy.ops.object.mode_set(mode='OBJECT')
image=bpy.data.images.new('Launch Park contact AO',width=1024,height=1024,alpha=False)
image.colorspace_settings.name='Non-Color'
for material in mats.values():
 node=material.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;material.node_tree.nodes.active=node
bpy.context.scene.render.engine='CYCLES';bpy.context.scene.cycles.device='CPU';bpy.context.scene.cycles.samples=16
bpy.context.scene.render.bake.use_clear=True;bpy.context.scene.render.bake.margin=3
bpy.ops.object.bake(type='AO')
image.filepath_raw=str(O/'LaunchPark_AO.png');image.file_format='PNG';image.save()

# Export solids and water separately: the water gets an inexpensive dedicated URP shader.
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.context.scene.objects:
 if o.type=='MESH' and o!=water:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(O/'LaunchPark.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,path_mode='STRIP',add_leaf_bones=False)
bpy.ops.object.select_all(action='DESELECT');water.select_set(True);bpy.context.view_layer.objects.active=water
bpy.ops.export_scene.fbx(filepath=str(O/'Pond.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,path_mode='STRIP',add_leaf_bones=False)
solids=[o for o in bpy.context.scene.objects if o.type=='MESH' and o!=water]
report={'name':'Lakeside Launch Park','launchAnchor':[PAD[0],PAD[2],PAD[1]],'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in solids),'solidMeshes':len(solids),'waterTriangles':len(water.data.polygons),'palette':{n:list(c) for n,c in colors.items()},'sources':[{'file':str((N/name).relative_to(R)),'sha256':hashlib.sha256((N/name).read_bytes()).hexdigest(),'source':'https://kenney.nl/assets/nature-kit','license':'CC0-1.0'} for name in sorted(source_files)]}
(S/'asset-report.json').write_text(json.dumps(report,indent=2))
# Keep editable source, with collection and materials intact.
bpy.ops.wm.save_as_mainfile(filepath=str(S/'LakesideLaunchPark.blend'))
print('JRC_PARK_REPORT',json.dumps({k:report[k] for k in ['triangles','solidMeshes','waterTriangles','launchAnchor']}))
