Shader "Hidden/PhantomLabRemote/PackStereo"
{
    Properties
    {
        [HideInInspector] _LeftTex ("Left eye", 2D) = "black" {}
        [HideInInspector] _RightTex ("Right eye", 2D) = "black" {}
        [HideInInspector] _Header ("Frame header", Float) = 0
        [HideInInspector] _FrameId ("Frame identifier", Float) = 0
        [HideInInspector] _Checksum ("Frame checksum", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _LeftTex, _RightTex;
            float _Header, _FrameId, _Checksum;
            float4 frag(v2f_img i) : SV_Target
            {
                if(i.uv.y < _Header)
                {
                    uint bit=min(31,(uint)(i.uv.x*32));
                    uint value=bit<16?(uint)_FrameId:(uint)_Checksum;
                    float level=(value>>(bit%16))&1;
                    return float4(level,level,level,1);
                }
                float2 uv=float2(frac(i.uv.x*2),(i.uv.y-_Header)/(1-_Header));
                return i.uv.x<.5?tex2D(_LeftTex,uv):tex2D(_RightTex,uv);
            }
            ENDHLSL
        }
    }
}
