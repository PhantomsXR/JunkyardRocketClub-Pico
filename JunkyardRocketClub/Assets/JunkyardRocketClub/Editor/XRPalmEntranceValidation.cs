#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string PalmArmed="JRC.XR.PalmEntranceValidation";
        sealed class PalmFixture:XRPalmPlacementSource
        {
            public bool focused=true,tracked;public XRPalmPlacementSample sample;
            public bool Focused=>focused;
            public bool TryRead(Handedness hand,out XRPalmPlacementSample value){value=sample;return tracked&&sample.hand==hand;}
        }
        [InitializeOnLoadMethod]static void RegisterPalmValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(PalmArmed,false)){SessionState.SetBool(PalmArmed,false);EditorApplication.delayCall+=RunPalmValidation;}};}
        static void ValidatePalmEntrance(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before checking the palm entrance.");
            SessionState.SetString(PalmArmed+".id",id);SessionState.SetBool(PalmArmed,true);SessionState.SetBool("JRC.XR.PalmFixtureNext",false);SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);busy=true;EditorApplication.isPlaying=true;
        }
        static async void RunPalmValidation()
        {
            var report=new CameraReport();WorkshopSession session=null;ClubProgress original=null;string data=null,save=null;bool existed=false;
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityPalmEntrance"));Directory.CreateDirectory(output);
            void WriteReport()=>File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);WriteReport();}
            Application.LogCallback capture=(m,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);};Application.logMessageReceived+=capture;
            try
            {
                var flat=new XRPalmPlacementSample{hand=Handedness.Left,position=new Vector3(.2f,.8f,.4f),normal=Vector3.up,head=new Vector3(0,1.4f,0),open=true};
                var hold=new XRPalmPlacementHold();hold.Advance(true,true,flat,0);for(int i=0;i<299;i++)hold.Advance(true,true,flat,.01f);
                Check(!hold.Confirmed&&hold.Elapsed>2.98f,"A horizontal palm held for 2.99 seconds does not reveal the scene");hold.Advance(true,true,flat,.01f);Check(hold.Confirmed,"The continuous hold confirms only after a full three seconds");
                XRPalmPlacementHold Partial(){var h=new XRPalmPlacementHold();h.Advance(true,true,flat,0);for(int i=0;i<20;i++)h.Advance(true,true,flat,.1f);return h;}
                hold=Partial();hold.Advance(true,false,flat,.01f);Check(hold.Elapsed==0&&hold.Hand==Handedness.Invalid,"Losing the hand resets the entire hold instead of pausing it");
                hold=Partial();hold.Advance(false,true,flat,.01f);Check(hold.Elapsed==0,"Losing application focus resets the hold");
                var tilted=flat;tilted.normal=Vector3.right;hold=Partial();hold.Advance(true,true,tilted,.01f);Check(hold.Elapsed==0,"A vertical palm cannot complete the horizontal tabletop gesture");
                var fist=flat;fist.open=false;hold=Partial();hold.Advance(true,true,fist,.01f);Check(hold.Elapsed==0,"A fist cannot confirm placement");
                var moved=flat;moved.position+=Vector3.right*.04f;hold=Partial();hold.Advance(true,true,moved,.01f);Check(hold.Elapsed==0&&!hold.Confirmed,"Moving more than the stability radius starts a fresh three-second hold");
                var other=flat;other.hand=Handedness.Right;hold=Partial();hold.Advance(true,true,other,.01f);Check(hold.Elapsed==0,"Switching hands cannot accumulate another hand's elapsed hold time");
                hold=Partial();hold.Advance(true,true,flat,1);Check(hold.Elapsed==0,"A paused or stalled frame cannot fast-forward scene appearance");
                var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();await Until(()=>boot.SceneEntrance!=null,"Palm gate did not start",8);var gate=boot.SceneEntrance;
                var rig=UnityEngine.Object.FindAnyObjectByType<WorkshopRig>();var view=rig.view;view.transform.rotation=Quaternion.Euler(12,47,24);var cameraPosition=view.transform.position;var cameraRotation=view.transform.rotation;var originPosition=rig.NativeOrigin.transform.position;var originRotation=rig.NativeOrigin.transform.rotation;
                var fixture=new PalmFixture();gate.Source=fixture;await Frames(12);
                Check(boot.session==null&&!UnityEngine.Object.FindAnyObjectByType<WorkshopSession>(),"Gameplay, tools and production UI are not initialized while waiting for the palm gesture");
                Check(!boot.xrAssemblyLayout.gameObject.activeInHierarchy&&!boot.environmentInstance.activeInHierarchy&&!boot.benchInstance.activeInHierarchy,"Every authored gameplay stage and legacy environment stays inactive before confirmation");
                Check(rig.NativeOrigin.gameObject.activeInHierarchy&&rig.NativePresentation,"Native hand tracking stays alive while the game scene is absent");
                fixture.sample=new XRPalmPlacementSample{hand=Handedness.Left,position=cameraPosition+new Vector3(.42f,-.55f,.70f),normal=Vector3.up,head=cameraPosition,open=true};fixture.tracked=true;
                await Until(()=>gate.Hold.Elapsed>=2.5f,"Real-time palm hold did not advance",8);
                Check(!gate.Placed&&boot.session==null&&!boot.xrAssemblyLayout.gameObject.activeInHierarchy,"The real boot path still has no gameplay scene during the final half-second of the hold");
                await Until(()=>gate.Placed&&boot.session&&boot.session.Tabletop&&boot.session.progress!=null,"Three-second confirmation did not initialize the game",12);await Frames(12);session=boot.session;
                var anchor=boot.xrAssemblyLayout.playSpaceAnchor;var forward=Vector3.ProjectOnPlane(cameraRotation*Vector3.forward,Vector3.up).normalized;var expected=boot.xrAssemblyLayout.ResolvePalmPlacement(new Pose(fixture.sample.position-Vector3.up*.018f,Quaternion.LookRotation(forward))).position;
                Check(Vector3.Distance(anchor.position,expected)<.002f&&Vector3.Dot(anchor.forward,forward)>.999f,"The palm determines tabletop height and position, with scene yaw aligned to the headset rather than the offset palm");
                Check(Vector3.Dot(anchor.up,Vector3.up)>.999f&&Mathf.Approximately(session.Tabletop.Assembly.Scale,session.Tabletop.Layout.assemblyDisplayScale),"Placement keeps the scene level and preserves the configured assembly display scale");
                Check(Vector3.Distance(cameraPosition,view.transform.position)<.001f&&Quaternion.Angle(cameraRotation,view.transform.rotation)<.02f&&Vector3.Distance(originPosition,rig.NativeOrigin.transform.position)<.001f&&Quaternion.Angle(originRotation,rig.NativeOrigin.transform.rotation)<.02f,"Placing the scene never translates or rotates the tracked camera or XR Origin");
                var toolkit=session.Tabletop.Workspace.UI.Toolkit;Check(boot.xrAssemblyLayout.gameObject.activeInHierarchy&&session.Tabletop.Assembly.Active&&toolkit&&toolkit.Surfaces.Any(p=>p.Visible&&p.Document.gameObject.activeInHierarchy),"The complete assembly, miniature and native UI Toolkit initialize after confirmation");
                Check(session.Tabletop.Workspace.Tablet.IsChildOf(anchor)&&toolkit.Surfaces.Where(p=>p.TableAligned).All(p=>Vector3.Dot(p.Transform.right,anchor.right)>.999f)&&Vector3.Distance(session.Tabletop.Board.position,boot.xrAssemblyLayout.diorama.LaunchPad.position)<.001f,"Production UI and the fixed miniature launch position follow the placed content anchor");
                original=session.progress;data=JsonUtility.ToJson(original.data);existed=File.Exists(original.SavePath);if(existed)save=File.ReadAllText(original.SavePath);
                session.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"palm-placement-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.tutorialSkipped=true;session.progress.data.waterRocketHelpIntroduced=true;session.ClearAssembly();session.Tabletop.Workspace.Controller.CancelSelection();await Frames(6);
                var materials=session.Tabletop.Spatial.Materials;var bottle=session.shop.catalog.First(p=>p.id=="B01");
                Check(materials.Dispense(bottle)&&materials.Dispense(bottle),"A translated and rotated placement still accepts multiple real material pickups");
                var tokens=materials.Tokens.ToArray();var points=tokens.Select(t=>anchor.InverseTransformPoint(t.GetComponent<BoxCollider>().bounds.center)).ToArray();
                var sizes=tokens.Select(t=>Vector3.Scale(t.GetComponent<BoxCollider>().size,t.transform.lossyScale)).ToArray();var separation=points[1]-points[0];
                File.WriteAllText(Path.Combine(output,"placed-materials.txt"),"anchor="+anchor.position+" yaw="+anchor.eulerAngles+" tray="+materials.PickupPoint+"\n"+string.Join("\n",tokens.Select((t,i)=>"part "+i+" local="+points[i]+" size="+sizes[i]+" angle="+Quaternion.Angle(t.transform.rotation,anchor.rotation)+" inside="+materials.Contains(t.GetComponent<BoxCollider>().bounds.center))));
                Physics.SyncTransforms();foreach(var token in tokens)
                {
                    var box=token.GetComponent<BoxCollider>();foreach(var hitCollider in Physics.OverlapBox(box.bounds.center,box.bounds.extents+Vector3.one*.01f,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))if(hitCollider!=box)
                    {
                        bool penetrating=Physics.ComputePenetration(box,box.transform.position,box.transform.rotation,hitCollider,hitCollider.transform.position,hitCollider.transform.rotation,out var direction,out float depth);
                        File.AppendAllText(Path.Combine(output,"placed-materials.txt"),"\noverlap "+token.name+" / "+hitCollider.name+" parent="+hitCollider.transform.parent?.name+" penetration="+penetrating+" depth="+depth+" dir="+direction);
                    }
                }
                bool apart=Mathf.Abs(separation.x)>=(sizes[0].x+sizes[1].x)*.5f+.008f||Mathf.Abs(separation.z)>=(sizes[0].z+sizes[1].z)*.5f+.008f;
                Check(tokens.All(t=>materials.Contains(t.GetComponent<BoxCollider>().bounds.center))&&apart&&tokens.All(t=>Quaternion.Angle(t.transform.rotation,anchor.rotation)<.1f),"Material allocation has non-overlapping scaled footprints and matches the placed yaw");await Frames(45);
                File.AppendAllText(Path.Combine(output,"placed-materials.txt"),"\nafter physics:\n"+string.Join("\n",tokens.Select(t=>"pos="+t.transform.position+" local="+anchor.InverseTransformPoint(t.GetComponent<BoxCollider>().bounds.center)+" rot="+t.transform.eulerAngles+" velocity="+t.GetComponent<Rigidbody>().linearVelocity+" gravity="+t.GetComponent<Rigidbody>().useGravity+" kinematic="+t.GetComponent<Rigidbody>().isKinematic+" inside="+materials.Contains(t.GetComponent<BoxCollider>().bounds.center))));
                CaptureUsabilityDetail(session,"placed-physical-materials",materials.PickupPoint,anchor.rotation*new Vector3(0,.5f,-.3f),output,60);
                Check(tokens.All(t=>materials.Contains(t.GetComponent<BoxCollider>().bounds.center)&&!t.GetComponent<Rigidbody>().isKinematic&&t.GetComponent<Rigidbody>().useGravity),"Placed pickups stay inside their tray with physical gravity enabled");
                materials.Clear();Check(session.heightWorkshop.Install(bottle,1),"The existing bottle assembly command remains usable after placement");await Frames(8);
                var assembly=session.Tabletop.Assembly;var a=assembly.Map(session.bottle.transform.position);var b=assembly.Map(session.bottle.transform.position+Vector3.right*.1f);
                Check(Vector3.Distance(b-a,anchor.right*.1f*assembly.Scale)<.001f,"Life-size assembly mapping respects placement yaw instead of remaining in old world axes");
                fixture.focused=false;fixture.tracked=false;await Frames(10);
                Check(gate.Placed&&boot.xrAssemblyLayout.gameObject.activeInHierarchy&&UnityEngine.Object.FindObjectsByType<WorkshopSession>(FindObjectsInactive.Include).Length==1,"After confirmation, lifting the hand never hides or duplicates the game scene");
                Check(report.errors.Count==0,"No runtime errors during palm placement, deferred initialization and rotated workspace use");report.passed=true;
            }
            catch(Exception error){report.failure=error.ToString();}
            finally
            {
                if(session&&original!=null){session.progress=original;original.data=JsonUtility.FromJson<ClubSave>(data);if(existed)File.WriteAllText(original.SavePath,save);else if(File.Exists(original.SavePath))File.Delete(original.SavePath);}
                Application.logMessageReceived-=capture;WriteReport();busy=false;Write(new Job{id=SessionState.GetString(PalmArmed+".id","menu"),command="validate-palm-entrance"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
