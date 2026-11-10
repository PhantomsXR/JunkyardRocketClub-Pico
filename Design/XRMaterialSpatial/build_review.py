"""Metre-authored spatial material UI review; no Unity assets are modified."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector
ROOT=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub')
OUT=ROOT/'Design/XRMaterialSpatial'
ASSETS=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.render.engine='CYCLES';scene.cycles.samples=48
scene.render.resolution_x=1600;scene.render.resolution_y=1200;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Neutral review world');scene.world.color=(.3,.3,.3)
scene.view_settings.view_transform='AgX'
font=bpy.data.fonts.load('/System/Library/Fonts/STHeiti Medium.ttc')

def material(name,color,rough=.5,metal=0,emission=0):
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
 n=m.node_tree.nodes.get('Principled BSDF');n.inputs['Base Color'].default_value=(*color,1);n.inputs['Roughness'].default_value=rough;n.inputs['Metallic'].default_value=metal
 n.inputs['Emission Color'].default_value=(*color,1);n.inputs['Emission Strength'].default_value=emission
 return m
ink=material('Ink',(.025,.045,.055));paper=material('Readable soft white',(.86,.9,.89));line=material('Quiet edge',(.24,.34,.35))
# Text uses a stable, unlit dark surface so lighting cannot erase its contrast.
for m,color in [(ink,(.025,.045,.055)),(line,(.18,.26,.27))]:
 nodes=m.node_tree.nodes;nodes.clear();output=nodes.new('ShaderNodeOutputMaterial');em=nodes.new('ShaderNodeEmission');em.inputs['Color'].default_value=(*color,1);em.inputs['Strength'].default_value=1;m.node_tree.links.new(em.outputs[0],output.inputs['Surface'])
cyan=material('Selection',(.13,.65,.66),emission=.2);peach=material('Rocket fin',(.94,.29,.14));bottle=material('Bottle pale PET',(.59,.79,.78),.24,.16)
grey=material('Inactive',(.46,.54,.54));white=material('Official hand model',(.75,.82,.81),.5);gold=material('Unlock',(.9,.6,.15));floor=material('Neutral review background',(.30,.37,.37),.9)

def applymat(obj,mat):
 if obj.type=='MESH':obj.data.materials.clear();obj.data.materials.append(mat)

def cube(name,loc,scale,mat,bevel=.002):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  b=o.modifiers.new('Soft edge','BEVEL');b.width=bevel;b.segments=4
 o.data.materials.append(mat);return o

def cyl(name,loc,r,d,mat):
 bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=r,depth=d,location=loc);o=bpy.context.object;o.name=name;applymat(o,mat)
 for p in o.data.polygons:p.use_smooth=True
 return o

def curve(name,pts,mat,r=.0006):
 c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=2
 p=c.splines.new('POLY');p.points.add(len(pts)-1)
 for v,co in zip(p.points,pts):v.co=(*co,1)
 o=bpy.data.objects.new(name,c);scene.collection.objects.link(o);o.data.materials.append(mat);return o

def rectangle(name,loc,w,h,mat):
 x,y,z=loc;return curve(name,[(x-w/2,y-h/2,z),(x+w/2,y-h/2,z),(x+w/2,y+h/2,z),(x-w/2,y+h/2,z),(x-w/2,y-h/2,z)],mat)

def text(name,body,loc,size=.008,mat=ink,rotation=(0,0,0),align='LEFT'):
 c=bpy.data.curves.new(name,'FONT');c.body=body;c.font=font;c.size=size*1.8;c.align_x=align;c.extrude=0
 o=bpy.data.objects.new(name,c);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=rotation;c.materials.append(mat);return o

def imported(name,path,loc,maxdim,mat):
 before=set(scene.objects);bpy.ops.import_scene.fbx(filepath=str(path));new=set(scene.objects)-before
 bpy.context.view_layer.update()
 meshes=[o for o in new if o.type=='MESH'];pts=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box]
 lo=Vector(tuple(min(p[i] for p in pts) for i in range(3)));hi=Vector(tuple(max(p[i] for p in pts) for i in range(3)))
 center=(lo+hi)*.5;scale=maxdim/max(hi-lo)
 root=bpy.data.objects.new(name,None);scene.collection.objects.link(root)
 for o in new:
  if o.parent not in new:o.parent=root
  applymat(o,mat)
 root.scale=(scale,)*3;root.location=Vector(loc)-center*scale
 return root,new

# Context is a miniature assembly area, deliberately no desk, projector or room.
cyl('Miniature build area',(.15,.93,.89),.18,.005,paper)
curve('Miniature perimeter',[(.15+.18*math.cos(i*math.tau/96),.93+.18*math.sin(i*math.tau/96),.895) for i in range(97)],line)
rocket,rocket_parts=imported('Existing miniature rocket bottle',ASSETS/'Art/Models/BottleSmall.fbx',(.15,.93,1.05),.235,bottle)
# A small nose and fins clarify the already-assembled rocket context, not new gameplay.
bpy.ops.mesh.primitive_cone_add(vertices=48,radius1=.032,radius2=0,depth=.055,location=(.15,.93,1.197));applymat(bpy.context.object,peach);bpy.context.object.name='Miniature nose context'
for a in (0,2*math.pi/3,4*math.pi/3):
 o=cube('Installed fin context',(.15+.035*math.cos(a),.93+.035*math.sin(a),.976),(.004,.067,.055),peach,.001);o.rotation_euler.z=a

# Material index: four 66 mm touch targets on a shallow, world-anchored plane.
palette=[]
def keep(o):palette.append(o);return o
keep(cube('Material index readability surface',(-.025,.40,.835),(.38,.19,.003),paper,.008))
keep(text('Current category','瓶体',(-.185,.465,.839),.012))
keep(text('Category trigger','切换类别',(.077,.466,.839),.008))
keep(text('Catalog position','2 / 8',(.137,.466,.839),.008))
centers=[-.145,-.065,.015,.095]
names=['330ml 轻瓶','500ml 可乐瓶','750ml 饮料瓶','1L 瓶']
thumbs=[]
for i,x in enumerate(centers):
 keep(cube('Index tile '+str(i),(x,.393,.839),(.066,.076,.002),paper,.002))
 keep(rectangle('Selected tile' if i==1 else 'Index tile edge',(x,.393,.841),.066,.076,cyan if i==1 else line))
 ob,new=imported('Index miniature '+str(i),ASSETS/'Art/Models/BottleSmall.fbx',(x,.395,.862),.035,bottle if i<2 else grey)
 thumbs+=list(new);palette+=list(new)
 keep(text('Tile name '+str(i),names[i],(x,.348,.842),.0056,align='CENTER'))
 keep(text('Ownership '+str(i),'已拥有' if i<2 else ('35 金币' if i==2 else '55 金币'),(x,.336,.842),.005,mat=ink if i<2 else line,align='CENTER'))
keep(text('Browse index','滑动浏览',(-.025,.317,.839),.0065,mat=line,align='CENTER'))

# One tangible sample. Information is subordinate and offset from the grab volume.
sample,sample_parts=imported('Selected full 3D sample',ASSETS/'Art/Models/BottleSmall.fbx',(-.19,.65,1.135),.155,bottle)
sample_origin=sample.location.copy()
sample_ring=curve('Sample focus footprint',[(-.19+.055*math.cos(i*math.tau/64),.65+.055*math.sin(i*math.tau/64),1.044) for i in range(65)],cyan)
sample_label=text('Grab hint','直接拿起',(-.19,.65,1.036),.008,mat=ink,align='CENTER')

# Information tag faces the player, with no enclosing floating window.
info=[]
tagroot=bpy.data.objects.new('Sample information anchor',None);scene.collection.objects.link(tagroot)
tagroot.location=(-.31,.66,1.13);tagroot.rotation_euler=(math.radians(65),0,0)
def tag(o):o.parent=tagroot;info.append(o);return o
tag(cube('Readability tag',(0,0,0),(.15,.07,.002),paper,.005))
title=tag(text('Sample title','500ml 可乐瓶',(-.064,.017,.002),.009))
params=tag(text('Sample parameters','500 ml    48 g',(-.064,-.002,.002),.007))
ownership=tag(text('Sample owned','已拥有 · 可重复使用',(-.064,-.022,.002),.006,mat=line))

# Official XR Hands model provides genuine scale; this is a static reach pose only.
handpath=ROOT/'JunkyardRocketClub/Assets/Samples/XR Hands/1.10.0/HandVisualizer/Models/RightHand.fbx'
hand,handparts=imported('Official XR Hands reach reference',handpath,(.23,.28,.86),.19,white)
arm=next(o for o in handparts if o.type=='ARMATURE')
bpy.context.view_layer.update()
wrist=arm.matrix_world@arm.data.bones['R_Wrist'].head_local
tip=arm.matrix_world@arm.data.bones['R_IndexTip'].head_local
direction=(tip-wrist).normalized();dest=Vector((-.1,.35,.22)).normalized()
hand.rotation_mode='QUATERNION';hand.rotation_quaternion=direction.rotation_difference(dest)
hand_wrist=(.22,.17,.86)
bpy.context.view_layer.update();current=arm.matrix_world@arm.data.bones['R_Wrist'].head_local;hand.location+=Vector(hand_wrist)-current
hand_home=hand.location.copy()

# Camera and lights. Camera origin is a seated eye point, not an isometric poster view.
def camera(name,loc,target,lens=34):
 bpy.ops.object.camera_add(location=loc);o=bpy.context.object;o.name=name;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens;o.data.clip_start=.02;return o
eye=camera('Player eye view',(0,-.12,1.48),(-.015,.64,.94),28)
side=camera('Side review - spatial separation',(1.18,-.05,1.46),(-.02,.6,1.0),42)
scene.camera=eye
cube('Neutral studio floor',(0,.7,.48),(200,200,.01),floor,0)
for name,loc,power,size in [('Large soft key',(-1,-1,3),75,3),('Fill',(2,1,2.5),45,2)]:
 bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,.65,1))-o.location).to_track_quat('-Z','Y').to_euler()

OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'material-spatial-review.blend'))
def render(name,cam=eye):
 scene.camera=cam;scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
render('browse-eye')
render('browse-side',side)
# Eligible unlock state: preview stays inspectable; buy requires its own explicit target.
scene.camera=eye
title.data.body='750ml 饮料瓶';params.data.body='750 ml    68 g';ownership.data.body='永久解锁 · 35 金币'
sample_label.data.body='预览 · 尚未拥有'
for obj in sample_parts:
 if obj.type=='MESH':applymat(obj,grey)
buyroot=bpy.data.objects.new('Explicit unlock confirmation',None);scene.collection.objects.link(buyroot)
buyroot.location=(-.055,.60,.97);buyroot.rotation_euler=(math.radians(48),0,0)
buys=[]
def buy(o):o.parent=buyroot;buys.append(o);return o
buy(cube('Unlock confirmation backing',(0,0,0),(.25,.105,.003),paper,.006))
buy(text('Unlock title','永久解锁 750ml 饮料瓶',(-.112,.031,.003),.008))
buy(text('Unlock wallet','35 金币 · 钱包 80 → 45',(-.112,.010,.003),.0068))
buy(text('Unlock permanent','之后安装与重试均免费',(-.112,-.008,.003),.006,mat=line))
buy(cube('Confirm hit target',(.065,-.034,.004),(.095,.032,.004),cyan,.003))
buy(text('Confirm label','确认解锁',(.065,-.037,.007),.007,align='CENTER'))
buy(text('Cancel label','再看看',(-.071,-.037,.004),.007,align='CENTER'))
render('unlock-eye')
for o in buys:o.hide_render=True
# Pickup state: palette retracts and the material follows the single hand. Release outside
# a compatible socket returns it; this static snapshot does not claim tracking validation.
for o in palette:o.hide_render=True
for o in info:o.hide_render=True
sample_label.hide_render=True;sample_ring.hide_render=True
for obj in sample_parts:
 if obj.type=='MESH':applymat(obj,bottle)
sample.location=sample_origin+Vector((.25,-.22,-.025))
hand.location=hand_home+Vector((-.12,.13,.12))
collapsed=cube('Collapsed material strip',(-.13,.4,.838),(.14,.044,.003),paper,.006)
text('Collapsed material entry','瓶体 · 继续选材',(-.13,.4,.841),.008,align='CENTER')
render('pickup-eye')
# Store all review states in the native file; default opens on browse.
for o in scene.objects:o.hide_render=False
for o in buys:o.hide_render=True
collapsed.hide_render=True;bpy.data.objects['Collapsed material entry'].hide_render=True
sample.location=sample_origin;hand.location=hand_home;title.data.body='500ml 可乐瓶';params.data.body='500 ml    48 g';ownership.data.body='已拥有 · 可重复使用';sample_label.data.body='直接拿起'
scene.camera=eye
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'material-spatial-review.blend'))
report={'units':'metres','index':{'width':.38,'depth':.19,'touchTarget':.066,'gap':.014,'visibleItems':4},'sample':{'height':.155,'position':[-.19,.65,1.135]},'eye':[0,-.12,1.48],'context':'miniature rocket only; no virtual desk','assets':'existing BottleSmall.fbx and official XR Hands RightHand.fbx','limitations':['static hand reach pose, not validated grab pose','neutral studio, not passthrough capture','inspectable spatial layout, not running XR input','unlock confirmation shown as a separate intentional action'],'renders':['browse-eye.png','browse-side.png','unlock-eye.png','pickup-eye.png']}
(OUT/'spatial-dimensions.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
print('MATERIAL_SPATIAL_REVIEW_COMPLETE',str(OUT))
