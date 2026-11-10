"""True orthographic, matched-scale references for Hunyuan multi-image generation."""
import bpy, math
from pathlib import Path
from mathutils import Vector
out=Path(__file__).parent/'references';out.mkdir(exist_ok=True)
scene=bpy.context.scene
for o in scene.objects:
    if o.type=='MESH':o.hide_render=o.name!='Projector_HIGH';o.hide_viewport=o.hide_render
scene.world.use_nodes=True
scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.72,.76,.76,1)
scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.7
for name,at,power,size in [('Key',(.3,-.4,.8),60,.8),('Fill',(-.4,-.2,.4),25,.6),('Rim',(.1,.5,.5),45,.5)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=at;o.rotation_euler=(Vector((0,0,.025))-o.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('Orthographic');data.type='ORTHO';data.ortho_scale=.47
cam=bpy.data.objects.new('Orthographic',data);scene.collection.objects.link(cam);scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.device='CPU'
scene.render.resolution_x=1024;scene.render.resolution_y=1024;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
scene.view_settings.view_transform='AgX'
scene.view_settings.exposure=-1.5
for name,at in [('projector-front',(0,-1,.026)),('projector-left',(-1,0,.026)),('projector-top',(0,0,1))]:
    cam.location=at;cam.rotation_euler=(Vector((0,0,.026))-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
print('XR_ORTHOGRAPHIC_REFERENCES_READY',str(out))
