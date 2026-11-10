#ifndef JRC_SHORT_PILE_GRASS
#define JRC_SHORT_PILE_GRASS
// Independently implemented shell + fin volume. Technique references:
// NVIDIA, Fur (using Shells and Fins), 2007; hecomi, UnityFurURP, 2021.
// No geometry/tessellation stages or external renderer features are required.
CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor,_TipColor;
    float4 _BuildingMin,_BuildingMax;
    float _PileHeight,_DensityTiling,_ShadowFactor,_FieldMask;
CBUFFER_END
TEXTURE2D_ARRAY(_FurVolume);SAMPLER(sampler_FurVolume);
float4 _JRCMeadowContacts[9],_JRCMeadowPads[4],_JRCGroundcoverParams;
float4 _JRCWeatherSurface,_JRCWeatherWind;
float _JRCMeadowTime,_JRCMeadowMotion;
float PileHash(float2 p)
{
    float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);
}
float PileNoise(float2 p)
{
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(PileHash(i),PileHash(i+float2(1,0)),f.x),lerp(PileHash(i+float2(0,1)),PileHash(i+1),f.x),f.y);
}
struct PileAttributes
{
    float4 positionOS:POSITION;
    float3 normalOS:NORMAL;
    float2 layer:TEXCOORD0; // x: normalized height, y: shell=0 / fin=1
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct PileVaryings
{
    float4 positionCS:SV_POSITION;
    float3 world:TEXCOORD0;
    float3 rootWS:TEXCOORD1;
    float2 root:TEXCOORD2;
    float2 layer:TEXCOORD3;
    half3 up:TEXCOORD4;
    half3 tangent:TEXCOORD5;
    UNITY_VERTEX_OUTPUT_STEREO
};
PileVaryings PileVertex(PileAttributes input)
{
    PileVaryings output=(PileVaryings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float t=input.layer.x;float3 root=input.positionOS.xyz;
    float scale=length(GetObjectToWorldMatrix()._m01_m11_m21);
    float3 up=TransformObjectToWorldNormal(input.normalOS);
    float3 rootWS=TransformObjectToWorld(root),world=rootWS+up*(_PileHeight*t*scale);
    float clock=_JRCMeadowTime<0?_Time.y:_JRCMeadowTime;
    // A slowly changing direction field bends the pile without large leaf tufts.
    float2 flow=float2(PileNoise(root.xz*11+5)-.5,PileNoise(root.xz*11+29)-.5);
    float3 bend=TransformObjectToWorldDir(float3(flow.x,0,flow.y),false)*_PileHeight*.42;
    float3 wind=_JRCWeatherSurface.z>.1?_JRCWeatherWind.xyz:TransformObjectToWorldDir(float3(.8,0,.4));
    bend+=wind*_PileHeight*.10*sin(clock*1.1+dot(root.xz,float2(17,11)))*_JRCMeadowMotion*(1+min(2,_JRCWeatherSurface.z*.2));
    world+=bend*(t*t*scale);
    [unroll]for(int i=0;i<9;i++)
    {
        if(_JRCMeadowContacts[i].w<.001)continue;
        float3 delta=rootWS-_JRCMeadowContacts[i].xyz;
        float vertical=max(0,abs(dot(delta,up))-.02);float3 away=delta-up*dot(delta,up);
        float push=saturate(1-length(float2(length(away),vertical))/max(.0001,_JRCMeadowContacts[i].w));push*=push;
        world+=away/max(length(away),.001)*push*t*t*_PileHeight*scale*1.4;
        world-=up*push*t*_PileHeight*scale*.82;
    }
    output.world=world;output.rootWS=rootWS;output.root=root.xz;output.layer=input.layer;output.up=up;output.tangent=TransformObjectToWorldDir(float3(1,0,0));
    output.positionCS=TransformWorldToHClip(world);return output;
}
void PileDomain(PileVaryings input)
{
    if(_FieldMask<.5)return;
    float2 p=input.root;
    clip(length(p/float2(.315,.238))-1.15);
    clip(abs(length(p/float2(.405,.315))-1)-.060);
    if(all(p>_BuildingMin.xz)&&all(p<_BuildingMax.xz))clip(-1);
    float r=length(p/float2(.59,.475));
    float fade=1-smoothstep(_JRCGroundcoverParams.x,_JRCGroundcoverParams.y,r);
    clip(fade-PileHash(floor(p*_DensityTiling*512)+float2(71,29))-.001);
    [unroll]for(int i=0;i<4;i++)
        if(_JRCMeadowPads[i].w>.001)clip(distance(input.rootWS.xz,_JRCMeadowPads[i].xz)-_JRCMeadowPads[i].w);
}
// A shared cross-section for both horizontal shells and vertical fins. The same
// strand keeps its random height and centre throughout the volume.
float PileCoverage(PileVaryings input,out half4 strand)
{
    PileDomain(input);
    float t=input.layer.x;
    float slice=input.layer.x*24;
    strand=SAMPLE_TEXTURE2D_ARRAY(_FurVolume,sampler_FurVolume,input.root*_DensityTiling,input.layer.y>.5?floor(slice):floor(slice+.5));
    if(input.layer.y>.5)
    {
        half4 next=SAMPLE_TEXTURE2D_ARRAY(_FurVolume,sampler_FurVolume,input.root*_DensityTiling,min(24,floor(slice)+1));
        strand=lerp(strand,next,frac(slice));
    }
    if(t<.001&&input.layer.y<.5)return 1;
    // Every slice follows actual curved hair centres, with stored fibre tangents.
    float aa=max(fwidth(strand.r),.12);
    float coverage=saturate((strand.r-.15)/aa+.5);
    if(input.layer.y>.5)
    {
        float grazing=1-abs(dot(normalize(input.up),GetWorldSpaceNormalizeViewDir(input.world)));
        coverage*=smoothstep(.30,.70,grazing);
    }
    clip(coverage-.35);return coverage;
}
half4 PileFragment(PileVaryings input):SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    half4 strand;float coverage=PileCoverage(input,strand);float seed=strand.a,t=input.layer.x;
    float macro=PileNoise(input.root*6+13),patch=PileNoise(input.root*27+7);
    half3 pigment=lerp(_BaseColor.rgb,_TipColor.rgb,saturate(.22+macro*.47+patch*.18));
    pigment*=lerp(.60,1.03,pow(t,.48))*lerp(.94,1.06,seed);
    half3 up=normalize(input.up);
    half3 tangent=normalize(input.tangent);
    half3 bitangent=normalize(cross(tangent,up));
    float2 tangentXZ=strand.gb*2-1;
    half3 hairTangent=normalize(tangent*tangentXZ.x+bitangent*tangentXZ.y+up*sqrt(saturate(1-dot(tangentXZ,tangentXZ))));
    Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
    // Cylindrical fibre response (Kajiya-Kay style), driven by the hair tangent.
    // Broad, restrained highlights keep this matte plush rather than glossy hair.
    half diffuse=sqrt(saturate(1-pow(dot(hairTangent,light.direction),2)));
    half3 view=GetWorldSpaceNormalizeViewDir(input.world),halfway=SafeNormalize(view+light.direction);
    half primary=pow(sqrt(saturate(1-pow(dot(hairTangent,halfway),2))),24);
    half3 shifted=normalize(hairTangent+up*.18);
    half secondary=pow(sqrt(saturate(1-pow(dot(shifted,halfway),2))),12);
    half3 ambient=lerp(half3(.65,.65,.65),SampleSH(up),.22);
    half shadow=lerp(1-_ShadowFactor,1,light.shadowAttenuation);
    half3 color=pigment*min(ambient+light.color*(.18+.21*diffuse),1.08)*shadow;
    half sheen=pow(1-abs(dot(up,view)),2.5)*.10;
    color+=pigment*light.color*(primary*.10+secondary*.035+sheen)*sqrt(t)*shadow;
    color=lerp(color,color*half3(.91,.98,1.02),_JRCWeatherSurface.x*.45);
    color=lerp(color,half3(.88,.94,.91),_JRCWeatherSurface.y*(.7+.2*macro));
    return half4(color*JRCContactShade(input.world),coverage);
}
half4 PileDepth(PileVaryings input):SV_Target
{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);half4 strand;return PileCoverage(input,strand);}
half4 PileDepthNormals(PileVaryings input):SV_Target
{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);half4 strand;float coverage=PileCoverage(input,strand);return half4(normalize(input.up),coverage);}
#endif
