#ifndef JRC_TABLETOP_CONTACT_SHADE
#define JRC_TABLETOP_CONTACT_SHADE
TEXTURE2D(_JRCContactShade);SAMPLER(sampler_JRCContactShade);
float4x4 _JRCContactW2L;
float4 _JRCContactRect;
float2 _JRCContactStrength;
half JRCContactShade(float3 world)
{
    float3 local=mul(_JRCContactW2L,float4(world,1)).xyz;
    float2 uv=(local.xz-_JRCContactRect.xy)/max(_JRCContactRect.zw,float2(.001,.001));
    half2 mask=SAMPLE_TEXTURE2D(_JRCContactShade,sampler_JRCContactShade,uv).rg;
    // Pin occlusion to the floor, letting the taller grass retain bright tips.
    half height=1-smoothstep(.035,.12,local.y);
    return 1-min(.55,dot(mask,_JRCContactStrength)*height);
}
#endif
