#ifndef JRC_ATMOSPHERE_INCLUDED
#define JRC_ATMOSPHERE_INCLUDED
// Shared sky radiance and height-dependent aerial perspective, in world metres.
TEXTURE2D(_ClubSkyLow); SAMPLER(sampler_ClubSkyLow);
TEXTURE2D(_ClubSkyHigh); SAMPLER(sampler_ClubSkyHigh);
float4 _ClubAtmosphere;
float4 _ClubFogRange;
float4 _ClubSunDirection;
float4 _ClubGroundHaze;
half3 ClubSkyRadiance(float3 direction)
{
 float3 d=normalize(direction);
 float azimuth=acos(clamp(dot(d.xz,_ClubSunDirection.xz)/max(.0001,length(d.xz)*length(_ClubSunDirection.xz)),-1,1))/PI;
 float2 uv=float2(azimuth,sqrt(saturate(d.y)));
 half3 low=SAMPLE_TEXTURE2D_LOD(_ClubSkyLow,sampler_ClubSkyLow,uv,0).rgb;
 half3 high=SAMPLE_TEXTURE2D_LOD(_ClubSkyHigh,sampler_ClubSkyHigh,uv,0).rgb;
 half3 sky=lerp(low,high,saturate(_WorldSpaceCameraPos.y/1500));
 return lerp(sky,_ClubGroundHaze.rgb,saturate(-d.y*.9));
}
half ClubAtmosphereTransmission(float3 positionWS)
{
 float3 ray=positionWS-_WorldSpaceCameraPos;float distanceToCamera=length(ray);
 float dh=clamp(ray.y*_ClubAtmosphere.z,-20,20);
 float meanDensity=abs(dh)<.001?1:(1-exp(-dh))/dh;
 meanDensity*=exp(-max(0,_WorldSpaceCameraPos.y)*_ClubAtmosphere.z);
 float opticalDepth=distanceToCamera*(_ClubAtmosphere.x+_ClubAtmosphere.y*meanDensity);
 return exp(-opticalDepth)*(1-smoothstep(_ClubFogRange.x,_ClubFogRange.y,distanceToCamera));
}
half3 ClubAtmosphereColor(half3 color,float3 positionWS,half legacyFog)
{
 if(_ClubAtmosphere.w<.5)return MixFog(color,legacyFog);
 float3 ray=positionWS-_WorldSpaceCameraPos;if(dot(ray,ray)<64)return color;
 return lerp(ClubSkyRadiance(ray),color,ClubAtmosphereTransmission(positionWS));
}
half3 ClubAtmospherePremultiplied(half3 color,half alpha,float3 positionWS,half legacyFog)
{
 if(_ClubAtmosphere.w<.5)return MixFogColor(color,unity_FogColor.rgb*alpha,legacyFog);
 float3 ray=positionWS-_WorldSpaceCameraPos;if(dot(ray,ray)<64)return color;
 return lerp(ClubSkyRadiance(ray)*alpha,color,ClubAtmosphereTransmission(positionWS));
}
#endif
