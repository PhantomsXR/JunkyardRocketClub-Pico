Shader "JunkyardRocketClub/Club Sky"
{
 Properties { _Top("Legacy zenith",Color)=(.28,.62,.87,1) _Horizon("Legacy horizon",Color)=(.80,.89,.87,1) _CloudCoverage("Cloud coverage",Range(0,1))=.44 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.0
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "ClubAtmosphere.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Top,_Horizon;float _CloudCoverage;
   CBUFFER_END
   struct A {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 position:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V Vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.position=TransformObjectToHClip(a.vertex.xyz);o.dir=a.vertex.xyz;return o;}
   float Hash(float2 p){p=frac(p*float2(.1031,.11369));p+=dot(p,p.yx+19.19);return frac(p.x*p.y*(p.x+p.y));}
   float Noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(a),Hash(a+float2(1,0)),f.x),lerp(Hash(a+float2(0,1)),Hash(a+1),f.x),f.y);}
   float Noise3(float3 p){float3 a=floor(p),f=frac(p);f=f*f*(3-2*f);float2 q=a.xz+a.y*float2(37,17);float low=lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.z);q+=float2(37,17);float high=lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.z);return lerp(low,high,f.y);}
   float CloudField(float3 p){return Noise3(p)*.58+Noise3(p*2.07+7.1)*.28+Noise3(p*4.13-3.4)*.14;}
   half4 Frag(V v):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);float3 d=normalize(v.dir);float3 toSun=dot(_ClubSunDirection.xyz,_ClubSunDirection.xyz)>.5?_ClubSunDirection.xyz:normalize(float3(.3,.743,.6));
    half3 sky=_ClubAtmosphere.w>.5?ClubSkyRadiance(d):lerp(_Horizon.rgb,_Top.rgb,pow(saturate(d.y+.12),.65));
    // A curved, world-anchored layer with 3D density avoids stretched horizon clouds.
    float3 cloudOrigin=_WorldSpaceCameraPos-float3(0,-8000,0);float b=dot(cloudOrigin,d);
    float distanceToCloud=-b+sqrt(max(0,b*b-dot(cloudOrigin,cloudOrigin)+10400*10400));
    if(distanceToCloud>0&&d.y>0)
    {
     float3 p=(_WorldSpaceCameraPos+d*distanceToCloud)/900+float3(_Time.y*.0018,0,_Time.y*.00055);
     float field=CloudField(p),coverage=smoothstep(.60-(_CloudCoverage-.44)*.25,.635-(_CloudCoverage-.44)*.25,field);
     coverage*=smoothstep(.035,.16,d.y);
     float litSide=saturate((CloudField(p+toSun*.20)-field)*6+.8);
     half3 cloud=lerp(half3(.75,.86,.96),half3(1.60,1.58,1.50),litSide)+pow(1-coverage,3)*half3(.08,.075,.06);
     sky=lerp(sky,cloud,coverage*.95);
     float cirrus=Noise(p.xz*.37+12)+Noise(p.xz*float2(2.1,.22))*.25;
     sky=lerp(sky,half3(.83,.91,.96),smoothstep(.91,1.12,cirrus)*.16*smoothstep(.10,.35,abs(d.y)));
    }
    float sunDot=saturate(dot(d,toSun));
    sky+=half3(2.5,2.25,1.8)*smoothstep(cos(.006),cos(.0045),sunDot);
    return half4(sky,1);
   }
   ENDHLSL
  }
 }
}
