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
        readonly List<XRPlacementPlane> slots=new();
        readonly List<MaterialPropertyBlock> blocks=new();
        readonly Dictionary<TrackableId,float> appeared=new();
        readonly HashSet<TrackableId> current=new();readonly List<TrackableId> expired=new();
        readonly List<Vector3> vertices=new();
        readonly List<int> triangles=new(), remaining=new();
        TrackableId contact=TrackableId.invalidId;float holdProgress;Color accent;
        Vector3 leftPalm,rightPalm;
        Material material,fill;
        Transform visualRoot;
        public Transform VisualRoot=>visualRoot;
        public int VisibleCount {get;private set;}
        public TrackableId ContactPlane=>contact;
        public float HoldProgress=>holdProgress;
        public void SetContact(TrackableId id,float progress,Vector3 left=default,Vector3 right=default)
        {contact=id;holdProgress=Mathf.Clamp01(progress);leftPalm=left;rightPalm=right;}
        public void Present(IReadOnlyList<XRPlacementPlane> planes)
        {
            int count=0;current.Clear();
            int selected=0;
            if(contact!=TrackableId.invalidId)
                for(int i=0;i<planes.Count;i++)
                    if(planes[i].id==contact){selected=i;break;}
            for(int planeIndex=0;planeIndex<planes.Count&&count<MaximumPlanes;planeIndex++)
            {
                // Reserve a visible slot for the surface the player actually touches.
                var plane=planes[planeIndex==0?selected:planeIndex==selected?0:planeIndex];
                var q=plane.pose.rotation;float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
                if(!plane.tracking||plane.subsumed||plane.boundary==null||plane.boundary.Length<3||
                    !float.IsFinite(plane.pose.position.sqrMagnitude)||!float.IsFinite(norm)||Mathf.Abs(norm-1)>.01f||
                    Vector3.Dot(plane.pose.rotation*Vector3.up,Vector3.up)<Mathf.Cos(8*Mathf.Deg2Rad))continue;
                bool finite=true;foreach(var point in plane.boundary)if(!float.IsFinite(point.sqrMagnitude)){finite=false;break;}
                if(!finite)continue;
                var line=count<outlines.Count?outlines[count]:CreateOutline();
                slots[count]=plane;current.Add(plane.id);if(!appeared.ContainsKey(plane.id))appeared[plane.id]=Time.unscaledTime;
                int points=Mathf.Min(plane.boundary.Length,MaximumPoints);line.positionCount=points;
                for(int i=0;i<points;i++)
                {
                    var point=plane.boundary[i*plane.boundary.Length/points];
                    line.SetPosition(i,plane.pose.position+plane.pose.rotation*new Vector3(point.x,.003f,point.y));
                }
                line.enabled=true;
                var surface=surfaces[count];
                surface.transform.SetPositionAndRotation(plane.pose.position,plane.pose.rotation);
                var mesh=surface.sharedMesh;mesh.Clear();
                Triangulate(plane.boundary,remaining,triangles);
                vertices.Clear();
                foreach(var point in plane.boundary)vertices.Add(new Vector3(point.x,.003f,point.y));
                mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);
                surface.gameObject.SetActive(triangles.Count>0);count++;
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
                var plane=slots[i];bool touching=plane.id==contact;
                float elapsed=Time.unscaledTime-appeared[plane.id];var properties=blocks[i];
                properties.SetFloat("_Opacity",Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.3f)));
                properties.SetFloat("_ScanTime",elapsed);properties.SetFloat("_Contact",touching?1:0);properties.SetFloat("_HoldProgress",holdProgress);properties.SetColor("_Accent",accent);
                var surface=surfaces[i].GetComponent<Renderer>();surface.enabled=touching;
                if(touching)
                {
                    var inverse=Quaternion.Inverse(plane.pose.rotation);
                    var left=inverse*(leftPalm-plane.pose.position);var right=inverse*(rightPalm-plane.pose.position);
                    properties.SetVector("_PalmSeeds",new Vector4(left.x,left.z,right.x,right.z));
                    properties.SetFloat("_FillDistance",FillDistance(plane.boundary,new Vector2(left.x,left.z),new Vector2(right.x,right.z)));
                    surface.SetPropertyBlock(properties);
                }
                outlines[i].SetPropertyBlock(properties);
            }
        }
        // The farthest point from its nearest palm is a corner or an edge's
        // intersection with the bisector between palms.
        internal static float FillDistance(Vector2[] boundary,Vector2 left,Vector2 right)
        {
            float farthest=0;var axis=right-left;var centre=(left+right)*.5f;
            float Reach(Vector2 point)=>Mathf.Min((point-left).sqrMagnitude,(point-right).sqrMagnitude);
            for(int i=0;i<boundary.Length;i++)
            {
                var a=boundary[i];var b=boundary[(i+1)%boundary.Length];
                farthest=Mathf.Max(farthest,Reach(a));
                float da=Vector2.Dot(a-centre,axis),db=Vector2.Dot(b-centre,axis);
                if((da<0&&db>0)||(da>0&&db<0))
                    farthest=Mathf.Max(farthest,Reach(Vector2.LerpUnclamped(a,b,da/(da-db))));
            }
            return Mathf.Sqrt(farthest);
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        // Keep concave outlines clipped as well as the rectangular Pico bounds.
        internal static void Triangulate(Vector2[] boundary,List<int> remaining,List<int> triangles)
        {
            const float epsilon=.0000001f;
            triangles.Clear();remaining.Clear();float signedArea=0;
            for(int i=0;i<boundary.Length;i++)
            {
                var a=boundary[i];var b=boundary[(i+1)%boundary.Length];signedArea+=Cross(a,b);
                if((b-a).sqrMagnitude>epsilon*epsilon)remaining.Add(i);
            }
            float winding=Mathf.Sign(signedArea);
            while(remaining.Count>=3)
            {
                bool clipped=false;
                for(int i=0;i<remaining.Count;i++)
                {
                    int ia=remaining[(i+remaining.Count-1)%remaining.Count],ib=remaining[i],ic=remaining[(i+1)%remaining.Count];
                    var a=boundary[ia];var b=boundary[ib];var c=boundary[ic];
                    float turn=Cross(b-a,c-b)*winding;
                    if(turn<-epsilon)continue;
                    if(turn>epsilon)
                    {
                        bool contains=false;
                        foreach(int index in remaining)
                        {
                            if(index==ia||index==ib||index==ic)continue;
                            var p=boundary[index];
                            if(Cross(b-a,p-a)*winding>=-epsilon&&Cross(c-b,p-b)*winding>=-epsilon&&Cross(a-c,p-c)*winding>=-epsilon)
                            {contains=true;break;}
                        }
                        if(contains)continue;
                        triangles.Add(ia);triangles.Add(ib);triangles.Add(ic);
                    }
                    remaining.RemoveAt(i);clipped=true;break;
                }
                if(!clipped){triangles.Clear();return;}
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
            surfaces.Add(surface);outlines.Add(line);slots.Add(default);blocks.Add(new MaterialPropertyBlock());return line;
        }
        public void Clear(){VisibleCount=0;appeared.Clear();SetContact(TrackableId.invalidId,0);foreach(var line in outlines)if(line)line.enabled=false;foreach(var surface in surfaces)if(surface)surface.gameObject.SetActive(false);}
        void OnDisable()=>Clear();
        void OnDestroy(){foreach(var surface in surfaces)if(surface)Destroy(surface.sharedMesh);if(visualRoot)Destroy(visualRoot.gameObject);if(material)Destroy(material);if(fill)Destroy(fill);}
    }
}
