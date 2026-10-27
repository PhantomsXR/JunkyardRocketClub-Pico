Shader "JunkyardRocketClub/Contained Liquid PBR"
{
 Properties { [HideInInspector] _SrcBlend("Source blend",Float)=1 [HideInInspector] _DstBlend("Destination blend",Float)=10 [HideInInspector] _AbsorptionPass("Transmission layer",Float)=0  [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull mode",Float)=2 _Absorption("Absorption per metre",Vector)=(1.2,.4,.15,0)  _WaterTint("Liquid tint",Color)=(.13,.62,.77,1) _Carbonation("Dissolved bubbles",Range(0,1))=0 _Agitation("Recent disturbance",Range(0,1))=0 _IsSurface("Meniscus",Float)=0 _LiquidPlane("Local surface plane",Vector)=(0,1,0,0) _Dissolve("Breakup",Range(0,1))=0 _WaterSmoothness("Surface finish",Range(0,1))=.92 _Radius("Interior radius",Float)=.05 _MinY("Interior bottom",Float)=-.1 _MaxY("Interior top",Float)=.1 _WaveStrength("Ripple",Float)=.001 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
  Pass
  {
   Name "Absorption meniscus and microbubbles" Tags {"LightMode"="UniversalForward"} Blend [_SrcBlend] [_DstBlend] ZWrite Off Cull [_Cull]
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
   #define _ALPHAPREMULTIPLY_ON 1
   #define _SURFACE_TYPE_TRANSPARENT 1
   #define _SPECULAR_SETUP 1
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "ClubAtmosphere.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _WaterTint;float4 _LiquidPlane,_Absorption;half _AbsorptionPass,_Carbonation,_Agitation,_IsSurface,_Dissolve,_WaterSmoothness;float _Radius,_MinY,_MaxY,_WaveStrength;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float3 positionOS:TEXCOORD1;half3 normalWS:TEXCOORD2;float2 uv:TEXCOORD3;half fog:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A a){V v=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);VertexPositionInputs p=GetVertexPositionInputs(a.positionOS.xyz);v.positionCS=p.positionCS;v.positionWS=p.positionWS;v.positionOS=a.positionOS.xyz;v.normalWS=TransformObjectToWorldNormal(a.normalOS);v.uv=a.uv;v.fog=ComputeFogFactor(p.positionCS.z);return v;}
   // Keep noise arithmetic in float: half loses the fractional part at this magnitude.
   float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float InteriorRadius(float y)
   {
    float t=saturate(y/max(.001,(_MaxY-_MinY)/.935)+.5);
    float r=t<.09?lerp(.30,.34,smoothstep(0,.09,t)):t<.30?lerp(.34,1,smoothstep(.09,.30,t)):t>.91?lerp(1,.78,smoothstep(.91,1,t)):1;
    return _Radius*r;
   }
   // Straight view-ray approximation through the clipped, tapered interior.
   // Beer-Lambert uses optical path length, never height below the free surface.
   float OpticalPath(float3 p,float3 viewWS)
   {
    float3 ray=normalize(TransformWorldToObjectDir(-viewWS));
    float a=dot(ray.xz,ray.xz),b=dot(p.xz,ray.xz),c=dot(p.xz,p.xz)-_Radius*_Radius;
    float exitSide=a>.00001?(-b+sqrt(max(0,b*b-a*c)))/a:1000;
    float exitEnd=abs(ray.y)>.00001?((ray.y>0?_MaxY:_MinY)-p.y)/ray.y:1000;
    float toPlane=dot(ray,_LiquidPlane.xyz);
    float exitSurface=toPlane>.00001?(_LiquidPlane.w-dot(p,_LiquidPlane.xyz))/toPlane:1000;
    float distance=max(0,min(exitSide,min(exitEnd,exitSurface))),stepSize=distance/6,inside=0;
    [unroll]for(int i=0;i<6;i++)
    {
     float3 samplePosition=p+ray*((i+.5)*stepSize);
     float boundary=length(samplePosition.xz)-InteriorRadius(samplePosition.y);
     inside+=1-smoothstep(-max(.0001,stepSize*.2),max(.0001,stepSize*.2),boundary);
    }
    return inside*stepSize*length(TransformObjectToWorldDir(ray,false));
   }
   half4 Frag(V v,FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
    float signedDepth=_LiquidPlane.w-dot(v.positionOS,_LiquidPlane.xyz);clip(signedDepth+.0008);
    half3 n=normalize(v.normalWS)*IS_FRONT_VFACE(facing,1,-1),view=GetWorldSpaceNormalizeViewDir(v.positionWS);
    // Coloured transmission must multiply the existing framebuffer per RGB channel.
    // Alpha alone would preserve unwanted green/blue background light in dark cola.
    [branch]if(_AbsorptionPass>.5)
    {
     half3 transmission=exp(-_Absorption.rgb*OpticalPath(v.positionOS,view));
     transmission=lerp(half3(1,1,1),transmission,(_ClubAtmosphere.w>.5?ClubAtmosphereTransmission(v.positionWS):ComputeFogIntensity(v.fog))*(1-_Dissolve));
     return half4(transmission,1);
    }
    float2 ripple=float2(cos(v.positionOS.x*85+_Time.y*2),sin(v.positionOS.z*97-_Time.y*1.7))*_WaveStrength*15*_IsSurface;n=normalize(n+TransformObjectToWorldDir(float3(ripple.x,0,ripple.y)));
    half rim=pow(1-abs(dot(n,view)),5);
    // Rise follows the liquid's gravity-aligned plane, including an inverted bottle.
    float bubbleHeight=dot(v.positionOS,_LiquidPlane.xyz)/max(.01,_MaxY-_MinY);
    float2 bubblesUV=float2(v.uv.x*28,bubbleHeight*36-_Time.y*(.6+_Carbonation*1.9));float2 cell=floor(bubblesUV);float seed=Hash(cell);float2 b=frac(bubblesUV)-.5+half2(Hash(cell+2)-.5,0)*.28;float bubbleDistance=length(b),aa=clamp(fwidth(bubbleDistance),.012,.04);half bubble=(1-smoothstep(.08-aa,.08+aa,bubbleDistance))*step(seed,_Carbonation*(.10+.22*_Agitation))*(1-_IsSurface)*step(.001,_Carbonation);
    half meniscus=1-smoothstep(.0005,.004,abs(signedDepth));half foam=_Carbonation*_Agitation*meniscus*lerp(1,smoothstep(.25,.5,length(v.uv-.5)),_IsSurface)*(.02+.045*pow(sin(v.uv.x*93+_Time.y)*.5+.5,4));
    InputData input=(InputData)0;input.positionWS=v.positionWS;input.positionCS=v.positionCS;input.normalWS=n;input.viewDirectionWS=view;input.shadowCoord=TransformWorldToShadowCoord(v.positionWS);input.bakedGI=SampleSH(n);input.shadowMask=1;input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
    // Liquid/air is about 2%; the liquid/PET interface is weaker. Both are non-metals.
    half f0=lerp(.003h,.02h,_IsSurface),fresnel=f0+(1-f0)*rim;
    half alpha=saturate(fresnel+meniscus*.015+bubble*.10+foam);
    SurfaceData surface=(SurfaceData)0;surface.smoothness=_WaterSmoothness;surface.occlusion=1;surface.specular=f0.xxx;surface.alpha=alpha;surface.normalTS=half3(0,0,1);
    half3 lit=UniversalFragmentPBR(input,surface).rgb;
    lit+=bubble*half3(.72,.85,.90)*.12+foam;
    return half4(ClubAtmospherePremultiplied(lit,alpha,v.positionWS,v.fog),alpha)*(1-_Dissolve);
   }
   ENDHLSL
  }
 }
}
