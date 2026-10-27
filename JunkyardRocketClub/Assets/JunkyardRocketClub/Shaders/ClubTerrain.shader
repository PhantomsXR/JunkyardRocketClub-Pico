Shader "JunkyardRocketClub/Lakeside Terrain"
{
 Properties { _Smoothness("Ground finish",Range(0,1))=.12 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "ClubAtmosphere.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half _Smoothness;
   CBUFFER_END
   struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR;};
   struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
   V Vert(A a){V v;v.positionWS=TransformObjectToWorld(a.positionOS.xyz);v.positionCS=TransformWorldToHClip(v.positionWS);v.normalWS=TransformObjectToWorldNormal(a.normalOS);v.color=a.color;v.fog=ComputeFogFactor(v.positionCS.z);return v;}
   half4 Frag(V v):SV_Target
   {
    InputData input=(InputData)0;input.positionWS=v.positionWS;input.positionCS=v.positionCS;input.normalWS=normalize(v.normalWS);input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(v.positionWS);input.shadowCoord=TransformWorldToShadowCoord(v.positionWS);input.bakedGI=SampleSH(input.normalWS);input.shadowMask=1;input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
    SurfaceData ground=(SurfaceData)0;ground.albedo=v.color.rgb;ground.smoothness=_Smoothness;ground.occlusion=1;ground.alpha=1;ground.normalTS=half3(0,0,1);
    half3 color=UniversalFragmentPBR(input,ground).rgb;return half4(ClubAtmosphereColor(color,v.positionWS,v.fog),1);
   }
   ENDHLSL
  }
  Pass
  {
   Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R
   HLSLPROGRAM
   #pragma vertex DepthOnlyVertex
   #pragma fragment DepthOnlyFragment
   #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
   ENDHLSL
  }
 }
}
