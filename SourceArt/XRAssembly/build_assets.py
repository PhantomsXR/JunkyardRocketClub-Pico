"""Reproducible Blender high-to-low PBR assets. Run in a separate background scene."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly'
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 8
scene.render.bake.margin = 12
scene.render.bake.use_selected_to_active = True
scene.render.bake.cage_extrusion = .003
scene.render.bake.max_ray_distance = .009
SIZE = 1024
report = []

def material(name, rgb, metal, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree.nodes
    bs = n.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*rgb, 1)
    bs.inputs['Metallic'].default_value = metal
    bs.inputs['Roughness'].default_value = rough
    noise = n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value = 550
    bump = n.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = .07
    bump.inputs['Distance'].default_value = .00012
    m.node_tree.links.new(noise.outputs['Fac'], bump.inputs['Height'])
    m.node_tree.links.new(bump.outputs['Normal'], bs.inputs['Normal'])
    return m

teal = material('Enamel teal', (.032, .15, .14), .55, .28)
steel = material('Brushed steel', (.39, .46, .46), .82, .31)
rubber = material('Graphite rubber', (.013, .024, .025), .10, .52)
brass = material('Warm brass', (.42, .26, .09), .75, .28)
light = material('Cyan lens', (.025, .66, .69), .28, .20)

def finish(o, name, mat, bevel=.002):
    o.name = name; o.data.materials.append(mat)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = o.modifiers.new('Machined high detail bevel', 'BEVEL')
        mod.width = bevel; mod.segments = 4
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in o.data.polygons: p.use_smooth = True
    return o

def cyl(name, at, radius, depth, mat, scale=(1, 1), vertices=64, bevel=.001):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=at)
    o = bpy.context.object; o.scale.x = scale[0]; o.scale.y = scale[1]
    return finish(o, name, mat, bevel)

def box(name, at, size, mat, bevel=.003):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at)
    o = bpy.context.object; o.dimensions = size
    return finish(o, name, mat, bevel)

def ring(name, at, outer, inner, height, mat, scale=(1, 1)):
    verts=[]; faces=[]; count=96
    for z, r in [(height/2,outer),(height/2,inner),(-height/2,outer),(-height/2,inner)]:
        for i in range(count):
            a=i*math.tau/count; verts.append((math.cos(a)*r*scale[0], math.sin(a)*r*scale[1], z))
    for i in range(count):
        j=(i+1)%count
        for a,b,c,d in [(i,j,count+j,count+i),(i,2*count+i,2*count+j,j),(count+i,count+j,3*count+j,3*count+i),(2*count+i,3*count+i,3*count+j,2*count+j)]: faces.append((a,b,c,d))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    o=bpy.data.objects.new(name,mesh);scene.collection.objects.link(o);o.location=at
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    return finish(o,name,mat,.0005)

def select_only(objects, active):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=active

def bake(name, pieces):
    select_only(pieces,pieces[0]);bpy.ops.object.join();high=bpy.context.object;high.name=name+'_HIGH'
    select_only([high],high);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    low=high.copy();low.data=high.data.copy();scene.collection.objects.link(low);low.name=name+'_LOW'
    select_only([low],low)
    dec=low.modifiers.new('Silhouette-preserving reduction','DECIMATE');dec.ratio=.32
    bpy.ops.object.modifier_apply(modifier=dec.name)
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.018)
    bpy.ops.object.mode_set(mode='OBJECT')
    high_tris=sum(len(p.vertices)-2 for p in high.data.polygons)
    low_tris=sum(len(p.vertices)-2 for p in low.data.polygons)
    originals=list(low.data.materials)
    baked=bpy.data.materials.new(name+' baked target');baked.use_nodes=True
    low.data.materials.clear();low.data.materials.append(baked)
    for p in low.data.polygons:p.material_index=0
    target=baked.node_tree.nodes.new('ShaderNodeTexImage');baked.node_tree.nodes.active=target
    def image(suffix, normal=False):
        im=bpy.data.images.new(name+'_'+suffix,SIZE,SIZE,alpha=True)
        im.colorspace_settings.name='Non-Color' if normal else 'sRGB'
        target.image=im;return im
    def save(im,suffix):
        im.filepath_raw=str(OUT/(name+'_'+suffix+'.png'));im.file_format='PNG';im.save()
    def emit_pass(suffix,socket):
        im=image(suffix,suffix!='BaseColor')
        changed=[]
        for m in set(high.data.materials):
            n=m.node_tree.nodes;output=n.get('Material Output');bs=n.get('Principled BSDF')
            emission=n.new('ShaderNodeEmission');value=bs.inputs[socket].default_value
            emission.inputs['Color'].default_value=value if hasattr(value,'__len__') else (value,value,value,1)
            m.node_tree.links.new(emission.outputs[0],output.inputs['Surface']);changed.append((m,emission,bs,output))
        select_only([high,low],low);bpy.ops.object.bake(type='EMIT')
        for m,e,bs,output in changed:m.node_tree.links.new(bs.outputs[0],output.inputs['Surface']);m.node_tree.nodes.remove(e)
        return im
    base=emit_pass('BaseColor','Base Color');save(base,'BaseColor')
    rough=emit_pass('Roughness','Roughness');metal=emit_pass('Metallic','Metallic')
    normal=image('Normal',True);select_only([high,low],low);bpy.ops.object.bake(type='NORMAL');save(normal,'Normal')
    mask=image('Mask',True);rp=list(rough.pixels);mp=list(metal.pixels)
    mask.pixels.foreach_set([v for i in range(0,len(rp),4) for v in (mp[i],1,0,1-rp[i])]);save(mask,'Mask')
    high.hide_render=True;high.hide_viewport=True
    select_only([low],low)
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,bake_space_transform=True,axis_forward='-Z',axis_up='Y',add_leaf_bones=False,path_mode='STRIP')
    report.append({'asset':name,'high_triangles':high_tris,'low_triangles':low_tris,'reduction':round(1-low_tris/high_tris,3),'atlas':SIZE,'maps':['BaseColor sRGB','Tangent Normal linear','Mask R metallic A smoothness linear'],'normal_bake':'selected high to active low'})
    low.hide_render=True;low.hide_viewport=True

# The projector is now authored through SingleApertureImagegen/prepare_hunyuan.py.

pieces=[]
pieces.append(cyl('Fixture graphite foot',(0,0,.008),.15,.016,rubber))
pieces.append(cyl('Turned fixture base',(0,0,.020),.148,.018,steel,bevel=.002))
pieces.append(ring('Brass inset',(0,0,.031),.141,.137,.003,brass))
pieces.append(cyl('Dark mounting plate',(0,0,.030),.126,.008,teal))
pieces.append(ring('Bore trim',(0,0,.036),.045,.037,.006,steel))
for i in range(8):
    a=i*math.tau/8;pieces.append(cyl('Recessed hex bolt',(math.cos(a)*.133,math.sin(a)*.133,.035),.0055,.004,steel,vertices=6,bevel=.0004))
for i in range(3):
    a=i*math.tau/3+.5
    jaw=box('Radial clamp',(math.cos(a)*.095,math.sin(a)*.095,.042),(.043,.023,.022),steel,.002)
    jaw.rotation_euler.z=a;pieces.append(jaw)
    pieces.append(cyl('Clamp thumbscrew',(math.cos(a)*.107,math.sin(a)*.107,.059),.009,.015,brass,vertices=32))
bake('Fixture',pieces)

scene.render.bake.use_selected_to_active=False
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).parent/'FixtureAssets.blend'))
(Path(__file__).parent/'asset-report.json').write_text(json.dumps(report,indent=2)+'\n')
print('XR_ASSET_BAKE_COMPLETE',json.dumps(report))
