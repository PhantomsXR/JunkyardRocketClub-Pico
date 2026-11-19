using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARSubsystems;

namespace JunkyardRocketClub
{
    // Placement-only surface feedback. No collider, input target or extra text.
    public sealed class XRPlacementPlaneFeedback:MonoBehaviour
    {
        const int MaximumPlanes=4,MaximumPoints=128;
        readonly List<LineRenderer> outlines=new();
        readonly List<MeshFilter> surfaces=new();
        readonly List<TrackableId> slots=new();
        readonly List<MaterialPropertyBlock> blocks=new();
        readonly Dictionary<TrackableId,float> appeared=new();
        readonly HashSet<TrackableId> current=new();readonly List<TrackableId> expired=new();
        TrackableId contact=TrackableId.invalidId;float holdProgress;Color accent;
        Material material,fill;
        Transform visualRoot;
        public Transform VisualRoot=>visualRoot;
        public int VisibleCount {get;private set;}
        public TrackableId ContactPlane=>contact;
        public float HoldProgress=>holdProgress;
        public void SetContact(TrackableId id,float progress){contact=id;holdProgress=Mathf.Clamp01(progress);}
        public void Present(IReadOnlyList<XRPlacementPlane> planes)
        {
            int count=0;current.Clear();
            foreach(var plane in planes)
            {
                if(count==MaximumPlanes)break;
                var q=plane.pose.rotation;float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
                if(!plane.tracking||plane.subsumed||plane.boundary==null||plane.boundary.Length<3||
                    !float.IsFinite(plane.pose.position.sqrMagnitude)||!float.IsFinite(norm)||Mathf.Abs(norm-1)>.01f||
                    Vector3.Dot(plane.pose.rotation*Vector3.up,Vector3.up)<Mathf.Cos(8*Mathf.Deg2Rad))continue;
                bool finite=true;foreach(var point in plane.boundary)if(!float.IsFinite(point.sqrMagnitude)){finite=false;break;}
                if(!finite)continue;
                var line=count<outlines.Count?outlines[count]:CreateOutline();
                slots[count]=plane.id;current.Add(plane.id);if(!appeared.ContainsKey(plane.id))appeared[plane.id]=Time.unscaledTime;
                int points=Mathf.Min(plane.boundary.Length,MaximumPoints);line.positionCount=points;
                for(int i=0;i<points;i++)
                {
                    var point=plane.boundary[i*plane.boundary.Length/points];
                    line.SetPosition(i,plane.pose.position+plane.pose.rotation*new Vector3(point.x,.003f,point.y));
                }
                line.enabled=true;
                var surface=surfaces[count];var vertices=new Vector3[points];var triangles=new int[(points-2)*3];
                for(int i=0;i<points;i++)vertices[i]=surface.transform.InverseTransformPoint(line.GetPosition(i));
                // Native AR plane boundaries are convex polygons.
                for(int i=0;i<points-2;i++){triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=i+2;}
                var mesh=surface.sharedMesh;mesh.Clear();mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateBounds();surface.gameObject.SetActive(true);count++;
            }
            VisibleCount=count;for(int i=count;i<outlines.Count;i++){outlines[i].enabled=false;surfaces[i].gameObject.SetActive(false);}
            expired.Clear();foreach(var id in appeared.Keys)if(!current.Contains(id))expired.Add(id);foreach(var id in expired)appeared.Remove(id);
            if(!current.Contains(contact))SetContact(TrackableId.invalidId,0);
            AnimateScan();
        }
        void LateUpdate()=>AnimateScan();
        void AnimateScan()
        {
            for(int i=0;i<VisibleCount;i++)
            {
                float elapsed=Time.unscaledTime-appeared[slots[i]];var properties=blocks[i];
                properties.SetFloat("_Opacity",Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.3f)));
                properties.SetFloat("_ScanTime",elapsed);properties.SetFloat("_Contact",slots[i]==contact?1:0);properties.SetFloat("_HoldProgress",holdProgress);properties.SetColor("_Accent",accent);
                outlines[i].SetPropertyBlock(properties);surfaces[i].GetComponent<Renderer>().SetPropertyBlock(properties);
            }
        }
        LineRenderer CreateOutline()
        {
            // XR Origin descendants are reserved for the local hand/controller
            // visuals and are force-hidden by XRLocalHandPresentation. These
            // world-space surfaces belong to placement, not to the tracked rig.
            if(!visualRoot)visualRoot=new GameObject("Placement surface feedback · visual only").transform;
            if(!material)
            {
                // Resource reference keeps this shader in device builds too.
                var shader=Resources.Load<Shader>("XRShared/PlacementPlane");
                if(!shader)shader=Shader.Find("Universal Render Pipeline/Unlit");
                material=new Material(shader){name="Placement plane · outline"};
                var library=Resources.Load<XRUIColorPaletteLibrary>(XRUIColorPaletteLibrary.ResourcePath);
                var palette=XRDisplayPolicy.Palette(library?library.Active:null);
                var colour=palette?palette.Resolve(XRUIColorRole.Icon,false,false):Color.white;colour.a=1;
                accent=palette?palette.Resolve(XRUIColorRole.Progress,false,false):new Color(.73f,.94f,1);accent.a=1;
                material.color=colour;
                fill=new Material(material){name="Placement plane · surface grid"};fill.color=new Color(.73f,.94f,1,.10f);fill.SetFloat("_Grid",1);
            }
            var line=new GameObject("Detected horizontal plane").AddComponent<LineRenderer>();
            line.transform.SetParent(visualRoot,false);line.useWorldSpace=true;line.loop=true;
            line.sharedMaterial=material;line.startWidth=line.endWidth=.003f;
            line.numCornerVertices=2;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
            var surface=new GameObject("Detected surface grid").AddComponent<MeshFilter>();surface.transform.SetParent(visualRoot,false);surface.sharedMesh=new Mesh{name="Placement plane boundary"};
            var renderer=surface.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=fill;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            surfaces.Add(surface);outlines.Add(line);slots.Add(TrackableId.invalidId);blocks.Add(new MaterialPropertyBlock());return line;
        }
        public void Clear(){VisibleCount=0;appeared.Clear();SetContact(TrackableId.invalidId,0);foreach(var line in outlines)if(line)line.enabled=false;foreach(var surface in surfaces)if(surface)surface.gameObject.SetActive(false);}
        void OnDisable()=>Clear();
        void OnDestroy(){foreach(var surface in surfaces)if(surface)Destroy(surface.sharedMesh);if(visualRoot)Destroy(visualRoot.gameObject);if(material)Destroy(material);if(fill)Destroy(fill);}
    }
}
