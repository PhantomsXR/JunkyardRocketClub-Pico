Shader "JunkyardRocketClub/Projection"
{
 Properties { _BaseColor("Projection color",Color)=(0.1,0.85,0.95,0.35) _RimStrength("Contour alpha",Range(0,1))=.5 _Bands("Reconstruction lines",Range(0,1))=.15 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;half _RimStrength,_Bands;
   CBUFFER_END
   struct A{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(i.n);return o;}
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half facing=saturate(abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.world))));half rim=pow(1-facing,2.8);
    // Fine, static surface reconstruction. No moving scan bars or flicker.
    float grid=frac(i.world.y*210);half stripe=(1-smoothstep(.025,.10,grid))*_Bands;
    half3 shade=_BaseColor.rgb*(.75+facing*.35+rim*.95+stripe*.12);
    return half4(shade,saturate(_BaseColor.a+rim*_RimStrength+stripe*.07));
   }
   ENDHLSL
  }
 }
}
