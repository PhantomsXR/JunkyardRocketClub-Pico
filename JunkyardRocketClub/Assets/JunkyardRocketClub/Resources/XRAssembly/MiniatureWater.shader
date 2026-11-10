Shader "JunkyardRocketClub/XR Miniature Water"
{
 Properties { _LakeCenter("Lake centre XZ",Vector)=(0,.66,0,0) _LakeExtent("Lake radius XZ",Vector)=(.453,.242,0,0) _LakeAxes("Lake axes",Vector)=(1,0,0,1) }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _LakeCenter,_LakeExtent,_LakeAxes;
   CBUFFER_END
   struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 p:SV_POSITION;float3 world:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.world);return o;}
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.world.xz;float t=_Time.y*.14;
    float a=dot(p,float2(165,72))+t,b=dot(p,float2(-80,188))-t*.8;
    float ripple=sin(a)*.52+sin(b)*.28+sin(a*1.61+b)*.20;
    float3 n=normalize(float3(-cos(a)*.065-cos(b)*.025,1,-cos(a)*.025-cos(b)*.07));
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));float3 view=GetWorldSpaceNormalizeViewDir(i.world);
    float spec=pow(saturate(dot(n,normalize(view+light.direction))),150)*1.15;
    float fres=pow(1-saturate(dot(n,view)),4);
    // Analytic shallow shoreline follows the authored lake, without a depth-texture dependency.
    float2 lakeDelta=p-_LakeCenter.xy;float2 lakeLocal=float2(dot(lakeDelta,_LakeAxes.xy),dot(lakeDelta,_LakeAxes.zw));
    float shore=saturate((length(lakeLocal/max(_LakeExtent.xy,.001))-.65)/.40);
    half3 deep=half3(.012,.16,.18),shallow=half3(.055,.38,.34);
    half3 reflection=GlossyEnvironmentReflection(reflect(-view,n),i.world,.18,1);
    float caustic=pow(saturate(sin(a*.60)*sin(b*.54)),8)*shore*.045;
    half3 color=lerp(deep,shallow,shore*.75)+ripple*.009+caustic;
    color*=lerp(.55,1,light.shadowAttenuation);color+=spec*light.color*light.shadowAttenuation+reflection*(.12+fres*.50);
    return half4(color,1);
   }
   ENDHLSL
  }
 }
}
