Shader "JRC/XR/Thin Hand Contour"
{
    Properties
    {
        _OutlineColor("Outline colour", Color) = (1,1,1,1)
        _OutlinePixels("Outline width (pixels)", Range(0,4)) = 1.05
        [HideInInspector] _WristOrigin("Tracked wrist position", Vector) = (0,0,0,0)
        [HideInInspector] _WristAxis("Wrist to palm direction", Vector) = (0,1,0,0)
        [HideInInspector] _WristFade("Fade start, end, enabled", Vector) = (0,0.04,0,0)
        // Keep native XRI affordance receivers valid without tinting the contour.
        [HideInInspector] _FingerColor_1("XRI finger colour", Color) = (1,1,1,1)
        [HideInInspector] _ThumbColor("XRI thumb colour", Color) = (1,1,1,1)
        [HideInInspector] _EdgeColor("XRI edge colour", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 1
        [Enum(UnityEngine.Rendering.ColorWriteMask)] _ColorMask("Colour mask", Float) = 15
        _StencilRef("Silhouette stencil bit", Float) = 128
        _StencilReadMask("Stencil read mask", Float) = 128
        _StencilWriteMask("Stencil write mask", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil compare", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil pass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+101" }
        Pass
        {
            Name "HandContour"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ColorMask [_ColorMask]
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
            }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlinePixels;
                float4 _WristOrigin;
                float4 _WristAxis;
                float4 _WristFade;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                float3 normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(input.normalOS), true);
                // The projection includes platform/render-target Y orientation.
                // View-space XY alone extrudes some edges inward on Metal RTs.
                float2 projectedNormal = mul((float3x3)UNITY_MATRIX_P, normalVS).xy;
                float2 direction = projectedNormal * rsqrt(max(dot(projectedNormal, projectedNormal), 1e-8));
                output.positionCS.xy += direction * (2.0 * _OutlinePixels / _ScaledScreenParams.xy) * output.positionCS.w;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Fade the open cuff without changing native hand geometry or
                // requiring a CPU-readable copy of the skinned mesh on Quest.
                float alongHand = dot(input.positionWS - _WristOrigin.xyz, _WristAxis.xyz);
                half wrist = smoothstep(_WristFade.x, _WristFade.y, alongHand);
                half alpha = _OutlineColor.a * lerp(1.0h, wrist, saturate(_WristFade.z));
                return half4(_OutlineColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
