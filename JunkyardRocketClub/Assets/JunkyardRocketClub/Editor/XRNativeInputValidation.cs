#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string NativeInputArmed="JRC.XR.NativeInputValidation";
        [InitializeOnLoadMethod]static void RegisterNativeInputValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(NativeInputArmed,false)){SessionState.SetBool(NativeInputArmed,false);EditorApplication.delayCall+=RunNativeInputValidation;}};}
        static void ValidateNativeInput(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before native cold-start validation.");
            SessionState.SetString(NativeInputArmed+".id",id);SessionState.SetBool(NativeInputArmed,true);
            SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);busy=true;EditorApplication.isPlaying=true;
        }
        static async void RunNativeInputValidation()
        {
            var report=new CameraReport();WorkshopSession s=null;ClubProgress original=null;string originalData=null,save=null;bool existed=false;
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityNativeInput"));Directory.CreateDirectory(output);Directory.CreateDirectory(MobileOutput);
            void Save()=>File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);Save();}
            Application.LogCallback log=(m,st,t)=>{if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)report.errors.Add(m);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial?.Materials!=null,"Native workshop did not boot",12);await Frames(12);
                s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var rig=s.rig;var policy=rig.NativePresentation;var ui=s.heightWorkshop.UI;var bench=s.Tabletop.Spatial;
                original=s.progress;originalData=JsonUtility.ToJson(original.data);existed=File.Exists(original.SavePath);if(existed)save=File.ReadAllText(original.SavePath);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"native-input-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();ui.CancelSelection();ui.ChooseCategory(PartKind.Bottle);await Frames(8);
                var stand=s.GetComponent<WorkshopLaunchStand>();Check(stand&&stand.Surfaces.Length>0&&stand.Surfaces.OfType<MeshCollider>().All(c=>c.sharedMesh&&c.sharedMesh.isReadable),"Launch cradle meshes remain CPU-readable for runtime collider cooking in a Quest player");
                Check(!rig.Simulated&&!UnityEngine.InputSystem.InputSystem.devices.Any(d=>d.GetType().Name.StartsWith("XRSimulated")),"Normal native boot runs without the simulator and without simulation shortcuts");
                var modality=rig.NativeOrigin.GetComponent<XRInputModalityManager>();if(modality)modality.enabled=false;
                rig.NativeLeftHand.gameObject.SetActive(true);rig.NativeRightHand.gameObject.SetActive(false);if(rig.NativeLeft)rig.NativeLeft.gameObject.SetActive(false);if(rig.NativeRight)rig.NativeRight.gameObject.SetActive(false);
                var source=new TrackingFixture{state=new XRLocalTrackingState{focused=true}};policy.TrackingSource=source;policy.RefreshNow();await Frames(5);
                var native=rig.NativeLeftHand.GetComponentsInChildren<XRBaseInteractor>(true);var near=native.OfType<NearFarInteractor>().First();var poke=native.OfType<XRPokeInteractor>().First();
                File.WriteAllLines(Path.Combine(output,"native-interactors.txt"),native.Select(i=>i.GetType().Name+" enabled="+i.enabled+" active="+i.gameObject.activeInHierarchy+" layers="+i.interactionLayers.value+" manager="+i.interactionManager));
                Check(native.All(i=>!i.enabled),"Actual prefab interactors are disabled before the first tracked hand arrives");
                source.state=new XRLocalTrackingState{focused=true,leftHand=true};policy.RefreshNow();await Frames(5);
                Check(near.isActiveAndEnabled&&poke.isActiveAndEnabled,"First valid hand tracking restores the authored native NearFar and Poke components after cold boot");
                Check(!near.enableFarCasting&&near.enableNearCasting,"Tracking recovery keeps near casting enabled and far casting forbidden");
                Check(rig.IsInteractorTracked(near.transform)&&rig.IsInteractorTracked(poke.transform),"Native rig sources pass tracking guards without desktop or isolated-interactor bypasses");
                foreach(var driver in rig.NativeLeftHand.GetComponentsInChildren<TrackedPoseDriver>(true))driver.enabled=false;
                // Inject poses and pinch input into the existing prefab components.
                // No replacement Direct/Poke interactor and no manual selection APIs.
                near.selectInput.inputSourceMode=XRInputButtonReader.InputSourceMode.ManualValue;near.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;near.selectInput.QueueManualState(false,0);
                var definition=s.shop.catalog.First(d=>d.id=="B01");Check(bench.Materials.Dispense(definition),"Real catalogue material is available for the native input test");await Frames(8);var token=bench.Materials.Tokens.Single();var hit=token.GetComponent<BoxCollider>();
                void MoveNear(Vector3 at){rig.NativeLeftHand.position+=at-near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();}
                MoveNear(hit.bounds.center+Vector3.up*.40f);await Frames(8);near.selectInput.QueueManualState(true,1);await Frames(5);
                Check(!token.Grab.isSelected,"A native pinch outside near reach cannot acquire the material");near.selectInput.QueueManualState(false,0);await Frames(5);
                MoveNear(hit.bounds.center);await Frames(12);
                File.AppendAllLines(Path.Combine(output,"native-interactors.txt"),new[]{"Near cast origin="+near.nearInteractionCaster.effectiveCastOrigin.position+" token="+hit.bounds+" hovered="+string.Join(",",near.interactablesHovered.Select(i=>i.transform.name))+" tracked="+rig.IsInteractorTracked(near.transform)});
                Check(near.interactablesHovered.Contains(token.Grab),"The actual native hand caster discovers the real material collider");
                near.selectInput.QueueManualState(true,1);await Until(()=>token.Grab.interactorsSelecting.Contains(near),"Native pinch did not select the material",6);
                Check(bench.Held==token,"The authored native NearFar interactor grabs a real material through its own input pipeline");
                source.state=new XRLocalTrackingState{focused=true};policy.RefreshNow();near.selectInput.QueueManualState(false,0);await Frames(16);
                Check(!near.enabled&&!token.Grab.isSelected&&!bench.Held&&!s.bottle,"Tracking loss cancels a native grab without installing a part at a stale pose");
                source.state=new XRLocalTrackingState{focused=true,leftHand=true};policy.RefreshNow();await Frames(8);MoveNear(hit.bounds.center);await Frames(8);
                Check(near.isActiveAndEnabled&&near.interactablesHovered.Contains(token.Grab),"The same native hand can interact again after tracking returns");
                bench.Materials.Clear();ui.CancelSelection();await Frames(8);CaptureMobile(s,"19-native-prefab-input");
                var point=ui.ButtonWorldPoint("category-menu");var normal=ui.Document.transform.forward;var trace=new List<string>();var root=ui.Document.rootVisualElement;root.RegisterCallback<PointerDownEvent>(e=>trace.Add("DOWN "+((VisualElement)e.target).name+" "+e.localPosition+" "+Time.frameCount),TrickleDown.TrickleDown);root.RegisterCallback<PointerUpEvent>(e=>trace.Add("UP "+((VisualElement)e.target).name+" "+e.localPosition+" "+Time.frameCount),TrickleDown.TrickleDown);root.RegisterCallback<ClickEvent>(e=>trace.Add("CLICK "+((VisualElement)e.target).name+" "+Time.frameCount),TrickleDown.TrickleDown);float peak=0;bool everOpen=false;
                void MoveTip(Vector3 at){rig.NativeLeftHand.position+=at-poke.GetAttachTransform(null).position;Physics.SyncTransforms();}
                MoveTip(point-normal*.08f);await Frames(8);
                for(int i=0;i<=18;i++){MoveTip(point+normal*Mathf.Lerp(-.06f,-.001f,i/18f));await Frames(2);peak=Mathf.Max(peak,ui.Document.GetComponent<XRAnchoredUIPokeFilter>().pokeStateData.Value.interactionStrength);everOpen|=ui.MobileCategoryOpen;}
                for(int i=0;i<=18;i++){MoveTip(point+normal*Mathf.Lerp(-.001f,-.08f,i/18f));await Frames(2);}
                File.WriteAllText(Path.Combine(output,"category-poke-trace.txt"),"focused="+Application.isFocused+" peak="+peak+" everOpen="+everOpen+" finalOpen="+ui.MobileCategoryOpen+"\n"+string.Join("\n",trace));
                Check(ui.MobileCategoryOpen,"The actual native hand Poke interactor activates the production material UI");
                ui.CloseMobileCategories();source.state=new XRLocalTrackingState{focused=false,leftHand=true};policy.RefreshNow();await Frames(5);
                Check(!near.enabled&&!poke.enabled&&!rig.IsInteractorTracked(near.transform),"Focus loss blocks real native hand input despite cached tracking flags");
                source.state=new XRLocalTrackingState{focused=true,leftHand=true};policy.RefreshNow();await Frames(5);
                Check(near.isActiveAndEnabled&&poke.isActiveAndEnabled&&!near.enableFarCasting,"Focus recovery restores native near interaction without enabling far rays");
                await VerifyXRUIOverlappingEntry(s,Check);
                await VerifyXRUIResponse(s,Check);
                Check(report.errors.Count==0,"No runtime errors in native cold boot, hand grabbing, UI poke, tracking loss and recovery");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(s&&original!=null){s.progress=original;original.data=JsonUtility.FromJson<ClubSave>(originalData);if(existed)File.WriteAllText(original.SavePath,save);else if(File.Exists(original.SavePath))File.Delete(original.SavePath);}
                Application.logMessageReceived-=log;Save();busy=false;Write(new Job{id=SessionState.GetString(NativeInputArmed+".id","menu"),command="validate-native-input"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
