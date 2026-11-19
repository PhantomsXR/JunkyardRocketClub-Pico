#ifndef JRC_FLUFFY_GROUNDCOVER_DOTS_PRAGMAS_INCLUDED
#define JRC_FLUFFY_GROUNDCOVER_DOTS_PRAGMAS_INCLUDED

// The pragma preprocessor understands SHADER_API_MOBILE. Keep DOTS variants
// at the same mobile target as the SubShader instead of raising them to 4.5.
#if defined(SHADER_API_MOBILE)
    #ifndef HAVE_VFX_MODIFICATION
        #pragma multi_compile _ DOTS_INSTANCING_ON
        #pragma target 3.5 DOTS_INSTANCING_ON
    #endif
#else
    #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
#endif

#endif
