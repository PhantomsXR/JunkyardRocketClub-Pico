using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace PhantomLab.Remote.Native
{
    // Eye projections and IPD come from the headset, independently of the Game view.
    public sealed class NativeXrCapture : IDisposable
    {
        public RenderTexture Texture {get;}
        public Camera First {get;}
        public Camera Last {get;}
        public bool Stereo {get;}
        readonly Camera source;readonly Transform origin;readonly RemoteCapabilities views;
        readonly Material pack;readonly RenderTexture left,right;uint originVersion,trackingSequence;
        public NativeXrCapture(Camera source,Transform origin,RemoteCapabilities views,int width,int height,bool stereo,Action<Camera,Camera> configure)
        {
            this.source=source;this.origin=origin;this.views=views;Stereo=stereo;
            int eyeWidth=stereo?width/2:width;
            RenderTexture Target(string name,int w,int depth){var rt=new RenderTexture(w,height,depth,RenderTextureFormat.BGRA32,RenderTextureReadWrite.Linear){name=name,antiAliasing=1};rt.Create();return rt;}
            left=Target("Native Remote left view",eyeWidth,24);if(stereo)right=Target("Native Remote right view",eyeWidth,24);
            Texture=stereo?Target("Native Remote stereo atlas",width,0):left;
            if(stereo){pack=new Material(Shader.Find("Hidden/PhantomLabRemote/PackStereo"));pack.SetTexture("_RightTex",right);}
            Camera Create(string name,RenderTexture target,float depth)
            {
                var c=new GameObject(name).AddComponent<Camera>();c.CopyFrom(source);c.targetTexture=target;c.rect=new Rect(0,0,1,1);c.depth=depth;c.aspect=(float)eyeWidth/height;c.allowHDR=false;c.allowMSAA=false;
                if(GraphicsSettings.currentRenderPipeline==null)c.stereoTargetEye=StereoTargetEyeMask.None;
                configure?.Invoke(source,c);c.enabled=true;return c;
            }
            First=Create(stereo?"Native Remote left camera":"Native Remote mono camera",left,source.depth+1);
            First.projectionMatrix=views?.leftProjection??source.projectionMatrix;
            Last=stereo?Create("Native Remote right camera",right,source.depth+2):First;
            if(stereo)Last.projectionMatrix=views.rightProjection;
        }
        public bool Owns(Camera camera)=>camera==First||camera==Last;
        public void Apply(RemoteTracking tracking)
        {
            if(tracking==null||!tracking.headTracked||views==null){First.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);if(Last!=First)Last.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);return;}
            originVersion=tracking.origin;trackingSequence=tracking.sequence;
            void Eye(Camera camera,Pose eye,Matrix4x4 projection){var head=tracking.head;camera.transform.SetPositionAndRotation(origin.TransformPoint(head.position+head.rotation*eye.position),origin.rotation*head.rotation*eye.rotation);camera.projectionMatrix=projection;}
            if(Stereo){Eye(First,views.leftEye,views.leftProjection);Eye(Last,views.rightEye,views.rightProjection);}
            else{var projection=views.leftProjection;for(int i=0;i<16;i++)projection[i]=(projection[i]+views.rightProjection[i])*.5f;Eye(First,Pose.identity,projection);}
        }
        public VideoFrameView FrameView()
        {
            if(!origin||views==null)return null;
            var rotation=Quaternion.Inverse(origin.rotation)*Last.transform.rotation;
            if(Stereo)rotation*=Quaternion.Inverse(views.rightEye.rotation);
            return new VideoFrameView{origin=originVersion,trackingSequence=trackingSequence,x=rotation.x,y=rotation.y,z=rotation.z,w=rotation.w};
        }
        public void Pack(CommandBuffer command)
        {
            if(!Stereo)return;
            // A render pass also closes Unity's texture-copy encoder before the native Metal compute event.
            command.Blit(left,Texture,pack);
        }
        public void Dispose()
        {
            if(pack)UnityEngine.Object.Destroy(pack);
            foreach(var camera in new[]{First,Last})if(camera){camera.targetTexture=null;UnityEngine.Object.Destroy(camera.gameObject);if(First==Last)break;}
            foreach(var rt in Stereo?new[]{left,right,Texture}:new[]{left})if(rt){rt.Release();UnityEngine.Object.Destroy(rt);}
        }
    }
}
