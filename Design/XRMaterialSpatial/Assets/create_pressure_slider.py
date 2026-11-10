import bpy, math, os
from mathutils import Vector
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
bpy.context.scene.unit_settings.system='METRIC'
materials={}
for name,color,metal,rough in [('GraphiteAnodised',(.055,.10,.11,1),.65,.38),('CeramicGrip',(.78,.80,.72,1),.03,.3),('BrushedSteel',(.42,.49,.49,1),.9,.23),('RubberRib',(.025,.045,.047,1),0,.65),('EtchedTick',(.61,.68,.65,1),.2,.35),('CopperAccent',(.78,.27,.10,1),.35,.3)]:
 m=bpy.data.materials.new(name);m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=color;p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough;materials[name]=m
root=bpy.data.objects.new('PressureSliderModel',None);bpy.context.collection.objects.link(root)
carriage=bpy.data.objects.new('Carriage',None);bpy.context.collection.objects.link(carriage);carriage.parent=root;carriage.location=(0,0,.14)
def finish(o,name,mat,parent=root):
 o.name=name;o.data.materials.append(materials[mat]);o.parent=parent
 for p in o.data.polygons:p.use_smooth=True
 n=o.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL');n.keep_sharp=True
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=n.name)
 return o
def box(name,x,y,z,w,h,d,mat,bevel=.003,parent=root):
 bpy.ops.mesh.primitive_cube_add(size=1,location=(x,-z,y));o=bpy.context.object;o.dimensions=(w,d,h);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 b=o.modifiers.new('Manufactured edge radii','BEVEL');b.width=min(bevel,w*.4,h*.4,d*.4);b.segments=3;bpy.ops.object.modifier_apply(modifier=b.name)
 if parent==carriage:o.location-=carriage.location
 return finish(o,name,mat,parent)
box('Recessed spine',0,.14,.008,.104,.28,.026,'GraphiteAnodised',.009)
box('Inner brushed channel',0,.14,-.008,.053,.224,.005,'BrushedSteel',.002)
for x in [-.041,.041]:box('Ceramic edge bezel',x,.14,-.010,.010,.254,.012,'CeramicGrip',.004)
for x in [-.026,.026]:
 bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=.0035,depth=.215,location=(x,.016,.14));finish(bpy.context.object,'Precision guide rail','BrushedSteel')
for y in [.025,.255]:box('Soft travel stop',0,y,-.012,.066,.014,.017,'RubberRib',.005)
for i in range(9):
 y=.04+i*.025;box('Etched scale',-.046,y,-.019,.007 if i%2==0 else .004,.0014,.001,'EtchedTick',.0004)
box('Sliding carriage',0,.14,-.026,.085,.049,.029,'CeramicGrip',.009,carriage)
box('Recessed finger pad',0,.14,-.042,.058,.030,.007,'RubberRib',.006,carriage)
for i in range(5):box('Tactile grip rib',0,.128+i*.006,-.047,.044,.0016,.002,'GraphiteAnodised',.0006,carriage)
box('Copper position index',-.045,.14,-.025,.006,.009,.009,'CopperAccent',.002,carriage)
bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=root
base=os.path.abspath('JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly')
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Design/XRMaterialSpatial/Assets/PressureSlider.blend'))
bpy.ops.export_scene.fbx(filepath=os.path.join(base,'PressureSlider.fbx'),use_selection=True,object_types={'MESH','EMPTY'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False)
print('PRESSURE_SLIDER_ASSET_READY',sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type=='MESH'))
