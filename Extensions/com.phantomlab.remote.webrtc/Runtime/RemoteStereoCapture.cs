using System;
using UnityEngine;
using Unity.WebRTC;

namespace PhantomLab.Remote
{
    public sealed class RemoteStereoCapture : IDisposable
    {
        public RenderTexture Texture {get;}
        public Camera Left {get;}
        public Camera Right {get;}
        readonly RenderTexture left,right;
        readonly Material pack;
        readonly Transform origin;
        readonly RemoteCapabilities capabilities;
        readonly Camera source;
        readonly Action<Camera,Camera> configure;
        uint frame;
        public uint FrameCount=>frame;
        public RemoteStereoCapture(Camera source,Transform origin,RemoteCapabilities capabilities,RemoteSettings settings,Action<Camera,Camera> configure=null)
        {
            settings.Validate();capabilities.Validate();this.origin=origin;this.capabilities=capabilities;this.source=source;this.configure=configure;
            var shader=Shader.Find("Hidden/PhantomLabRemote/PackStereo");if(!shader)throw new NotSupportedException("XR Remote pack shader is missing.");
            pack=new Material(shader);
            var format=WebRTC.GetSupportedGraphicsFormat(SystemInfo.graphicsDeviceType);
            left=new RenderTexture(settings.eyeWidth,settings.eyeHeight,24,format){name="Remote left eye",antiAliasing=1};
            right=new RenderTexture(settings.eyeWidth,settings.eyeHeight,24,format){name="Remote right eye",antiAliasing=1};left.Create();right.Create();
            Texture=new RenderTexture(settings.eyeWidth*2,settings.eyeHeight+RemoteWire.HeaderHeight,0,format){name="Remote stereo atlas",antiAliasing=1};Texture.Create();
            Left=Create(source,left,"Remote left capture",configure);Right=Create(source,right,"Remote right capture",configure);
            pack.SetTexture("_LeftTex",left);pack.SetTexture("_RightTex",right);pack.SetFloat("_Header",(float)RemoteWire.HeaderHeight/Texture.height);
        }
        static Camera Create(Camera source,RenderTexture target,string name,Action<Camera,Camera> configure)
        {
            var c=new GameObject(name).AddComponent<Camera>();c.CopyFrom(source);configure?.Invoke(source,c);
            c.targetTexture=target;c.rect=new Rect(0,0,1,1);if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null)c.stereoTargetEye=StereoTargetEyeMask.None;c.depth=source.depth+1;
            c.enabled=true;return c;
        }
        public void Apply(RemoteTracking tracking)
        {
            ApplyEye(Left,tracking.head,capabilities.leftEye,capabilities.leftProjection);
            ApplyEye(Right,tracking.head,capabilities.rightEye,capabilities.rightProjection);
        }
        void ApplyEye(Camera c,Pose head,Pose eye,Matrix4x4 projection)
        {
            c.clearFlags=source.clearFlags;c.backgroundColor=source.backgroundColor;c.cullingMask=source.cullingMask;c.allowHDR=source.allowHDR;
            configure?.Invoke(source,c);
            if(capabilities.opticalSeeThrough){c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.black;}
            var trackingPose=new Pose(head.position+head.rotation*eye.position,head.rotation*eye.rotation);
            c.transform.SetPositionAndRotation(origin.TransformPoint(trackingPose.position),origin.rotation*trackingPose.rotation);
            c.projectionMatrix=projection;
        }
        public RemoteFrame Pack(RemoteTracking tracking)
        {
            uint id=++frame;
            pack.SetFloat("_FrameId",id&65535);pack.SetFloat("_Checksum",RemoteWire.MarkerChecksum((ushort)id));
            var previous=RenderTexture.active;Graphics.Blit(null,Texture,pack);RenderTexture.active=previous;
            Matrix4x4 Projection(Camera c,Matrix4x4 p)
            {
                var rotation=Quaternion.Inverse(origin.rotation)*c.transform.rotation;
                return p*Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.Rotate(Quaternion.Inverse(rotation));
            }
            return new RemoteFrame{id=id,origin=tracking.origin,trackingSequence=tracking.sequence,
                leftRotationProjection=Projection(Left,capabilities.leftProjection),rightRotationProjection=Projection(Right,capabilities.rightProjection)};
        }
        public void Dispose()
        {
            if(Left){Left.targetTexture=null;UnityEngine.Object.Destroy(Left.gameObject);}if(Right){Right.targetTexture=null;UnityEngine.Object.Destroy(Right.gameObject);}
            foreach(var t in new[]{left,right,Texture})if(t){t.Release();UnityEngine.Object.Destroy(t);}
            if(pack)UnityEngine.Object.Destroy(pack);
        }
        public void Clear(){var previous=RenderTexture.active;Graphics.Blit(Texture2D.blackTexture,Texture);RenderTexture.active=previous;}
    }
}
