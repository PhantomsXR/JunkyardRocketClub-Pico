#ifndef JRC_FLUFFY_GROUNDCOVER
#define JRC_FLUFFY_GROUNDCOVER
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "TabletopContactShade.hlsl"
float4x4 _JRCMeadowW2L;
float4 _JRCGroundcoverParams;float4 _JRCWeatherSurface,_JRCWeatherWind;
float4 _Growth_WindNoise_ST;
float4 _JRCMeadowContacts[9],_JRCMeadowPads[4];
float _JRCMeadowTime,_JRCMeadowMotion;
float JRCCoverVisibility(float3 rootWS)
{
    float3 local=mul(_JRCMeadowW2L,float4(rootWS,1)).xyz;
    float fade=1-smoothstep(_JRCGroundcoverParams.x,_JRCGroundcoverParams.y,length(local.xz/float2(.59,.475)));
    float pad=0;
    [unroll]for(int j=0;j<4;j++)
        if(_JRCMeadowPads[j].w>.001)pad=max(pad,1-smoothstep(_JRCMeadowPads[j].w*.90,_JRCMeadowPads[j].w,length(rootWS.xz-_JRCMeadowPads[j].xz)));
    return fade*(1-pad);
}
float3 JRCDeformCover(float3 original,float3 vendorWind,float4 rootOS,float4x4 o2w,float4x4 w2o)
{
    float weight=saturate((original.y-rootOS.y)/max(.001,rootOS.w));weight*=weight;
    // Keep the vendor's soft silhouette and shaped normals while pinning roots.
    float3 pos=lerp(original,vendorWind,weight*.35);
    float3 rootWS=mul(o2w,float4(rootOS.xyz,1)).xyz;
    float3 world=mul(o2w,float4(pos,1)).xyz;
    float worldScale=length(o2w._m01_m11_m21);
    float clock=_JRCMeadowTime<0?_Time.y:_JRCMeadowTime;
    float2 windDirection=_JRCWeatherSurface.z>.1?normalize(_JRCWeatherWind.xz):float2(.8,.4);
    world.xz+=windDirection*(1+min(3,_JRCWeatherSurface.z*.32))*sin(clock*1.1+dot(rootOS.xz,float2(13,9)))*.003*worldScale*weight*_JRCMeadowMotion;
    [unroll]for(int j=0;j<9;j++)
    {
        float2 away=rootWS.xz-_JRCMeadowContacts[j].xz;
        float vertical=max(0,abs(_JRCMeadowContacts[j].y-rootWS.y)-.02);
        float push=saturate(1-length(float3(away,vertical))/max(.0001,_JRCMeadowContacts[j].w));push*=push;
        world.xz+=away/max(length(away),.001)*push*weight*_JRCGroundcoverParams.w;
        world.y=max(rootWS.y,world.y-push*weight*_JRCGroundcoverParams.w*.5);
    }
    return mul(w2o,float4(world,1)).xyz;
}
#endif
