#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable] sealed class HighlightCase{public string id,context;public float meshError,poseError;public List<string> errors=new();}
        [Serializable] sealed class HighlightAudit{public bool baseline;public List<HighlightCase> cases=new();}
        sealed class HighlightShape{public string name;public int vertices;public Vector3[] points;}
        static Renderer[] PartRenderers(Transform root)=>root.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&(r is MeshRenderer||r is LineRenderer)&&!r.GetComponentInParent<WorkshopBottleLiquid>()&&!r.GetComponentInParent<TMPro.TMP_Text>()).ToArray();
        static List<HighlightShape> HighlightShapes(IEnumerable<Transform> roots)
        {
            var result=new List<HighlightShape>();foreach(var root in roots)foreach(var renderer in PartRenderers(root))
            {
                if(renderer is LineRenderer line)
                {var points=new Vector3[line.positionCount];line.GetPositions(points);if(!line.useWorldSpace)for(int i=0;i<points.Length;i++)points[i]=line.transform.TransformPoint(points[i]);result.Add(new HighlightShape{name="line:"+line.name,vertices=points.Length,points=points});}
                else
                {var mesh=renderer.GetComponent<MeshFilter>()?.sharedMesh;if(!mesh)continue;var points=new List<Vector3>();var b=mesh.bounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)points.Add(renderer.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));result.Add(new HighlightShape{name=mesh.name,vertices=mesh.vertexCount,points=points.ToArray()});}
            }
            return result;
        }
        static float HighlightError(List<HighlightShape> expected,List<HighlightShape> actual)
        {
            float error=0;foreach(var shape in expected)
            {float best=float.PositiveInfinity;foreach(var copy in actual.Where(c=>c.name==shape.name&&c.vertices==shape.vertices&&c.points.Length==shape.points.Length)){float delta=0;for(int i=0;i<shape.points.Length;i++)delta=Mathf.Max(delta,Vector3.Distance(shape.points[i],copy.points[i]));best=Mathf.Min(best,delta);}error=Mathf.Max(error,best);}return error;
        }
        static async Task VerifyPartHighlightAudit(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            bool baseline=SessionState.GetBool("JRC.XR.PartHighlightBaseline",false);var audit=new HighlightAudit{baseline=baseline};
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRPartHighlightAudit"));Directory.CreateDirectory(folder);
            void Save()=>File.WriteAllText(Path.Combine(folder,baseline?"baseline.json":"audit.json"),JsonUtility.ToJson(audit,true));
            var table=s.Tabletop;var control=table.Workspace.Controller;var materials=table.Spatial.Materials;var graph=s.heightWorkshop.Build;var frame=table.Layout.playSpaceAnchor;
            var original=new Pose(frame.position,frame.rotation);float yaw=table.Assembly.ViewYaw;
            var sync=typeof(XRSpatialWorkbench).GetMethod("SyncSockets",BindingFlags.Instance|BindingFlags.NonPublic);var candidate=typeof(XRSpatialWorkbench).GetMethod("RefreshCandidate",BindingFlags.Instance|BindingFlags.NonPublic);
            s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();
            void Clear(){if(table.Spatial.Held)table.Spatial.ReleaseMaterial(table.Spatial.Held);control.CancelSelection();materials.Clear();s.ClearAssembly();s.phase=SessionPhase.Build;s.heightWorkshop.Back();frame.SetPositionAndRotation(original.position,original.rotation);table.Assembly.RotateView(yaw-table.Assembly.ViewYaw);}
            void Problem(HighlightCase row,bool ok,string error){if(!ok)row.errors.Add(error);}
            async Task Settled(){float end=Time.time+.32f;await Until(()=>Time.time>=end,"Part installation feedback did not settle",4);await Frames(2);}
            Transform[] Displays(RocketPartDefinition d)
            {
                if(d.kind==PartKind.Tape)return table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Where(h=>h.Part==s.bottle).Select(h=>h.transform.Find("Reinforced seam")).Where(t=>t).ToArray();
                return table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Where(h=>h.Part&&h.Part.attached&&h.Part.definition==d).Select(h=>h.transform).ToArray();
            }
            try
            {
                foreach(bool occupied in new[]{false,true})foreach(var definition in s.shop.catalog)
                {
                    bool append=occupied&&definition.kind==PartKind.Fin,replacement=occupied&&!append;
                    Clear();await Frames(2);int quantity=definition.kind==PartKind.Fin&&!append?3:1;
                    var row=new HighlightCase{id=definition.id,context=append?"fin-append":replacement?"replacement":"empty-install"};audit.cases.Add(row);
                    if(occupied){ui.OpenUtility("collection-open");await Frames(3);}
                    if(definition.kind!=PartKind.Bottle)s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="B02"),1);
                    if(occupied)s.heightWorkshop.Install(definition,append?3:quantity);await Frames(3);if(occupied)ui.ClosePopover();await Settled();
                    var previous=append?Displays(definition):Array.Empty<Transform>();
                    string key=replacement&&(definition.kind==PartKind.Connector||definition.kind==PartKind.Utility)?"replace:"+graph.Nodes.First(n=>n.definitionId==definition.id).instanceId:"root";
                    control.BeginAssembly(definition,quantity);Problem(row,materials.Dispense(definition),"material could not be dispensed");var token=materials.Tokens.Single();table.Spatial.PickMaterial(token);sync.Invoke(table.Spatial,null);
                    var pickupBox=token.GetComponent<BoxCollider>();
                    foreach(var shape in HighlightShapes(new[]{token.transform}))foreach(var world in shape.points)
                    {var p=token.transform.InverseTransformPoint(world)-pickupBox.center;Problem(row,Mathf.Abs(p.x)<=pickupBox.size.x*.5f+.008f&&Mathf.Abs(p.y)<=pickupBox.size.y*.5f+.008f&&Mathf.Abs(p.z)<=pickupBox.size.z*.5f+.008f,"floating material geometry extends outside its interaction collider");}
                    var socket=table.Spatial.Sockets.FirstOrDefault(c=>c.Key==key);if(!socket){row.errors.Add("missing compatible socket");Save();continue;}
                    token.transform.SetPositionAndRotation(socket.transform.position,socket.transform.rotation);var rb=token.GetComponent<Rigidbody>();rb.position=token.transform.position;rb.rotation=token.transform.rotation;candidate.Invoke(table.Spatial,null);await Frames(3);
                    var cue=socket.GetComponent<XRAssemblySocketCue>();Problem(row,cue.GhostVisible,"preview is hidden");
                    if(!replacement){typeof(XRSpatialWorkbench).GetField("next",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(table.Spatial,Time.unscaledTime+.08f);table.Assembly.RotateView(31);frame.rotation*=Quaternion.Euler(0,17,0);await Frames(2);var expected=control.Targets().First(t=>t.key==key);row.poseError=Vector3.Distance(socket.transform.position,expected.position);Problem(row,row.poseError<.0001f&&Quaternion.Angle(socket.transform.rotation,control.TargetRotation(key))<.01f,"installation highlight keeps an old pose during assembly rotation");}
                    var shown=HighlightShapes(new[]{cue.PreviewRoot});
                    if(replacement){row.meshError=HighlightError(HighlightShapes(Displays(definition)),shown);Problem(row,row.meshError<.0001f,"replacement geometry does not overlay the installed object");}
                    else
                    {Problem(row,control.InstallAt(key),"native installation command failed");table.Spatial.ReleaseMaterial(token);materials.Clear();await Settled();row.meshError=HighlightError(HighlightShapes(Displays(definition).Except(previous)),shown);Problem(row,row.meshError<.0001f,"installation preview does not match the installed geometry");}
                    if(replacement&&cue.PreviewRoot)
                    {typeof(XRSpatialWorkbench).GetField("next",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(table.Spatial,Time.unscaledTime+.08f);table.Assembly.RotateView(31);frame.rotation*=Quaternion.Euler(0,17,0);await Frames(2);row.poseError=HighlightError(HighlightShapes(Displays(definition)),HighlightShapes(new[]{cue.PreviewRoot}));Problem(row,row.poseError<.0001f,"replacement highlight lags behind moving geometry");}
                    var target=replacement?Displays(definition).FirstOrDefault()?.GetComponent<XRPartHoverTarget>():null;
                    if(target)
                    {
                        var box=(BoxCollider)target.Shape;
                        foreach(var shape in HighlightShapes(new[]{target.transform}))foreach(var world in shape.points)
                        {var p=target.transform.InverseTransformPoint(world)-box.center;Problem(row,Mathf.Abs(p.x)<=box.size.x*.5f+.008f&&Mathf.Abs(p.y)<=box.size.y*.5f+.008f&&Mathf.Abs(p.z)<=box.size.z*.5f+.008f,"visible geometry extends outside the hover collider");}
                        target.Highlight(true,Color.cyan);foreach(var renderer in PartRenderers(target.transform).OfType<LineRenderer>())
                        {var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block,0);Problem(row,block.HasProperty("_BaseColor")||block.HasProperty("_Color")||block.HasProperty("_Tint"),"visible line geometry receives no hover highlight");}target.Highlight(false,Color.clear);
                    }
                    row.errors=row.errors.Distinct().ToList();Save();if(!baseline)check(row.errors.Count==0,definition.id+" "+row.context+": visible geometry, preview and highlight align");
                }
                check(audit.cases.Select(c=>c.id).Distinct().Count()==s.shop.catalog.Length,"Every catalog part was checked with an empty and an occupied bottle");if(!baseline)check(audit.cases.All(c=>c.errors.Count==0),"All catalog highlight audit cases pass");
                if(!baseline)
                {
                    Clear();s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="B02"),1);s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="U05"),1);s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="F01"),3);await Settled();
                    var fin=s.parts.First(p=>p.attached&&!graph.OwnsPart(p)&&p.definition.id=="F01");check(control.TryDetachToMaterials(fin,out var detached)&&detached.CoreMounts.Count==3,"An extended three-fin set detaches as one group with its authored return poses");
                    table.Spatial.PickMaterial(detached);sync.Invoke(table.Spatial,null);var restore=table.Spatial.Sockets.Single(c=>c.Key=="core-return");
                    detached.transform.SetPositionAndRotation(restore.transform.position,restore.transform.rotation);detached.GetComponent<Rigidbody>().position=detached.transform.position;candidate.Invoke(table.Spatial,null);await Frames(3);
                    var cue=restore.GetComponent<XRAssemblySocketCue>();check(cue.GhostVisible,"Detached fin return has a visible installation highlight");var firstPreview=cue.PreviewRoot;var firstPose=control.TargetLocalPose("core-return");
                    detached.CoreMounts[1].position+=Vector3.up*.02f;await Frames(3);
                    check(cue.PreviewRoot!=firstPreview&&control.TargetLocalPose("core-return").position==firstPose.position,"Changing a secondary saved group pose refreshes the highlight even when the first pose and quantity are unchanged");
                    var preview=HighlightShapes(new[]{cue.PreviewRoot});check(control.InstallAt("core-return"),"The extended fin group restores through its original return socket");table.Spatial.ReleaseMaterial(detached);materials.Clear();await Settled();
                    check(HighlightError(HighlightShapes(Displays(s.shop.catalog.First(d=>d.id=="F01"))),preview)<.0001f,"Restored extended fins match every preview member within 0.1 mm");
                    Clear();s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="B02"),1);s.heightWorkshop.Install(s.shop.catalog.First(d=>d.id=="U01"),1);await Settled();control.BeginAssembly(s.shop.catalog.First(d=>d.id=="U01"),1);materials.Dispense(control.Selected);var spring=materials.Tokens.Single();table.Spatial.PickMaterial(spring);sync.Invoke(table.Spatial,null);var springSocket=table.Spatial.Sockets.Single(c=>c.Key.StartsWith("replace:"));spring.transform.SetPositionAndRotation(springSocket.transform.position,springSocket.transform.rotation);spring.GetComponent<Rigidbody>().position=spring.transform.position;candidate.Invoke(table.Spatial,null);await Frames(4);
                    var display=Displays(control.Selected).Single();CaptureUsabilityDetail(s,"spring-highlight",XRPartGeometry.VisibleBounds(display).center,frame.rotation*new Vector3(.23f,.18f,-.31f),folder,60);
                }
            }
            finally{Clear();s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(4);Save();}
        }
    }
}
#endif
