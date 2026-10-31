Shader "JunkyardRocketClub/Friend Flight Spray"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _Ribbon("Nozzle Ribbon", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Ribbon;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; half fog:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                output.color=input.color*_Tint;output.uv=input.uv;output.fog=ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float radial=1-smoothstep(.12,.5,length(input.uv-.5));
                float ribbon=(1-smoothstep(.12,.5,abs(input.uv.y-.5)))*(1-smoothstep(.6,1,input.uv.x));
                half4 color=input.color;color.a*=lerp(radial*radial,ribbon,saturate(_Ribbon));
                color.rgb=MixFog(color.rgb,input.fog);return color;
            }
            ENDHLSL
        }
    }
}
