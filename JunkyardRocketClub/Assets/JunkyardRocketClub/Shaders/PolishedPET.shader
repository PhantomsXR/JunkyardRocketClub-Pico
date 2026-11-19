Shader "JunkyardRocketClub/Polished PET"
{
 Properties { _GlassTint("PET transmission tint",Color)=(.93,.98,1,1) _GlassOpacity("Wall density",Range(0,1))=.025 _GlassSmoothness("Polished PET",Range(0,1))=.88 _EdgeOpacity("Edge thickness",Range(0,1))=.85 _Dissolve("Breakup",Range(0,1))=0 _NormalMap("Moulding normal",2D)="bump"{} _NormalScale("Moulding strength",Range(0,1))=.12 [HideInInspector] _AssemblyPET("XR assembly PET finish",Float)=0 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+100"}
  Pass
  {
   Name "Clear coated PET" Tags {"LightMode"="UniversalForward"} Blend One OneMinusSrcAlpha ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   // Independent URP features: mobile enables blending AND box projection together.
   // A single mutually exclusive set lets URP strip every variant from the player.
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
   // Preserve dielectric specular while premultiplying only the transmitted wall tint.
   #define _SURFACE_TYPE_TRANSPARENT 1
   #define _ALPHAPREMULTIPLY_ON 1
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "ClubAtmosphere.hlsl"
   TEXTURE2D(_NormalMap);SAMPLER(sampler_NormalMap);
   CBUFFER_START(UnityPerMaterial)
   half4 _GlassTint;half _GlassOpacity,_GlassSmoothness,_EdgeOpacity,_Dissolve,_NormalScale,_AssemblyPET;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half4 tangentWS:TEXCOORD2;float2 uv:TEXCOORD3;half fog:TEXCOORD4;half heightOS:TEXCOORD5;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A a){V v=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);VertexPositionInputs p=GetVertexPositionInputs(a.positionOS.xyz);v.positionCS=p.positionCS;v.positionWS=p.positionWS;v.normalWS=TransformObjectToWorldNormal(a.normalOS);v.tangentWS=half4(TransformObjectToWorldDir(a.tangentOS.xyz),a.tangentOS.w*GetOddNegativeScale());v.uv=a.uv;v.fog=ComputeFogFactor(p.positionCS.z);v.heightOS=a.positionOS.y;return v;}
   half4 Frag(V v):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
    half3 n=normalize(v.normalWS),view=GetWorldSpaceNormalizeViewDir(v.positionWS);half3 tangent=normalize(v.tangentWS.xyz);half3 bitangent=cross(n,tangent)*v.tangentWS.w;
    half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,v.uv),_NormalScale);n=normalize(tangent*detail.x+bitangent*detail.y+n*detail.z);
    half NoV=saturate(dot(n,view));
    half fresnel=.04h+.96h*pow(1-NoV,5);
    half alpha=saturate(_GlassOpacity+(1-_GlassOpacity)*fresnel*_EdgeOpacity);
    half rim=0,neck=0,smoothness=_GlassSmoothness;
    half3 tint=_GlassTint.rgb;
    UNITY_BRANCH if(_AssemblyPET>.5h)
    {
     // The smooth shell defines coverage. Normal-map detail stays in the reflections.
     rim=pow(1-saturate(dot(normalize(v.normalWS),view)),2.1h);
     neck=1-smoothstep(-.455h,-.37h,v.heightOS);
     alpha=saturate(alpha+.025h+(1-alpha)*(.42h*rim+.12h*neck));
     tint*=lerp(half3(.59h,.76h,.78h),half3(.36h,.52h,.54h),neck);
     smoothness=min(smoothness,.76h);
    }
    InputData input=(InputData)0;input.positionWS=v.positionWS;input.positionCS=v.positionCS;input.normalWS=n;input.viewDirectionWS=view;input.shadowCoord=TransformWorldToShadowCoord(v.positionWS);input.bakedGI=SampleSH(n);input.shadowMask=1;input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
    SurfaceData wall=(SurfaceData)0;wall.albedo=tint;wall.smoothness=smoothness;wall.occlusion=1;wall.alpha=alpha;wall.normalTS=half3(0,0,1);
    half4 color=UniversalFragmentPBR(input,wall);
    UNITY_BRANCH if(_AssemblyPET>.5h)
    {
     // Roll off concentrated highlights before adding the faint grazing reflection.
     half peak=max(color.r,max(color.g,color.b));
     half excess=max(peak-.24h,0);
     color.rgb*=min(1,(.24h+excess/(1+2.4h*excess))/max(peak,.001h));
     color.rgb+=rim*half3(.043h,.075h,.09h)*(1-.45h*neck);
    }
    color.rgb=ClubAtmospherePremultiplied(color.rgb,alpha,v.positionWS,v.fog);
    // Fade both premultiplied reflection and coverage together during existing transitions.
    return half4(color.rgb,alpha)*(1-_Dissolve);
   }
   ENDHLSL
  }
 }
}
