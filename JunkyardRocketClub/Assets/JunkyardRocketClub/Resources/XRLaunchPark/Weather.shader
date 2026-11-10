Shader "JRC/XR/Weather"
{
 Properties { _Snow("Snowflake",Float)=0 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Snow;
   CBUFFER_END
   struct A {float4 p:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 p:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.p=TransformObjectToHClip(i.p.xyz);o.color=i.color;o.uv=i.uv;return o;}
   float4 Frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.uv*2-1;float r=length(p);
    float rain=(1-smoothstep(.15,1,abs(p.x)))*(1-smoothstep(.5,1,abs(p.y)));
    float flake=(1-smoothstep(.25,1,r))*(.7+.3*abs(cos(atan2(p.y,p.x)*3)));
    return float4(i.color.rgb,i.color.a*lerp(rain,flake,_Snow));
   }
   ENDHLSL
  }
 }
}
