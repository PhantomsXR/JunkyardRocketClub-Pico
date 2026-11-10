Shader "JRC/XR/Stylized Pond"
{
 Properties
 {
  _DeepColor("Deep turquoise",Color)=(.13,.46,.52,1)
  _ShoreColor("Shallow mint",Color)=(.42,.76,.71,1)
  _FoamColor("Shoreline cream",Color)=(.83,.94,.85,1)
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _DeepColor,_ShoreColor,_FoamColor;
   CBUFFER_END
   struct Attributes {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings Vert(Attributes i)
   {
    UNITY_SETUP_INSTANCE_ID(i);Varyings o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(i.vertex.xyz);o.positionCS=TransformWorldToHClip(o.world);o.uv=i.uv;return o;
   }
   half4 Frag(Varyings i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.uv-.5;float radius=length(p)*2;float t=_Time.y*.16;
    half shallow=smoothstep(.38,1,radius);half3 color=lerp(_DeepColor.rgb,_ShoreColor.rgb,shallow);
    float wave=sin(i.uv.x*95+i.uv.y*31+t)*sin(i.uv.y*71-i.uv.x*23-t*.8);
    half glint=pow(saturate(wave),14)*.10;
    half edge=smoothstep(.950,.995,radius+sin(i.uv.x*44+i.uv.y*36+t)*.009);
    half inner=smoothstep(.83,.88,radius)* (1-smoothstep(.89,.92,radius));
    color=lerp(color,_FoamColor.rgb,edge*.82+inner*.12);color+=glint;
    Light main=GetMainLight(TransformWorldToShadowCoord(i.world));color*=lerp(.76,1,main.shadowAttenuation);
    return half4(color,1);
   }
   ENDHLSL
  }
 }
}
