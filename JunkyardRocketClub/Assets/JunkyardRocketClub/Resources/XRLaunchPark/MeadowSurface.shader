Shader "JRC/XR/Meadow Surface"
{
    Properties
    {
        _BaseColor("Meadow colour",Color)=(.43,.59,.39,1)
        _LightColor("Soft growth patches",Color)=(.58,.68,.42,1)
        _GroundMap("Filtered ground texture",2D)="white" {}
        _GroundTiling("Tiles per miniature metre",Float)=4
        _GroundDetail("Texture contrast",Range(0,1))=.4
        _ReliefShading("Soft relief lighting",Range(0,1))=0
        _SandBlendMap("Signed distance to sand edge",2D)="white" {}
        _SandBlendRect("Sand coverage origin and size",Vector)=(-.8,-.68,1.6,1.36)
        _SandColor("Walking path sand",Color)=(.84,.75,.56,1)
        _SandBlend("Blend existing sand and meadow",Float)=0
        _RoadGrounding("Ground the raised sand surface",Float)=0
        [HideInInspector]_SandRootY("Authored ground Y from object position",Vector)=(0,1,0,0)
        [HideInInspector]_SandUpOS("Authored ground up in object space",Vector)=(0,1,0,0)
        _SandInnerFeather("Fade into sand (tabletop metres)",Range(.001,.03))=.006
        _SandOuterFeather("Fade into grass (tabletop metres)",Range(.001,.05))=.018
        _Feather("Use vertex alpha edge",Float)=0
        [Enum(Off,0,On,1)]_ZWrite("Depth write",Float)=1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite [_ZWrite] Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "TabletopContactShade.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor,_LightColor;float _Feather,_ZWrite,_GroundTiling,_GroundDetail,_ReliefShading;
            half4 _SandColor;float4 _SandBlendRect;float _SandBlend,_RoadGrounding;
            float _SandInnerFeather,_SandOuterFeather;
            float4 _SandRootY,_SandUpOS;
        CBUFFER_END
        TEXTURE2D(_GroundMap);SAMPLER(sampler_GroundMap);
        TEXTURE2D(_SandBlendMap);SAMPLER(sampler_SandBlendMap);
        float4x4 _JRCMeadowW2L;
        float4 _JRCWeatherSurface;
        struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half alpha:TEXCOORD1;half3 normal:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
        Varyings Vert(Attributes input)
        {
            Varyings output=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            if(_RoadGrounding>.5)
            {
                float localY=dot(_SandRootY,input.positionOS);
                // The authored sand top sits at .030-.034, over the .028
                // meadow. Ground only those sand vertices; retain the submerged
                // .027 shore edge. The authored object-space mapping remains
                // stable throughout tabletop placement and entrance animation.
                if(localY>.0295&&localY<.0345)
                    input.positionOS.xyz+=(.02835-localY)*_SandUpOS.xyz;
            }
            output.world=TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS=TransformWorldToHClip(output.world);output.alpha=lerp(1,input.color.a,_Feather);output.normal=TransformObjectToWorldNormal(input.normalOS);return output;
        }
        half4 Frag(Varyings input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 local=mul(_JRCMeadowW2L,float4(input.world,1)).xz;
            float pattern=sin(local.x*6.5+sin(local.y*4.5)*1.3)*sin(local.y*5.7+local.x*1.2)*.5+.5;
            Light light=GetMainLight(TransformWorldToShadowCoord(input.world));
            half3 fill=lerp(half3(.62,.62,.62),SampleSH(half3(0,1,0)),.30);
            // Preserve the old brightness on horizontal ground. Only the baked
            // relief materials enable this gentle directional slope response.
            half diffuse=lerp(saturate(light.direction.y),saturate(dot(normalize(input.normal),light.direction)),_ReliefShading);
            half3 illumination=fill+light.color*(.20+.26*diffuse)*light.shadowAttenuation;
            half3 pigment=lerp(_BaseColor.rgb,_LightColor.rgb,pattern*.30);
            half slope=dot(normalize(input.normal),light.direction)-saturate(light.direction.y);
            pigment*=lerp(1,clamp(1+slope*.60,.82,1.09),_ReliefShading);
            half3 ground=SAMPLE_TEXTURE2D(_GroundMap,sampler_GroundMap,local*_GroundTiling).rgb;
            half detail=clamp(dot(ground,half3(.2126,.7152,.0722))/.14,.8,1.2);
            pigment*=lerp(1,detail,_GroundDetail);
            if(_SandBlend>.5)
            {
                float2 blendUV=(local-_SandBlendRect.xy)/_SandBlendRect.zw;
                float edge=(SAMPLE_TEXTURE2D(_SandBlendMap,sampler_SandBlendMap,blendUV).r-.5)*.128;
                float pixelWidth=max(fwidth(edge),.00025);
                half sand=1-smoothstep(-_SandInnerFeather-pixelWidth,_SandOuterFeather+pixelWidth,edge);
                half3 sandPigment=_SandColor.rgb*lerp(.97,1.03,pattern);
                pigment=lerp(pigment,sandPigment,sand);
            }
            pigment=lerp(pigment,pigment*half3(.91,.98,1.02),_JRCWeatherSurface.x*.45);
            pigment=lerp(pigment,half3(.88,.94,.91),_JRCWeatherSurface.y*(.68+.24*pattern));
            return half4(pigment*min(illumination,1.08)*JRCContactShade(input.world),input.alpha);
        }
        half4 Depth(Varyings input):SV_Target {clip(input.alpha-.01);return 0;}
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
