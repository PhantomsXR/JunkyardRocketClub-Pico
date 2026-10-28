Shader "JunkyardRocketClub/Lake Contact Mask"
{
 Properties { [HideInInspector] _ContactSource("Source mask",2D)="black"{} [HideInInspector] _ContactBlur("Horizontal filter",2D)="black"{} }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Name "Submerged silhouette" Cull Off ZTest Always ZWrite Off Blend One One ColorMask R
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "ClubLakeWaves.hlsl"
   float4 _ContactRect;
   struct A {float3 positionOS:POSITION;};
   struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
   V Vert(A i)
   {
    V o;o.world=TransformObjectToWorld(i.positionOS);float2 clip=(o.world.xz-_ContactRect.xy)/_ContactRect.zw*2-1;
    #if UNITY_UV_STARTS_AT_TOP
     clip.y=-clip.y;
    #endif
    o.positionCS=float4(clip,0,1);return o;
   }
   half4 Frag(V i):SV_Target
   {clip(.032+ClubLakeWave(i.world.xz)+.006-i.world.y);return 1;}
   ENDHLSL
  }
  Pass
  {
   Name "Horizontal contact filter" Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_ContactSource);SAMPLER(sampler_ContactSource);
   float4 _ContactRect;
   struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
   V Vert(uint id:SV_VertexID){V o;o.positionCS=GetFullScreenTriangleVertexPosition(id);o.uv=GetFullScreenTriangleTexCoord(id);return o;}
   half4 Frag(V i):SV_Target
   {
    static const half weight[6]={.204,.176,.121,.065,.027,.009};half sum=0;
    [unroll] for(int k=-5;k<=5;k++)sum+=SAMPLE_TEXTURE2D(_ContactSource,sampler_ContactSource,i.uv+float2(k*.009/_ContactRect.z,0)).r*weight[abs(k)];
    return half4(sum,0,0,1);
   }
   ENDHLSL
  }
  Pass
  {
   Name "Soft exterior contact band" Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_ContactSource);SAMPLER(sampler_ContactSource);
   TEXTURE2D(_ContactBlur);SAMPLER(sampler_ContactBlur);
   float4 _ContactRect;
   struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
   V Vert(uint id:SV_VertexID){V o;o.positionCS=GetFullScreenTriangleVertexPosition(id);o.uv=GetFullScreenTriangleTexCoord(id);return o;}
   half4 Frag(V i):SV_Target
   {
    static const half weight[6]={.204,.176,.121,.065,.027,.009};half sum=0;
    [unroll] for(int k=-5;k<=5;k++)sum+=SAMPLE_TEXTURE2D(_ContactBlur,sampler_ContactBlur,i.uv+float2(0,k*.009/_ContactRect.w)).r*weight[abs(k)];
    half centre=SAMPLE_TEXTURE2D(_ContactSource,sampler_ContactSource,i.uv).r;
    return half4(smoothstep(.18,.48,sum)*(1-centre),saturate(sum*2)*(1-centre),centre,1);
   }
   ENDHLSL
  }
 }
}
