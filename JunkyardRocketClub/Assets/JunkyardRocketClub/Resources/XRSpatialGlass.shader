Shader "JRC/XR/Spatial UI Glass"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white"{}
        _Color("Tint",Color)=(1,1,1,1)
        _RimColor("Rim",Color)=(1,1,1,1)
        _HoverColor("Proximity",Color)=(1,1,1,1)
        _ContactColor("Contact",Color)=(1,1,1,1)
        _SheenColor("Sheen",Color)=(1,1,1,1)
        _FeedbackStrength("Rim, proximity, contact, sheen",Vector)=(.18,.145,.11,.055)
        _SurfaceLighting("Gradient, press dimming",Vector)=(.065,.055,0,0)
        _StencilComp("Stencil Comparison",Float)=8
        _Stencil("Stencil ID",Float)=0
        _StencilOp("Stencil Operation",Float)=0
        _StencilWriteMask("Stencil Write Mask",Float)=255
        _StencilReadMask("Stencil Read Mask",Float)=255
        _ColorMask("Color Mask",Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use Alpha Clip",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True"}
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "SpatialGlass"
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct Input
            {
                float4 position:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;
                float4 shape:TEXCOORD1;float4 state:TEXCOORD2;float2 style:TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position:SV_POSITION;fixed4 color:COLOR;float2 uv:TEXCOORD0;
                float4 shape:TEXCOORD1;float4 state:TEXCOORD2;float4 local:TEXCOORD3;float2 style:TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            fixed4 _Color,_RimColor,_HoverColor,_ContactColor,_SheenColor;float4 _ClipRect,_FeedbackStrength,_SurfaceLighting;
            Output Vert(Input i)
            {
                Output o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=UnityObjectToClipPos(i.position);o.local=i.position;o.uv=i.uv;
                o.shape=i.shape;o.state=i.state;o.style=i.style;o.color=i.color*_Color;return o;
            }
            fixed4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 size=max(i.shape.xy,1);float radius=i.shape.z;
                float circular=fmod(floor(i.shape.w/16),2),reducedMotion=fmod(floor(i.shape.w/32),2);
                float shrink=1-.10*i.state.y*(1-reducedMotion);
                float2 local=(i.uv-.5)*size/shrink;
                float2 q=abs(local)-(size*.5-radius);
                float distance=lerp(length(max(q,0))+min(max(q.x,q.y),0)-radius,length(local)-min(size.x,size.y)*.5,circular)*shrink;
                float upperHalf=fmod(floor(i.shape.w/64),2),lowerHalf=fmod(floor(i.shape.w/128),2);
                if(upperHalf+lowerHalf>.5)
                {
                    float halfSign=upperHalf>.5?1:-1;
                    float2 arcPoint=float2(local.x,local.y+halfSign*size.y*.5);
                    distance=max(length(arcPoint)-size.x*.5,-halfSign*arcPoint.y)*shrink;
                }
                float aa=max(fwidth(distance),.6);
                float mask=1-smoothstep(-aa,aa,distance);
                float rim=1-smoothstep(1,2.5,-distance);
                float top=saturate(i.uv.y*.7+.15);
                float highlight=exp(-dot((i.uv-i.state.zw)*float2(size.x/max(size.y,1),1),(i.uv-i.state.zw)*float2(size.x/max(size.y,1),1))*12);
                float contrast=fmod(i.shape.w,2)*(1-_SurfaceLighting.z);
                float container=fmod(floor(i.shape.w*.5),2);
                if(fmod(floor(i.shape.w/4),2)>.5)
                {
                    float stroke=max(.35,i.style.x);float edge=1-smoothstep(stroke,stroke+aa,-distance);
                    float solid=i.state.x*(1-i.state.y)*(1-_SurfaceLighting.z);
                    float fillAlpha=lerp(lerp(.012,.96,solid),.92,contrast)*(1-i.state.y*.98);
                    float quiet=fmod(floor(i.shape.w/8),2)*(1-contrast);
                    fillAlpha*=lerp(1,saturate(i.state.x+i.state.y),quiet);
                    float3 ink=lerp(lerp(float3(.035,.045,.055),i.color.rgb,solid),i.color.rgb,edge);
                    fixed4 outline=fixed4(ink,lerp(fillAlpha,i.color.a*lerp(.76+.24*i.state.x,i.state.x,quiet),edge)*mask);
                    #ifdef UNITY_UI_CLIP_RECT
                    outline.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
                    #endif
                    #ifdef UNITY_UI_ALPHACLIP
                    clip(outline.a-.001);
                    #endif
                    return outline;
                }
                float3 base=i.color.rgb;
                base+=_RimColor.rgb*(1-smoothstep(max(.35,i.style.x),max(.35,i.style.x)+aa,-distance))*.09*container*i.style.y;
                // Broad static illumination provides a frosted appearance without
                // sampling real-world passthrough or blurring a camera per widget.
                base+=_SheenColor.rgb*lerp(_SurfaceLighting.x,_SurfaceLighting.x*.23,contrast)*top;
                base+=_RimColor.rgb*rim*_FeedbackStrength.x*lerp(1,.39,contrast)*(.35+.65*top)*lerp(.18,1,container);
                float sheen=pow(saturate(1-length((i.uv-float2(.18,1))*float2(.7,1.2))),3);
                base+=_SheenColor.rgb*sheen*_FeedbackStrength.w*container*(1-contrast);
                base+=_HoverColor.rgb*i.state.x*_FeedbackStrength.y*(.31+.69*highlight);
                base-=i.state.y*_SurfaceLighting.y;
                base+=_ContactColor.rgb*i.state.y*_FeedbackStrength.z*highlight;
                fixed4 result=fixed4(saturate(base),i.color.a*mask);
                #ifdef UNITY_UI_CLIP_RECT
                result.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a-.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
    FallBack "UI/Default"
}
