Shader "JunkyardRocketClub/Club Sky"
{
    Properties { _Top("Zenith",Color)=(.15,.45,.72,1) _Horizon("Horizon",Color)=(.66,.83,.87,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Top,_Horizon;
            struct A {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 position:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            V Vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.position=TransformObjectToHClip(a.vertex.xyz);o.dir=a.vertex.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);}
            half4 Frag(V v):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);float3 d=normalize(v.dir);half3 sky=lerp(_Horizon.rgb,_Top.rgb,pow(saturate(d.y+.12),.65));float2 p=d.xz/max(.18,d.y)*2.4;float cloud=noise(p)*.65+noise(p*2.7)*.23+noise(p*7)*.12;
            float mask=smoothstep(.55,.73,cloud)*smoothstep(.02,.16,d.y)*(1-smoothstep(.65,.94,d.y));
            sky=lerp(sky,half3(.96,.97,.91),mask*.92);return half4(sky,1);}
            ENDHLSL
        }
    }
}