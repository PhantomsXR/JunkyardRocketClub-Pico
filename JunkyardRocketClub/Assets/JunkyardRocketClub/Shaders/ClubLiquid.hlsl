#ifndef JRC_CLUB_LIQUID_INCLUDED
#define JRC_CLUB_LIQUID_INCLUDED
void ClubWater_float(float3 P,float Time,float3 Tint,float Top,float2 Slosh,float Radius,float Surface,float Wave,float3 Backdrop,out float3 Color,out float Alpha,out float3 Normal)
{
    float phase=P.x*70+P.z*45+Time*2.3;
    float ripple=sin(phase)*Wave+sin(P.z*105-Time*1.7)*Wave*.35;
    float plane=Top-dot(P.xz,Slosh)+ripple;
    float depth=saturate((plane-P.y)/.12);
    float radial=length(P.xz)/max(.001,Radius);
    float meniscus=Surface>.5?smoothstep(.86,1,radial):1-smoothstep(.0005,.006,abs(P.y-plane));
    float glint=pow(saturate(sin(P.x*120+sin(P.z*65+Time)*2+Time*.9)),18)*.06;
    Color=lerp(Tint*1.16,Tint*.62,depth)+meniscus*float3(.22,.35,.32)+glint;
    Color=lerp(Color,Backdrop*Tint*1.6,.20);
    Alpha=Surface>.5?.90:(P.y<=plane?.85:0);
    Normal=Surface>.5?normalize(float3(-cos(phase)*Wave*70,-cos(phase)*Wave*45-cos(P.z*105-Time*1.7)*Wave*36.75,1)):float3(0,0,1);
}
void ClubWater_half(half3 P,half Time,half3 Tint,half Top,half2 Slosh,half Radius,half Surface,half Wave,half3 Backdrop,out half3 Color,out half Alpha,out half3 Normal)
{
    float3 c,n;float a;ClubWater_float(P,Time,Tint,Top,Slosh,Radius,Surface,Wave,Backdrop,c,a,n);Color=c;Alpha=a;Normal=n;
}
#endif
