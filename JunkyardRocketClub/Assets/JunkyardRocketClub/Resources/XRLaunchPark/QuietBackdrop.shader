Shader "JRC/XR/Quiet Gradient Sky"
{
 Properties {_Top("Top",Color)=(.12,.22,.27,1) _Horizon("Horizon",Color)=(.31,.44,.46,1) _Bottom("Bottom",Color)=(.17,.29,.32,1)}
 SubShader
 {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Top,_Horizon,_Bottom;
   CBUFFER_END
   struct A {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 positionCS:SV_POSITION;float3 direction:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(i.vertex.xyz);o.direction=i.vertex.xyz;return o;}
   half4 Frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float y=normalize(i.direction).y;return half4(y>=0?lerp(_Horizon.rgb,_Top.rgb,smoothstep(0,.8,y)):lerp(_Horizon.rgb,_Bottom.rgb,smoothstep(0,.9,-y)),1);}
   ENDHLSL
  }
 }
}
