using System;
using UnityEngine;

namespace PhantomLab.Remote
{
    // The frame marker travels inside the actual compressed video image. The
    // shader only uses metadata with the matching marker; DataChannel order or
    // decoder frame drops cannot associate a new pose with an older video frame.
    public sealed class RemoteStereoDisplay : MonoBehaviour
    {
        Material material;
        Texture2D metadata;
        GameObject surface;
        Mesh mesh;
        uint origin;bool hasOrigin;
        uint newestFrame;
        Camera camera;
        readonly Color[] row=new Color[9];
        public void Prepare(Camera camera)
        {
            this.camera=camera;Camera.onPreRender+=BeforeCamera;
            var shader=Shader.Find("Hidden/PhantomLabRemote/DisplayStereo");if(!shader)throw new NotSupportedException("XR Remote display shader is missing.");
            material=new Material(shader);
            metadata=new Texture2D(9,RemoteWire.MetadataSlots,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            Clear();material.SetTexture("_Metadata",metadata);
            surface=new GameObject("Remote stereo display");surface.transform.SetParent(camera.transform,false);surface.transform.localPosition=Vector3.forward;
            surface.layer=camera.gameObject.layer;
            mesh=new Mesh{name="XR Remote fullscreen"};mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100000);
            surface.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=surface.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        public void SetVideo(Texture texture)=>material.SetTexture("_Video",texture);
        public void SetHeaderFraction(float fraction)=>material.SetFloat("_Header",fraction);
        public void Put(RemoteFrame frame)
        {
            if(hasOrigin&&!RemoteWire.Newer(frame.id,newestFrame)&&unchecked(newestFrame-frame.id)>=RemoteWire.MetadataSlots)return;
            if(hasOrigin&&origin!=frame.origin&&!RemoteWire.Newer(frame.id,newestFrame))return;
            if(hasOrigin&&origin!=frame.origin)Clear();origin=frame.origin;hasOrigin=true;
            if(RemoteWire.Newer(frame.id,newestFrame))newestFrame=frame.id;
            for(int i=0;i<4;i++){row[i]=frame.leftRotationProjection.GetRow(i);row[i+4]=frame.rightRotationProjection.GetRow(i);}
            row[8]=new Color(frame.id&65535,RemoteWire.MarkerChecksum((ushort)frame.id),1,0);
            metadata.SetPixels(0,(int)(frame.id%RemoteWire.MetadataSlots),9,1,row);metadata.Apply(false,false);
        }
        public void UpdateViews(Pose left,Matrix4x4 leftProjection,Pose right,Matrix4x4 rightProjection)
        {
            material.SetMatrix("_LeftInvProjection",leftProjection.inverse);material.SetMatrix("_RightInvProjection",rightProjection.inverse);
            material.SetMatrix("_LeftToTracking",Matrix4x4.Rotate(left.rotation));material.SetMatrix("_RightToTracking",Matrix4x4.Rotate(right.rotation));
        }
        public void Clear(){if(!metadata)return;metadata.SetPixels(new Color[9*RemoteWire.MetadataSlots]);metadata.Apply(false,false);}
        void BeforeCamera(Camera rendering){if(rendering==camera&&material)material.SetFloat("_MonoEye",camera.stereoActiveEye==Camera.MonoOrStereoscopicEye.Right?1:0);}
        void OnDestroy(){Camera.onPreRender-=BeforeCamera;if(surface)Destroy(surface);if(mesh)Destroy(mesh);if(material)Destroy(material);if(metadata)Destroy(metadata);}
    }
}
