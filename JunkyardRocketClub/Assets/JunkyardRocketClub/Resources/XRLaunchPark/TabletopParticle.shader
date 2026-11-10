Shader "JRC/XR/Tabletop Particle"
{
 Properties {_Soft("Soft sparkle or ribbon",Range(0,1))=1 _Ring("Pressure ring",Range(0,1))=0 _Shard("Thin PET edge",Range(0,1))=0 _Width("Silhouette width",Range(.01,1))=1 _Height("Silhouette height",Range(.01,1))=1}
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
   float _Soft,_Ring,_Shard,_Width,_Height;
   CBUFFER_END
   struct A {float4 p:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 p:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.p=TransformObjectToHClip(i.p.xyz);o.color=i.color;o.uv=i.uv;return o;}
   float4 Frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 shape=(i.uv*2-1)/float2(max(_Width,.01),max(_Height,.01));
    float radius=length(shape);float a=saturate(1-radius);
    float rect=step(abs(shape.x),1.0)*step(abs(shape.y),1.0);
    float ring=1-smoothstep(.025,.085,abs(radius-.72));
    float2 uv=shape*.5+.5;
    float edge=smoothstep(0,.06,uv.x-.12*uv.y)*smoothstep(0,.06,1-uv.x-.18*(1-uv.y));
    return float4(i.color.rgb,i.color.a*lerp(lerp(rect,a*a,_Soft),ring,_Ring)*lerp(1,edge,_Shard));
   }
   ENDHLSL
  }
 }
}
