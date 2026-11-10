#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "TabletopContactShade.hlsl"
CBUFFER_START(UnityPerMaterial)
    half4 _RootColor, _TipColor;
    float4 _WindDirection;
    float _WindStrength, _WindSpeed, _ContactStrength, _MotionScale, _GrassTime;
CBUFFER_END
float4 _GrassContacts[4], _GrassPads[4];
struct Attributes { float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float4 root:TEXCOORD1;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings { float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 data:TEXCOORD1;half tint:TEXCOORD2;float3 positionWS:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO };
float4 _JRCWeatherSurface,_JRCWeatherWind;
Varyings MeadowVertex(Attributes input)
{
    Varyings output=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float3 rootWS=TransformObjectToWorld(input.root.xyz),positionWS=TransformObjectToWorld(input.positionOS.xyz);
    float t=input.uv.y,weight=t*t,clock=_GrassTime<0?_Time.y:_GrassTime;
    float phase=dot(rootWS.xz,float2(8.1,5.7))+clock*_WindSpeed;
    float breeze=sin(phase)*.65+sin(phase*1.73+input.root.w*6.28)*.25+.30;
    float3 wind=TransformObjectToWorldDir(_WindDirection.xyz);
    if(_JRCWeatherSurface.z>.1)wind=normalize(_JRCWeatherWind.xyz);
    positionWS.xz+=wind.xz*(breeze*_WindStrength*(1+min(3,_JRCWeatherSurface.z*.32))*_MotionScale*weight);
    float padMask=0;
    [unroll]for(int i=0;i<4;i++)
    {
        float2 away=rootWS.xz-_GrassContacts[i].xz;
        float vertical=max(0,abs(_GrassContacts[i].y-rootWS.y)-.025);
        float distance=sqrt(dot(away,away)+vertical*vertical);
        float push=saturate(1-distance/max(.0001,_GrassContacts[i].w));push*=push;
        positionWS.xz+=away/max(length(away),.001)*push*weight*_ContactStrength;
        positionWS.y=max(rootWS.y,positionWS.y-push*weight*_ContactStrength*.60);
        padMask=max(padMask,_GrassPads[i].w>.001?1-smoothstep(_GrassPads[i].w*.94,_GrassPads[i].w,length(rootWS.xz-_GrassPads[i].xz)):0);
    }
    output.positionWS=positionWS;output.positionCS=TransformWorldToHClip(positionWS);output.normalWS=TransformObjectToWorldNormal(input.normalOS);
    output.data=float2(t,padMask);output.tint=input.root.w;return output;
}
half4 MeadowFragment(Varyings input):SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);clip(.5-input.data.y);
    Light light=GetMainLight(TransformWorldToShadowCoord(input.positionWS));half diffuse=saturate(dot(normalize(input.normalWS),light.direction)*.4+.65);
    half bands=floor(diffuse*3+.5)/3;half3 color=lerp(_RootColor.rgb,_TipColor.rgb,saturate(input.data.x*.85+input.tint*.18));
    color=lerp(color,half3(.88,.94,.89),_JRCWeatherSurface.y*smoothstep(.25,.9,input.data.x));
    return half4(JRCContactShade(input.positionWS)*color*(.68+bands*.30)*lerp(.76,1,light.shadowAttenuation)*lerp(half3(1,1,1),light.color,.25),1);
}
half4 MeadowDepth(Varyings input):SV_Target {clip(.5-input.data.y);return 0;}
