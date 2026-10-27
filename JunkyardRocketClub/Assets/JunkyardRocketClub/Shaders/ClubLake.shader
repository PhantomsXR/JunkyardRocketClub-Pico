Shader "JunkyardRocketClub/Lakeside Water"
{
 Properties { _BaseColor("Deep water",Color)=(.06,.35,.40,1) _Shallow("Sky reflection",Color)=(.32,.64,.73,1) }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" } Pass {
 Tags {"LightMode"="UniversalForward"} Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_fog
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "ClubAtmosphere.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseColor,_Shallow;
 CBUFFER_END
 struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;half fog:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V Vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float2 p=i.world.xz;float a=dot(p,float2(.9,.3))*3+_Time.y*.48;float b=dot(p,float2(-.2,.8))*5-_Time.y*.28;
 float3 n=normalize(float3(-cos(a)*.035,1,-cos(b)*.026));float3 v=GetWorldSpaceNormalizeViewDir(i.world);
 float fresnel=pow(1-saturate(dot(n,v)),3);float ripple=smoothstep(.74,.97,sin(a)*sin(b));
 Light sun=GetMainLight();float spec=pow(saturate(dot(n,normalize(v+sun.direction))),180);
 half3 c=lerp(_BaseColor.rgb,_Shallow.rgb,.2+fresnel*.7)+ripple*.024+spec*sun.color*.4;
 return half4(ClubAtmosphereColor(c,i.world,i.fog),1);}
 ENDHLSL
 }}
}