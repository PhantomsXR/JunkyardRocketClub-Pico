Shader "JunkyardRocketClub/Lakeside Water"
{
 Properties
 {
  _BaseColor("Deep turquoise",Color)=(.075,.46,.53,1)
  _Shallow("Shallow mint",Color)=(.30,.78,.77,1)
  _FoamColor("Warm white foam",Color)=(.92,.98,.88,1)
  _CrestColor("Painted wave crests",Color)=(.47,.85,.86,1)
  _SurfaceNoise("Flow and foam noise",2D)="gray"{}
  _ShoreField("Static rock shore distance",2D)="white"{}
  _ShoreFieldRect("Shore field world rect",Vector)=(-26,10.5,52,25)
  _RockFoamWidth("Rock foam width / metres",Range(.05,.4))=.12
  _FoamDistance("Intersection foam depth / metres",Range(.05,.6))=.18
  _FoamStrength("Foam visibility",Range(0,1))=1
  _ReflectionStrength("Environment reflection",Range(0,.5))=.10
  [HideInInspector] _DynamicContactMask("Moving contact",2D)="black"{}
  [HideInInspector] _DynamicContactRect("Moving contact rect",Vector)=(0,0,1,1)
  [HideInInspector] _DynamicContactActive("Moving contact enabled",Float)=0
  [HideInInspector] _DebugFoam("Foam validation",Float)=0
  [Toggle] _TabletopMode("MR tabletop coordinates",Float)=0
  _TabletopWaveScale("Tabletop wave height multiplier",Range(0,.1))=.018
  _TabletopShoreBlend("Tabletop sand shore transition",Range(0,1))=0
  _TabletopShoreWidth("Tabletop shore fade / authored metres",Range(.005,.05))=.022
  _TabletopShoreAxes("Tabletop shore radii / authored metres",Vector)=(.315,.238,0,0)
  _TabletopShoreTint("Tabletop wet sand tint",Color)=(.77,.71,.55,1)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
  Pass
  {
   Tags {"LightMode"="UniversalForward"} Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   #include "ClubAtmosphere.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseColor,_Shallow,_FoamColor,_CrestColor,_ShoreFieldRect,_DynamicContactRect;
   float _FoamDistance,_FoamStrength,_ReflectionStrength,_DebugFoam,_RockFoamWidth,_DynamicContactActive;
   float _TabletopMode,_TabletopWaveScale;float4 _JRCWeatherSurface;
   float _TabletopShoreBlend,_TabletopShoreWidth;float4 _TabletopShoreAxes,_TabletopShoreTint;
   CBUFFER_END
   TEXTURE2D(_SurfaceNoise);SAMPLER(sampler_SurfaceNoise);
   TEXTURE2D(_ShoreField);SAMPLER(sampler_ShoreField);
   TEXTURE2D(_DynamicContactMask);SAMPLER(sampler_DynamicContactMask);
   #include "ClubLakeWaves.hlsl"
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;half fog:TEXCOORD2;float2 lakeUV:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A i)
   {
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.p.xyz);
    o.lakeUV=i.uv;
    // The mobile lake keeps its world-metre coordinates. The miniature uses the
    // authored shoreline UV, so moving/scaling a palm-placed table cannot move its foam.
    float2 waveP=lerp(o.world.xz,(i.uv-.5)*float2(52,25)+float2(0,23),_TabletopMode);
    float scale=length(GetObjectToWorldMatrix()._m01_m11_m21);
    float amplitude=lerp(1,_TabletopWaveScale*scale,_TabletopMode);
    amplitude*=1+_TabletopMode*min(1.4,_JRCWeatherSurface.z*.12);
    float h=ClubLakeWave(waveP);o.world.y+=h*amplitude;
    o.normal=normalize(float3((h-ClubLakeWave(waveP+float2(.03,0)))/.03,1,(h-ClubLakeWave(waveP+float2(0,.03)))/.03));
    o.p=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 Frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=lerp(i.world.xz,(i.lakeUV-.5)*float2(52,25)+float2(0,23),_TabletopMode),uv=GetNormalizedScreenSpaceUV(i.p);
    float ellipse=dot((p-float2(0,23))/float2(26,12.5),(p-float2(0,23))/float2(26,12.5));
    float basinDepth=.852*(1-smoothstep(.48,1,ellipse));
    float shoreBlend=_TabletopMode*_TabletopShoreBlend;
    float shoreDistance=1,shoreCoverage=1;
    if(shoreBlend>.001)
    {
     float2 shoreQ=(i.lakeUV-.5)*2;
     float shoreRadius=length(shoreQ);
     float2 shoreDirection=shoreQ/max(.001,shoreRadius);
     float2 shoreMetric=shoreDirection/max(_TabletopShoreAxes.xy,.001);
     float shoreMetres=rsqrt(max(.001,dot(shoreMetric,shoreMetric)));
     shoreDistance=max(0,1-shoreRadius)*shoreMetres;
     shoreCoverage=smoothstep(0,max(.001,_TabletopShoreWidth),shoreDistance);
    }
    // MR needs no room depth texture or full-size underwater valley.
    float depth=basinDepth;
    if(_TabletopMode<.5)
    {
    float deviceDepth=SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
     deviceDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,deviceDepth);
    #endif
    float3 below=ComputeWorldSpacePosition(uv,deviceDepth,UNITY_MATRIX_I_VP);
    // Vertical metres keep the shore gradient consistent in top and oblique views.
    depth=max(0,i.world.y-below.y);
    // The authored flat garden remains in edit mode; the runtime valley has this same basin.
    // Ignore that preview floor while preserving depth intersections with sloped rock surfaces.
    float3 sceneNormal=normalize(cross(ddx(below),ddy(below))+float3(0,1e-6,0));
    float previewFloor=step(.995,abs(sceneNormal.y))*step(-.03,below.y)*step(below.y,.015);
    depth=lerp(depth,max(depth,basinDepth),previewFloor);
    }
    float t=_Time.y;
    half3 flow=SAMPLE_TEXTURE2D(_SurfaceNoise,sampler_SurfaceNoise,p*.095+float2(t*.009,-t*.006)).rgb;
    float2 foamUV=p*.65+(flow.gb-.5)*.22+float2(t*.023,-t*.017);
    half noise=SAMPLE_TEXTURE2D(_SurfaceNoise,sampler_SurfaceNoise,foamUV).r;
    float d=depth/max(.02,_FoamDistance);
    float reach=1-smoothstep(.30,1.0,d);
    float inner=1-smoothstep(.015,.060+flow.g*.018,depth);
    float outer=smoothstep(.38,.64,noise)*(1-smoothstep(.30,1.05,d));
    float swash=.5+.5*sin(d*10-t*1.25+flow.r*2);
    float lace=smoothstep(.76,.96,swash)*reach*smoothstep(.30,.55,noise);
    float rockDistance=SAMPLE_TEXTURE2D(_ShoreField,sampler_ShoreField,(p-_ShoreFieldRect.xy)/_ShoreFieldRect.zw).r*1.6-.38;
    float rockReach=1-smoothstep(.014,_RockFoamWidth,rockDistance);
    float rim=1-smoothstep(.006,.028,rockDistance);
    float rockSwash=smoothstep(.78,.95,.5+.5*sin(rockDistance*40-t*1.5+flow.g*2));
    float rockFoam=max(rim*.78*smoothstep(.32,.60,noise),max(smoothstep(.48,.65,noise)*rockReach*.72,rockSwash*rockReach*.60*smoothstep(.50,.64,noise)));
    float movingFoam=0;
    if(_DynamicContactActive>.5)
    {
     float2 movingUV=(p-_DynamicContactRect.xy)/_DynamicContactRect.zw;
     if(all(movingUV>=0)&&all(movingUV<=1))
     {
      half2 band=SAMPLE_TEXTURE2D(_DynamicContactMask,sampler_DynamicContactMask,movingUV).rg;
      movingFoam=max(band.r*.86,band.g*.84*smoothstep(.32,.62,noise));
     }
    }
    if(_DebugFoam>1.5)return half4(movingFoam*_FoamStrength,0,movingFoam*_FoamStrength,1);
    float foam=saturate(max(movingFoam,max(rockFoam,max(inner*.88,max(outer*.82,lace*.7)))))*_FoamStrength;
    // Foam must fade with the water at the sand contact instead of restoring
    // nearly full opacity and drawing a solid white border around the mesh.
    foam*=lerp(1,.28*smoothstep(.002,_TabletopShoreWidth,shoreDistance),shoreBlend);
    if(_DebugFoam>.5)return half4(foam,0,foam,1);
    float2 micro=float2(cos(p.x*.7+p.y*2.3+flow.g*2+t*1.2),cos(p.x*-1.8+p.y*1.1+flow.b*2-t*.8))*.008;
    float3 n=normalize(i.normal+float3(micro.x,0,micro.y));float3 v=GetWorldSpaceNormalizeViewDir(i.world);
    float fresnel=.0204+.9796*pow(1-saturate(dot(n,v)),5);Light sun=GetMainLight();
    float shine=smoothstep(.35,.72,pow(saturate(dot(n,normalize(v+sun.direction))),100));
    half3 reflection=lerp(GlossyEnvironmentReflection(reflect(-v,n),i.world,.20,1),ClubSkyRadiance(reflect(-v,n)),.35*(1-_TabletopMode));
    float wash=smoothstep(.02,.24,depth)*.38+smoothstep(.25,.85,depth)*.62;
    half3 color=lerp(_Shallow.rgb,_BaseColor.rgb,wash);
    float sandWash=(1-smoothstep(0,_TabletopShoreWidth*1.8,shoreDistance))*shoreBlend;
    color=lerp(color,_TabletopShoreTint.rgb,sandWash*.52);
    color*=.90+.10*saturate(dot(n,sun.direction));color=lerp(color,reflection,saturate(fresnel*.45+_ReflectionStrength));
    // Sparse, distorted strokes suggest small ripples instead of glossy parallel bands.
    float stroke=.5+.5*sin(p.x*1.4+p.y*3.2+flow.g*7-t*.8);
    float aa=max(.025,fwidth(stroke));float crest=smoothstep(.91-aa,.98,stroke)*smoothstep(.50,.66,flow.r);
    crest*=1-smoothstep(30,100,distance(i.world,_WorldSpaceCameraPos));
    crest*=lerp(1,smoothstep(_TabletopShoreWidth*.5,_TabletopShoreWidth*2,shoreDistance),shoreBlend);
    color=lerp(color,_CrestColor.rgb,crest*.58);color+=shine*sun.color*.15;
    color=lerp(color,_FoamColor.rgb,foam);
    // Contact foam retains opacity right up to the rock/water boundary.
    float alpha=max(lerp(.58,.94,saturate(depth/.8)),foam*.98);
    // The tabletop's narrow opaque sand bed receives this gradient. Fully
    // opaque inner water hides the inner end of that bed; the mobile lake keeps
    // its original depth-based opacity when shoreBlend is zero.
    alpha=lerp(alpha,shoreCoverage,shoreBlend);
    return half4(ClubAtmosphereColor(color,i.world,i.fog),alpha);
   }
   ENDHLSL
  }
 }
}
