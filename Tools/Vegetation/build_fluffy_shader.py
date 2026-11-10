"""Make a project-owned derivative of the installed foliage shader.
Retains the vendor alpha textures, shaped normals, gradient lighting and all URP
passes; adds rooted tabletop wind/contact and the same fade in every depth pass.
The installed vendor shader is never edited.
"""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[2]/'JunkyardRocketClub/Assets'
source=root/'Stylized Trees Pack/Shared/Shaders/Foliage.shader'
target=root/'JunkyardRocketClub/Resources/XRLaunchPark/FluffyGroundcover.shader'
s=source.read_text().replace('Shader "Growth/Foliage"','Shader "JRC/XR/Fluffy Groundcover"').replace('AlphaToMask Off','AlphaToMask On')
s=s.replace('HLSLINCLUDE','HLSLINCLUDE\n        #include "FluffyGroundcover.hlsl"',1)
# Wind UV belongs to the shared scene wind, not the per-material constant buffer.
# Keeping this undeclared material property in the vendor CBUFFER breaks URP's
# GPU Resident Drawer. The project include declares it once as a global instead.
s,n=re.subn(r'float4 _Growth_WindNoise_ST;', '', s);assert n==7,n
s,n=re.subn(r'(struct Attributes\s*\{)',r'\1\n                float4 jrcRootOS : TEXCOORD2;',s);assert n==7,n
s,n=re.subn(r'(struct PackedVaryings\s*\{)',r'\1\n                float4 jrcRootWS : TEXCOORD7;',s);assert n==7,n
s,n=re.subn(r'(UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO\(\s*output\s*\);)',r'\1\n                output.jrcRootWS = float4(mul(GetObjectToWorldMatrix(),float4(input.jrcRootOS.xyz,1)).xyz,input.jrcRootOS.w);',s);assert n==7,n
s,n=re.subn(r'float3 vertexValue = Wind107;',r'float3 vertexValue = JRCDeformCover(input.positionOS.xyz,Wind107,input.jrcRootOS,GetObjectToWorldMatrix(),GetWorldToObjectMatrix());',s);assert n==7,n
s,n=re.subn(r'(tex2D\( _Albedo, uv_Albedo \).a \* dither6_g62669)',r'\1 * JRCCoverVisibility(input.jrcRootWS.xyz)',s);assert n==7,n
# Apply the same baked root/canopy contact field to forward and GBuffer colour.
s,n=re.subn(r'(float3 Color = [^\n]*\.rgb;)',r'\1\n                Color *= JRCContactShade(PositionWS);',s);assert n==2,n
# Drop Amplify's serialized graph trailer: the shader is a maintained derivative.
s=s.split('/*ASEBEGIN')[0]
s=s.replace('Fallback "UnityEditor.ShaderGraphUnlitGUI"','')
target.write_text('// Project derivative; regenerate with Tools/Vegetation/build_fluffy_shader.py.\n'+s)
print(target)
