Shader "Hidden/PhantomLabRemote/DisplayStereo"
{
    Properties
    {
        [HideInInspector] _Video ("Stereo video", 2D) = "black" {}
        [HideInInspector] _Metadata ("Frame metadata", 2D) = "black" {}
        [HideInInspector] _Header ("Frame header", Float) = 0
        [HideInInspector] _MonoEye ("Mono eye", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background+1" "RenderType"="Opaque" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _Video;
            // Exact 16-bit frame IDs/CRC and projection coefficients are data,
            // not colour. Mobile default samplers use half precision and round
            // values above 2048, causing valid frames to intermittently go black.
            sampler2D_float _Metadata;
            float _Header, _MonoEye;
            float4x4 _LeftInvProjection,_RightInvProjection,_LeftToTracking,_RightToTracking;
            struct Attributes {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 position:SV_POSITION;float3 source:TEXCOORD0;nointerpolation float valid:TEXCOORD1;nointerpolation float eye:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
            float4 ReadMeta(uint col,uint slot){return tex2Dlod(_Metadata,float4((col+.5)/9.,(slot+.5)/128.,0,0));}
            Varyings vert(Attributes v)
            {
                Varyings o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(Varyings,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=float4(v.vertex.xy,0,1);
                uint id=0,checksum=0;
                // Read once per vertex, never 32 texture reads per output pixel.
                [unroll]for(uint bit=0;bit<32;bit++)
                {
                    uint value=tex2Dlod(_Video,float4((bit+.5)/32.,_Header*.5,0,0)).r>.5?1:0;
                    if(bit<16)id|=value<<bit;else checksum|=value<<(bit-16);
                }
                uint slot=id%128;float4 stamp=ReadMeta(8,slot);
                o.valid=abs(stamp.r-id)<.1&&abs(stamp.g-checksum)<.1&&stamp.b>.5;
                uint eye=(uint)_MonoEye;
                #if defined(UNITY_SINGLE_PASS_STEREO) || defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                    eye=unity_StereoEyeIndex;
                #endif
                o.eye=eye;
                float4 ray=mul(eye==0?_LeftInvProjection:_RightInvProjection,float4(v.vertex.xy,1,1));
                ray.xyz=float3(ray.xy,-ray.z);
                float3 trackingRay=mul((float3x3)(eye==0?_LeftToTracking:_RightToTracking),ray.xyz);
                uint offset=eye*4;
                float4x4 source=float4x4(ReadMeta(offset,slot),ReadMeta(offset+1,slot),ReadMeta(offset+2,slot),ReadMeta(offset+3,slot));
                float4 clip=mul(source,float4(trackingRay,0));
                o.source=float3(clip.xy*.5+clip.w*.5,clip.w);
                return o;
            }
            float4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.source.xy/i.source.z;
                if(i.valid<.5||i.source.z<=0||any(uv<0)||any(uv>1))return float4(0,0,0,1);
                uv.x=(uv.x+i.eye)*.5;uv.y=_Header+uv.y*(1-_Header);
                float3 rgb=tex2D(_Video,uv).rgb;return float4(rgb,1);
            }
            ENDHLSL
        }
    }
}
