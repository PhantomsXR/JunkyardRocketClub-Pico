#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]
    public static partial class XRTabletopEditor
    {
        public const string Scene="Assets/JunkyardRocketClub/Scenes/XRTabletopWorkshop.unity";
        const string Prefabs="Assets/JunkyardRocketClub/Prefabs/Tabletop";
        const string Starter="Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets";
        const string Armed="JRC.Tabletop.Validation";
        [Serializable]sealed class Report{public bool passed;public string stage,failure,layout;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;static string folder;static bool running;
        static XRTabletopEditor()
        {
            EditorApplication.update+=AdvancePipeline;
            EditorApplication.playModeStateChanged+=p=>
            {
                if(p==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Armed,false)){SessionState.SetBool(Armed,false);EditorApplication.delayCall+=Run;}
                if(p==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.XR.CheckSimulator",false)){SessionState.SetBool("JRC.XR.CheckSimulator",false);EditorApplication.delayCall+=RunSimulatorCheck;}
                if(p==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.XR.RestoreProfile",false))
                {var path=SessionState.GetString("JRC.XR.PreviousProfile","");SessionState.SetBool("JRC.XR.RestoreProfile",false);BuildProfile.SetActiveBuildProfile(string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<BuildProfile>(path));}
                if(p==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Tabletop.Restore",false))
                {EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Tabletop.OldPhone",false));SessionState.SetBool("JRC.Tabletop.Restore",false);}
            };
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Open single player")]
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Open prototype")]
        public static void Open()
        {
            if(EditorApplication.isPlaying)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            PreparePrefabs();EditorSceneManager.OpenScene(Scene);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();boot.tabletopKeyboardPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.6.1/Spatial Keyboard/Prefabs/XRI Spatial Keyboard.prefab");boot.tabletopRigPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/XRHologramOrigin.prefab")??AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/XRTabletopOrigin.prefab");boot.tabletopAvatarPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/XRTabletopAvatar.prefab");EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
        static void PreparePrefabs()
        {
            Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/XRTabletopOrigin.prefab"))
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(Starter+"/Prefabs/XR Origin (XR Rig).prefab");if(!source)throw new InvalidOperationException("Import the installed XRI 3.6.1 Starter Assets first");
                var rig=(GameObject)PrefabUtility.InstantiatePrefab(source);rig.name="XRTabletopOrigin";var locomotion=rig.transform.Find("Locomotion");if(locomotion)locomotion.gameObject.SetActive(false);
                var controller=rig.GetComponent<CharacterController>();if(controller)controller.enabled=false;
                PrefabUtility.SaveAsPrefabAsset(rig,Prefabs+"/XRTabletopOrigin.prefab");UnityEngine.Object.DestroyImmediate(rig);
            }
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/XRTabletopAvatar.prefab"))
            {
                var material=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=new Color(.32f,.65f,.85f)};AssetDatabase.CreateAsset(material,Prefabs+"/Avatar.mat");
                var go=new GameObject("XRTabletopAvatar");var avatar=go.AddComponent<XRTabletopAvatar>();
                Transform Anchor(string name,Vector3 p){var t=new GameObject(name).transform;t.SetParent(go.transform,false);t.localPosition=p;return t;}
                void Shape(Transform parent,PrimitiveType type,Vector3 size){var mesh=GameObject.CreatePrimitive(type);mesh.transform.SetParent(parent,false);mesh.transform.localScale=size;UnityEngine.Object.DestroyImmediate(mesh.GetComponent<Collider>());mesh.GetComponent<Renderer>().sharedMaterial=material;}
                avatar.head=Anchor("Head",Vector3.up*1.6f);Shape(avatar.head,PrimitiveType.Sphere,new Vector3(.19f,.22f,.20f));
                avatar.torso=Anchor("Torso",Vector3.up*1.28f);Shape(avatar.torso,PrimitiveType.Capsule,new Vector3(.28f,.20f,.18f));
                avatar.leftHand=Anchor("Left Hand",new Vector3(-.22f,1.2f,.25f));avatar.rightHand=Anchor("Right Hand",new Vector3(.22f,1.2f,.25f));
                var visual=AssetDatabase.LoadAssetAtPath<GameObject>(Starter+"/Models/UniversalController.fbx");
                foreach(var hand in new[]{avatar.leftHand,avatar.rightHand})
                {if(visual){var model=(GameObject)PrefabUtility.InstantiatePrefab(visual);model.transform.SetParent(hand,false);}else Shape(hand,PrimitiveType.Cube,new Vector3(.06f,.08f,.1f));}
                var tag=Anchor("Name Tag",Vector3.up*1.92f);avatar.nameTag=tag.gameObject.AddComponent<TMPro.TextMeshPro>();avatar.nameTag.fontSize=.23f;avatar.nameTag.alignment=TMPro.TextAlignmentOptions.Center;avatar.nameTag.rectTransform.sizeDelta=new Vector2(.50f,.08f);avatar.nameTag.text="XR PLAYER";
                PrefabUtility.SaveAsPrefabAsset(go,Prefabs+"/XRTabletopAvatar.prefab");UnityEngine.Object.DestroyImmediate(go);
            }
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Build Quest single player APK")]
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Build Quest prototype APK")]
        public static void BuildQuest()
        {
            if(EditorApplication.isPlaying)return;
            Open();if(EditorSceneManager.GetActiveScene().path!=Scene)return;
            var previousProfile=BuildProfile.GetActiveBuildProfile();BuildProfile.SetActiveBuildProfile(QuestProfile());EditorUserBuildSettings.selectedBuildTargetGroup=BuildTargetGroup.Android;
            CoreBuilder.ConfigureXR();Directory.CreateDirectory("Builds/Quest");
            PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel36;
            var diagnostics=new List<string>();Application.LogCallback capture=(m,stack,type)=>{if(type==LogType.Error||type==LogType.Exception)diagnostics.Add(m+"\n"+stack);};
            BuildReport result;Application.logMessageReceived+=capture;
            try{result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},target=BuildTarget.Android,targetGroup=BuildTargetGroup.Android,locationPathName="Builds/Quest/JunkyardRocketClub-XRSolo.apk",extraScriptingDefines=new[]{"JRC_XR"},options=BuildOptions.Development});}
            finally{Application.logMessageReceived-=capture;BuildProfile.SetActiveBuildProfile(previousProfile);}
            File.WriteAllText("Builds/Quest/xr-single-player-build.json",JsonUtility.ToJson(new XRBuildRecord{result=result.summary.result.ToString(),errors=result.summary.totalErrors,bytes=result.summary.totalSize,messages=result.steps.SelectMany(step=>step.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception).Select(m=>m.content).ToArray(),diagnostics=diagnostics.ToArray()},true));
            if(result.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("XR single-player Quest build: "+result.summary.result);
        }
        [Serializable]sealed class XRBuildRecord{public string result;public int errors;public ulong bytes;public string[] messages,diagnostics;}
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Play single player")]
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Play prototype")]
        public static void Play()
        {
            if(EditorApplication.isPlaying)return;
            Open();if(EditorSceneManager.GetActiveScene().path!=Scene)return;
            var previous=BuildProfile.GetActiveBuildProfile();SessionState.SetString("JRC.XR.PreviousProfile",previous?AssetDatabase.GetAssetPath(previous):"");SessionState.SetBool("JRC.XR.RestoreProfile",true);
            BuildProfile.SetActiveBuildProfile(QuestProfile());SessionState.SetBool("JRC.XR.SimulateNext",!UnityEngine.XR.XRSettings.isDeviceActive);EditorApplication.isPlaying=true;
        }
        static BuildProfile QuestProfile()
        {
            const string path="Assets/Settings/Build Profiles/XR Tabletop Quest.asset";
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
            if(!profile)
            {
                if(!AssetDatabase.CopyAsset("Assets/Settings/Build Profiles/Android™.asset",path))throw new InvalidOperationException("Could not copy the installed Android build profile");
                profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(path);profile.name="XR Tabletop Quest";
            }
            profile.overrideGlobalScenes=true;profile.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};profile.scriptingDefines=new[]{"JRC_XR"};var serialized=new SerializedObject(profile);var defines=serialized.FindProperty("m_HasScriptingDefines");if(defines!=null){defines.boolValue=true;serialized.ApplyModifiedPropertiesWithoutUndo();}EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();return profile;
        }

        [MenuItem("Junkyard Rocket Club/XR Tabletop/Validate Quest settings (no build)")]
        public static void ValidateQuestSettings()
        {
            var previous=BuildProfile.GetActiveBuildProfile();var r=new Report{stage="Quest settings"};
            try
            {
                BuildProfile.SetActiveBuildProfile(QuestProfile());EditorUserBuildSettings.selectedBuildTargetGroup=BuildTargetGroup.Android;CoreBuilder.ConfigureXR();
                r.checks.Add("Active profile: "+BuildProfile.GetActiveBuildProfile().name+"; selected group: "+EditorUserBuildSettings.selectedBuildTargetGroup);
                var issues=new List<UnityEngine.XR.OpenXR.Features.OpenXRFeature.ValidationRule>();UnityEditor.XR.OpenXR.OpenXRProjectValidation.GetCurrentValidationIssues(issues,BuildTargetGroup.Android);
                r.errors.AddRange(issues.Where(i=>i.error).Select(i=>i.message));r.checks.Add("Native OpenXR Quest validation completed without an exception");
            }
            catch(Exception e){r.failure=e.ToString();}
            finally
            {
                BuildProfile.SetActiveBuildProfile(previous);r.passed=r.failure==null&&r.errors.Count==0;r.stage="Finished";
                var directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletop/UnityValidation"));Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"quest-settings-validation.json"),JsonUtility.ToJson(r,true));Debug.Log("XR QUEST SETTINGS passed="+r.passed+" "+r.failure);
            }
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Validate single player (no build)")]
        public static void ValidateSolo(){if(EditorApplication.isPlaying||running)return;SessionState.SetBool("JRC.XR.SoloOnly",true);Validate();}
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Validate playable loop (no build)")]
        public static void Validate()
        {
            if(EditorApplication.isPlaying||running)return;
            SessionState.SetBool("JRC.Tabletop.OldPhone",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));Open();
            if(EditorSceneManager.GetActiveScene().path!=Scene)return;
            SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.Tabletop.Restore",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);
            SessionState.SetBool(Armed,true);WorkshopPhonePreview.SetSize(1600,1000);EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static void Save(){if(folder!=null)File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));}
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);Save();}
        static async Task Frames(int n=3){for(int i=0;i<n;i++){int f=Time.frameCount;do{await Task.Yield();}while(f==Time.frameCount);}}
        static async Task Until(Func<bool> test,string text,double seconds=60)
        {double end=EditorApplication.timeSinceStartup+seconds;while(!test()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(text);await Frames(1);}}
        static void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);}
        static async Task Capture(string name)
        {
            await Frames(8);var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);
        }
        static async void Run()
        {
            running=true;report=new Report{stage="Boot"};folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletop/UnityValidation"));Directory.CreateDirectory(folder);Save();
            Application.logMessageReceived+=Log;WorkshopSession s=null;ClubProgress original=null;SavedDesign design=null;float best=0;var peers=new List<HeightLanSession>();string originalJson=null;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Console!=null,"Tabletop boot");s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();await Frames(12);
                var table=s.Tabletop;var club=s.heightWorkshop;original=s.progress;design=s.CaptureDesign();best=s.bestHeight;originalJson=JsonUtility.ToJson(original.data);
                Check(s.rig.NativeOrigin&&s.rig.NativeLeft&&s.rig.NativeRight,"Native XRI origin prefab and controller transforms loaded");
                Check(s.rig.NativeOrigin.GetComponentsInChildren<NearFarInteractor>(true).Length==2&&!s.rig.GetComponentInChildren<WorkshopHand>(),"Native near-far prefab interactors replace custom hand drivers");
                Check(table.AvatarPrefab&&table.AvatarPrefab.GetComponent<XRTabletopAvatar>(),"Native Unity avatar prefab assigned");
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"tabletop-test-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.progress.data.coins=5000;s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames();
                await ValidateSoloWorkspace(s);
                Check(table.Board.localScale==Vector3.one&&s.bottle.transform.localScale==Vector3.one,"Display and source remain unscaled");
                var a=XRTabletopSpace.Map(new Vector3(10,100,20),Vector3.zero,200);
                Check(Vector3.Distance(a,new Vector3(.03f,.30f,.06f))<.00001f,"Uniform metre-to-table mapping");
                Check(XRTabletopSpace.Clip(new Vector3(0,.2f,0),new Vector3(0,2,0),out _,out var end)&&Mathf.Abs(end.y-.6f)<.00001f,"High flight clips at exact boundary");
                Check(!XRTabletopSpace.Clip(new Vector3(2,0,0),new Vector3(2,1,0),out _,out _),"Fully outside segment does not flatten onto boundary");
                club.RemoveCore(PartKind.Fin);await Frames();Check(!s.parts.Any(p=>p.attached&&p.definition.kind==PartKind.Fin),"Spatial picking starts with an empty fin socket");
                await ValidateSpatialAssembly(s);
                var camera=s.rig.view;var cameraPos=camera.transform.position;var cameraRot=camera.transform.rotation;
                Check(!table.RayInput(new Ray(new Vector3(20,20,20),Vector3.up),true,out _),"World panel rejects off-surface ray");
                await Capture("01-assembly");report.stage="Solo flight";Save();
                table.Primary();await Frames();Check(club.Step==HeightStep.Power,"Existing assembly-to-power state transition");
                table.SetFill(.35f);await ValidateSpatialPump(s);Check(club.PreparedPressure>=12,"Native pump strokes charge the production rocket");
                table.Primary();await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Rocket moved to physical launch pad");
                table.Primary();await Until(()=>s.phase==SessionPhase.Countdown,"Actual countdown");s.Vent();await Until(()=>!s.IsTransferring,"Cancel returns rocket");
                Check(s.phase==SessionPhase.Build&&club.Step==HeightStep.Power,"Countdown cancellation restores preparation");
                club.SetPressure(48);table.Primary();await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Second physical mount");table.Primary();await Until(()=>s.phase==SessionPhase.Flying,"Actual solo launch");
                await Frames(30);Check(camera.transform.position==cameraPos&&Quaternion.Angle(camera.transform.rotation,cameraRot)<.001f,"Tabletop never moves or replaces view camera");
                await Capture("02-solo-flight");await Until(()=>s.phase==SessionPhase.Result&&table.Reviewing,"Real solo flight reaches replay",110);
                Check(table.Flights.Count==1&&table.Flights[0].Clip.frames.Count>3,"Solo replay records actual source poses");
                Check(Mathf.Abs(table.Flights[0].Clip.peak-s.LastReport.peak)<.001f,"Tabletop height equals authoritative solo result");
                var physical=s.bottle.transform.position;float score=s.LastReport.peak;table.Seek(table.Duration*.35f);table.FitReplay();table.ToggleDetail();await Frames(5);
                table.Spatial.Root.GetComponentsInChildren<XRSpatialControl>(true).First(c=>c.Caption=="观察旋转").Set(45,true);Check(Mathf.Abs(table.DetailAngle-45)<.1f,"Physical replay rotation handle controls the read-only inspection anchor");
                Check(s.bottle.transform.position==physical&&s.LastReport.peak==score,"Seek, fit and inspection never write back to physics or score");
                await Capture("03-solo-review");await CaptureTablet(s,"03b-solo-result");
                await Until(()=>club.Highlights.Ready,"Original highlight recorder seals",10);club.UI.OpenHighlights();await Frames(12);Check(club.UI.Document.rootVisualElement.Q("highlight-preview")!=null,"Full highlight studio opens on the XR work tablet");
                var previewCamera=UnityEngine.Object.FindObjectsByType<Camera>().First(c=>c.name=="Highlights · clean camera");Check(previewCamera.stereoTargetEye==StereoTargetEyeMask.None&&!previewCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().allowXRRendering,"Highlight camera stays monoscopic when the source rig is XR");
                var highlightRoot=club.UI.Document.rootVisualElement;var inspector=WorkshopSpatialUI.ElementBounds(highlightRoot,highlightRoot.Q("highlight-inspector"));var media=WorkshopSpatialUI.ElementBounds(highlightRoot,highlightRoot.Q(className:"highlight-media"));Check(inspector.width>350&&inspector.height>500&&!inspector.Overlaps(media),"Highlight inspector and media have separate readable regions");Check(camera.transform.position==cameraPos&&Quaternion.Angle(camera.transform.rotation,cameraRot)<.001f,"Highlight preview does not move the XR view");await CaptureTablet(s,"03c-highlight-studio");club.UI.CloseModal();table.Primary();await Until(()=>s.phase==SessionPhase.Build&&!s.IsTransferring,"Retry same real design");await Frames();
                Check(s.bottle&&table.Flights.Count==0&&s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==3,"Retry clears presentation and preserves assembly");
                if(SessionState.GetBool("JRC.XR.SoloOnly",false)){Check(JsonUtility.ToJson(original.data)==originalJson,"Single-player validation preserves the real player progress");return;}
                report.stage="Four real TLS clients";Save();
                await club.Friends.Enter(true,null,"XR 房主",null,HeightMatchMode.HeightChallenge);var net=club.Friends.Network;var invite=new Uri(net.Invite);
                for(int i=0;i<3;i++)
                {
                    var peer=new GameObject("Tabletop TLS peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                    await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"XR 朋友 "+(i+1));await Until(()=>peer.Connected,"Peer connected");await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending,"Peer confirms");
                }
                await Until(()=>net.State.members.Count==4&&net.State.members.Where(p=>p.id!=net.ClientId).All(p=>p.confirmed),"Four authenticated ready members");string room=net.State.roomId;
                await peers[0].SendTabletopPose(new XRTabletopPose{sequence=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,1.6f,0),left=new Vector3(-.2f,1.2f,.3f),right=new Vector3(.2f,1.2f,.3f)});
                await Until(()=>net.TabletopPoses.ContainsKey(peers[0].ClientId),"Authenticated avatar pose relayed over existing TLS");
                Check(table.GetComponent<XRTabletopPresence>().AvatarCount==3,"Remote native avatar prefabs instantiated for three peers");
                Check(!new XRTabletopPose{head=new Vector3(float.NaN,0,0)}.Valid(),"Non-finite avatar poses rejected before transport");
                table.Primary();await Until(()=>club.Friends.Editing&&peers.All(p=>p.State.phase==HeightMatchPhase.Building),"Common build phase");
                for(int i=0;i<peers.Count;i++){var d=HeightMatchRules.Starter(s.shop.catalog);d.fill=.2f+i*.1f;await peers[i].SendCommand("submit",d);await Until(()=>!peers[i].CommandPending,"Real peer submission");Check(peers[i].Failure==null,"Peer design validated "+i);}
                table.Primary();await Until(()=>net.State.phase==HeightMatchPhase.Flying&&table.Flights.Count==4,"Four real simulated tabletop flights",120);
                Check(net.Replays.Count==4&&table.Flights.All(f=>ReferenceEquals(f.Clip,net.Replays[f.Id])),"Tabletop consumes exact authoritative network clips");
                float expectedRange=Mathf.Max(XRTabletopSpace.DefaultRange,Mathf.Ceil(net.Replays.Values.Max(c=>c.peak)*1.1f/50)*50);
                Check(table.Range==expectedRange,"All competitors share deterministic fixed scale during flight");Check(camera.enabled&&camera.transform.position==cameraPos,"Network spectator does not override XR view");
                Check(!UnityEngine.Object.FindObjectsByType<Camera>().Any(c=>c.name=="Friend spectator camera"),"No secondary spectator camera in tabletop mode");await Capture("04-four-player-flight");
                await Until(()=>net.State.phase==HeightMatchPhase.Complete&&table.Reviewing,"Authoritative four-player result",120);
                Check(table.Flights.All(f=>net.State.members.Any(p=>HeightMatchModes.ReplayKey(net.State,p)==f.Id&&Mathf.Abs(p.roundScore*.1f-f.Clip.peak)<=.051f)),"Displayed heights agree with quantized multiplayer scores");
                table.Seek(table.Duration*.5f);await Frames();
                var panel=table.Console.Document.rootVisualElement;var buttons=panel.Query<Button>().ToList().Where(HeightWorkshopUI.Visible).ToArray();
                var frame=new Rect(Vector2.zero,panel.layout.size);
                report.layout="panel="+frame+"\n"+string.Join("\n",buttons.Select(b=>b.name+" "+WorkshopSpatialUI.ElementBounds(panel,b)));Save();await Capture("05-four-player-review");
                Check(buttons.All(b=>{var bounds=WorkshopSpatialUI.ElementBounds(panel,b);return frame.Contains(bounds.min)&&frame.Contains(bounds.max-Vector2.one);}),"Every replay control stays inside its spatial panel");
                Check(!buttons.Any(b=>buttons.Any(other=>other!=b&&WorkshopSpatialUI.ElementBounds(panel,b).Overlaps(WorkshopSpatialUI.ElementBounds(panel,other)))),"Replay, inspection and primary controls do not overlap");
                await Capture("05-four-player-review");
                foreach(var peer in peers){await Until(()=>peer.State.phase==HeightMatchPhase.Complete,"Peer sees result");await peer.SendCommand("return-room");await Until(()=>!peer.CommandPending,"Peer returns");}
                table.Primary();await Until(()=>net.State.phase==HeightMatchPhase.Lobby,"Same room reopened");await Frames();
                Check(net.State.roomId==room&&net.State.members.Count==4&&table.Flights.Count==0,"Return preserves four seats and clears old trajectories");
                Check(JsonUtility.ToJson(original.data)==originalJson,"Existing prototype player progress preserved by validation");await Capture("06-return-room");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(s){s.heightWorkshop.Friends.Leave();if(original!=null){s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=original;s.bestHeight=best;s.heightWorkshop.Back();if(design?.saved==true)s.RestoreDesign(design);s.ResetDesignHistory();}}
                foreach(var peer in peers){peer.Dispose();UnityEngine.Object.Destroy(peer.gameObject);}Application.logMessageReceived-=Log;
                SessionState.SetBool("JRC.XR.SoloOnly",false);report.passed=report.failure==null&&report.errors.Count==0;report.stage="Finished";Save();running=false;CompletePipelineStage("loop",report.passed);Debug.Log("XR TABLETOP passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
