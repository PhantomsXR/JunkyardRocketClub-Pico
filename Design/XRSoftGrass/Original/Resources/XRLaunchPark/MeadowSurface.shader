Shader "JRC/XR/Meadow Surface"
{
    Properties
    {
        _BaseColor("Meadow colour",Color)=(.43,.59,.39,1)
        _LightColor("Soft growth patches",Color)=(.58,.68,.42,1)
        _Feather("Use vertex alpha edge",Float)=0
        [Enum(Off,0,On,1)]_ZWrite("Depth write",Float)=1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite [_ZWrite] Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "TabletopContactShade.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor,_LightColor;float _Feather,_ZWrite;
        CBUFFER_END
        float4 _JRCWeatherSurface;
        struct Attributes {float4 positionOS:POSITION;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half alpha:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
        Varyings Vert(Attributes input)
        {Varyings output=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);output.world=TransformObjectToWorld(input.positionOS.xyz);output.positionCS=TransformWorldToHClip(output.world);output.alpha=lerp(1,input.color.a,_Feather);return output;}
        half4 Frag(Varyings input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float pattern=sin(input.world.x*6.5+sin(input.world.z*4.5)*1.3)*sin(input.world.z*5.7+input.world.x*1.2)*.5+.5;
            Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
            half3 fill=lerp(half3(.62,.62,.62),SampleSH(half3(0,1,0)),.30);
            half3 illumination=fill+light.color*(.20+.26*saturate(light.direction.y))*light.shadowAttenuation;
            half3 pigment=lerp(_BaseColor.rgb,_LightColor.rgb,pattern*.30);
            pigment=lerp(pigment,pigment*half3(.91,.98,1.02),_JRCWeatherSurface.x*.45);
            pigment=lerp(pigment,half3(.88,.94,.91),_JRCWeatherSurface.y*(.68+.24*pattern));
            return half4(pigment*min(illumination,1.08)*JRCContactShade(input.world),input.alpha);
        }
        half4 Depth(Varyings input):SV_Target {clip(input.alpha-.01);return 0;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
