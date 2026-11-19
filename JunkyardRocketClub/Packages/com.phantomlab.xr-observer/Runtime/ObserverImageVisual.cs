using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace XRObserver
{
    // Project with the observer's own camera; overlay composition also keeps
    // all synchronized UI out of the clean camera recording.
    public static class ObserverImageVisual
    {
        public static ObserverVisualInstance Create(Transform parent)
        {
            var root=new GameObject("Read-only observed UI").transform;root.SetParent(parent,false);
            var layer=ObserverUIOverlay.Get();var element=layer.Add(root);Texture2D texture=null;
            return new ObserverVisualInstance{Root=root,ApplyImage=image=>
            {
                if(!image.Valid()||string.IsNullOrEmpty(image.png))return;
                if(!texture)texture=new Texture2D(2,2,TextureFormat.RGBA32,false){name="Observed UI pixels",wrapMode=TextureWrapMode.Clamp};
                if(!texture.LoadImage(Convert.FromBase64String(image.png),true)||texture.width!=image.width||texture.height!=image.height)throw new ArgumentException("Invalid observer UI image");element.Image=texture;
            },DisposeExtras=()=>{element.RemoveFromHierarchy();if(texture)UnityEngine.Object.Destroy(texture);layer.Release();}};
        }
    }
    [Serializable]public sealed class ObserverLineFrame
    {
        public const string VisualKey="observer-ui-line";public Vector3[] points;public float width;public Color color;
        public bool Valid()=>points!=null&&points.Length>=2&&points.Length<=64&&points.All(p=>ObserverProtocol.Finite(p.sqrMagnitude)&&p.sqrMagnitude<400)&&ObserverProtocol.Finite(width)&&width>0&&width<.05f&&ObserverProtocol.Finite(color.r+color.g+color.b+color.a);
        public static ObserverVisualInstance Create(Transform parent)
        {
            var root=new GameObject("Read-only observed UI line").transform;root.SetParent(parent,false);var layer=ObserverUIOverlay.Get();var element=layer.Add(root);
            return new ObserverVisualInstance{Root=root,ApplyState=json=>{var value=JsonUtility.FromJson<ObserverLineFrame>(json);if(value?.Valid()!=true)throw new ArgumentException("Invalid UI line");element.Line=value;},DisposeExtras=()=>{element.RemoveFromHierarchy();layer.Release();}};
        }
    }
    sealed class ObserverUIOverlay:MonoBehaviour
    {
        static ObserverUIOverlay instance;UIDocument document;PanelSettings settings;
        public static ObserverUIOverlay Get()
        {
            if(instance)return instance;instance=new GameObject("Observer read-only UI overlay").AddComponent<ObserverUIOverlay>();
            instance.settings=ScriptableObject.CreateInstance<PanelSettings>();instance.settings.scaleMode=PanelScaleMode.ConstantPixelSize;
            instance.document=instance.gameObject.AddComponent<UIDocument>();instance.document.panelSettings=instance.settings;instance.document.sortingOrder=-10;instance.document.rootVisualElement.pickingMode=PickingMode.Ignore;return instance;
        }
        public ProjectedImage Add(Transform root){var element=new ProjectedImage(root);document.rootVisualElement.Add(element);return element;}
        public void Release(){if(document.rootVisualElement.childCount==0){if(instance==this)instance=null;Destroy(gameObject);}}
        void LateUpdate(){foreach(var child in document.rootVisualElement.Children())child.MarkDirtyRepaint();}
        void OnDestroy(){if(settings)Destroy(settings);if(instance==this)instance=null;}
        public sealed class ProjectedImage:VisualElement
        {
            readonly Transform source;public Texture2D Image;public ObserverLineFrame Line;
            static readonly Vector3[] corners={new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,-.5f,0)};
            static readonly Vector2[] uvs={Vector2.up,Vector2.one,Vector2.right,Vector2.zero};
            static readonly ushort[] indices={0,1,2,0,2,3};readonly Vector2[] points=new Vector2[4];
            public ProjectedImage(Transform root)
            {source=root;pickingMode=PickingMode.Ignore;style.position=Position.Absolute;style.left=0;style.top=0;style.width=Length.Percent(100);style.height=Length.Percent(100);generateVisualContent+=Draw;}
            void Draw(MeshGenerationContext context)
            {
                var camera=Camera.main;if(!source||!source.gameObject.activeInHierarchy||!camera||panel==null)return;
                Vector2 Project(Vector3 world){var screen=camera.WorldToScreenPoint(world);return RuntimePanelUtils.ScreenToPanel(panel,new Vector2(screen.x,Screen.height-screen.y));}
                if(Line!=null)
                {
                    if(Line.points.Any(p=>camera.WorldToScreenPoint(source.TransformPoint(p)).z<=camera.nearClipPlane))return;
                    var first=source.TransformPoint(Line.points[0]);var painter=context.painter2D;painter.strokeColor=Line.color;painter.lineWidth=Mathf.Max(.5f,Vector2.Distance(Project(first),Project(first+camera.transform.up*Line.width)));painter.BeginPath();painter.MoveTo(Project(first));foreach(var p in Line.points.Skip(1))painter.LineTo(Project(source.TransformPoint(p)));painter.Stroke();return;
                }
                if(!Image)return;
                for(int i=0;i<4;i++){var screen=camera.WorldToScreenPoint(source.TransformPoint(corners[i]));if(screen.z<=camera.nearClipPlane)return;points[i]=RuntimePanelUtils.ScreenToPanel(panel,new Vector2(screen.x,Screen.height-screen.y));}
                var mesh=context.Allocate(4,6,Image);var region=mesh.uvRegion;for(int i=0;i<4;i++)mesh.SetNextVertex(new Vertex{position=new Vector3(points[i].x,points[i].y,Vertex.nearZ),tint=Color.white,uv=region.position+Vector2.Scale(uvs[i],region.size)});foreach(ushort index in indices)mesh.SetNextIndex(index);
            }
        }
    }
}
