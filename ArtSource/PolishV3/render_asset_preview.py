import bpy,math
from mathutils import Vector
scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.device='CPU';scene.render.resolution_x=640;scene.render.resolution_y=720;scene.render.resolution_percentage=100
scene.world.color=(.75,.80,.82)
for o in scene.objects:
 if o.type in {'CAMERA','LIGHT'}:o.hide_render=True
camera_data=bpy.data.cameras.new('Asset review camera');camera=bpy.data.objects.new('Asset review camera',camera_data);scene.collection.objects.link(camera);camera.location=(4,-6,3.0);camera.rotation_euler=(Vector((0,0,1.5))-camera.location).to_track_quat('-Z','Y').to_euler();camera_data.type='ORTHO';camera_data.ortho_scale=4.1;scene.camera=camera
for name,at,power,size in [('Key',(2,-4,6),800,5),('Fill',(-4,-1,4),450,4),('Rim',(1,3,5),900,3)]:
 data=bpy.data.lights.new(name,type='AREA');data.energy=power;data.shape='DISK';data.size=size;o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=at;o.rotation_euler=(Vector((0,0,1.3))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.02));plane=bpy.context.object;mat=bpy.data.materials.new('Review ground');mat.diffuse_color=(.73,.80,.76,1);plane.data.materials.append(mat)
scene.render.image_settings.file_format='PNG';from pathlib import Path
scene.render.filepath=str(Path(__file__).resolve().parent/'Previews/Oak_LOD0.png');bpy.ops.render.render(write_still=True)
