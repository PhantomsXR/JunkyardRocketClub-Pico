Shader "JunkyardRocketClub/Workshop Timber"
{
    Properties
    {
        [MainColor] _BaseColor("Paint colour",Color)=(1,1,1,1)
        [MainTexture] _BaseMap("Colour atlas",2D)="white"{}
        [Normal] _GrainNormalMap("Timber normal",2D)="bump"{}
        _GrainScale("Grain metres",Float)=1.3
        _GrainMix("Grain depth",Range(0,1))=.38
        _Smoothness("Finish",Range(0,1))=.2
        _Selection("Interaction glow",Range(0,1))=0
        _Grain("Wood grain",Range(0,1))=0
        _Metallic("Metal finish",Range(0,1))=0
        _Dissolve("Breakup transition",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Soft Cartoon"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "ClubAtmosphere.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float _Smoothness;float _GrainScale;float _GrainMix;
                float _Selection;
                float _Grain;
                float _Metallic;
                float _Dissolve;
            CBUFFER_END
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);TEXTURE2D(_GrainNormalMap);SAMPLER(sampler_GrainNormalMap);
            struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float3 positionWS:TEXCOORD1;half fog:TEXCOORD2;float2 uv:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
            Varyings Vert(Attributes input)
            {
                Varyings output=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,output);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos=GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS=pos.positionCS;output.positionWS=pos.positionWS;output.normalWS=TransformObjectToWorldNormal(input.normalOS);output.fog=ComputeFogFactor(pos.positionCS.z);
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half grainBreak=frac(sin(dot(input.positionWS,float3(53.1,91.7,37.9)))*143758.54);
                clip(grainBreak-_Dissolve+.001);
                half3 normal=normalize(input.normalWS);
                float3 p=input.positionWS*_GrainScale;
                float3 w=pow(abs(normal),4);w/=max(.001,w.x+w.y+w.z);
                half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.zy*float2(.75,1.7)).rgb*w.x+SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz*float2(.75,1.7)).rgb*w.y+SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xy*float2(.75,1.7)).rgb*w.z;
                half3 nx=UnpackNormal(SAMPLE_TEXTURE2D(_GrainNormalMap,sampler_GrainNormalMap,p.zy*float2(.75,1.7)));
                half3 ny=UnpackNormal(SAMPLE_TEXTURE2D(_GrainNormalMap,sampler_GrainNormalMap,p.xz*float2(.75,1.7)));
                half3 nz=UnpackNormal(SAMPLE_TEXTURE2D(_GrainNormalMap,sampler_GrainNormalMap,p.xy*float2(.75,1.7)));
                half3 detail=normalize(half3(nx.z*sign(normal.x),nx.y,nx.x)*w.x+half3(ny.x,ny.z*sign(normal.y),ny.y)*w.y+half3(nz.x,nz.y,nz.z*sign(normal.z))*w.z);
                normal=normalize(lerp(normal,detail,.15));
                half lum=dot(tex,half3(.3,.6,.1));
                half3 albedo=_BaseColor.rgb*lerp(1,saturate(sqrt(lum)*1.65),_GrainMix);
                // Quiet world-space grain complements the original CC0 colour atlases.
                half grain=sin(input.positionWS.x*105+sin(input.positionWS.z*9)*2+sin(input.positionWS.x*13)*.6);
                albedo*=1-_Grain*(.028+.045*smoothstep(.4,.95,grain))*saturate(normal.y+.2);
                // Native URP BRDF gives enamel, cloth and metal distinct, view-dependent finishes.
                InputData lighting=(InputData)0;
                lighting.positionWS=input.positionWS;lighting.positionCS=input.positionCS;
                lighting.normalWS=normal;lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord=TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI=SampleSH(normal);lighting.shadowMask=half4(1,1,1,1);
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=albedo;surface.metallic=saturate(_Metallic);
                surface.smoothness=saturate(_Smoothness);surface.occlusion=1;surface.alpha=1;
                surface.normalTS=half3(0,0,1);
                half3 paint=UniversalFragmentPBR(lighting,surface).rgb;
                half rim=pow(1-saturate(dot(normal,lighting.viewDirectionWS)),3);
                paint=lerp(paint,half3(.25,1,.83),_Selection*(.12+rim*.5));
                return half4(ClubAtmosphereColor(paint,input.positionWS,input.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
}
