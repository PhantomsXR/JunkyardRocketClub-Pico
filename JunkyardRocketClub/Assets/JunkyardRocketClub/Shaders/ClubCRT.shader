Shader "JunkyardRocketClub/CRT Phosphor"
{
 Properties {
  _MainTex("Terminal image",2D)="black"{}
  _ScanStrength("Scan line strength",Range(0,0.25))=0.10
  _Curvature("Lens distortion",Range(0,0.1))=0.018
  _Glow("Phosphor glow",Range(0,0.4))=0.13
  _FlipY("Flip render texture",Float)=0
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Name "CRT" Cull Back ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
    float4 _MainTex_TexelSize;float _ScanStrength,_Curvature,_Glow,_FlipY;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings Vert(Attributes a){Varyings o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o;}
   half4 Frag(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.uv*2-1;
    float2 uv=(p*(1+_Curvature*dot(p,p))+1)*.5;
    float2 q=abs(p)-float2(.92,.90);
    float corner=length(max(q,0))+min(max(q.x,q.y),0)-.085;
    float mask=1-smoothstep(-.004,.004,corner);
    if(_FlipY>.5)uv.y=1-uv.y;
    half3 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
    float2 t=_MainTex_TexelSize.xy*2;
    half3 glow=(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+float2(t.x,0)).rgb+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-float2(t.x,0)).rgb+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+float2(0,t.y)).rgb+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-float2(0,t.y)).rgb)*.25;
    // Attenuate fine patterns in the distance to avoid XR shimmer. No strobing or rolling bars.
    float scanPhase=uv.y*465;
    float resolved=1-saturate(fwidth(scanPhase));
    float scan=1-_ScanStrength*resolved*(.5+.5*cos(scanPhase*6.2831853));
    float triad=1-.035*(1-saturate(fwidth(uv.x*620)))*(.5+.5*cos(uv.x*620*6.2831853));
    float vignette=1-.12*dot(p,p);
    float noise=frac(sin(dot(floor(uv*float2(1240,930)),float2(12.9898,78.233)))*43758.5453)-.5;
    c=(c+glow*_Glow)*scan*triad*vignette+noise*.002;
    float reflection=pow(saturate(1-abs(p.x*.5+p.y-.78)*3),12)*.012;
    return half4(lerp(half3(.008,.017,.014),c+reflection,mask),1);
   }
   ENDHLSL
  }
 }
}
