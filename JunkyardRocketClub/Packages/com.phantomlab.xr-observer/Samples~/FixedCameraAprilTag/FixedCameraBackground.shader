Shader "Hidden/XR Observer/Fixed Camera Background"
{
    Properties { _MainTex ("Video", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            sampler2D _MainTex;
            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                return output;
            }
            fixed4 frag(Varyings input) : SV_Target { return tex2D(_MainTex, input.uv); }
            ENDCG
        }
    }
}
