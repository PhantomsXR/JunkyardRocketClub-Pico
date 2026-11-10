Shader "JRC/XR/Short Pile Fur"
{
    Properties
    {
        _BaseColor("Root green",Color)=(.34,.49,.22,1)
        _TipColor("Sunlit pile",Color)=(.62,.74,.36,1)
        _PileHeight("Pile height in miniature metres",Range(.001,.018))=.0038
        [NoScaleOffset] _FurVolume("Curved hair density and tangent slices",2DArray)="" {}
        _DensityTiling("Density field tiles per miniature metre",Float)=14
        _ShadowFactor("Tree and building shadow strength",Range(0,1))=.58
        _FieldMask("Use park exclusions",Float)=0
        _BuildingMin("Building exclusion minimum",Vector)=(0,0,0,0)
        _BuildingMax("Building exclusion maximum",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Cull Off ZWrite On AlphaToMask On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "../TabletopContactShade.hlsl"
        #include "ShortPileGrass.hlsl"
        ENDHLSL
        Pass
        {
            Name "Forward" Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PileVertex
            #pragma fragment PileFragment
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
            #pragma vertex PileVertex
            #pragma fragment PileDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PileVertex
            #pragma fragment PileDepthNormals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
