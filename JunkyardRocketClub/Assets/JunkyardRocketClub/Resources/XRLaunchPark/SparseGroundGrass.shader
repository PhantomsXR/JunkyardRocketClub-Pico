Shader "JRC/XR/Sparse Ground Grass"
{
    Properties
    {
        _RootColor("Ground blend",Color)=(.43,.58,.36,1)
        _TipColor("Soft grass tip",Color)=(.54,.67,.39,1)
        _VisibilityPixels("Smooth subpixel collapse",Vector)=(5,8,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+30"}
        Cull Off ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "TabletopContactShade.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _RootColor,_TipColor;float4 _VisibilityPixels;
        CBUFFER_END
        float4 _JRCMeadowContacts[9],_JRCMeadowPads[4],_JRCWeatherSurface,_JRCWeatherWind;
        float _JRCMeadowTime,_JRCMeadowMotion;
        struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float4 root:TEXCOORD2;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half t:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
        V Vert(A input)
        {
            V output=(V)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 rootWS=TransformObjectToWorld(input.root.xyz);
            float3 eye=GetCameraPositionWS();
            #if defined(USING_STEREO_MATRICES)
            eye=(unity_StereoWorldSpaceCameraPos[0]+unity_StereoWorldSpaceCameraPos[1])*.5;
            #endif
            float scale=length(GetObjectToWorldMatrix()._m01_m11_m21);
            float pixels=input.root.w*scale*_ScreenParams.y*abs(UNITY_MATRIX_P._m11)/(2*max(.02,distance(rootWS,eye)));
            // Smooth geometric collapse of sparse tufts before their widths become
            // subpixel. Both eyes use the same camera centre. No dither/cutout.
            float visibility=smoothstep(_VisibilityPixels.x,_VisibilityPixels.y,pixels);
            [unroll]for(int i=0;i<4;i++)
                if(_JRCMeadowPads[i].w>.001&&distance(rootWS.xz,_JRCMeadowPads[i].xz)<_JRCMeadowPads[i].w)visibility=0;
            float3 local=input.root.xyz+(input.positionOS.xyz-input.root.xyz)*visibility;
            float3 world=TransformObjectToWorld(local);float weight=input.uv.y*input.uv.y*visibility;
            float clock=_JRCMeadowTime<0?_Time.y:_JRCMeadowTime;
            float3 wind=TransformObjectToWorldDir(float3(.8,0,.4));
            if(_JRCWeatherSurface.z>.1)wind=normalize(_JRCWeatherWind.xyz);
            world+=wind*(sin(clock*1.1+dot(input.root.xz,float2(17,11)))*.00035*scale*weight*_JRCMeadowMotion);
            [unroll]for(int i=0;i<9;i++)
            {
                if(_JRCMeadowContacts[i].w<.001)continue;
                float3 delta=rootWS-_JRCMeadowContacts[i].xyz;float vertical=max(0,abs(delta.y)-.02);
                float push=saturate(1-length(float3(delta.x,vertical,delta.z))/max(.001,_JRCMeadowContacts[i].w));push*=push;
                world.xz+=delta.xz/max(length(delta.xz),.001)*push*weight*.008*scale;
                world.y=max(rootWS.y,world.y-push*weight*.006*scale);
            }
            output.world=world;output.positionCS=TransformWorldToHClip(world);output.normal=TransformObjectToWorldNormal(input.normalOS);output.t=input.uv.y;return output;
        }
        half4 Frag(V input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
            half diffuse=saturate(dot(normalize(input.normal),light.direction)*.5+.5);
            half3 pigment=lerp(_RootColor.rgb,_TipColor.rgb,input.t*.75);
            half3 fill=lerp(half3(.62,.62,.62),SampleSH(half3(0,1,0)),.30);
            half3 illumination=fill+light.color*(.20+.26*diffuse)*light.shadowAttenuation;
            pigment=lerp(pigment,half3(.88,.94,.91),_JRCWeatherSurface.y*.7);
            return half4(pigment*min(illumination,1.08)*JRCContactShade(input.world),1);
        }
        half4 Depth(V input):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);return 0;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
