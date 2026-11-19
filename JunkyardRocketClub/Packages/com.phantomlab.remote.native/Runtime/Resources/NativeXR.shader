Shader "Hidden/PhantomLabRemote/NativeXR"
{
 Properties {
  _MainTex ("Native decoded stereo video", 2D) = "black" {}
  _FramePose ("Native frame pose", 2D) = "black" {}
  _Stereo ("Stereo atlas", Float) = 1
  _MonoEye ("Multipass eye", Float) = 0
 }
 SubShader {
 Tags { "Queue"="Background+1" "RenderType"="Opaque" }
 Pass {
 ZTest Always ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 // Data texture is authored alongside the displayed image by the native render event.
 sampler2D_float _FramePose;
 float4 _MainTex_TexelSize;float _Stereo,_MonoEye;float4 _Origin;
 float4x4 _LeftInvProjection,_RightInvProjection,_LeftToTracking,_RightToTracking;
 float4x4 _LeftSourceProjection,_RightSourceProjection,_LeftEyeToHead,_RightEyeToHead;
 struct Input {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 position:SV_POSITION;float3 source:TEXCOORD0;nointerpolation float eye:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 float3 Rotate(float4 q,float3 p){return p+2*cross(q.xyz,cross(q.xyz,p)+q.w*p);}
 Output vert(Input v)
 {
  Output o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(Output,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.position=float4(v.vertex.xy,1,1);
  #if defined(UNITY_REVERSED_Z)
   o.position.z=0;
  #endif
  uint eye=(uint)_MonoEye;
  #if defined(UNITY_SINGLE_PASS_STEREO) || defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
   eye=unity_StereoEyeIndex;
  #endif
  o.eye=eye;
  float4 ray=mul(eye==0?_LeftInvProjection:_RightInvProjection,float4(v.vertex.xy,1,1));ray.xyz=float3(ray.xy,-ray.z);
  float4 pose=tex2Dlod(_FramePose,float4(.25,.5,0,0));float4 stamp=tex2Dlod(_FramePose,float4(.75,.5,0,0));
  float3 sourceRay=ray.xyz;
  if(stamp.x>.5&&all(abs(stamp.yz-_Origin.xy)<.1))
  {
   float3 trackingRay=mul((float3x3)(eye==0?_LeftToTracking:_RightToTracking),ray.xyz);
   float3 headRay=Rotate(float4(-pose.xyz,pose.w),trackingRay);
   sourceRay=mul((float3x3)(eye==0?_LeftEyeToHead:_RightEyeToHead),headRay);
  }
  // A missing startup pose disables timewarp, never hides an otherwise valid frame.
  float4 clip=mul(eye==0?_LeftSourceProjection:_RightSourceProjection,float4(sourceRay.xy,-sourceRay.z,0));
  o.source=float3(clip.xy*.5+clip.w*.5,clip.w);return o;
 }
 float4 frag(Output i):SV_Target
 {
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float2 uv=i.source.xy/i.source.z;
  if(i.source.z<=0||any(uv<0)||any(uv>1))return float4(0,0,0,1);
  float2 inset=_MainTex_TexelSize.xy*float2(_Stereo>.5?2:1,1)*.5;uv=clamp(uv,inset,1-inset);
  if(_Stereo>.5)uv.x=(uv.x+i.eye)*.5;
  return float4(tex2D(_MainTex,uv).rgb,1);
 }
 ENDHLSL
 }
 }
}
