#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        internal const string FreePlayKey="JRC.XR.FreePlay";
        static readonly string[] FreePlayValidationFlags={
            "JRC.XR.WorkshopPolishOnly","JRC.XR.VoiceContinuityOnly","JRC.XR.WeatherOnly","JRC.XR.ViewFitOnly","JRC.XR.AudioVisualOnly","JRC.XR.RoomEntryPerformanceOnly","JRC.XR.AvatarScenePolishOnly","JRC.XR.RoomPresencePolishOnly","JRC.XR.FlightMotionOnly","JRC.XR.ExperienceFeedbackOnly","JRC.XR.RoomLaunchOnly","JRC.XR.RoomModesOnly",
            "JRC.XR.ToolkitMigrationValidation","JRC.XR.AvatarsOnly","JRC.XR.WorkbenchCorrections","JRC.XR.TraceGestureFixture","JRC.Hologram.Validation","JRC.Hologram.FinishPrepare","JRC.Tabletop.Validation","JRC.Tabletop.Restore",
            "JRC.XR.DedicatedUIValidation","JRC.XR.HandReferenceValidation","JRC.XR.CameraOwnershipValidation",
            "JRC.XR.PalmEntranceValidation","JRC.XR.NativeInputValidation","JRC.XR.TextFocusValidation",
            "JRC.XR.MobileMaterialValidation","JRC.XR.UIResponseProfile","JRC.XR.CheckSimulator",
            "JRC.XR.SpatialGlassValidation","JRC.XR.PaletteValidation","JRC.XR.RadialUIValidation",
            "JRC.XR.ParkSizeValidation","JRC.XR.ParkMotionCapture","JRC.XR.LaunchParkValidation","JRC.XR.SpatialControlsValidation","JRC.XR.RadialLayoutOnly","JRC.XR.DetachOnly","JRC.XR.UsabilityOnly","JRC.XR.CountdownOnly","JRC.XR.WorkshopUsabilityValidation","JRC.XR.IsolatedNearValidation","JRC.XR.PalmFixtureNext",
            "JRC.TutorialFixtureBoot","JRC.WaterRocketHelpFixtureBoot","JRC.XR.InteractionFixesValidation","JRC.XR.AdaptiveTabletopValidation"
        };
        internal static bool StartFreePlay(bool simulator)
        {
            if(busy)throw new InvalidOperationException("Wait for the current validation to finish before starting free play.");
            if(EditorApplication.isPlaying)return SessionState.GetBool(FreePlayKey,false);
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(AssemblyScene)||!AssetDatabase.LoadAssetAtPath<GameObject>(RigPath))
                throw new InvalidOperationException("The authored XR assembly scene and native rig must exist before free play.");
            if(EditorSceneManager.GetActiveScene().path!=AssemblyScene)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return false;
                EditorSceneManager.OpenScene(AssemblyScene);
            }
            foreach(var flag in FreePlayValidationFlags)SessionState.SetBool(flag,false);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);
            SessionState.SetBool(FreePlayKey,true);SessionState.SetBool("JRC.XR.SimulateNext",simulator);
            XRFreePlayWindow.Open();EditorApplication.isPlaying=true;return true;
        }
        [Serializable]sealed class FreePlayStatus
        {public bool playing,freePlay,simulator,placed,ready,pointAndClick,validationArmed;public string scene,deviceMode,mainCamera;public int simulatorCount,farInteractors,pokeInteractors,uiSurfaces;public Vector3 headPosition;}
        static void WriteFreePlayStatus(Job job)
        {
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();var sim=XRInteractionSimulator.instance;
            var status=new FreePlayStatus{playing=EditorApplication.isPlaying,freePlay=SessionState.GetBool(FreePlayKey,false),simulator=sim,
                scene=EditorSceneManager.GetActiveScene().path,placed=boot&&boot.SceneEntrance&&boot.SceneEntrance.Placed,ready=boot&&boot.Ready,uiSurfaces=boot&&boot.session&&boot.session.Tabletop?boot.session.Tabletop.Workspace.UI.Toolkit.Surfaces.Count:0,mainCamera=Camera.main?Camera.main.name:"none",headPosition=Camera.main?Camera.main.transform.position:Vector3.zero,
                simulatorCount=UnityEngine.Object.FindObjectsByType<XRInteractionSimulator>().Length,pointAndClick=sim&&sim.usePointAndClick,
                validationArmed=FreePlayValidationFlags.Any(f=>SessionState.GetBool(f,false)),deviceMode=sim?sim.currentState.deviceMode.ToString():"Native tracking",
                farInteractors=UnityEngine.Object.FindObjectsByType<NearFarInteractor>().Count(i=>i.enableFarCasting),
                pokeInteractors=UnityEngine.Object.FindObjectsByType<XRPokeInteractor>().Length};
            Write(job,true,JsonUtility.ToJson(status,true));
        }
    }

    [InitializeOnLoad]
    public sealed class XRFreePlayWindow:EditorWindow
    {
        static XRFreePlayWindow window;static bool wasPlaced;Vector2 scroll;
        static void TickPlacement()
        {
            if(!EditorApplication.isPlaying||!SessionState.GetBool(XRHologramEditor.FreePlayKey,false))return;
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();if(!boot||!XRInteractionSimulator.instance||boot.GetComponent<XRFreePlayEntrance>())return;var placement=boot.gameObject.AddComponent<XRFreePlayEntrance>();if(placement)placement.Setup(boot);
        }
        static XRFreePlayWindow()
        {
            EditorApplication.update+=()=>{TickPlacement();if(window&&EditorApplication.isPlaying)window.Repaint();};
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(XRHologramEditor.FreePlayKey,false))
                {wasPlaced=false;EditorApplication.delayCall+=FocusGame;}
                if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(XRHologramEditor.FreePlayKey,false);}
            };
        }
        [MenuItem("Junkyard Rocket Club/XR 自由交互/打开启动入口",false,0)]
        public static void Open(){GetWindow<XRFreePlayWindow>("XR 自由交互").minSize=new Vector2(350,430);}
        [MenuItem("Junkyard Rocket Club/XR 自由交互/启动鼠标键盘模拟",false,1)]
        public static void PlaySimulator()=>XRHologramEditor.StartFreePlay(true);
        static void FocusGame()
        {var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");if(type!=null)GetWindow(type).Focus();}
        void OnEnable(){window=this;}

        void OnDisable(){if(window==this)window=null;}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("XR 自由交互",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("当前装配场景 · 原生 XRI · 自由操作材料、组装、发射与复盘",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                bool automatic=EditorPrefs.GetBool(XRFreePlayEntrance.AutoPlacePreference,true);bool nextAutomatic=EditorGUILayout.ToggleLeft("模拟器启动后自动放置桌面场景（3 秒）",automatic);if(nextAutomatic!=automatic)EditorPrefs.SetBool(XRFreePlayEntrance.AutoPlacePreference,nextAutomatic);
                if(GUILayout.Button("启动鼠标键盘模拟",GUILayout.Height(38)))PlaySimulator();
                if(GUILayout.Button("启动 XR 设备原生追踪",GUILayout.Height(30)))XRHologramEditor.StartFreePlay(false);
            }
            if(EditorApplication.isPlaying)
            {
                var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();var gate=boot?boot.SceneEntrance:null;
                var sim=XRInteractionSimulator.instance;if(sim)sim.usePointAndClick=false;
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField(gate&&gate.Placed?(boot.Ready?"场景与 UI 已就绪 · 可自由交互":"放置完成 · 正在加载场景与 UI…"):"等待模拟桌面放置",EditorStyles.boldLabel);
                if(sim&&gate&&!gate.Placed)
                {
                    var placement=boot.GetComponent<XRFreePlayEntrance>();
                    if(GUILayout.Button("模拟放置桌面场景（3 秒）",GUILayout.Height(38)))placement?.BeginPlacement();
                    EditorGUILayout.LabelField("放置进度",gate.Hold.Elapsed.ToString("F1")+" / 3.0 秒");
                }
                if(gate&&gate.Placed&&!wasPlaced){wasPlaced=true;EditorApplication.delayCall+=FocusGame;}
                if(GUILayout.Button("聚焦 Game 视图",GUILayout.Height(28)))FocusGame();
                if(GUILayout.Button("停止自由交互",GUILayout.Height(28)))EditorApplication.isPlaying=false;
            }
            EditorGUILayout.Space(10);
            if(GUILayout.Button("FOV 可视范围模拟（Editor）",GUILayout.Height(28)))XRFovPreviewWindow.Open();
            EditorGUILayout.LabelField("原生模拟器操作",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("先聚焦 Game 视图。\n] / [：选择右手 / 左手，再按同一键切换手柄与手。\nW A S D / Q E：移动当前设备；方向键：旋转。\nH：选择头部；Tab：切换操控对象。\n`：切换手势；Space：执行当前手势。\nY / X：输入与手势操作提示。\n\n用食指手势移近并戳按 UI，用捏取手势抓取材料。",MessageType.None);
            EditorGUILayout.LabelField("默认自动模拟 3 秒放置；关闭自动放置后，可使用 Game 视图中的放置按钮。头显仍使用真实手掌放置。",EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
