using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.Linq;

namespace JunkyardRocketClub
{
    // Presentation only: selection and installation still go through the native XRI socket.
    [DefaultExecutionOrder(400)]
    public sealed class XRAssemblySocketCue:MonoBehaviour
    {
        internal const float PreviewDistance=.20f;
        const float RingRadius=.030f;
        XRAssemblySocket socket;LineRenderer ring,guide;Material lineMaterial,ghostMaterial,placementMaterial;GameObject ghost;RocketPartDefinition definition;string geometryKey;
        Transform bottleCollar;Bounds bottleCollarMesh;BuildNode shownBottleTarget;
        public bool Ready {get;private set;}
        public bool GhostVisible=>ghost&&ghost.activeSelf;
        public Transform PreviewRoot=>ghost?ghost.transform:null;
        public Vector3 FeedbackPoint=>bottleCollar?bottleCollar.TransformPoint(bottleCollarMesh.center+Vector3.up*bottleCollarMesh.extents.y)+bottleCollar.up*.0025f:
            anchorSource?anchorSource.TransformPoint(anchorLocal):transform.position;
        readonly List<Transform> replacementSources=new();
        readonly List<(Transform source,Transform overlay)> replacementCopies=new();
        readonly List<(LineRenderer source,LineRenderer overlay,Vector3[] points)> replacementLines=new();
        Transform anchorSource;Vector3 anchorLocal;int replacementRevision=-1;RocketPartDefinition replacementDefinition;
        public int ReplacementCount=>replacementSources.Count;
        public void Setup(XRAssemblySocket value)
        {
            socket=value;
            lineMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            LineRenderer Line(string name,int count,float width)
            {
                var go=new GameObject(name);go.layer=2;go.transform.SetParent(transform,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=lineMaterial;line.positionCount=count;line.startWidth=line.endWidth=width;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.useWorldSpace=false;return line;
            }
            ring=Line("Compatible interface · bright ring",49,.0025f);
            for(int i=0;i<49;i++){float a=i*Mathf.PI*2/48;ring.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*RingRadius);}
            guide=Line("Nearest compatible interface · guide",2,.0015f);guide.useWorldSpace=true;
        }
        void LateUpdate()
        {
            if(!socket||!socket.Bench)return;var bench=socket.Bench;var held=bench.Held;
            bench.RefreshSocketPoses();
            if(!held||!bench.Table.Workspace.Controller.TryTargetPose(socket.Key,out _)){Ready=false;ring.enabled=guide.enabled=false;if(ghost)ghost.SetActive(false);return;}ring.enabled=true;
            var assembly=bench.Table.Assembly;
            if(replacementRevision!=assembly.GeometryRevision||replacementDefinition!=(held?held.Definition:null)||shownBottleTarget!=socket.BottleTarget)
            {
                replacementRevision=assembly.GeometryRevision;replacementDefinition=held?held.Definition:null;geometryKey=null;
                replacementSources.Clear();if(held)replacementSources.AddRange(assembly.ReplacementVisuals(socket.Key));
                anchorSource=replacementSources.FirstOrDefault();if(anchorSource)anchorLocal=anchorSource.InverseTransformPoint(XRPartGeometry.VisibleBounds(anchorSource).center);
                FindBottleCollar(assembly);
            }
            var anchor=FeedbackPoint;
            ring.transform.SetPositionAndRotation(anchor,bottleCollar?bottleCollar.rotation:anchorSource?anchorSource.rotation:transform.rotation);
            bool nearest=held&&bench.LockedTarget==socket.Key;Ready=nearest&&bench.SocketReady;
            bool show=nearest&&Vector3.Distance(held.transform.position,transform.position)<PreviewDistance;
            bool bottlePort=socket.BottlePortLabel!=null;
            var issue=nearest?bench.FinPreviewIssue:XRFinPlacementIssue.None;
            bool overlap=issue==XRFinPlacementIssue.Overlap,warning=issue!=XRFinPlacementIssue.None;
            var ui=bench.Table.Workspace.UI;var settings=bench.Table.Session.progress.data;
            var tint=ui.ActivePalette.Resolve(Ready?XRUIColorRole.SocketReady:warning?bench.FinPreviewRole:nearest?XRUIColorRole.SocketCandidate:XRUIColorRole.SocketAvailable,settings.uiHighContrast,settings.uiReduceTransparency);
            if(bottlePort&&!show)tint=Color.Lerp(ui.ActivePalette.Resolve(XRUIColorRole.SocketAvailable,settings.uiHighContrast,settings.uiReduceTransparency),new Color(.30f,.47f,.50f),.51f);
            lineMaterial.SetColor("_BaseColor",tint);ring.startWidth=ring.endWidth=Ready?.004f:bottlePort&&show?.0035f:.0025f;
            bool reduced=bench.Table.Session.progress.data.uiReduceMotion;
            float ringSize=bottleCollar?(bottleCollarMesh.extents.x*bottleCollar.lossyScale.x+.003f)/RingRadius:1;
            ring.transform.localScale=Vector3.one*(ringSize*(Ready&&!reduced?1+.05f*Mathf.Sin(Time.unscaledTime*5):1));
            guide.enabled=show&&!Ready&&!overlap;if(guide.enabled){guide.SetPosition(0,held.transform.position);guide.SetPosition(1,anchor);}
            string key=null;
            if(show)
            {
                var parent=XRPartGeometry.SocketParent(bench.Table.Session,socket.Key);int poseHash=17;
                // Sliding and turning move the socket and its ghost together. Only a new group shape needs new geometry.
                if(bench.Table.Session.bottle)foreach(var pose in bench.Table.Workspace.Controller.BasePreviewPoses(socket.Key))poseHash=unchecked((poseHash*31+pose.position.GetHashCode())*31+pose.rotation.GetHashCode());
                key=held.Definition.id+":"+held.AssemblyQuantity+":"+(parent?parent.id:"")+":"+poseHash;
            }
            if(show&&geometryKey!=key)
            {
                if(ghost){ghost.SetActive(false);Destroy(ghost);}replacementCopies.Clear();replacementLines.Clear();geometryKey=key;definition=held.Definition;ghost=new GameObject("Socket preview · "+definition.id);ghost.layer=2;ghost.transform.SetParent(transform,false);
                var visual=replacementSources.Count>0?CreateReplacementHighlight():XRPartGeometry.CreateSocketPreview(definition,bench.Table.Session,socket.Key,ghost.transform);
                var material=PreviewMaterial();
                foreach(var node in visual.GetComponentsInChildren<Transform>(true))node.gameObject.layer=2;
                foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))
                {var materials=new Material[renderer.sharedMaterials.Length];for(int i=0;i<materials.Length;i++)materials[i]=material;renderer.sharedMaterials=materials;renderer.shadowCastingMode=ShadowCastingMode.Off;}
                foreach(var collider in visual.GetComponentsInChildren<Collider>(true))Destroy(collider);
            }
            if(ghost)
            {
                ghost.SetActive(show);ghost.transform.localScale=Vector3.one*(replacementCopies.Count>0?1:bench.Table.Assembly.Scale);
                var material=PreviewMaterial();material.SetColor("_Tint",overlap?Color.Lerp(tint,Color.white,.25f):tint);
                if(definition.kind==PartKind.Fin)
                {
                    material.SetFloat("_Pattern",overlap?1:warning?2:0);
                    material.SetFloat("_Opacity",settings.uiReduceTransparency?.80f:overlap?.72f:warning?.49f:.55f);
                }
                if(bottlePort)
                {
                    material.SetFloat("_Pattern",Ready?0:2);
                    material.SetFloat("_Opacity",settings.uiReduceTransparency?.80f:Ready?.48f:.36f);
                }
                foreach(var pair in replacementCopies)if(pair.source&&pair.overlay)
                {pair.overlay.SetPositionAndRotation(pair.source.position,pair.source.rotation);var scale=pair.overlay.parent.lossyScale;var wanted=pair.source.lossyScale;pair.overlay.localScale=new Vector3(wanted.x/scale.x,wanted.y/scale.y,wanted.z/scale.z);}
                foreach(var line in replacementLines)if(line.source&&line.overlay){line.source.GetPositions(line.points);line.overlay.SetPositions(line.points);}
            }
        }
        void FindBottleCollar(XRAssemblyPresentation assembly)
        {
            bottleCollar=null;
            var target=shownBottleTarget=socket.BottleTarget;
            if(target==null)return;
            var connector=socket.Bench.Table.Session.heightWorkshop.Build.PartFor(target.parentId);
            if(!connector||!assembly.TryGetObservationVisual(connector,out var mounted))return;
            bool upper=target.socket=="upper";
            string collarName=upper?"Upper collar":"Bottle collar";
            foreach(var mesh in mounted.GetComponentsInChildren<MeshFilter>())
            {
                if(!mesh.sharedMesh||mesh.name!=collarName)continue;
                if(!upper&&(mounted.InverseTransformPoint(mesh.transform.position).x<0)!=(target.socket=="left"))continue;
                bottleCollar=mesh.transform;bottleCollarMesh=mesh.sharedMesh.bounds;break;
            }
        }
        Material PreviewMaterial()
        {
            if(definition.kind==PartKind.Fin||socket.BottlePortLabel!=null)
            {
                if(!placementMaterial)placementMaterial=new Material(Resources.Load<Shader>("XRAssembly/FinPlacementPreview"));
                return placementMaterial;
            }
            if(!ghostMaterial){ghostMaterial=new Material(Shader.Find("JRC/XR/Teleport Dissolve"));ghostMaterial.SetFloat("_Dissolve",.5f);}
            return ghostMaterial;
        }
        GameObject CreateReplacementHighlight()
        {
            // Copy render geometry only. Cloning the mounted GameObject would also
            // register duplicate XRI handles, colliders and rigidbodies.
            foreach(var source in replacementSources)
            {
                var group=new GameObject("Replacement highlight · "+source.name);group.transform.SetParent(ghost.transform,false);replacementCopies.Add((source,group.transform));
                var nodes=new Dictionary<Transform,Transform>{{source,group.transform}};
                Transform CopyNode(Transform original)
                {
                    if(nodes.TryGetValue(original,out var found))return found;
                    var copy=new GameObject(original.name).transform;copy.SetParent(CopyNode(original.parent),false);
                    copy.SetLocalPositionAndRotation(original.localPosition,original.localRotation);copy.localScale=original.localScale;nodes.Add(original,copy);return copy;
                }
                foreach(var mesh in source.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer=mesh.GetComponent<MeshRenderer>();if(!mesh.sharedMesh||!renderer||!renderer.enabled||!mesh.gameObject.activeInHierarchy)continue;
                    var copy=CopyNode(mesh.transform).gameObject;
                    copy.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;copy.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                }
                foreach(var line in source.GetComponentsInChildren<LineRenderer>(true))
                {
                    if(!line.enabled||!line.gameObject.activeInHierarchy)continue;
                    var copy=CopyNode(line.transform).gameObject.AddComponent<LineRenderer>();copy.useWorldSpace=line.useWorldSpace;copy.loop=line.loop;copy.alignment=line.alignment;copy.textureMode=line.textureMode;
                    copy.widthCurve=line.widthCurve;copy.widthMultiplier=line.widthMultiplier;copy.colorGradient=line.colorGradient;copy.numCapVertices=line.numCapVertices;copy.numCornerVertices=line.numCornerVertices;copy.positionCount=line.positionCount;copy.sharedMaterials=line.sharedMaterials;
                    var points=new Vector3[line.positionCount];line.GetPositions(points);copy.SetPositions(points);replacementLines.Add((line,copy,points));
                }
            }
            return ghost;
        }
        void OnDestroy(){if(lineMaterial)Destroy(lineMaterial);if(ghostMaterial)Destroy(ghostMaterial);if(placementMaterial)Destroy(placementMaterial);}
    }
}
