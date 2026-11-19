Shader "Hidden/PhantomLabRemote/PackStereo"
{
    Properties { _MainTex("Left eye",2D)="black"{} _RightTex("Right eye",2D)="black"{} }
    SubShader { Pass { ZTest Always ZWrite Off Cull Off
        CGPROGRAM
        #pragma vertex vert_img
        #pragma fragment frag
        #pragma target 3.5
        #include "UnityCG.cginc"
        sampler2D _MainTex,_RightTex;
        float4 frag(v2f_img i):SV_Target {
            float2 uv=float2(frac(i.uv.x*2),i.uv.y);
            return i.uv.x<.5?tex2D(_MainTex,uv):tex2D(_RightTex,uv);
        }
        ENDCG
    } }
}
