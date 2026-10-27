import bpy
for image in bpy.data.images:
 if image.source in {'FILE','GENERATED'} and not image.packed_file:
  try:image.pack()
  except RuntimeError:pass
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
