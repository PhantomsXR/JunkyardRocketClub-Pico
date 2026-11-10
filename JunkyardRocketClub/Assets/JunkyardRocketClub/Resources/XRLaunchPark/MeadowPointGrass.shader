Shader "JRC/XR/Meadow Point Grass"
{
    Properties
    {
        _RootColor("Root colour",Color)=(.29,.43,.14,1)
        _TipColor("Sunlit tip",Color)=(.68,.79,.36,1)
        _BladeWidth("Blade width",Float)=.005
        _BladeHeight("Height range",Vector)=(.015,.038,0,0)
        _WindDirection("Wind direction",Vector)=(.8,0,.4,0)
        _WindStrength("Wind metres",Float)=.006
        _WindSpeed("Wind speed",Float)=1.1
        _ContactStrength("Hand push metres",Float)=.045
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+30" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "TabletopContactShade.hlsl"
        struct MeshPoint {float3 position;float3 normal;float4 color;float4 extraData;};
        #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
        StructuredBuffer<MeshPoint> _MeshPoints;
        #endif
        float4x4 _ObjMatrix_L2W,_ObjMatrix_W2L;
        CBUFFER_START(UnityPerMaterial)
        half4 _RootColor,_TipColor;
        float4 _BladeHeight,_WindDirection;
        float _BladeWidth,_WindStrength,_WindSpeed,_ContactStrength;
        CBUFFER_END
        float4 _JRCMeadowContacts[9],_JRCMeadowPads[4],_JRCGroundcoverParams;
        float _JRCMeadowTime,_JRCMeadowMotion;float4 _JRCWeatherSurface,_JRCWeatherWind;
        void ConfigureProcedural(){}
        struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 data:TEXCOORD1;half tint:TEXCOORD2;float3 positionWS:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
        Varyings Vert(Attributes input)
        {
            Varyings output=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            MeshPoint sampledBlade=(MeshPoint)0;sampledBlade.normal=float3(0,1,0);sampledBlade.extraData=float4(0,0,1,.5);
            #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
            // UNITY_SETUP_INSTANCE_ID removes the eye bit in single-pass instanced rendering.
            sampledBlade=_MeshPoints[unity_InstanceID];
            #endif
            float seed=sampledBlade.extraData.w,angle=seed*6.2831853;
            float3 side=float3(cos(angle),0,sin(angle)),forward=float3(-side.z,0,side.x);
            float fade=1-smoothstep(_JRCGroundcoverParams.x,_JRCGroundcoverParams.y,length(sampledBlade.position.xz/float2(.59,.475)));
            float t=input.uv.y,weight=t*t*fade,height=lerp(_BladeHeight.x,_BladeHeight.y,saturate(sampledBlade.extraData.z))*lerp(.85,1.15,frac(seed*13.1))*fade;
            float3 local=sampledBlade.position+side*input.positionOS.x*_BladeWidth*fade+float3(0,input.positionOS.y*height,0)+forward*input.positionOS.z*height;
            float3 rootWS=mul(_ObjMatrix_L2W,float4(sampledBlade.position,1)).xyz,world=mul(_ObjMatrix_L2W,float4(local,1)).xyz;
            float clock=_JRCMeadowTime<0?_Time.y:_JRCMeadowTime;
            float phase=dot(rootWS.xz,float2(4.8,3.1))+clock*_WindSpeed;
            float gust=sin(phase)*.5+sin(phase*.61+1.7)*.3+.35;
            float3 wind=normalize(mul((float3x3)_ObjMatrix_L2W,_WindDirection.xyz));
            if(_JRCWeatherSurface.z>.1)wind=normalize(_JRCWeatherWind.xyz);
            world.xz+=wind.xz*(gust*_WindStrength*(1+min(3,_JRCWeatherSurface.z*.32))*_JRCMeadowMotion*weight);
            [unroll]for(int i=0;i<9;i++)
            {
                float2 away=rootWS.xz-_JRCMeadowContacts[i].xz;float vertical=max(0,abs(_JRCMeadowContacts[i].y-rootWS.y)-.02);
                float push=saturate(1-length(float3(away,vertical))/max(.0001,_JRCMeadowContacts[i].w));push*=push;
                world.xz+=away/max(length(away),.001)*push*weight*_ContactStrength;
                world.y=max(rootWS.y,world.y-push*weight*_ContactStrength*.65);
            }
            float pad=0;[unroll]for(int i=0;i<4;i++)pad=max(pad,_JRCMeadowPads[i].w>.001?1-smoothstep(_JRCMeadowPads[i].w*.90,_JRCMeadowPads[i].w,length(rootWS.xz-_JRCMeadowPads[i].xz)):0);
            output.positionWS=world;output.positionCS=TransformWorldToHClip(world);output.normalWS=normalize(float3(side.x*.28,1,side.z*.28));
            output.data=float2(t,pad);output.tint=seed;return output;
        }
        half4 Frag(Varyings input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);clip(.5-input.data.y);
            Light light=GetMainLight(TransformWorldToShadowCoord(input.positionWS));half diffuse=saturate(dot(input.normalWS,light.direction));
            half3 col=lerp(_RootColor.rgb,_TipColor.rgb,saturate(input.data.x*.8+input.tint*.16));
            col*=lerp(.88,1.08,input.tint)*(.78+diffuse*.23)*lerp(.76,1,light.shadowAttenuation)*lerp(half3(1,1,1),light.color,.16);col=lerp(col,half3(.88,.94,.89),_JRCWeatherSurface.y*smoothstep(.25,.9,input.data.x));return half4(col*JRCContactShade(input.positionWS),1);
        }
        half4 Depth(Varyings input):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);clip(.5-input.data.y);return 0;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ConfigureProcedural
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ColorMask R ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ConfigureProcedural
            ENDHLSL
        }
    }
}
