Shader "JRC/XR/Interactive Meadow"
{
    Properties
    {
        _RootColor("Root green",Color)=(.20,.38,.22,1)
        _TipColor("Sunlit sage",Color)=(.64,.78,.40,1)
        _WindDirection("Breeze direction",Vector)=(.8,0,.4,0)
        _WindStrength("Breeze metres",Range(0,.03))=.009
        _WindSpeed("Breeze speed",Range(0,5))=1.4
        _ContactStrength("Hand displacement metres",Range(0,.10))=.05
        [HideInInspector]_MotionScale("Motion",Float)=1
        [HideInInspector]_GrassTime("Time override",Float)=-1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+30" }
        Cull Off
        HLSLINCLUDE
        #include "InteractiveMeadowCommon.hlsl"
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MeadowVertex
            #pragma fragment MeadowFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MeadowVertex
            #pragma fragment MeadowDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
