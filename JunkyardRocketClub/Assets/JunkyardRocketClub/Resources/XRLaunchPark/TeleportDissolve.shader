Shader "JRC/XR/Teleport Dissolve"
{
 Properties {_Tint("Tint",Color)=(.6,.9,1,1) _Dissolve("Dissolve",Range(0,1))=0 _DissolveDensity("Dissolve Density",Float)=145}
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest"}
  Cull Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Tint;float _Dissolve,_DissolveDensity;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 p:SV_POSITION;float3 local:TEXCOORD0;half light:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.p=TransformObjectToHClip(i.p.xyz);o.local=i.p.xyz;o.light=.6+.4*abs(TransformObjectToWorldNormal(i.normal).y);return o;}
   half4 Frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float noise=frac(sin(dot(floor(i.local*_DissolveDensity),float3(12.98,78.23,35.71)))*43758.54);clip(noise-lerp(-.01,1.01,_Dissolve));half edge=1-smoothstep(0,.10,noise-_Dissolve);return half4(lerp(_Tint.rgb*i.light,half3(.6,1,1),edge),1);}
   ENDHLSL
  }
 }
}
