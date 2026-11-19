Shader "JRC/XR Placement Plane"
{
    Properties
    {
        _Color("Colour", Color) = (1,1,1,1)
        _Grid("Surface grid", Float) = 0
        _Opacity("Reveal", Range(0,1)) = 1
        _ScanTime("Scan time", Float) = 0
        _Contact("Palm contact", Float) = 0
        _HoldProgress("Hold progress", Range(0,1)) = 0
        _Accent("Contact accent", Color) = (.73,.94,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Accent; float _Grid, _Opacity, _ScanTime, _Contact, _HoldProgress;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS=TransformWorldToHClip(output.world);return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 cell=input.world.xz/.08;
                float2 distanceToLine=abs(frac(cell-.5)-.5)/max(fwidth(cell),.0001);
                half grid=1-saturate(min(distanceToLine.x,distanceToLine.y));
                // Continuous world-space sweep; provider boundary updates do not
                // restart it. Hold feedback changes ink, never placement timing.
                float phase=frac((input.world.x+input.world.z)*.45-_ScanTime*.42);
                half sweep=1-smoothstep(.025,.12,abs(phase-.5));
                half breath=.88+.12*sin(_ScanTime*2.8);
                half4 colour=_Color;colour.rgb=lerp(colour.rgb,_Accent.rgb,saturate(_Contact)*.65);
                half gridAlpha=_Color.a+grid*(.28+.12*_Contact*_HoldProgress)+sweep*.14*(1-_Contact*.7);
                colour.a=lerp(_Color.a*breath,gridAlpha,saturate(_Grid))*_Opacity;return colour;
            }
            ENDHLSL
        }
    }
}
