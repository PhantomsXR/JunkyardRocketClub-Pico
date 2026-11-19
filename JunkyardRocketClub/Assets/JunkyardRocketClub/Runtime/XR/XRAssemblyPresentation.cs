using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // A configurable workbench copy; production geometry and flight physics stay unchanged.
    [DefaultExecutionOrder(300)]
    public sealed class XRAssemblyPresentation:MonoBehaviour
    {
        static readonly int AssemblyPET=Shader.PropertyToID("_AssemblyPET");
        static readonly int AssemblyContact=Shader.PropertyToID("_AssemblyContact");
        static readonly int Smoothness=Shader.PropertyToID("_Smoothness");
        MaterialPropertyBlock finishProperties;
        public Transform DisplayRoot {get;private set;}
        public int GeometryRevision {get;private set;}
        float measuredScale=.65f;int measuredFrame=-1;
        public float Scale {get{MeasureScale();return AtPad?launchScale:measuredScale;}}
        float launchScale=.15f;
        public float ViewYaw {get;private set;}
        public bool TryGetObservationVisual(WorkshopPart part,out Transform visual)=>copies.TryGetValue(part,out visual);
        public Quaternion Rotation=>FrameRotation;
        public bool Active=>table&&(table.Session.phase==SessionPhase.Build||Mounted)&&(!table.Session.heightWorkshop.Friends.Active||table.Session.heightWorkshop.Friends.AssemblySurface||table.Session.heightWorkshop.Friends.InRoom);
        bool Mounted=>table&&(table.Session.phase==SessionPhase.Mounted||table.Session.phase==SessionPhase.Pumping);
        float MountProgress=>Mounted?(table.Session.IsTransferring?table.Session.TransferProgress:1):0;
        bool AtPad=>table.Session.IsTransferring?(table.Session.TransferToLaunch?table.Session.TransferProgress>=.5f:table.Session.TransferProgress<.5f):Mounted;
        readonly Dictionary<WorkshopPart,Transform> copies=new Dictionary<WorkshopPart,Transform>();
        readonly Dictionary<WorkshopPart,string> geometryKeys=new();
        readonly Dictionary<WorkshopPart,WorkshopBottleLiquid> liquids=new Dictionary<WorkshopPart,WorkshopBottleLiquid>();
        readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();readonly Dictionary<Collider,bool> disabled=new Dictionary<Collider,bool>();
        XRTabletopWorkshop table;Vector3 origin;Vector3 anchor=new Vector3(.16f,1.105f,.09f);
        public void Setup(XRTabletopWorkshop owner){table=owner;DisplayRoot=new GameObject("Local assembly and preparation").transform;DisplayRoot.SetParent(transform,false);DisplayRoot.gameObject.AddComponent<XRTeleportVisual>().Setup(owner);}
        Quaternion FrameRotation=>AtPad&&table.FreeRoom&&table.FreeRoom.Active?table.FreeRoom.LaunchAnchor.rotation:(table.Layout&&table.Layout.playSpaceAnchor?table.Layout.playSpaceAnchor.rotation:Quaternion.identity)*Quaternion.Euler(0,AtPad?0:ViewYaw,0);
        public void RotateView(float degrees){if(float.IsFinite(degrees))ViewYaw=Mathf.Repeat(ViewYaw+degrees,360);}
        Vector3 Anchor=>AtPad?table.LaunchDisplayPoint:table.Layout?table.Layout.assemblyAnchor.position:anchor;
        void MeasureScale()
        {
            if(measuredFrame==Time.frameCount)return;measuredFrame=Time.frameCount;
            measuredScale=(table&&table.Layout?Mathf.Clamp(table.Layout.assemblyDisplayScale,.15f,1f):.65f)*XRDisplayPolicy.WorkspaceScale;
            // Assembly size is an authored tabletop choice, never a fit-to-bounds
            // calculation. New accessories and extra stages retain that same scale.
            launchScale=table&&table.Layout?table.Layout.FlightModelScale:.15f;
        }
        public Vector3 Map(Vector3 world){if(!Active)return world;UpdateOrigin();return Anchor+FrameRotation*(world-origin)*Scale;}
        void UpdateOrigin()
        {
            var s=table.Session;
            if(!s.bottle)
            {
                var held=table.Spatial?table.Spatial.Held:null;
                // The first bottle docks by its real assembly origin (the body centre),
                // while the fixture supports the bottom. Keep that offset before and
                // after installation so a life-size pickup never jumps upward on snap.
                float heldBottom=held&&held.Definition.kind==PartKind.Bottle?held.LocalVisualBounds.min.y:0;
                origin=s.buildPosition+Vector3.up*heldBottom;return;
            }
            var bounds=WorkshopArt.VisibleModelBounds(s.bottle.Visual.gameObject);var root=s.bottle.transform.position;
            // The bottle's ground reference is fixed when the build gains accessories.
            float bottom=bounds.min.y;
            if(AtPad)
            {
                float mountedBottom=bottom;
                foreach(var p in s.parts)if(p&&p.attached&&p.Visual)mountedBottom=Mathf.Min(mountedBottom,WorkshopArt.VisibleModelBounds(p.Visual.gameObject).min.y);
                bottom=AtPad?mountedBottom:bottom;
            }
            origin=new Vector3(root.x,bottom,root.z);
        }
        public bool NearMountedPart(Vector3 point)
        {foreach(var copy in copies.Values)if(copy&&copy.gameObject.activeInHierarchy){var box=copy.GetComponent<Collider>();if(box&&box.enabled&&(box.ClosestPoint(point)-point).sqrMagnitude<.000064f)return true;}return false;}
        // Replacement feedback uses the displayed old object, including free
        // placement, fin extensions, bottle fitting and the current view rotation.
        // Installation previews remain a separate description of the new part.
        public IEnumerable<Transform> ReplacementVisuals(string key)
        {
            var selected=table.Workspace.Controller.Selected;if(!selected)yield break;
            var s=table.Session;var graph=s.heightWorkshop.Build;
            if(key=="root")
            {
                if(selected.kind==PartKind.Connector||selected.kind==PartKind.Utility||selected.kind==PartKind.Fin)yield break;
                if(selected.kind==PartKind.Tape&&s.reinforced&&s.bottle&&copies.TryGetValue(s.bottle,out var bottle))
                {var band=bottle.Find("Reinforced seam");if(band)yield return band;yield break;}
                foreach(var part in s.parts)
                    if(part&&part.attached&&!graph.OwnsPart(part)&&part.definition.kind==selected.kind&&copies.TryGetValue(part,out var display))yield return display;
            }
            else if(key.StartsWith("replace:"))
            {
                var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==key.Substring(8));if(node==null)yield break;
                foreach(var member in graph.EditGroup(node).OrderByDescending(n=>n==node))
                {var part=graph.PartFor(member.instanceId);if(part&&copies.TryGetValue(part,out var display))yield return display;}
            }
        }
        void Restore()
        {foreach(var pair in hidden)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;hidden.Clear();foreach(var pair in disabled)if(pair.Key)pair.Key.enabled=pair.Value;disabled.Clear();}
        void ApplyAssemblyFinish(GameObject visual,Transform copy,PartKind kind,Bounds bounds)
        {
            if(kind!=PartKind.Bottle&&kind!=PartKind.Nozzle&&kind!=PartKind.Fin)return;
            finishProperties??=new MaterialPropertyBlock();
            foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var material=renderer.sharedMaterial;
                if(!material)continue;
                renderer.GetPropertyBlock(finishProperties);
                if(kind==PartKind.Bottle&&renderer.name=="PET shell"&&material.HasProperty(AssemblyPET))
                    finishProperties.SetFloat(AssemblyPET,1);
                else if(kind==PartKind.Bottle&&renderer.name=="Threaded neck collar"&&material.HasProperty(Smoothness))
                    finishProperties.SetFloat(Smoothness,.34f);
                else if(material.HasProperty(AssemblyContact)&&(kind==PartKind.Fin||renderer.name=="Grip collar"))
                {
                    // Express the installed contact plane in the mesh's local space so it stays with the part.
                    var meshToCopy=copy.worldToLocalMatrix*renderer.localToWorldMatrix;
                    const float finFalloff=.012f,nozzleFalloff=.008f;
                    var contact=kind==PartKind.Fin?-meshToCopy.GetRow(0)/finFalloff:meshToCopy.GetRow(1)/nozzleFalloff;
                    contact.w+=1+(kind==PartKind.Fin?bounds.min.x/finFalloff:-bounds.max.y/nozzleFalloff);
                    finishProperties.SetVector(AssemblyContact,contact);
                    if(kind==PartKind.Nozzle)finishProperties.SetFloat(Smoothness,.34f);
                }
                else continue;
                renderer.SetPropertyBlock(finishProperties);
            }
        }
        // Restore before the flight presenter hides production parts in LateUpdate.
        // Otherwise a phase transition can reveal the far-away simulation for one frame.
        void Update(){if(table&&!Active)Restore();}
        void LateUpdate()
        {
            if(!table)return;DisplayRoot.gameObject.SetActive(Active&&!table.Workspace.Controller.CollectionOpen&&!(table.Workspace.Controller.View.Toolkit?.AvatarEditing??false)&&!(table.FreeRoom&&table.FreeRoom.Placing));if(!Active){Restore();return;}UpdateOrigin();var s=table.Session;
            foreach(var p in copies.Keys.Where(p=>!p||!p.attached).ToArray()){if(copies[p])Destroy(copies[p].gameObject);copies.Remove(p);liquids.Remove(p);geometryKeys.Remove(p);GeometryRevision++;}
            foreach(var p in s.parts.Where(p=>p&&p.attached))
            {
                foreach(var r in p.GetComponentsInChildren<Renderer>(true)){if(!hidden.ContainsKey(r))hidden[r]=r.forceRenderingOff;r.forceRenderingOff=true;}
                foreach(var c in p.GetComponentsInChildren<Collider>(true)){if(!disabled.ContainsKey(c))disabled[c]=c.enabled;c.enabled=false;}
                var parentBottle=XRPartGeometry.ParentBottle(p,s);string key=p.definition.id+":"+parentBottle.id+(p.definition.kind==PartKind.Tape?XRPartGeometry.MountHeight(p,s).ToString("F4"):"");
                bool parallel=p.definition.ability==ModuleAbility.Parallel;
                if(parallel)key+=XRPartGeometry.MountOffset(p,s).ToString("F4");
                if(p.definition.kind==PartKind.Fin)key+=XRPartGeometry.MountOffset(p,s).ToString("F4")+p.assemblyRotation.ToString("F4")+p.MountPosition.y.ToString("F4");
                if(copies.TryGetValue(p,out var prior)&&geometryKeys.GetValueOrDefault(p)!=key)
                {prior.gameObject.SetActive(false);Destroy(prior.gameObject);copies.Remove(p);liquids.Remove(p);GeometryRevision++;}
                if(!copies.TryGetValue(p,out var copy))
                {
                    var go=new GameObject("Assembly display · "+p.definition.id);go.layer=LayerMask.NameToLayer("XR Materials");copy=go.transform;copy.SetParent(DisplayRoot,false);var visual=XRPartGeometry.CreateMounted(p,s,copy);geometryKeys[p]=key;
                    if(p.definition.kind==PartKind.Bottle){var liquid=new GameObject("Read-only assembly fill");liquid.transform.SetParent(copy,false);var playback=liquid.AddComponent<WorkshopBottleLiquid>();playback.SetupPlayback(p.definition.height,WorkshopPolishedArt.BottleRadius(p.definition)*.965f);liquids[p]=playback;}
                    foreach(var existing in go.GetComponentsInChildren<Collider>())existing.enabled=false;
                    // A blueprint may rebuild while this display is hidden. Fit
                    // local geometry, independent of visibility, pose and scale.
                    var bounds=parallel?HeightModuleArt.ParallelRackGrabBounds:XRPartGeometry.BoundsIn(visual,copy);ApplyAssemblyFinish(visual,copy,p.definition.kind,bounds);
                    var collider=go.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=Vector3.Max(bounds.size+Vector3.one*.004f,Vector3.one*.025f);
                    var body=go.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
                    var pick=go.AddComponent<XRMountedPartHandle>();pick.Setup(p,table);copies[p]=copy;GeometryRevision++;
                }
                if(p==s.bottle)
                {
                    var band=copy.Find("Reinforced seam");if(s.reinforced&&!band){WorkshopPolishedArt.AppliedReinforcement(p.definition,copy);GeometryRevision++;}
                    else if(!s.reinforced&&band){band.gameObject.SetActive(false);Destroy(band.gameObject);GeometryRevision++;}
                }
                copy.SetPositionAndRotation(Anchor+FrameRotation*(p.transform.position-origin)*Scale,FrameRotation*p.transform.rotation);copy.localScale=Vector3.one*Scale;
                if(liquids.TryGetValue(p,out var water))water.SetPlaybackFraction(s.LiquidFractionFor(p));
            }
            hidden.Keys.Where(r=>!r).ToList().ForEach(r=>hidden.Remove(r));disabled.Keys.Where(c=>!c).ToList().ForEach(c=>disabled.Remove(c));
        }
        void OnDestroy(){Restore();if(DisplayRoot)Destroy(DisplayRoot.gameObject);}
    }
}
