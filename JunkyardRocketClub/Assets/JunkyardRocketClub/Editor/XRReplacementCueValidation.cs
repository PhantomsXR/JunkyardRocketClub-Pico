#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class ReplacementCueAudit{public List<ReplacementCueCase> cases=new();}
        [Serializable]sealed class ReplacementCueCase{public string name,oldDefinition,newDefinition;public int members,meshes;public float maximumMeshError,markerError;}
        static async Task VerifyReplacementCues(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            var table=s.Tabletop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;var graph=s.heightWorkshop.Build;var assembly=table.Assembly;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRReplacementCues"));Directory.CreateDirectory(folder);var audit=new ReplacementCueAudit();
            var stagePose=new Pose(table.Layout.playSpaceAnchor.position,table.Layout.playSpaceAnchor.rotation);float yaw=assembly.ViewYaw;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            void Save()=>File.WriteAllText(Path.Combine(folder,"geometry.json"),JsonUtility.ToJson(audit,true));
            void Restore(){if(near.hasSelection)near.EndManualInteraction();if(table.Spatial.Held)table.Spatial.ReleaseMaterial(table.Spatial.Held);away();control.CancelSelection();ui.ClosePopover();tray.Clear();table.Layout.playSpaceAnchor.SetPositionAndRotation(stagePose.position,stagePose.rotation);assembly.RotateView(yaw-assembly.ViewYaw);s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
            MeshFilter[] Meshes(Transform source)=>source.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.sharedMesh&&m.GetComponent<MeshRenderer>() is MeshRenderer r&&r.enabled&&m.gameObject.activeInHierarchy).ToArray();
            float MeshError(Transform[] originals,Transform preview)
            {
                var copies=Meshes(preview);float error=0;
                foreach(var mesh in originals.SelectMany(Meshes))
                {
                    float best=float.PositiveInfinity;var box=mesh.sharedMesh.bounds;
                    foreach(var copy in copies.Where(c=>c.sharedMesh==mesh.sharedMesh))
                    {
                        float delta=0;
                        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                        {var p=box.center+Vector3.Scale(box.extents,new Vector3(x,y,z));delta=Mathf.Max(delta,Vector3.Distance(mesh.transform.TransformPoint(p),copy.transform.TransformPoint(p)));}
                        best=Mathf.Min(best,delta);
                    }
                    error=Mathf.Max(error,best);
                }
                return error;
            }
            async Task Align(XRSpatialPartToken token,string key)
            {
                for(int i=0;i<4;i++){var point=control.Targets().First(t=>t.key==key).position;move(poke.GetAttachTransform(null).position+point-token.transform.position);await Frames(5);}
            }
            async Task Review(string name,RocketPartDefinition incoming,string key,Transform[] originals,int quantity=1,bool release=false)
            {
                control.BeginAssembly(incoming,quantity);check(tray.Dispense(incoming),"Dispense replacement sample: "+name);var token=tray.Tokens.Single();near.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(6);await Align(token,key);
                var cue=table.Spatial.Sockets.First(p=>p.Key==key).GetComponent<XRAssemblySocketCue>();
                check(cue.GhostVisible&&cue.ReplacementCount==originals.Length,"Replacement feedback selects exactly the existing displayed members: "+name);
                var item=new ReplacementCueCase{name=name,oldDefinition=originals[0].name,newDefinition=incoming.id,members=originals.Length,meshes=originals.Sum(p=>Meshes(p).Length),maximumMeshError=MeshError(originals,cue.PreviewRoot)};
                item.markerError=Vector3.Distance(cue.transform.Find("Compatible interface · bright ring").position,WorkshopArt.VisibleModelBounds(originals[0].gameObject).center);audit.cases.Add(item);Save();
                check(item.maximumMeshError<.0001f&&item.markerError<.0001f,"Highlight meshes and marker align with the old visible objects within 0.1 mm: "+name);
                check(!cue.PreviewRoot.GetComponentsInChildren<Collider>(true).Any()&&!cue.PreviewRoot.GetComponentsInChildren<Rigidbody>(true).Any()&&!cue.PreviewRoot.GetComponentsInChildren<XRBaseInteractable>(true).Any(),"Replacement highlighting creates no duplicate physics or interaction components: "+name);
                var preview=cue.PreviewRoot;assembly.RotateView(37);table.Layout.playSpaceAnchor.rotation*=Quaternion.Euler(0,23,0);await Frames(16);await Align(token,key);
                check(cue.PreviewRoot==preview&&MeshError(originals,preview)<.0001f,"The same highlight follows assembly and scene yaw without stale positions or rebuilding: "+name);
                if(name=="core-Fin"||name=="child-Nozzle")CaptureUsabilityDetail(s,name,WorkshopArt.VisibleModelBounds(originals[0].gameObject).center,table.Layout.playSpaceAnchor.rotation*new Vector3(.24f,.18f,-.38f),folder,60);
                if(release)
                {
                    near.EndManualInteraction();away();await Frames(55);check(!table.Spatial.Held&&s.parts.Count(p=>p&&p.attached&&p.definition==incoming)==quantity,"Native socket release still installs the incoming replacement: "+name);
                }
                else{away();await Frames(3);near.EndManualInteraction();table.Spatial.ReleaseMaterial(token);tray.Clear();control.CancelSelection();await Frames(4);}
            }
            try
            {
                foreach(var kind in new[]{PartKind.Nozzle,PartKind.Nose,PartKind.Fin,PartKind.Bottle,PartKind.Weight,PartKind.Tape})
                {
                    Restore();await Frames(10);var old=s.parts.FirstOrDefault(p=>p&&p.attached&&!graph.OwnsPart(p)&&p.definition.kind==kind)?.definition;
                    if(kind==PartKind.Tape||!old){old=s.shop.catalog.First(d=>d.kind==kind);check(s.heightWorkshop.Install(old,kind==PartKind.Weight?2:1),"Prepare existing core "+kind);}
                    if(kind==PartKind.Fin||kind==PartKind.Weight)s.heightWorkshop.MoveCore(kind,.035f);
                    assembly.RotateView(19);await Frames(12);var incoming=s.shop.catalog.FirstOrDefault(d=>d.kind==kind&&d!=old)??old;
                    var originals=kind==PartKind.Tape?new[]{assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Single(h=>h.Part==s.bottle).transform.Find("Reinforced seam")}:assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Where(h=>h.Part&&h.Part.attached&&!graph.OwnsPart(h.Part)&&h.Part.definition.kind==kind).Select(h=>h.transform).ToArray();
                    await Review("core-"+kind,incoming,"root",originals,kind==PartKind.Fin?4:kind==PartKind.Weight?3:1,kind==PartKind.Fin||kind==PartKind.Nozzle);
                }
                foreach(var kind in new[]{PartKind.Bottle,PartKind.Nozzle,PartKind.Nose,PartKind.Fin})
                {
                    Restore();await Frames(10);s.heightWorkshop.RemoveCore(PartKind.Nose);var bridgeDefinition=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);check(graph.Add(bridgeDefinition,"root"),"Prepare parallel parent for "+kind);var bridge=graph.Nodes.First();check(graph.Add(s.bottle.definition,bridge.instanceId+"/left"),"Prepare offset child bottle for "+kind);var bottle=graph.Nodes.First(n=>graph.Definition(n).kind==PartKind.Bottle);
                    BuildNode target=bottle;
                    if(kind!=PartKind.Bottle){var d=s.shop.catalog.First(d=>d.kind==kind);check(graph.Add(d,bottle.instanceId+"/"+(kind==PartKind.Nozzle?"bottom":kind==PartKind.Nose?"top":"body"),kind==PartKind.Fin?3:1),"Prepare existing child "+kind);target=graph.Nodes.First(n=>n.parentId==bottle.instanceId&&graph.Definition(n).kind==kind);}
                    graph.MoveNode(target.instanceId,new Vector3(0,.025f,.013f));await Frames(12);var old=graph.Definition(target);var incoming=s.shop.catalog.FirstOrDefault(d=>d.kind==kind&&d!=old)??old;var parts=graph.EditGroup(target).OrderByDescending(n=>n==target).Select(n=>graph.PartFor(n.instanceId)).ToArray();var originals=parts.Select(p=>assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Single(h=>h.Part==p).transform).ToArray();
                    await Review("child-"+kind,incoming,"replace:"+target.instanceId,originals,kind==PartKind.Fin?4:1);
                }
                Restore();await Frames(10);s.heightWorkshop.RemoveCore(PartKind.Nose);var nose=s.shop.catalog.First(d=>d.kind==PartKind.Nose);control.BeginAssembly(nose,1);tray.Dispense(nose);var addition=tray.Tokens.Single();near.StartManualInteraction((IXRSelectInteractable)addition.Grab);await Frames(5);await Align(addition,"root");var empty=table.Spatial.Sockets.First(x=>x.Key=="root").GetComponent<XRAssemblySocketCue>();check(empty.GhostVisible&&empty.ReplacementCount==0&&Mathf.Abs(empty.PreviewRoot.lossyScale.x-assembly.Scale)<.0001f,"An empty attachment still previews the incoming part at the authored assembly scale");Save();
            }
            finally{Restore();}
        }
    }
}
#endif
