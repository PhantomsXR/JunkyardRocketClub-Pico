"""Hunyuan three-view GLB -> reduced, re-unwrapped, baked Unity PBR + editable Blender source."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector

HERE=Path(__file__).resolve().parent
OUT=HERE.parents[2]/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(HERE/'HunyuanProjector-high.glb'))
high=next(o for o in bpy.context.scene.objects if o.type=='MESH');high.name='Hunyuan single-aperture HIGH'
bpy.context.view_layer.objects.active=high;high.select_set(True)
high.rotation_euler.x=math.pi/2
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
high.scale=Vector((1,1,1))*(.32/high.dimensions.x)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
points=[high.matrix_world@Vector(v) for v in high.bound_box];lo=Vector(tuple(min(p[i] for p in points) for i in range(3)));hi=Vector(tuple(max(p[i] for p in points) for i in range(3)))
high.location-=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z));bpy.ops.object.transform_apply(location=True,rotation=False,scale=False)
# Keep generated geometry; correct only the optical glass finish to the approved cyan.
for source_mat in high.data.materials:
    nodes=source_mat.node_tree.nodes;links=source_mat.node_tree.links
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    tc=nodes.new('ShaderNodeTexCoord');sub=nodes.new('ShaderNodeVectorMath');sub.operation='SUBTRACT';sub.inputs[1].default_value=(.5,.5,0);links.new(tc.outputs['Generated'],sub.inputs[0])
    mul=nodes.new('ShaderNodeVectorMath');mul.operation='MULTIPLY';mul.inputs[1].default_value=(high.dimensions.x,high.dimensions.y,0);links.new(sub.outputs[0],mul.inputs[0])
    length=nodes.new('ShaderNodeVectorMath');length.operation='LENGTH';links.new(mul.outputs[0],length.inputs[0])
    inside=nodes.new('ShaderNodeMath');inside.operation='LESS_THAN';inside.inputs[1].default_value=.044;links.new(length.outputs['Value'],inside.inputs[0])
    split=nodes.new('ShaderNodeSeparateXYZ');links.new(tc.outputs['Generated'],split.inputs[0])
    top=nodes.new('ShaderNodeMath');top.operation='GREATER_THAN';top.inputs[1].default_value=.5;links.new(split.outputs['Z'],top.inputs[0])
    mask_node=nodes.new('ShaderNodeMath');mask_node.operation='MULTIPLY';links.new(inside.outputs[0],mask_node.inputs[0]);links.new(top.outputs[0],mask_node.inputs[1])
    for socket,color in [('Base Color',(.015,.39,.43,1)),('Metallic',(.12,.12,.12,1)),('Roughness',(.22,.22,.22,1))]:
        entry=bs.inputs[socket];mix=nodes.new('ShaderNodeMixRGB');mix.inputs[2].default_value=color
        if entry.is_linked:links.new(entry.links[0].from_socket,mix.inputs[1])
        else:
            value=entry.default_value;mix.inputs[1].default_value=value if hasattr(value,'__len__') else (value,value,value,1)
        links.new(mask_node.outputs[0],mix.inputs[0]);links.new(mix.outputs[0],entry)
low=high.copy();low.data=high.data.copy();bpy.context.scene.collection.objects.link(low);low.name='Projector_LOD0'
def select(objects,active):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=active
select([low],low)
dec=low.modifiers.new('XR silhouette reduction','DECIMATE');dec.ratio=12000/len(high.data.polygons);bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.012);bpy.ops.object.mode_set(mode='OBJECT')
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=8
scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.002;scene.render.bake.max_ray_distance=.006;scene.render.bake.margin=10
mat=bpy.data.materials.new('Projector baked PBR');mat.use_nodes=True;low.data.materials.clear();low.data.materials.append(mat)
for p in low.data.polygons:p.material_index=0
target=mat.node_tree.nodes.new('ShaderNodeTexImage');mat.node_tree.nodes.active=target
def img(name,linear=True):
    im=bpy.data.images.new('Projector_'+name,1024,1024,alpha=True);im.colorspace_settings.name='Non-Color' if linear else 'sRGB';target.image=im;return im
def save(im,name):im.filepath_raw=str(OUT/('Projector_'+name+'.png'));im.file_format='PNG';im.save()
def emit(name,socket):
    image=img(name,name!='BaseColor');changed=[]
    for m in high.data.materials:
        n=m.node_tree.nodes;bs=next(n for n in n if n.type=='BSDF_PRINCIPLED');out=next(n for n in n if n.type=='OUTPUT_MATERIAL');e=n.new('ShaderNodeEmission')
        source=bs.inputs[socket]
        if source.is_linked:m.node_tree.links.new(source.links[0].from_socket,e.inputs['Color'])
        else:
            v=source.default_value;e.inputs['Color'].default_value=v if hasattr(v,'__len__') else (v,v,v,1)
        m.node_tree.links.new(e.outputs[0],out.inputs['Surface']);changed.append((m,e,bs,out))
    select([high,low],low);bpy.ops.object.bake(type='EMIT')
    for m,e,bs,out in changed:m.node_tree.links.new(bs.outputs[0],out.inputs['Surface']);m.node_tree.nodes.remove(e)
    return image
base=emit('BaseColor','Base Color');save(base,'BaseColor')
rough=emit('Roughness','Roughness');metal=emit('Metallic','Metallic')
normal=img('Normal');select([high,low],low);bpy.ops.object.bake(type='NORMAL');save(normal,'Normal')
mask=img('Mask');r=list(rough.pixels);m=list(metal.pixels);mask.pixels.foreach_set([v for i in range(0,len(r),4) for v in (m[i],1,0,1-r[i])]);save(mask,'Mask')
bs=mat.node_tree.nodes.get('Principled BSDF');tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=base;mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
normal_node=mat.node_tree.nodes.new('ShaderNodeNormalMap');tex_n=mat.node_tree.nodes.new('ShaderNodeTexImage');tex_n.image=normal;mat.node_tree.links.new(tex_n.outputs['Color'],normal_node.inputs['Color']);mat.node_tree.links.new(normal_node.outputs['Normal'],bs.inputs['Normal'])
select([low],low)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Projector.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,path_mode='STRIP')
lod=low.copy();lod.data=low.data.copy();scene.collection.objects.link(lod);lod.name='Projector_LOD1';select([lod],lod)
dec=lod.modifiers.new('Secondary LOD','DECIMATE');dec.ratio=.4;bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.export_scene.fbx(filepath=str(OUT/'ProjectorLOD1.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,path_mode='STRIP')
report={'source':'Hunyuan 3.1 image-to-3D, three imagegen references','apertures':1,'input_triangles':len(high.data.polygons),'lod0_triangles':sum(len(p.vertices)-2 for p in low.data.polygons),'lod1_triangles':sum(len(p.vertices)-2 for p in lod.data.polygons),'dimensions_metres':list(low.dimensions),'atlas_size':1024,'maps':['BaseColor sRGB','Tangent Normal linear','Mask R metallic A smoothness linear'],'normal_bake':'source high geometry and material normal to reduced mesh'}
(HERE/'asset-report.json').write_text(json.dumps(report,indent=2)+'\n')
high.hide_render=True;high.hide_viewport=True;lod.hide_render=True;lod.hide_viewport=True
for image in bpy.data.images:
    if image.source=='FILE':
        try:image.pack()
        except Exception:pass
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Projector-PBR.blend'),compress=True)
print('HY_XR_BAKE_COMPLETE',json.dumps(report))
