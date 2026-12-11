Shader "JRC/XR Placement Plane"
{
    Properties
    {
        _Color("Colour", Color) = (1,1,1,1)
        _Grid("Surface dots", Float) = 0
        _Opacity("Reveal", Range(0,1)) = 1
        _ScanTime("Scan time", Float) = 0
        _Contact("Palm contact", Float) = 0
        _HoldProgress("Hold progress", Range(0,1)) = 0
        _Accent("Contact accent", Color) = (.73,.94,1,1)
        _PalmSeeds("Palm contacts in plane space", Vector) = (0,0,0,0)
        _FillDistance("Full surface reach", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float2 plane:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Accent; float _Grid, _Opacity, _ScanTime, _Contact, _HoldProgress;
                float4 _PalmSeeds;
                float _FillDistance;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.plane=input.positionOS.xz;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 colour=_Color;colour.rgb=lerp(colour.rgb,_Accent.rgb,saturate(_Contact)*.65);
                if(_Grid<.5)
                    return half4(colour.rgb,_Color.a*(.88+.12*sin(_ScanTime*2.8))*_Opacity);

                float2 cell=input.plane/.026;
                float dotDistance=length(frac(cell+.5)-.5);
                float aa=max(fwidth(dotDistance),.001);
                half dotAlpha=1-smoothstep(.22-aa,.22+aa,dotDistance);
                float nearest=min(distance(input.plane,_PalmSeeds.xy),distance(input.plane,_PalmSeeds.zw));
                float radius=lerp(.045,_FillDistance+.065,smoothstep(0,.95,_HoldProgress));
                half filled=1-smoothstep(radius-.065,radius,nearest);
                half3 front=lerp(half3(.36,.73,.82),_Accent.rgb,.35);
                half3 ink=lerp(front,half3(.90,.98,1),filled);
                return half4(ink,dotAlpha*filled*_Contact*_Opacity*.92);
            }
            ENDHLSL
        }
    }
}
