# MR tabletop vegetation update

The new GHIBLI pack is used for six ordinary trees, perimeter shrubs and a small flower accent. Its imported URP Shader Graph materials are retained through project-owned material variants. Native decorative colliders are removed from scene instances and every decorative node uses Ignore Raycast.

The fluffy carpet uses the Bush 001–003 meshes and foliage alpha texture from Stylized Tree Pack (the asset pictured by the user). Approximately 900 low, overlapping clumps are baked into one mesh and material. Inner-shore clumps are smaller to keep the walking path clear. Perimeter density falls with a power curve; clump dimensions shrink toward the edge and the foliage shader applies a separate alpha fade. Sparse Point Grass blades are now accents rather than the main carpet.

`MeadowStyle.asset` controls the common ground/foliage palette, wind, blade accents, cover dimensions and fade interval. Palette and wind changes apply through the Meadow editor; cover count/dimension changes require rebuilding the authored park. The original vendor materials and shaders are preserved. `Tools/Vegetation/build_fluffy_shader.py` regenerates the project foliage shader derivative. Its wind UV uniform is global so it remains compatible with Unity 6 GPU Resident Drawer.

The tabletop Pond material copies the existing mobile `Art/Materials/Lakeside/Lake.mat` and uses the same `JunkyardRocketClub/Lakeside Water` shader and flow texture. An opt-in tabletop coordinate mode anchors foam and ripples to the pond UV at any palm placement or scale. The mobile material retains the default world-coordinate mode. The mobile valley, world-space rock SDF, buoyancy components, reflection probe and camera setup are not attached to the tabletop scene.

MR tabletop mode, personal UI placement and the existing 1–4 player layout remain in use. Editor previews are artwork checks; hardware visual quality, OST contrast and headset frame time still require device verification. See the current acceptance JSON for actual automated validation results.
