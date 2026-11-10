"""Paint the Hunyuan low mesh with clean enamel/brass fields; bake directly to its new continuous UV surface.
This avoids selected-to-active ray misses in the earlier generated texture bake.
Original high model, maps, and reference images remain untouched.
"""
import bpy, math, json
from pathlib import Path
root=Path('/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub')
out=root/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRAssembly'
bpy.ops.wm.open_mainfile(filepath=str(root/'SourceArt/XRAssembly/ScenePolish/ProjectorRefined.blend'))
low=bpy.data.objects['Projector_LOD0']
for o in bpy.context.scene.objects:o.hide_render=o!=low;o.hide_viewport=o!=low;o.select_set(False)
low.hide_render=False;low.hide_viewport=False;low.select_set(True);bpy.context.view_layer.objects.active=low
mat=bpy.data.materials.new('Clean teal enamel and brass');mat.use_nodes=True;n=mat.node_tree.nodes;l=mat.node_tree.links;n.clear()
tc=n.new('ShaderNodeTexCoord');sub=n.new('ShaderNodeVectorMath');sub.operation='SUBTRACT';sub.inputs[1].default_value=(.5,.5,0);l.new(tc.outputs['Generated'],sub.inputs[0]);mul=n.new('ShaderNodeVectorMath');mul.operation='MULTIPLY';mul.inputs[1].default_value=(.32,.1911,0);l.new(sub.outputs[0],mul.inputs[0]);r=n.new('ShaderNodeVectorMath');r.operation='LENGTH';l.new(mul.outputs[0],r.inputs[0])
def test(value,op,limit):
 a=n.new('ShaderNodeMath');a.operation=op;l.new(value,a.inputs[0]);a.inputs[1].default_value=limit;return a.outputs[0]
def mix(factor,color1,color2):
 a=n.new('ShaderNodeMixRGB');l.new(factor,a.inputs[0]);
 for k,c in [(1,color1),(2,color2)]:
  if isinstance(c,tuple):a.inputs[k].default_value=c
  else:l.new(c,a.inputs[k])
 return a.outputs[0]
inside=test(r.outputs['Value'],'LESS_THAN',.040)
trim=test(r.outputs['Value'],'LESS_THAN',.050)
separate=n.new('ShaderNodeSeparateXYZ');l.new(tc.outputs['Generated'],separate.inputs[0]);top=test(separate.outputs['Z'],'GREATER_THAN',.5)
mask=n.new('ShaderNodeMath');mask.operation='MULTIPLY';l.new(inside,mask.inputs[0]);l.new(top,mask.inputs[1]);lens=mask.outputs[0]
color=mix(trim,(.018,.115,.105,1),(.46,.30,.10,1));color=mix(lens,color,(.015,.46,.52,1))
metal=mix(trim,(.40,.40,.40,1),(.78,.78,.78,1));metal=mix(lens,metal,(.12,.12,.12,1))
rough=mix(trim,(.30,.30,.30,1),(.26,.26,.26,1));rough=mix(lens,rough,(.2,.2,.2,1))
em=n.new('ShaderNodeEmission');output=n.new('ShaderNodeOutputMaterial');l.new(em.outputs[0],output.inputs['Surface']);target=n.new('ShaderNodeTexImage');n.active=target;low.data.materials.clear();low.data.materials.append(mat)
for p in low.data.polygons:p.material_index=0
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=8;scene.render.bake.use_selected_to_active=False;scene.render.bake.margin=18
imgs={}
for name,socket in [('BaseColor',color),('Metal',metal),('Rough',rough)]:
 image=bpy.data.images.new('ProjectorRefined_'+name,2048,2048,alpha=True);image.colorspace_settings.name='sRGB' if name=='BaseColor' else 'Non-Color';target.image=image;l.new(socket,em.inputs['Color']);bpy.ops.object.bake(type='EMIT');imgs[name]=image
 if name=='BaseColor':image.filepath_raw=str(out/'ProjectorRefined_BaseColor.png');image.file_format='PNG';image.save()
# Shader uses R metal / A smoothness. Black unused UV space is harmless after generous dilation.
maskimage=bpy.data.images.new('ProjectorRefined_Mask',2048,2048,alpha=True);maskimage.colorspace_settings.name='Non-Color'
m=list(imgs['Metal'].pixels);r=list(imgs['Rough'].pixels);maskimage.pixels.foreach_set([v for i in range(0,len(m),4) for v in (m[i],1,0,1-r[i])]);maskimage.filepath_raw=str(out/'ProjectorRefined_Mask.png');maskimage.file_format='PNG';maskimage.save()
for im in bpy.data.images:
 try:im.pack()
 except:pass
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/XRAssembly/ScenePolish/ProjectorFinish.blend'),compress=True)
print('PROJECTOR_REFINISHED_2048')
