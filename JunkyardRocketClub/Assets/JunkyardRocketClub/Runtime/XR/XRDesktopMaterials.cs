using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Loose parts are reachable, world-anchored previews. Inventory is charged at
    // launch, so stowing an unheld preview never discards a purchased material.
    public sealed class XRDesktopMaterials:MonoBehaviour
    {
        readonly List<XRSpatialPartToken> tokens=new();
        readonly Dictionary<XRSpatialPartToken,Rect> places=new();
        public const int Capacity=10;
        public const float Side=.36f,AssemblyGap=.035f;
        XRSpatialWorkbench bench;
        public IReadOnlyList<XRSpatialPartToken> Tokens=>tokens;
        public int Count=>tokens.Where(t=>t&&!t.Stowing).Sum(t=>Mathf.Max(1,t.AssemblyQuantity));
        public int Available=>Mathf.Max(0,Capacity-Count);
        public float AreaSide=>Side;
        public Transform Tray=>null;
        public bool PresentationSuspended {get;set;}
        public Vector3 PickupPoint=>PickupPose(0).position;
        public float SurfaceHeight=>bench.Table.Layout.materialAnchor.position.y;
        public Rect PickupArea=>new(PickupPoint.x-Side*.5f,PickupPoint.z-Side*.5f,Side,Side);
        public Vector3 RecyclePoint=>PickupPoint;
        public bool IsOverRecycle(XRSpatialPartToken token)=>false;
        public void Recycle(XRSpatialPartToken token){if(token){bench.ReleaseMaterial(token);Consume(token);}}
        public void Setup(XRSpatialWorkbench owner,Transform anchor){bench=owner;}
        Pose PickupPose(int slot)
        {
            var head=bench.Table.Session.rig.view.transform;
            var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=bench.Table.Layout.playSpaceAnchor.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            // Capture this pose on spawn/return, never chase a moving head/hand.
            float workspace=XRDisplayPolicy.WorkspaceScale;
            int column=slot%5;float x=column==0?0:(column%2==1?1:-1)*((column+1)/2)*.14f;
            var point=head.position+forward*(.34f+(slot/5)*.13f*workspace)+right*((.12f+x)*workspace);
            point.y=Mathf.Max(SurfaceHeight+.17f*workspace,head.position.y-.32f*workspace)+(slot/5)*.03f*workspace;
            return new Pose(point,Quaternion.LookRotation(forward,Vector3.up));
        }
        int FreeSlot()
        {for(int i=0;i<Capacity;i++)if(!places.Values.Any(p=>Mathf.RoundToInt(p.x)==i))return i;return 0;}
        bool MakeRoom(int quantity)
        {
            Prune();if(quantity>Capacity)return false;
            // A tray-full error must not block taking or replacing a part. Stow
            // oldest idle previews automatically; held/socket-bound parts are safe.
            foreach(var old in tokens.ToArray())
            {if(Available>=quantity)break;if(old&&old!=bench.Held&&!old.Grab.isSelected&&!old.ReleasedForSocket)Consume(old);}
            return Available>=quantity;
        }
        public bool Dispense(RocketPartDefinition definition)
        {
            var session=bench.Table.Session;var ui=bench.Table.Workspace.Controller;
            if(!definition||bench.Held||!session.heightWorkshop.CanAssemble||!session.progress.Owns(definition)||ui.PopoverOpen&&!ui.MaterialPopover)return false;
            int quantity=definition.kind==PartKind.Fin||definition.kind==PartKind.Weight?ui.Quantity:1;
            if(!MakeRoom(quantity))return false;
            return Spawn(definition,quantity,false,out _);
        }
        bool Spawn(RocketPartDefinition definition,int quantity,bool detached,out XRSpatialPartToken result)
        {
            int slot=FreeSlot();var pose=PickupPose(slot);
            var go=new GameObject("Floating material · "+definition.id);go.transform.SetParent(transform,false);
            var token=go.AddComponent<XRSpatialPartToken>();token.Setup(bench,definition,pose.position,quantity);
            token.ReturnToMaterialArea=detached;token.transform.rotation=pose.rotation;
            var box=token.GetComponent<BoxCollider>();Physics.SyncTransforms();
            token.SetHome(token.transform.position+pose.position-box.bounds.center,pose.rotation);
            token.GetComponent<Rigidbody>().mass=Mathf.Max(.005f,definition.mass*quantity);
            tokens.Add(token);places.Add(token,new Rect(slot,0,0,0));result=token;
            bench.Table.Session.feedback.PresentXRMaterial(token.transform.position);return true;
        }
        public void Reanchor(XRSpatialPartToken token)
        {
            if(!token||!places.TryGetValue(token,out var place))return;
            var pose=PickupPose(Mathf.RoundToInt(place.x));token.transform.rotation=pose.rotation;Physics.SyncTransforms();var box=token.GetComponent<BoxCollider>();
            token.SetHome(token.transform.position+pose.position-box.bounds.center,pose.rotation);
        }
        public bool ReserveDetached(IReadOnlyList<RocketPartDefinition> definitions,out List<XRSpatialPartToken> reserved)
        {
            reserved=new();if(!MakeRoom(definitions.Count))return false;
            foreach(var group in definitions.GroupBy(d=>d.kind==PartKind.Fin||d.kind==PartKind.Weight?d.id:System.Guid.NewGuid().ToString("N")))
            {if(!Spawn(group.First(),group.Count(),true,out var token)){foreach(var pending in reserved)Consume(pending);reserved.Clear();return false;}reserved.Add(token);}
            return true;
        }
        public bool ReserveDetached(IReadOnlyList<List<WorkshopPart>> groups,out List<XRSpatialPartToken> reserved)
        {
            reserved=new();if(!MakeRoom(groups.Sum(g=>g.Count)))return false;
            foreach(var group in groups)
            {if(!Spawn(group[0].definition,group.Count,true,out var token)){foreach(var pending in reserved)Consume(pending);reserved.Clear();return false;}token.RememberMounts(group);reserved.Add(token);}
            return true;
        }
        // These are scene previews. Hiding one must never sell stock, award coins,
        // detach installed parts, or alter a flight's material manifest.
        public bool Stow(XRSpatialPartToken token,bool sound=true)
        {
            if(!token||!tokens.Contains(token)||!token.CanStow||!bench.Table.Session.heightWorkshop.CanAssemble||PresentationSuspended)return false;
            places.Remove(token);token.BeginStow();if(sound)bench.Table.Session.feedback.UIAudio("ui-stow");return true;
        }
        readonly Dictionary<Material,Material> stowMaterials=new();Material stowFallback;
        public Material StowMaterial(Material source)
        {
            if(source&&stowMaterials.TryGetValue(source,out var cached))return cached;
            if(!source&&stowFallback)return stowFallback;
            var shader=Shader.Find("JRC/XR/Teleport Dissolve");if(!shader)return source;
            var material=new Material(shader){name="Material stow dissolve"};
            material.SetColor("_Tint",source&&source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source&&source.HasProperty("_Color")?source.GetColor("_Color"):Color.white);
            if(source)stowMaterials[source]=material;else stowFallback=material;return material;
        }
        public bool Contains(Vector3 point)=>false;
        void Prune()=>tokens.RemoveAll(t=>{if(t)return false;if(!ReferenceEquals(t,null))places.Remove(t);return true;});
        public System.Action SuspendForTutorial()
        {
            var saved=tokens.ToArray();var slots=new Dictionary<XRSpatialPartToken,Rect>(places);
            tokens.Clear();places.Clear();foreach(var token in saved)if(token)token.gameObject.SetActive(false);
            return ()=>{Clear();foreach(var token in saved)if(token){tokens.Add(token);if(slots.TryGetValue(token,out var slot))places[token]=slot;token.gameObject.SetActive(true);}Refresh();};
        }
        public void Clear(){foreach(var token in tokens.ToArray())Consume(token);places.Clear();}
        public void Consume(XRSpatialPartToken token){tokens.Remove(token);places.Remove(token);if(token){token.gameObject.SetActive(false);Destroy(token.gameObject);}}
        public bool ReleaseInstallationPlace(XRSpatialPartToken token,out Rect place)=>places.Remove(token,out place);
        public void RestoreInstallationPlace(XRSpatialPartToken token,Rect place){if(token&&tokens.Contains(token))places[token]=place;}
        public void Refresh()
        {
            Prune();var ui=bench.Table.Workspace.Controller;
            bool phase=bench.Table.Session.phase==SessionPhase.Build&&bench.Table.Session.heightWorkshop.Step==HeightStep.Assembly;
            bool visible=phase&&!PresentationSuspended&&(!ui.InputBlocked||ui.MaterialPopover);
            bool available=visible&&bench.Table.Session.heightWorkshop.CanAssemble&&!ui.CollectionOpen;
            foreach(var token in tokens)if(token&&bench.Held!=token){token.Grab.enabled=available&&!bench.Held&&!token.Stowing;token.gameObject.SetActive(visible);}
            if(!phase&&!bench.Held)Clear();
        }
        void OnDestroy(){Clear();foreach(var material in stowMaterials.Values)if(material)Destroy(material);if(stowFallback)Destroy(stowFallback);}
    }
}
