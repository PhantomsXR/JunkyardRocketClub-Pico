Shader "JunkyardRocketClub/XR/SidekickAvatar"
{
    Properties
    {
        _SpawnProgress("Arrival reveal",Range(0,1))=1
        _PartVisibility("Part replacement reveal",Range(0,1))=1
        _TrackingVisibility("Tracked pose visibility",Range(0,1))=1
        _SpawnBaseY("Arrival base height",Float)=0
        _SpawnHeight("Arrival height",Float)=1.05
        [MainTexture] _BaseMap("Synty colour atlas",2D)="white"{}
        _SurfaceMap("Synty detail / region / smoothness / emission",2D)="white"{}
        [MainColor] _BaseColor("Seat accent",Color)=(1,1,1,1)
        _SeatTint("Apply seat clothing colour",Range(0,1))=0
        _ClothingColor("Character clothing colour",Color)=(1,1,1,1)
        _StyleMix("Fabric colour blend",Range(0,1))=0
        _Metallic("Armour response",Range(0,1))=0.22
        _Smoothness("Surface smoothness",Range(0,1))=0.38
        _AmbientStrength("Scene ambient light",Range(0,2))=0.75
        _FillColor("Soft fill colour",Color)=(0.78,0.86,1,1)
        _FillStrength("Minimum soft fill",Range(0,0.5))=0.16
        _RimColor("Edge light colour",Color)=(0.68,0.85,0.90,1)
        _RimStrength("Soft edge light",Range(0,0.3))=0.06
        _RimPower("Edge light falloff",Range(1,8))=3.5
        _EmissionStrength("Synty emissive accents",Range(0,3))=0.8
        _ReadabilityFloor("MR dark colour floor",Range(0,0.1))=0.012
        _Exposure("Character exposure",Range(0.5,2))=1
        _DiffuseWrap("Soft diffuse wrap",Range(0,0.6))=0.25
        _ShadowStrength("Soft shadow weight",Range(0,1))=0.55
        _HighlightStrength("Broad highlight weight",Range(0,1))=0.4
        _ReflectionStrength("Reflection weight",Range(0,1))=0.35
        _DetailStrength("Palette crease contrast",Range(0,1))=0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SurfaceMap);SAMPLER(sampler_SurfaceMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor,_ClothingColor,_FillColor,_RimColor;
            half _SeatTint,_StyleMix,_Metallic,_Smoothness;
            half _AmbientStrength,_FillStrength,_RimStrength,_RimPower;
            half _ReadabilityFloor,_Exposure,_EmissionStrength;
            half _DiffuseWrap,_ShadowStrength,_HighlightStrength,_ReflectionStrength,_DetailStrength;
            float _SpawnProgress,_SpawnBaseY,_SpawnHeight,_PartVisibility,_TrackingVisibility;
        CBUFFER_END
        struct AvatarAttributes
        {
            float4 positionOS:POSITION;float3 normalOS:NORMAL;
            float2 uv:TEXCOORD0;half4 color:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct AvatarVaryings
        {
            float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;
            half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;half mask:TEXCOORD3;
            half4 fogAndVertexLight:TEXCOORD4;
            float4 screenShadowCoord:TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        AvatarVaryings AvatarVertex(AvatarAttributes input)
        {
            AvatarVaryings output=(AvatarVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,output);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position=GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS=position.positionCS;output.positionWS=position.positionWS;
            output.normalWS=TransformObjectToWorldNormal(input.normalOS);
            output.uv=TRANSFORM_TEX(input.uv,_BaseMap);output.mask=input.color.r;
            output.fogAndVertexLight=half4(ComputeFogFactor(position.positionCS.z),VertexLighting(position.positionWS,output.normalWS));
            output.screenShadowCoord=GetShadowCoord(position);
            return output;
        }
        half ArrivalClip(float3 positionWS)
        {
            if(_TrackingVisibility<.999){float trackingNoise=frac(sin(dot(floor(positionWS*480),float3(39.346,11.135,83.155)))*47453.5453);clip(_TrackingVisibility-trackingNoise-.001);}
            half edge=0;if(_PartVisibility<.999){float partNoise=frac(sin(dot(floor(positionWS*330),float3(12.9898,78.233,37.719)))*43758.5453);clip(_PartVisibility-partNoise-.001);edge=(1-smoothstep(0,.045,_PartVisibility-partNoise))*.35;}
            if(_SpawnProgress>=.999)return edge;
            float height=saturate((positionWS.y-_SpawnBaseY)/max(.01,_SpawnHeight));
            float3 cell=floor(positionWS*85);float noise=frac(sin(dot(cell,float3(12.9898,78.233,37.719)))*43758.5453);
            float threshold=height*.86+noise*.14;clip(_SpawnProgress-threshold-.001);
            return max(edge,1-smoothstep(0,.055,_SpawnProgress-threshold));
        }
        half3 SoftAvatarLight(BRDFData brdf,Light light,half3 normal,half3 view)
        {
            half raw=dot(normal,light.direction);
            half diffuse=saturate((raw+_DiffuseWrap)/(1+_DiffuseWrap));
            half shadow=lerp(1.0h,light.shadowAttenuation,_ShadowStrength);
            half3 radiance=light.color*(light.distanceAttenuation*shadow);
            half3 specular=brdf.specular*DirectBRDFSpecular(brdf,normal,light.direction,view);
            return radiance*(brdf.diffuse*diffuse+specular*saturate(raw)*_HighlightStrength);
        }
        half3 SoftAvatarLighting(InputData inputData,SurfaceData surface)
        {
            BRDFData brdf;InitializeBRDFData(surface,brdf);
            AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(inputData,surface);
            Light main=GetMainLight(inputData,inputData.shadowMask,ao);
            MixRealtimeAndBakedGI(main,inputData.normalWS,inputData.bakedGI);
            const BRDFData noCoat=(BRDFData)0;
            half3 indirect=GlobalIllumination(brdf,noCoat,0,inputData.bakedGI,ao.indirectAmbientOcclusion,inputData.positionWS,inputData.normalWS,inputData.viewDirectionWS,inputData.normalizedScreenSpaceUV);
            half3 diffuseGI=inputData.bakedGI*brdf.diffuse*ao.indirectAmbientOcclusion;
            half3 colour=lerp(diffuseGI,indirect,_ReflectionStrength)+SoftAvatarLight(brdf,main,inputData.normalWS,inputData.viewDirectionWS);
            #if defined(_ADDITIONAL_LIGHTS)
                uint count=GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                    [loop]for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light=GetAdditionalLight(lightIndex,inputData,inputData.shadowMask,ao);
                        colour+=SoftAvatarLight(brdf,light,inputData.normalWS,inputData.viewDirectionWS);
                    }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light light=GetAdditionalLight(lightIndex,inputData,inputData.shadowMask,ao);
                    colour+=SoftAvatarLight(brdf,light,inputData.normalWS,inputData.viewDirectionWS);
                LIGHT_LOOP_END
            #endif
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                colour+=inputData.vertexLighting*brdf.diffuse;
            #endif
            return colour+surface.emission;
        }
        half4 AvatarFragment(AvatarVaryings input):SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half arrival=ArrivalClip(input.positionWS);
            half3 original=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
            half4 masks=SAMPLE_TEXTURE2D(_SurfaceMap,sampler_SurfaceMap,input.uv);
            half value=dot(original,half3(.2126,.7152,.0722));
            half chroma=max(original.r,max(original.g,original.b))-min(original.r,min(original.g,original.b));
            // Recolour saturated fabric only: retain the vendor's ivory armour,
            // skin, eyes and trim. The old full-body luminance tint erased these.
            half fabric=input.mask*masks.g*smoothstep(.025h,.18h,chroma);
            half3 albedo=lerp(original,_ClothingColor.rgb*lerp(.30h,1.08h,value),fabric*_StyleMix);
            albedo=lerp(albedo,_BaseColor.rgb*lerp(.58h,1.05h,value),fabric*_SeatTint);
            albedo*=lerp(1.0h,masks.r,_DetailStrength);
            SurfaceData surface=(SurfaceData)0;
            surface.albedo=albedo;surface.metallic=_Metallic*masks.g;
            surface.specular=half3(.04,.04,.04);surface.smoothness=saturate(_Smoothness*lerp(.6h,1.25h,masks.b));
            surface.normalTS=half3(0,0,1);surface.occlusion=1;surface.alpha=1;
            surface.emission=original*masks.a*_EmissionStrength;
            InputData lighting=(InputData)0;
            lighting.positionWS=input.positionWS;lighting.positionCS=input.positionCS;
            lighting.normalWS=NormalizeNormalPerPixel(input.normalWS);
            lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.positionWS);
            lighting.shadowCoord=TransformWorldToShadowCoord(input.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                lighting.shadowCoord=input.screenShadowCoord;
            #endif
            lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
            lighting.vertexLighting=input.fogAndVertexLight.yzw;lighting.shadowMask=half4(1,1,1,1);
            // Preserve actual studio/scene lighting; a small fill is only a floor
            // for backlit MR faces, not the former constant .42 ambient wash.
            lighting.bakedGI=max(SampleSH(lighting.normalWS)*_AmbientStrength,_FillColor.rgb*_FillStrength);
            half4 colour=half4(SoftAvatarLighting(lighting,surface),1);
            Light sun=GetMainLight();
            half fresnel=pow(saturate(1-dot(lighting.normalWS,lighting.viewDirectionWS)),_RimPower);
            half litEdge=.35h+.65h*saturate(dot(lighting.normalWS,sun.direction));
            colour.rgb+=lerp(albedo,_RimColor.rgb,.55h)*fresnel*_RimStrength*litEdge;
            colour.rgb=max(colour.rgb,albedo*_ReadabilityFloor)*_Exposure;
            colour.rgb=lerp(colour.rgb,half3(.55,.95,.86)*1.4,arrival);
            colour.rgb=MixFog(colour.rgb,input.fogAndVertexLight.x);colour.a=1;return colour;
        }
        half4 AvatarDepth(AvatarVaryings input):SV_Target
        {UNITY_SETUP_INSTANCE_ID(input);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);ArrivalClip(input.positionWS);return 0;}
        half4 AvatarNormals(AvatarVaryings input):SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            ArrivalClip(input.positionWS);float3 normal=normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct=PackNormalOctQuadEncode(normal);
                return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
            #else
                return half4(normal,0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "MeadowAvatar"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AvatarVertex
            #pragma fragment AvatarFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Back ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AvatarShadowVertex
            #pragma fragment AvatarDepth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;float3 _LightPosition;
            AvatarVaryings AvatarShadowVertex(AvatarAttributes input)
            {
                AvatarVaryings output=AvatarVertex(input);
                float3 direction=_LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    direction=normalize(_LightPosition-output.positionWS);
                #endif
                output.positionCS=TransformWorldToHClip(ApplyShadowBias(output.positionWS,output.normalWS,direction));
                #if UNITY_REVERSED_Z
                    output.positionCS.z=min(output.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z=max(output.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AvatarVertex
            #pragma fragment AvatarDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AvatarVertex
            #pragma fragment AvatarNormals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    Fallback Off
}
