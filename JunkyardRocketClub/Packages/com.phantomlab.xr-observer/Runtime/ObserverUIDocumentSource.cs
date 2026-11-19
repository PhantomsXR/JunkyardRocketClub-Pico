#if UNITY_6000_6_OR_NEWER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
namespace XRObserver
{
    // Captures authored world-space UI, including custom painters and fonts.
    // Observer replicas are textured meshes, with no document, input or commands.
    public sealed class ObserverUIDocumentSource:ObserverSceneSource
    {
        [Serializable]sealed class PanelUnits{public float m_PixelsPerUnit=100;}
        sealed class Surface
        {
            public UIDocument document;public Canvas canvas;public Transform geometry;public Bounds plane;public float pixelsPerUnit=100;
            public RenderTexture texture;public volatile ObserverImageFrame image;public int hash;public float next;public volatile bool pending;public bool gpuPending,retired;
            public Transform Transform=>document?document.transform:canvas?canvas.transform:geometry;
            public Vector2 PixelSize=>document?(document.worldSpaceSizeMode==WorldSpaceSizeMode.Dynamic?document.rootVisualElement.layout.size:document.worldSpaceSize):canvas?((RectTransform)canvas.transform).rect.size:(Vector2)plane.size*5000;
            public Vector2 Size=>document?PixelSize/pixelsPerUnit:canvas?PixelSize:(Vector2)plane.size;
            public Vector3 Center=>document?document.transform.position:canvas?canvas.transform.TransformPoint(((RectTransform)canvas.transform).rect.center):geometry.TransformPoint(plane.center);
        }
        public const string VisualKey="observer-ui-surface";
        public UIDocument[] documents=Array.Empty<UIDocument>();public Canvas[] canvases=Array.Empty<Canvas>();public Transform[] geometryRoots=Array.Empty<Transform>();public bool Requested;public float refreshSeconds=.2f;public int maximumPixels=512;
        readonly Dictionary<int,Surface> surfaces=new();Camera capture;int cursor;
        static bool Visible(UIDocument doc)=>doc&&doc.isActiveAndEnabled&&doc.panelSettings&&doc.panelSettings.renderMode==PanelRenderMode.WorldSpace&&doc.rootVisualElement?.panel!=null&&doc.rootVisualElement.resolvedStyle.display!=DisplayStyle.None&&doc.rootVisualElement.resolvedStyle.visibility!=Visibility.Hidden&&ObserverProtocol.Finite(doc.rootVisualElement.layout.size.sqrMagnitude)&&doc.rootVisualElement.layout.width>0&&doc.rootVisualElement.layout.height>0;
        static bool Visible(Canvas canvas)=>canvas&&canvas.isActiveAndEnabled&&canvas.isRootCanvas&&canvas.renderMode==RenderMode.WorldSpace;
        static bool Visible(Surface surface)=>surface.document?Visible(surface.document):surface.canvas?Visible(surface.canvas):surface.geometry&&surface.geometry.gameObject.activeInHierarchy;
        public override ObserverEntityState[] CaptureObserverEntities(Pose reference)
        {
            var result=new List<ObserverEntityState>();var current=new HashSet<int>();
            foreach(var doc in documents.Where(Visible).Take(64))
            {
                int id=doc.GetEntityId().GetHashCode();current.Add(id);if(!surfaces.TryGetValue(id,out var surface))surfaces[id]=surface=new Surface{document=doc,pixelsPerUnit=Mathf.Max(1,JsonUtility.FromJson<PanelUnits>(JsonUtility.ToJson(doc.panelSettings)).m_PixelsPerUnit)};
                Add(surface,id);
            }
            foreach(var canvas in canvases.Where(Visible).Take(Math.Max(0,64-current.Count)))
            {int id=canvas.GetEntityId().GetHashCode();current.Add(id);if(!surfaces.TryGetValue(id,out var surface))surfaces[id]=surface=new Surface{canvas=canvas};Add(surface,id);}
            foreach(var root in geometryRoots.Where(root=>root&&root.gameObject.activeInHierarchy).Take(Math.Max(0,64-current.Count)))
            {
                bool found=false;Bounds bounds=default;
                foreach(var renderer in Geometry(root))
                {
                    var b=renderer.localBounds;for(int corner=0;corner<8;corner++){var p=root.InverseTransformPoint(renderer.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1))));if(found)bounds.Encapsulate(p);else{bounds=new Bounds(p,Vector3.zero);found=true;}}
                }
                if(!found||bounds.size.x<=0||bounds.size.y<=0)continue;int id=root.GetEntityId().GetHashCode();current.Add(id);if(!surfaces.TryGetValue(id,out var surface))surfaces[id]=surface=new Surface{geometry=root};surface.plane=bounds;Add(surface,id);
            }
            void Add(Surface surface,int id){var size=surface.Size;var scale=surface.Transform.lossyScale;if(!ObserverProtocol.Finite(size.sqrMagnitude)||size.x*Mathf.Abs(scale.x)<=.0001f||size.y*Mathf.Abs(scale.y)<=.0001f)return;result.Add(new ObserverEntityState{id="ui-"+id,visualKey=VisualKey,position=Quaternion.Inverse(reference.rotation)*(surface.Center-reference.position),rotation=Quaternion.Inverse(reference.rotation)*surface.Transform.rotation,scale=new Vector3(size.x*Mathf.Abs(scale.x),size.y*Mathf.Abs(scale.y),1),image=surface.image,visible=surface.image!=null});}
            foreach(int id in surfaces.Keys.Where(id=>!current.Contains(id)).ToArray())Release(surfaces[id],id);
            return result.ToArray();
        }
        static IEnumerable<Renderer> Geometry(Transform root)=>root.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&r is not LineRenderer);
        static int Fingerprint(VisualElement element)
        {
            unchecked
            {
                int hash=element.GetType().GetHashCode();var s=element.resolvedStyle;
                hash=hash*31+element.worldBound.GetHashCode();hash=hash*31+s.opacity.GetHashCode();hash=hash*31+s.backgroundColor.GetHashCode();hash=hash*31+s.color.GetHashCode();hash=hash*31+s.display.GetHashCode();hash=hash*31+s.visibility.GetHashCode();hash=hash*31+element.enabledInHierarchy.GetHashCode();
                hash=hash*31+s.backgroundImage.GetHashCode();hash=hash*31+s.unityBackgroundImageTintColor.GetHashCode();hash=hash*31+s.borderTopColor.GetHashCode();
                if(element is INotifyValueChanged<float> number)hash=hash*31+number.value.GetHashCode();if(element is INotifyValueChanged<bool> toggle)hash=hash*31+toggle.value.GetHashCode();
                if(element is TextElement text)hash=hash*31+(text.text?.GetHashCode()??0);
                if(element is Image image)hash=hash*31+(image.image?image.image.GetEntityId().GetHashCode():0);
                if(element is Image moving&&moving.image is RenderTexture)hash=hash*31+Time.frameCount;
                foreach(var child in element.Children())hash=hash*31+Fingerprint(child);return hash;
            }
        }
        void LateUpdate()
        {
            if(!Requested||surfaces.Count==0)return;var list=surfaces.Values.ToArray();
            for(int i=0;i<list.Length;i++)
            {
                var surface=list[(cursor+i)%list.Length];if(!Visible(surface)||surface.pending||Time.unscaledTime<surface.next)continue;
                int hash=surface.document?Fingerprint(surface.document.rootVisualElement):Time.frameCount;surface.next=Time.unscaledTime+refreshSeconds;
                if(surface.image!=null&&surface.hash==hash)continue;surface.hash=hash;cursor=(cursor+i+1)%list.Length;Capture(surface);break;
            }
        }
        void Capture(Surface surface)
        {
            var transform=surface.Transform;var size=Vector2.Scale(surface.Size,new Vector2(Mathf.Abs(transform.lossyScale.x),Mathf.Abs(transform.lossyScale.y)));if(size.x<=0||size.y<=0)return;
            if(!capture){capture=new GameObject("Observer UI capture").AddComponent<Camera>();capture.enabled=false;capture.stereoTargetEye=StereoTargetEyeMask.None;capture.orthographic=true;capture.clearFlags=CameraClearFlags.SolidColor;capture.backgroundColor=Color.clear;capture.allowHDR=false;capture.allowMSAA=false;capture.nearClipPlane=.001f;capture.farClipPlane=.2f;}
            var nativeSize=surface.PixelSize;
            float factor=Mathf.Min(maximumPixels,Mathf.Max(nativeSize.x,nativeSize.y))/Mathf.Max(size.x,size.y);int w=Mathf.Clamp(Mathf.CeilToInt(size.x*factor),2,maximumPixels),h=Mathf.Clamp(Mathf.CeilToInt(size.y*factor),2,maximumPixels);
            if(!surface.texture||surface.texture.width!=w||surface.texture.height!=h){if(surface.texture)Destroy(surface.texture);surface.texture=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);surface.texture.Create();}
            capture.transform.SetPositionAndRotation(surface.Center-transform.forward*.1f,transform.rotation);capture.orthographicSize=size.y*.5f;capture.aspect=w/(float)h;
            var objects=surface.document?new[]{transform.gameObject}:surface.canvas?surface.canvas.GetComponentsInChildren<CanvasRenderer>(true).Select(renderer=>renderer.gameObject).Concat(Geometry(transform).Select(r=>r.gameObject)).Append(transform.gameObject).Distinct().ToArray():Geometry(transform).Select(renderer=>renderer.gameObject).Append(transform.gameObject).Distinct().ToArray();var layers=objects.Select(go=>go.layer).ToArray();capture.cullingMask=1<<31;surface.pending=surface.gpuPending=true;
            try
            {
                foreach(var go in objects)go.layer=31;
                RenderPipeline.SubmitRenderRequest(capture,new RenderPipeline.StandardRequest{destination=surface.texture});
                AsyncGPUReadback.Request(surface.texture,0,TextureFormat.RGBA32,request=>
                {
                    surface.gpuPending=false;
                    if(surface.retired){DestroyTexture(surface);surface.pending=false;return;}
                    if(request.hasError){surface.pending=false;surface.hash=0;return;}
                    byte[] rgba=request.GetData<byte>().ToArray();bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
                    ThreadPool.QueueUserWorkItem(_=>
                    {
                        try
                        {
                            StraightAlpha(rgba,linear);
                            byte[] png=ImageConversion.EncodeArrayToPNG(rgba,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,(uint)w,(uint)h);
                            string encoded=Convert.ToBase64String(png);if(encoded.Length<=262144)surface.image=new ObserverImageFrame{width=w,height=h,png=encoded,hash=ObserverProtocol.Hash(encoded)};
                        }
                        catch(Exception e){Debug.LogWarning("Observer UI capture: "+e.Message);surface.hash=0;}
                        finally{surface.pending=false;}
                    });
                });
            }
            catch(Exception e){surface.pending=surface.gpuPending=false;surface.hash=0;Debug.LogWarning("Observer UI capture: "+e.Message);}
            finally{for(int i=0;i<objects.Length;i++)if(objects[i])objects[i].layer=layers[i];}
        }
        static readonly Lazy<byte[]> linearAlpha=new Lazy<byte[]>(()=>
        {
            var table=new byte[65536];for(int a=1;a<256;a++)for(int value=0;value<256;value++)
            {
                double encoded=value/255d,l=encoded<=.04045?encoded/12.92:Math.Pow((encoded+.055)/1.055,2.4);l=Math.Min(1,l*255/a);
                double color=l<=.0031308?l*12.92:1.055*Math.Pow(l,1/2.4)-.055;table[a*256+value]=(byte)Math.Round(color*255);
            }
            return table;
        });
        static void StraightAlpha(byte[] pixels,bool linear)
        {
            var table=linear?linearAlpha.Value:null;
            for(int at=0;at<pixels.Length;at+=4)
            {
                int alpha=pixels[at+3];if(alpha==255)continue;
                for(int c=0;c<3;c++)pixels[at+c]=alpha==0?(byte)0:linear?table[alpha*256+pixels[at+c]]:(byte)Math.Min(255,pixels[at+c]*255/alpha);
            }
        }
        static void DestroyTexture(Surface surface){if(surface.texture){surface.texture.Release();Destroy(surface.texture);surface.texture=null;}}
        void Release(Surface surface,int id){surfaces.Remove(id);surface.retired=true;if(!surface.gpuPending)DestroyTexture(surface);}
        void OnDestroy(){foreach(var id in surfaces.Keys.ToArray())Release(surfaces[id],id);if(capture)Destroy(capture.gameObject);}
    }
}
#endif
