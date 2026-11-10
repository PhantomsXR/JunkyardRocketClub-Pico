Shader "JRC/XR/Terrain Gray Study"
{
    Properties
    {
        _Control("Terrain layer weights",2D)="red" {}
        _Ground("Ground",Color)=(.52,.52,.52,1)
        _Soil("Soil",Color)=(.44,.44,.44,1)
        _Path("Path and shore",Color)=(.62,.62,.62,1)
        _SurfaceMap("Baked terrain surface",2D)="white" {}
        _UseSurfaceMap("Use baked terrain surface",Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Control);SAMPLER(sampler_Control);
        TEXTURE2D(_SurfaceMap);SAMPLER(sampler_SurfaceMap);
        CBUFFER_START(UnityPerMaterial)
        half4 _Ground,_Soil,_Path;
        half _UseSurfaceMap;
        CBUFFER_END
        struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
        V Vert(A a)
        {V v=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);v.world=TransformObjectToWorld(a.positionOS.xyz);v.positionCS=TransformWorldToHClip(v.world);v.normal=TransformObjectToWorldNormal(a.normalOS);v.uv=a.uv;return v;}
        half4 Frag(V v):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
            half3 albedo;
            if(_UseSurfaceMap>.5)albedo=SAMPLE_TEXTURE2D(_SurfaceMap,sampler_SurfaceMap,v.uv).rgb;
            else
            {
                half3 weights=SAMPLE_TEXTURE2D(_Control,sampler_Control,v.uv).rgb;weights/=max(.001,weights.x+weights.y+weights.z);
                albedo=_Ground.rgb*weights.x+_Soil.rgb*weights.y+_Path.rgb*weights.z;
            }
            SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.alpha=1;surface.occlusion=1;surface.normalTS=half3(0,0,1);
            InputData input=(InputData)0;input.positionWS=v.world;input.positionCS=v.positionCS;input.normalWS=normalize(v.normal);input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(v.world);input.shadowCoord=TransformWorldToShadowCoord(v.world);input.bakedGI=SampleSH(input.normalWS);input.shadowMask=1;input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
            return half4(UniversalFragmentPBR(input,surface).rgb,1);
        }
        half4 Depth(V v):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);return 0;}
        float3 _LightDirection;
        V Shadow(A a)
        {V v=Vert(a);v.positionCS=TransformWorldToHClip(ApplyShadowBias(v.world,normalize(v.normal),_LightDirection));
        #if UNITY_REVERSED_Z
            v.positionCS.z=min(v.positionCS.z,UNITY_NEAR_CLIP_VALUE*v.positionCS.w);
        #else
            v.positionCS.z=max(v.positionCS.z,UNITY_NEAR_CLIP_VALUE*v.positionCS.w);
        #endif
            return v;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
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
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} ColorMask 0
            HLSLPROGRAM
            #pragma vertex Shadow
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
