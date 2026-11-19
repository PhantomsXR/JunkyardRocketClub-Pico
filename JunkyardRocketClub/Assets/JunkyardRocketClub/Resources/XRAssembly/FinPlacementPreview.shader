Shader "JRC/XR/Fin Placement Preview"
{
    Properties
    {
        _Tint("Tint", Color) = (.48, 1, .76, 1)
        _Opacity("Opacity", Range(0, 1)) = .55
        [Enum(Solid,0,Overlap,1,Range,2)] _Pattern("Placement pattern", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Name "Fin preview"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            // Keep a coplanar overlap visible without drawing through a part in front of it.
            Offset -1, -3

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Opacity, _Pattern;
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
                half3 normalWS : TEXCOORD1;
                float2 surfaceMetres : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float scaleX = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                float scaleY = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                output.surfaceMetres = input.positionOS.xy * float2(scaleX, scaleY);
                return output;
            }
            half Band(float coordinate, float halfWidth)
            {
                float filter = clamp(fwidth(coordinate), .01, .23);
                return 1 - smoothstep(halfWidth - filter, halfWidth + filter, abs(frac(coordinate) - .5));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half facing = abs(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                half rim = 1 - saturate(facing);
                half3 color = lerp(_Tint.rgb, half3(1, 1, 1), rim * rim * .34);
                half opacity = _Opacity + rim * rim * .23;
                if (_Pattern == 1)
                {
                    float2 diagonal = float2(input.surfaceMetres.x + input.surfaceMetres.y,
                        input.surfaceMetres.x - input.surfaceMetres.y) * 86;
                    half crosshatch = max(Band(diagonal.x, .11), Band(diagonal.y, .11));
                    color *= 1 - .55 * crosshatch;
                    opacity += .15 * crosshatch;
                }
                else if (_Pattern == 2)
                {
                    half horizontal = Band(input.surfaceMetres.y * 57, .16);
                    color = lerp(color, half3(1, .93, .65), horizontal * .40);
                    opacity += .28 * horizontal;
                }
                return half4(color, saturate(opacity));
            }
            ENDHLSL
        }
    }
}
