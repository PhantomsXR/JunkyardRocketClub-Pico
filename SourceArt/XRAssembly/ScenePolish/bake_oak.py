import bpy
from pathlib import Path
out=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub/JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.mesh.primitive_plane_add(size=2)
o=bpy.context.object
m=bpy.data.materials.new('Warm oak procedural master');m.use_nodes=True;n=m.node_tree.nodes;l=m.node_tree.links;n.clear()
coord=n.new('ShaderNodeTexCoord');mapping=n.new('ShaderNodeVectorMath');mapping.operation='MULTIPLY';mapping.inputs[1].default_value=(4,95,4);l.new(coord.outputs['Generated'],mapping.inputs[0])
noise=n.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=2;noise.inputs['Detail'].default_value=3;noise.inputs['Roughness'].default_value=.65;l.new(mapping.outputs[0],noise.inputs['Vector'])
ramp=n.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.20;ramp.color_ramp.elements[0].color=(.18,.072,.025,1);ramp.color_ramp.elements[1].position=.78;ramp.color_ramp.elements[1].color=(.43,.22,.082,1);l.new(noise.outputs['Fac'],ramp.inputs[0])
em=n.new('ShaderNodeEmission');l.new(ramp.outputs[0],em.inputs[0]);output=n.new('ShaderNodeOutputMaterial');l.new(em.outputs[0],output.inputs['Surface'])
image=bpy.data.images.new('WarmOak_BaseColor',1024,1024);image.colorspace_settings.name='sRGB';tex=n.new('ShaderNodeTexImage');tex.image=image;n.active=tex;o.data.materials.append(m)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=8;scene.render.bake.margin=4
bpy.ops.object.bake(type='EMIT');image.filepath_raw=str(out/'WarmOak_BaseColor.png');image.file_format='PNG';image.save()
print('WARM_OAK_BAKED')
