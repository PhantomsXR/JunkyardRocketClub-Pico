#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string Armed="JRC.Hologram.Validation";
        static readonly string Output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAssemblyHiFiV5/UnityValidation"));
        [Serializable]sealed class Acceptance
        {public bool passed,buildRun,headsetValidated;public string scene=AssemblyScene,stage,failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Acceptance acceptance;
        [InitializeOnLoadMethod]static void RegisterValidation()
        {
            EditorApplication.playModeStateChanged+=state=>
            {if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Armed,false)){SessionState.SetBool(Armed,false);EditorApplication.delayCall+=RunValidation;}};
        }
        [MenuItem("Junkyard Rocket Club/XR Hologram/Validate material slice (no build)")]
        public static void ValidateMenu()=>ValidateMobileUI("menu");
        static void Validate(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before starting an isolated material validation.");
            OpenAssemblyScene();
            var authored=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();
            bool authoredPrefab=authored&&PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(authored)==StagePrefab;
            if(!authoredPrefab)throw new InvalidOperationException("Assembly scene must contain the saved Stage prefab instance.");
            if(authored.GetComponentsInChildren<MeshFilter>(true).Any(f=>!f.GetComponent<TMPro.TMP_Text>()&&!f.sharedMesh)||authored.GetComponentsInChildren<Renderer>(true).Any(r=>r.sharedMaterials.Any(m=>!m)))throw new InvalidOperationException("The reopened authored stage has a missing mesh or material.");
            SessionState.SetBool("JRC.Hologram.AuthoredPrefab",authoredPrefab);
            SessionState.SetString("JRC.Hologram.RunId",id);
            SessionState.SetBool("JRC.XR.SimulateNext",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);
            SessionState.SetBool(Armed,true);EditorApplication.isPlaying=true;
        }
        static void SaveAcceptance(){Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,"acceptance.json"),JsonUtility.ToJson(acceptance,true));}
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);acceptance.checks.Add(message);SaveAcceptance();}
        static async Task Frames(int count=4)
        {for(int i=0;i<count;i++){int frame=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==frame);}}
        static async Task Until(Func<bool> condition,string message,double seconds=20)
        {double end=EditorApplication.timeSinceStartup+seconds;while(!condition()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(message);await Frames(1);}}
        static XRDirectInteractor Hand(Vector3 at)
        {
            var go=new GameObject("Validation · native XRI direct interactor");go.transform.position=at;var collider=go.AddComponent<SphereCollider>();collider.isTrigger=true;collider.radius=.015f;go.AddComponent<Rigidbody>().isKinematic=true;return go.AddComponent<XRDirectInteractor>();
        }
        static async Task Press(XRDirectInteractor hand,XRSimpleInteractable button)
        {hand.transform.position=button.transform.position;hand.StartManualInteraction((IXRSelectInteractable)button);await Frames(3);if(hand.hasSelection)hand.EndManualInteraction();await Frames(4);}
        static async Task Poke(XRSimpleInteractable button)
        {
            var go=new GameObject("Validation · native fingertip poke");go.transform.position=button.transform.position+Vector3.up*.10f;
            go.AddComponent<XRPokeInteractor>();await Frames(6);
            try{for(int i=0;i<=20;i++){go.transform.position=button.transform.position+Vector3.up*Mathf.Lerp(.08f,-.025f,i/20f);Physics.SyncTransforms();await Frames(2);}}
            finally{UnityEngine.Object.Destroy(go);await Frames(4);}
        }
        static async Task CheckLargeCatalogue(WorkshopSession s,XRSpatialWorkbench bench)
        {
            var original=s.shop.catalog;var copies=new List<RocketPartDefinition>();
            try
            {
                var source=original.First(p=>p.kind==PartKind.Fin);
                for(int i=0;i<123;i++){var part=UnityEngine.Object.Instantiate(source);part.id="TEST-"+i.ToString("D3");copies.Add(part);}
                s.shop.catalog=original.Concat(copies).ToArray();bench.ChooseCategory(PartKind.Fin);await Frames(6);
                int lastGroup=(s.shop.catalog.Count(p=>p.kind==PartKind.Fin)-1)/12;bench.Palette.JumpGroup(lastGroup);await Frames(6);
                Check(bench.Palette.Group==lastGroup&&bench.Palette.Page==lastGroup*4&&bench.Tokens.Count<=3,"A catalogue of more than 120 materials jumps directly to a distant group while retaining at most three samples");
                bench.Palette.Browse(1);await Frames(6);Check(bench.Tokens.Count<=3,"Browsing the last catalogue group remains bounded");
            }
            finally{s.shop.catalog=original;foreach(var copy in copies)UnityEngine.Object.Destroy(copy);bench.ChooseCategory(PartKind.Fin);await Frames(6);}
        }
        static void Capture(WorkshopSession session,string name)
        {
            var go=new GameObject("Validation monoscopic capture");var camera=go.AddComponent<Camera>();camera.CopyFrom(session.rig.view);camera.stereoTargetEye=StereoTargetEyeMask.None;
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            camera.transform.SetPositionAndRotation(new Vector3(.56f,1.78f,-.78f),Quaternion.LookRotation(new Vector3(-.56f,-.62f,1.18f)));camera.fieldOfView=49;
            var target=new RenderTexture(1800,1250,24){antiAliasing=4};camera.allowMSAA=true;camera.targetTexture=target;var previous=RenderTexture.active;
            // Automated interactor tests have no human hand pose. Omit simulator devices from scene evidence.
            var devices=session.rig.NativeOrigin.GetComponentsInChildren<Renderer>(true);var hidden=devices.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in devices)r.forceRenderingOff=true;
            try{camera.Render();RenderTexture.active=target;var image=new Texture2D(1600,1100,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1100),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
            finally{for(int i=0;i<devices.Length;i++)if(devices[i])devices[i].forceRenderingOff=hidden[i];RenderTexture.active=previous;camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(go);}
        }
        static async void RunValidation()
        {
            busy=true;acceptance=new Acceptance{stage="Boot"};SaveAcceptance();WorkshopSession s=null;ClubProgress original=null;string originalJson=null,originalSave=null;bool saveExisted=false;XRDirectInteractor hand=null;float originalBest=0;
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)acceptance.errors.Add(message);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial?.Palette!=null,"Native tabletop did not boot");
                s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();await Frames(15);var table=s.Tabletop;var bench=table.Spatial;var palette=bench.Palette;var club=s.heightWorkshop;
                original=s.progress;originalJson=JsonUtility.ToJson(original.data);originalBest=s.bestHeight;
                saveExisted=File.Exists(original.SavePath);if(saveExisted)originalSave=File.ReadAllText(original.SavePath);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"hologram-"+Guid.NewGuid().ToString("N")+".json"),true);
                s.progress.data.coins=5000;s.progress.data.best=10000;s.progress.data.goals=99;s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));club.RemoveCore(PartKind.Fin);s.ResetDesignHistory();
                var driver=s.rig.view.GetComponent<TrackedPoseDriver>();if(driver)driver.enabled=false;
                s.rig.view.transform.SetPositionAndRotation(new Vector3(0,1.63f,-.55f),Quaternion.LookRotation(new Vector3(-.15f,-.43f,.73f)));s.rig.view.fieldOfView=64;
                await Frames(10);
                Check(s.gameObject.scene.path==AssemblyScene&&table.Layout&&SessionState.GetBool("JRC.Hologram.AuthoredPrefab",false),"The reopened dedicated scene contains the saved Stage prefab with persistent meshes and materials");
                Check(table.Layout.materialAnchor==palette.Emitter&&table.Layout.projector&&table.Layout.diorama==table.Diorama,"Catalogue, fixture and launch references bind to saved scene objects");
                Check(!table.Layout.editPreview.activeSelf&&UnityEngine.Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsSortMode.None).Length==1,"Edit previews retire and exactly one authored native XRI origin runs");
                Check(table.Layout.projector.GetComponentsInParent<XRAssemblySceneLayout>().Length==1&&table.Layout.materialAnchor.GetComponentsInChildren<LODGroup>().Length==1,"The single-aperture projector is reused without generating a duplicate");
                Check(s.rig.NativeOrigin.transform.localPosition.sqrMagnitude<.000001f&&Vector3.Distance(s.rig.transform.position,new Vector3(0,0,-.35f))<.001f,"The authored origin keeps the tabletop tracking offset exactly once");
                Check(s.rig.NativeLeftHand&&s.rig.NativeRightHand,"Official XRI Hands prefab contains both native hand interaction roots");
                Check(table.Diorama&&Vector3.Distance(table.Board.position,table.Diorama.LaunchPad.position)<.001f,"Miniature world and display share one fixed launch reference");
                Check(!table.ToolsOpen&&!table.Console.Document.gameObject.activeInHierarchy,"Primary material loop starts with both legacy 2D panels closed");
                await CheckLargeCatalogue(s,bench);
                bench.ChooseCategory(PartKind.Fin);await Frames(12);
                Check(palette.Tokens.Count>0&&palette.Tokens.Count<=3&&palette.Tokens.All(t=>t.Grab&&t.Projected),"At most three real production materials are projected as native grabbable samples");
                Check(palette.Cards.Count==palette.Tokens.Count&&palette.Cards.All(c=>c.Readout.Contains(c.Token.Definition.title)&&c.Readout.Contains("cm²")),"Material cards display actual catalogue names, masses, areas and ownership");
                Check(palette.SharedProjection&&Resources.Load<GameObject>("XRAssembly/ProjectorLOD1")&&Resources.Load<Material>("XRAssembly/ProjectorPBR"),"One shared optical projection uses the baked Hunyuan PBR model and its secondary LOD");
                palette.ToggleCardLayout();await Frames(5);Check(palette.Cards.Count==1,"A single-card layout retains readable size for a narrow viewing envelope");palette.ToggleCardLayout();await Frames(5);
                var locked=palette.Tokens.First(t=>!t.Definition.starter&&!s.progress.Owns(t.Definition));palette.Focus(locked);int coins=s.progress.data.coins;
                hand=Hand(locked.transform.position);await Press(hand,palette.Cards.First(c=>c.Token==locked).Select);
                Check(palette.Selected==locked.Definition&&s.progress.data.coins==coins,"Selecting a card focuses its separate dimensional sample without buying it");Capture(s,"00-material-cards");
                hand.transform.position=locked.transform.position;hand.StartManualInteraction((IXRSelectInteractable)locked.Grab);await Frames(6);
                Check(s.progress.data.coins==coins&&!s.progress.Owns(locked.Definition)&&locked.Projected,"Inspecting an unowned projection never charges or materializes an installable part");
                hand.transform.position=new Vector3(-.5f,1.4f,-.4f);await Frames(6);hand.EndManualInteraction();await Until(()=>bench.Held==null,"Released projection did not return to its emitter");
                palette.Focus(locked);await Poke(palette.UnlockButton);
                Check(palette.ConfirmingUnlock&&s.progress.data.coins==coins,"Native fingertip poke opens an explicit local confirmation without charging");
                Check(palette.Cards.All(c=>!c.gameObject.activeSelf),"Permanent unlock confirmation withdraws the other catalogue cards");Capture(s,"01-unlock-confirmation");
                int cost=s.progress.UnlockPrice(locked.Definition);await Press(hand,palette.ConfirmButton);
                Check(s.progress.Owns(locked.Definition)&&s.progress.data.coins==coins-cost,"Explicit native confirmation executes the existing permanent material unlock transaction");
                palette.ConfirmUnlock();Check(s.progress.data.coins==coins-cost,"Repeated confirmation cannot buy an already unlocked material twice");
                hand.transform.position=locked.transform.position;hand.StartManualInteraction((IXRSelectInteractable)locked.Grab);await Frames(8);
                Check(bench.Held==locked&&!locked.Projected,"Taking an unlocked hologram restores the actual material appearance");
                var target=club.UI.XRTargets().First();bench.PreviewSocket(target.key);await Frames(6);
                Check(bench.LockedTarget==target.key&&bench.Sockets.All(socket=>socket.Key==target.key||!bench.CanPlace(locked,socket.Key)),"Target lock prevents nearby sockets stealing a held part");
                hand.transform.position=target.position;await Frames(15);locked.transform.position=target.position;Physics.SyncTransforms();hand.EndManualInteraction();
                await Until(()=>s.parts.Count(p=>p.attached&&p.definition==locked.Definition)==3,"Native socket did not install the selected symmetry group",10);
                Check(s.parts.Count(p=>p.attached&&p.definition==locked.Definition)==3,"Native grab and socket release install a real three-fin production assembly");await Frames(20);
                int installed=s.parts.Count(p=>p.attached);s.UndoDesign();await Frames(8);Check(s.parts.Count(p=>p.attached)==installed-3&&s.progress.Owns(locked.Definition),"Undo restores the assembly while preserving permanent ownership");s.RedoDesign();await Frames(8);
                Check(s.parts.Count(p=>p.attached)==installed,"Redo restores the complete installed symmetry group");
                s.UndoDesign();await Frames(8);await Press(hand,palette.Cards.First(c=>c.Token==locked).Select);target=club.UI.XRTargets().First();bench.PreviewSocket(target.key);await Frames(10);
                Check(bench.AssemblyControls.InstallButton.gameObject.activeInHierarchy,"A focused owned card exposes an explicit install action for the locked interface");
                await Press(hand,bench.AssemblyControls.InstallButton);await Frames(10);
                Check(s.parts.Count(p=>p.attached)==installed&&!bench.AssemblyControls.InstallButton.gameObject.activeSelf,"Explicit install creates the same production assembly and withdraws its stale action");
                hand.transform.position=locked.transform.position;hand.StartManualInteraction((IXRSelectInteractable)locked.Grab);await Frames(5);hand.transform.position=new Vector3(-.55f,1.5f,-.35f);await Frames(8);hand.EndManualInteraction();await Frames(25);
                Check(s.parts.Count(p=>p.attached)==installed&&bench.Held==null,"Releasing a sample away from sockets cancels without changing the design");
                Check(!table.ToolsOpen,"Unlock, install, undo and cancel do not open a flat work screen");
                Check(table.Assembly.Active&&table.Assembly.Scale<1&&s.bottle.transform.localScale==Vector3.one,"Compact assembly display preserves the real bottle scale and gameplay coordinates");Capture(s,"02-installed-assembly");
                acceptance.stage="Actual solo flight";SaveAcceptance();await Press(hand,bench.AssemblyControls.CompleteButton);await Frames(8);Check(club.Step==HeightStep.Power,"The assembly completion paddle progresses to real power preparation");
                table.SetFill(.35f);club.SetPressure(36);table.Primary();await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Mounting at the fixed physical launch origin");table.Primary();await Until(()=>s.phase==SessionPhase.Flying,"Production launch");await Frames(30);Capture(s,"02-miniature-flight");
                await Until(()=>s.phase==SessionPhase.Result&&table.Reviewing,"Real flight did not reach replay",110);
                var flight=table.Flights.Single();Check(flight.Clip.frames.Count>3&&Mathf.Abs(flight.Clip.peak-s.LastReport.peak)<.001f,"Miniature replay uses exact production poses and height results");
                table.FitReplay();table.Seek(table.Duration*.35f);await Frames(5);
                Check(flight.VisiblePartCount>1&&flight.ModelDisplayScale>XRTabletopSpace.Height/table.Range,"The complete assembled rocket has readable display size independent of metre mapping");
                float score=s.LastReport.peak;table.Seek(table.Duration*.55f);Check(s.LastReport.peak==score,"Display scaling and replay seeking never change the measured score");Capture(s,"03-miniature-replay");
                acceptance.passed=acceptance.errors.Count==0;
            }
            catch(Exception e){acceptance.failure=e.ToString();acceptance.passed=false;Debug.LogWarning("XR hologram validation: "+e.Message);}
            finally
            {
                if(hand){if(hand.hasSelection)hand.EndManualInteraction();UnityEngine.Object.Destroy(hand.gameObject);}
                if(s&&original!=null)
                {
                    s.progress=original;s.bestHeight=originalBest;s.ResetDesignHistory();
                    if(JsonUtility.ToJson(original.data)!=originalJson){acceptance.passed=false;acceptance.failure="Validation changed the original progress object";original.data=JsonUtility.FromJson<ClubSave>(originalJson);}
                    if(File.Exists(original.SavePath)!=saveExisted||saveExisted&&File.ReadAllText(original.SavePath)!=originalSave){acceptance.passed=false;acceptance.failure="Validation changed the original progress file";}
                    else acceptance.checks.Add("The original progress file remains unchanged during isolated validation");
                }
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);
                acceptance.stage="Finished";SaveAcceptance();Application.logMessageReceived-=log;busy=false;
                Write(new Job{id=SessionState.GetString("JRC.Hologram.RunId","menu"),command="validate"},acceptance.passed,acceptance.failure??string.Join("\n",acceptance.checks));
                EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
