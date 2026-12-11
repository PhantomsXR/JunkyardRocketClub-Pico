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
            public Vector3 rightOffset;
            public bool Focused=>focused;
            public bool TryRead(Handedness hand,out XRPalmPlacementSample value)
            {
                value=sample;value.hand=hand;
                value.position+=hand==Handedness.Left?Vector3.left*.12f:Vector3.right*.12f+rightOffset;
                return tracked;
            }
        }
        static void VerifyTwoHandHold(Action<bool,string> check)
        {
            var left=new XRPalmPlacementSample{hand=Handedness.Left,position=new Vector3(-.12f,.8f,.4f),normal=Vector3.up,head=new Vector3(0,1.4f,0),open=true};
            var right=left;right.hand=Handedness.Right;right.position.x=.12f;
            var flat=new XRPalmPlacementPair(left,right);
            var hold=new XRPalmPlacementHold();hold.Advance(true,true,flat,0);for(int i=0;i<299;i++)hold.Advance(true,true,flat,.01f);
            check(!hold.Confirmed&&hold.Elapsed>2.98f,"Two flat palms held for 2.99 seconds do not reveal the scene");
            hold.Advance(true,true,flat,.01f);check(hold.Confirmed&&hold.Centre==flat.Centre,"A full three seconds confirms placement at the palms' midpoint");
            XRPalmPlacementHold Partial(){var h=new XRPalmPlacementHold();h.Advance(true,true,flat,0);for(int i=0;i<20;i++)h.Advance(true,true,flat,.1f);return h;}
            hold=Partial();hold.Advance(true,false,flat,.01f);check(hold.Elapsed==0&&!hold.Active,"Losing either tracked hand resets the whole hold");
            hold=Partial();hold.Advance(false,true,flat,.01f);check(hold.Elapsed==0,"Losing application focus resets the hold");
            var changed=right;changed.normal=Vector3.right;hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(left,changed),.01f);check(hold.Elapsed==0,"One vertical palm invalidates the pair");
            changed=right;changed.normal=Vector3.down;hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(left,changed),.01f);check(hold.Elapsed==0,"A palm facing upward invalidates the pair");
            changed=right;changed.open=false;hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(left,changed),.01f);check(hold.Elapsed==0,"One closed hand invalidates the pair");
            changed=right;changed.position.y+=.08f;hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(left,changed),.01f);check(hold.Elapsed==0,"Hands at two different heights cannot confirm");
            var movedLeft=left;movedLeft.position.x-=.04f;changed=right;changed.position.x+=.04f;
            hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(movedLeft,changed),.01f);check(hold.Elapsed==0&&!hold.Confirmed,"Equal and opposite hand motion resets the hold even with a stationary midpoint");
            hold=Partial();hold.Advance(true,true,new XRPalmPlacementPair(left,left),.01f);check(hold.Elapsed==0,"The same hand cannot supply both samples");
            hold=Partial();hold.Advance(true,true,flat,1);check(hold.Elapsed==0,"A paused or stalled frame cannot fast-forward scene appearance");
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
            bool planeOnly=SessionState.GetBool("JRC.XR.PlanePlacementOnly",false);SessionState.SetBool("JRC.XR.PlanePlacementOnly",false);
            bool startupOnly=planeOnly||SessionState.GetBool("JRC.XR.StartupGuideOnly",false);SessionState.SetBool("JRC.XR.StartupGuideOnly",false);
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,planeOnly?"../../Design/XRPlanePlacement":startupOnly?"../../Design/XRStartupGuide":"../../Design/XRMaterialSpatial/UnityPalmEntrance"));Directory.CreateDirectory(output);
            void WriteReport()=>File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);WriteReport();}
            Application.LogCallback capture=(m,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);};Application.logMessageReceived+=capture;
            try
            {
                if(planeOnly)VerifyPlaneSelection(Check);
                VerifyTwoHandHold(Check);
                var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();await Until(()=>boot.SceneEntrance!=null,"Palm gate did not start",8);var gate=boot.SceneEntrance;
                var rig=UnityEngine.Object.FindAnyObjectByType<WorkshopRig>();var view=rig.view;view.transform.rotation=Quaternion.Euler(12,47,24);var cameraPosition=view.transform.position;var cameraRotation=view.transform.rotation;var originPosition=rig.NativeOrigin.transform.position;var originRotation=rig.NativeOrigin.transform.rotation;
                var fixture=new PalmFixture();gate.Source=fixture;await Frames(12);
                Check(boot.session==null&&!UnityEngine.Object.FindAnyObjectByType<WorkshopSession>(),"Gameplay, tools and production UI are not initialized while waiting for the palm gesture");
                Check(!boot.xrAssemblyLayout.gameObject.activeInHierarchy&&!boot.environmentInstance.activeInHierarchy&&!boot.benchInstance.activeInHierarchy,"Every authored gameplay stage and legacy environment stays inactive before confirmation");
                Check(rig.NativeOrigin.gameObject.activeInHierarchy&&rig.NativePresentation,"Native hand tracking stays alive while the game scene is absent");
                if(startupOnly)await VerifyStartupCoach(gate,rig,fixture,output,Check);
                var detected=new PlacementPlaneFixture();
                fixture.sample=new XRPalmPlacementSample{hand=Handedness.Left,position=cameraPosition+new Vector3(.42f,-.55f,.70f),normal=Vector3.up,head=cameraPosition,open=true};fixture.tracked=true;
                if(planeOnly)
                {
                    detected.available=false;detected.plane=TestPlane(fixture.sample.position+Vector3.up*(.015f-.018f),1);gate.PlanePlacement.Source=detected;
                    float scanStarted=Time.unscaledTime;await Until(()=>Time.unscaledTime-scanStarted>3.2f,"Plane scan wait",6);
                    Check(gate.PlanePlacement.RequiresPlane&&!gate.Placed&&gate.Hold.Elapsed==0,"A capable plane provider with no detected surface cannot confirm an airborne three-second palm hold");
                    Check(gate.StartupGuide.Scanning,"The existing startup guide animates surface search while no plane has been found");
                    detected.available=true;fixture.rightOffset=Vector3.right*.65f;float waitingForContact=Time.unscaledTime;
                    await Until(()=>Time.unscaledTime-waitingForContact>1.1f,"Plane contact wait",4);
                    Check(gate.PlanePlacement.DetectedPlaneCount==1&&!gate.Placed&&gate.Hold.Elapsed==0,"One palm outside the recognized surface cannot start the hold");
                    var feedback=gate.PlanePlacement.GetComponent<XRPlacementPlaneFeedback>();
                    var surfaceMeshes=feedback.VisualRoot.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Detected surface grid").ToArray();var surfaceLines=feedback.VisualRoot.GetComponentsInChildren<LineRenderer>().Where(l=>l.name=="Detected horizontal plane").ToArray();
                    var animationBlock=new MaterialPropertyBlock();surfaceLines[0].GetPropertyBlock(animationBlock);float scanAge=animationBlock.GetFloat("_ScanTime");await Frames(10);surfaceLines[0].GetPropertyBlock(animationBlock);
                    Check(!gate.StartupGuide.Scanning&&animationBlock.GetFloat("_Opacity")>.99f&&animationBlock.GetFloat("_ScanTime")>scanAge,"Detected planes fade in and scan smoothly without restarting on each provider snapshot");
                    Check(surfaceMeshes.Any(m=>m.sharedMesh&&m.sharedMesh.vertexCount>=3)&&surfaceLines.Any(l=>l.enabled&&l.startWidth>=.003f)&&surfaceMeshes.All(m=>!m.GetComponent<Collider>())&&surfaceLines.All(l=>!l.GetComponent<Collider>()),"Plane feedback has an OST-visible boundary and surface grid with no interaction collider");
                    Check(!feedback.VisualRoot.IsChildOf(rig.NativeOrigin.transform)&&surfaceMeshes.All(m=>!m.GetComponent<Renderer>().forceRenderingOff)&&surfaceLines.All(l=>!l.forceRenderingOff),"Plane visuals are outside the hand-visibility hierarchy and remain renderable after hand visibility updates");
                    Check(Resources.Load<Shader>("XRShared/PlacementPlane")?.isSupported==true,"Plane visualization shader is explicitly retained as a runtime resource");
                    var captureRotation=view.transform.rotation;view.transform.rotation=Quaternion.LookRotation(detected.plane.pose.position-view.transform.position,Vector3.up);
                    File.WriteAllText(Path.Combine(output,"plane-render-diagnostics.txt"),"camera="+view.transform.position+" forward="+view.transform.forward+" mask="+view.cullingMask+" plane="+detected.plane.pose.position+" nativeOrigin="+rig.NativeOrigin.transform.localToWorldMatrix+"\n"+string.Join("\n",surfaceMeshes.Select(m=>"mesh="+m.sharedMesh.bounds+" bounds="+m.GetComponent<Renderer>().bounds+" enabled="+m.GetComponent<Renderer>().enabled+" active="+m.gameObject.activeInHierarchy+" shader="+m.GetComponent<Renderer>().sharedMaterial.shader.name+" supported="+m.GetComponent<Renderer>().sharedMaterial.shader.isSupported+" colour="+m.GetComponent<Renderer>().sharedMaterial.color+" point="+view.WorldToViewportPoint(m.GetComponent<Renderer>().bounds.center)))+"\n"+string.Join("\n",ShaderUtil.GetShaderMessages(Resources.Load<Shader>("XRShared/PlacementPlane")).Select(m=>m.message)));
                    CaptureObserver(view,Path.Combine(output,"detected-plane.png"));view.transform.rotation=captureRotation;
                    fixture.rightOffset=Vector3.zero;
                }
                await Until(()=>gate.Hold.Elapsed>=2.5f,"Real-time palm hold did not advance",8);
                if(planeOnly){var feedback=gate.PlanePlacement.GetComponent<XRPlacementPlaneFeedback>();Check(feedback.ContactPlane==detected.plane.id&&feedback.HoldProgress>.8f&&feedback.HoldProgress<1,"Surface contact feedback follows the original continuous three-second hold");}
                Check(!gate.Placed&&boot.session==null&&!boot.xrAssemblyLayout.gameObject.activeInHierarchy,"The real boot path still has no gameplay scene during the final half-second of the hold");
                await Until(()=>gate.Placed&&boot.session&&boot.session.Tabletop&&boot.session.progress!=null,"Three-second confirmation did not initialize the game",12);await Frames(12);session=boot.session;
                var anchor=boot.xrAssemblyLayout.playSpaceAnchor;var forward=Vector3.ProjectOnPlane(cameraRotation*Vector3.forward,Vector3.up).normalized;var expectedSurface=fixture.sample.position-Vector3.up*.018f;if(planeOnly)expectedSurface.y+=.015f;var expected=boot.xrAssemblyLayout.ResolvePalmPlacement(new Pose(expectedSurface,Quaternion.LookRotation(forward))).position;
                Check(Vector3.Distance(anchor.position,expected)<.002f&&Vector3.Dot(anchor.forward,forward)>.999f,"The palm determines tabletop height and position, with scene yaw aligned to the headset rather than the offset palm");
                Check(Vector3.Dot(anchor.up,Vector3.up)>.999f&&Mathf.Approximately(session.Tabletop.Assembly.Scale,session.Tabletop.Layout.assemblyDisplayScale*XRDisplayPolicy.WorkspaceScale),"Placement keeps the scene level and preserves the configured device-specific assembly display scale");
                Check(Vector3.Distance(cameraPosition,view.transform.position)<.001f&&Quaternion.Angle(cameraRotation,view.transform.rotation)<.02f&&Vector3.Distance(originPosition,rig.NativeOrigin.transform.position)<.001f&&Quaternion.Angle(originRotation,rig.NativeOrigin.transform.rotation)<.02f,"Placing the scene never translates or rotates the tracked camera or XR Origin");
                var toolkit=session.Tabletop.Workspace.UI.Toolkit;Check(boot.xrAssemblyLayout.gameObject.activeInHierarchy&&session.Tabletop.Assembly.Active&&toolkit&&toolkit.Surfaces.Any(p=>p.Visible&&p.Document.gameObject.activeInHierarchy),"The complete assembly, miniature and native UI Toolkit initialize after confirmation");
                await Until(()=>!session.Tabletop.SceneTransition.Running,"The original scene reveal did not finish",4);
                var shared=boot.xrAssemblyLayout.GetComponent<XRSharedArenaLayout>();var boardAnchor=shared?shared.BoardFor(0):boot.xrAssemblyLayout.diorama.LaunchPad;
                Check(session.Tabletop.Workspace.Tablet.IsChildOf(anchor)&&toolkit.Surfaces.Where(p=>p.TableAligned).All(p=>Vector3.Dot(p.Transform.right,anchor.right)>.999f)&&Vector3.Distance(session.Tabletop.Board.position,boardAnchor.position)<.001f,"Production UI and the configured miniature launch position follow the placed content anchor");
                if(startupOnly)
                {
                    if(planeOnly)
                    {
                        Check(gate.PlanePlacement.LastUsedPlane&&!gate.PlanePlacement.Scanning&&Mathf.Abs(gate.SurfacePlacement.position.y-expectedSurface.y)<.0001f,"Real startup confirms after three seconds, applies the stable plane height once, then stops scanning");
                        await VerifyPlaneRelocation(session,fixture,detected,Check);
                    }
                    await Until(()=>!gate.StartupGuide.Visible,"The startup coach did not finish dismissing",3);
                    Check(gate.StartupGuide.State==XRStartupGuide.Phase.Hidden&&!gate.GetComponentsInChildren<LineRenderer>().Any(l=>l.enabled&&l.gameObject.activeInHierarchy),"Startup graphics finish fading and the original palm progress ring hides after scene reveal");
                    fixture.tracked=false;await Frames(10);Check(gate.Placed&&boot.Ready&&boot.xrAssemblyLayout.gameObject.activeInHierarchy,"Losing hands after startup does not hide or duplicate the placed scene");
                    Check(report.errors.Count==0,"No runtime errors during hand-free startup, FOV fitting, placement and scene reveal");report.passed=true;return;
                }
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
                Application.logMessageReceived-=capture;WriteReport();busy=false;Write(new Job{id=SessionState.GetString(PalmArmed+".id","menu"),command=planeOnly?"validate-plane-placement":startupOnly?"validate-startup-guide":"validate-palm-entrance"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
