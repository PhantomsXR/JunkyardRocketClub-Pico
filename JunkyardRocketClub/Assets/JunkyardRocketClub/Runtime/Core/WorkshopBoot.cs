using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    public sealed class WorkshopBoot:MonoBehaviour
    {
        public WorkshopSession session;
        public WorkshopAssets assets;
        public bool heightProgression;
        public bool xrTabletop;
        public GameObject tabletopRigPrefab,tabletopAvatarPrefab,tabletopKeyboardPrefab;
        public GameObject environmentInstance,benchInstance;
        public XRAssemblySceneLayout xrAssemblyLayout;
        public Unity.XR.CoreUtils.XROrigin tabletopRigInstance;
        public Light tabletopKeyLight;
        public XRPalmSceneEntrance SceneEntrance {get;private set;}
        WorkshopRig preparedRig;bool simulateXR,initialized;
        Transform world;
        WorkshopFlow flow;Material runtimeSky;
        void Awake()
        {
            if(!assets){Debug.LogError("Workshop bootstrap requires its authored asset catalog.",this);enabled=false;return;}
            if(xrTabletop&&!tabletopRigPrefab){Debug.LogError("Assign the native XRI tabletop origin prefab. Open the prototype through the XR Tabletop menu to prepare it.",this);enabled=false;return;}
            WorkshopAssets.Active=assets;
            if(xrTabletop)
            {
                preparedRig=CreateRig();StartEditorSimulator();
                SceneEntrance=gameObject.AddComponent<XRPalmSceneEntrance>();SceneEntrance.Setup(this,preparedRig,InitializeWorkshop);
            }
            else InitializeWorkshop();
        }
        public readonly Dictionary<string,double> InitializationMilliseconds=new Dictionary<string,double>();
        readonly Dictionary<Renderer,bool> stagingHidden=new Dictionary<Renderer,bool>();
        public bool Ready {get;private set;}
        void InitializeWorkshop()
        {
            if(initialized)return;initialized=true;
            if(xrTabletop)StartCoroutine(InitializeWorkshopStages());else{var stages=InitializeWorkshopStages();while(stages.MoveNext()){} }
        }
        void HideSimulationVisuals(){if(world)foreach(var r in world.GetComponentsInChildren<Renderer>(true)){if(!stagingHidden.ContainsKey(r))stagingHidden[r]=r.forceRenderingOff;r.forceRenderingOff=true;}}
        void RestoreStagingVisibility(){foreach(var pair in stagingHidden)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;stagingHidden.Clear();}
        IEnumerator InitializeWorkshopStages()
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            void Mark(string name){InitializationMilliseconds[name]=watch.Elapsed.TotalMilliseconds;watch.Restart();}

            Application.targetFrameRate=60;Time.fixedDeltaTime=heightProgression?HeightCareerRules.Active.fixedStep:1f/72f;
            world=new GameObject("Junkyard Rocket Club Workshop").transform;
            if(WorkshopPlatform.TouchControls)world.gameObject.AddComponent<WorkshopMobileQuality>().Setup(assets.phonePipeline);
            session=world.gameObject.AddComponent<WorkshopSession>();session.DedicatedTabletop=xrTabletop;session.enabled=!xrTabletop;session.feedback=world.gameObject.AddComponent<FeedbackDirector>();
            if(heightProgression){session.heightWorkshop=world.gameObject.AddComponent<HeightWorkshop>();session.heightWorkshop.session=session;if(xrTabletop)session.heightWorkshop.enabled=false;}
            session.rig=preparedRig?preparedRig:CreateRig();session.rig.heightWorkshop=session.heightWorkshop;session.rig.enabled=true;
            var camera=session.rig.view;
            bool picoPlacement=xrTabletop&&XRDisplayPolicy.PicoDevice&&!Application.isEditor;
            if(picoPlacement)XRPassthrough.ConfigurePicoCamera(camera);
            else{camera.clearFlags=CameraClearFlags.Skybox;camera.backgroundColor=new Color(.72f,.83f,.84f);camera.allowHDR=true;}
            var sky=runtimeSky=Instantiate(assets.skyMaterial);sky.name="Lakeside daylight sky";RenderSettings.skybox=sky;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.48f,.65f,.78f);RenderSettings.ambientEquatorColor=new Color(.52f,.59f,.57f);RenderSettings.ambientGroundColor=new Color(.25f,.28f,.22f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.72f,.82f,.87f);RenderSettings.fogStartDistance=24;RenderSettings.fogEndDistance=110;
            var sun=tabletopKeyLight?tabletopKeyLight:new GameObject("Warm afternoon key").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.18f;sun.color=new Color(1,.91f,.73f);sun.transform.rotation=Quaternion.Euler(48,-28,0);
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.7f;sun.shadowBias=.035f;sun.shadowNormalBias=.10f;RenderSettings.sun=sun;
            if(!(xrAssemblyLayout&&xrAssemblyLayout.fillLight))
            {
            var daylight=new GameObject("Canopy daylight fill").AddComponent<Light>();daylight.transform.SetParent(world,false);daylight.transform.position=new Vector3(-.35f,2.5f,-1.0f);daylight.type=LightType.Point;daylight.range=6;daylight.intensity=6;daylight.color=new Color(.82f,.91f,1);daylight.shadows=LightShadows.None;
            }
            var volume=world.gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.profile=ScriptableObject.CreateInstance<VolumeProfile>();
            var tone=volume.profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.ACES);
            var grading=volume.profile.Add<ColorAdjustments>();grading.contrast.Override(5);grading.saturation.Override(2);grading.postExposure.Override(.04f);
            var bloom=volume.profile.Add<Bloom>();bloom.threshold.Override(1.25f);bloom.intensity.Override(session.rig.touch?0:.12f);bloom.scatter.Override(.55f);
            if(session.rig.desktop){var depth=volume.profile.Add<DepthOfField>();depth.mode.Override(DepthOfFieldMode.Gaussian);depth.gaussianStart.Override(8);depth.gaussianEnd.Override(45);depth.gaussianMaxRadius.Override(.65f);}
            var cameraData=camera.GetUniversalAdditionalCameraData();cameraData.renderPostProcessing=!picoPlacement;if(session.rig.desktop){cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;cameraData.antialiasingQuality=AntialiasingQuality.High;}
            if(xrTabletop){Mark("core-and-lighting");SceneEntrance.Loading("正在准备场地…");yield return null;watch.Restart();}
            if(environmentInstance)environmentInstance.transform.SetParent(world,true);else environmentInstance=Instantiate(assets.environmentPrefab,world);
            FixLaunchSurface();
            if(heightProgression)world.gameObject.AddComponent<WorkshopLaunchStand>().Setup();
            if(benchInstance)benchInstance.transform.SetParent(world,true);else benchInstance=Instantiate(assets.benchPrefab,world);
            session.preview=WorkshopArt.Shape("Snap preview",PrimitiveType.Sphere,world,Vector3.zero,Vector3.one*.045f,WorkshopArt.TealMat).transform;session.preview.gameObject.SetActive(false);
            Parts();
            if(xrTabletop){HideSimulationVisuals();Mark("physics-world");yield return null;watch.Restart();}
            var uiInput=new GameObject("World space UI input").AddComponent<UnityEngine.UIElements.PanelInputConfiguration>();
            uiInput.panelInputRedirection=UnityEngine.UIElements.PanelInputConfiguration.PanelInputRedirection.Never;
            uiInput.processWorldSpaceInput=!session.rig.touch&&(!heightProgression||WorkshopPlatform.WantsXR||session.rig.Simulated);uiInput.maxInteractionDistance=12;
            world.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIToolkitManager>();
            flow=world.gameObject.AddComponent<WorkshopFlow>();flow.session=session;if(xrTabletop)flow.enabled=false;
            Controls();
            if(xrTabletop){HideSimulationVisuals();Mark("legacy-controls");yield return null;watch.Restart();}
            Shop();if(xrTabletop)session.shop.enabled=false;
            Liquids();
            if(xrTabletop){HideSimulationVisuals();Mark("catalog-and-supplies");SceneEntrance.Loading("正在准备交互界面…");yield return null;watch.Restart();}
            if(!WorkshopPlatform.WantsXR)foreach(var sample in world.GetComponentsInChildren<WorkshopStockSample>())if(sample.name.StartsWith("Bench supply"))sample.gameObject.SetActive(false);
            if(session.rig.touch&&!heightProgression)world.gameObject.AddComponent<WorkshopMobileController>().Setup(session,flow);
            if(!heightProgression)world.gameObject.AddComponent<WorkshopAssemblyInspection>().Setup(session);
            else session.heightWorkshop.Setup(flow,xrTabletop);
            if(heightProgression){var look=world.gameObject.AddComponent<WorkshopLookDevelopment>();look.enabled=!xrTabletop;look.Setup(session);}
            if(heightProgression&&xrTabletop)
            {
                HideSimulationVisuals();Mark("workshop-services");session.enabled=true;session.heightWorkshop.enabled=true;flow.enabled=true;
                yield return null;watch.Restart();
                RestoreStagingVisibility();world.gameObject.AddComponent<XRTabletopWorkshop>().Setup(this,true);Mark("native-tabletop-ui");
                yield return null;watch.Restart();session.Tabletop.Workspace.InitializeKeyboard();Mark("native-keyboard");
                yield return null;watch.Restart();SceneEntrance.RevealReady();xrAssemblyLayout.Place(SceneEntrance.Placement);Mark("scene-reveal");
            }
            if(session.rig.desktop&&!xrTabletop){var reflection=new GameObject("Workshop material reflections");reflection.transform.SetParent(world,false);reflection.transform.position=new Vector3(0,1.65f,.4f);reflection.AddComponent<WorkshopEnvironmentReflection>();}
            Ready=true;
        }
        WorkshopRig CreateRig()
        {
            var rigGo=new GameObject("XR Origin");rigGo.SetActive(false);if(!xrTabletop)rigGo.transform.position=new Vector3(0,0,-1.35f);
            var rig=rigGo.AddComponent<WorkshopRig>();
#if UNITY_EDITOR
            simulateXR=xrTabletop&&UnityEditor.SessionState.GetBool("JRC.XR.SimulateNext",false);UnityEditor.SessionState.SetBool("JRC.XR.SimulateNext",false);
#endif
            if(xrTabletop&&tabletopRigPrefab)
            {var native=tabletopRigInstance?tabletopRigInstance:Instantiate(tabletopRigPrefab,rigGo.transform,false).GetComponent<Unity.XR.CoreUtils.XROrigin>();rig.SetupNative(native,simulateXR);}
            else rig.Setup();
            rigGo.SetActive(true);return rig;
        }
        void StartEditorSimulator()
        {
#if UNITY_EDITOR
            bool isolated=UnityEditor.SessionState.GetBool("JRC.XR.IsolatedNearValidation",false);UnityEditor.SessionState.SetBool("JRC.XR.IsolatedNearValidation",false);
            if(!simulateXR||isolated)return;
            if(!UnityEngine.EventSystems.EventSystem.current)new GameObject("XR simulator input",typeof(UnityEngine.EventSystems.EventSystem),typeof(UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule));
            var simulator=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab")??UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.6.1/XR Device Simulator/XR Device Simulator.prefab");
            if(simulator)StartCoroutine(ParkSimulatorHelp(Instantiate(simulator)));
#endif
        }
#if UNITY_EDITOR
        System.Collections.IEnumerator ParkSimulatorHelp(GameObject simulator)
        {
            yield return null;
            if(UnityEditor.SessionState.GetBool("JRC.XR.FreePlay",false))
            {
                var native=simulator?simulator.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>():null;
                if(native)native.usePointAndClick=false;
                yield break;
            }
            if(simulator)simulator.BroadcastMessage("OnClickCloseSimulatorUIPanel",SendMessageOptions.DontRequireReceiver);
        }
#endif
        void FixLaunchSurface()
        {
            // Old authored cylinder primitives retained a capsule that grew vertically with radius.
            // Match the visible thin disk so it cannot kick a tilted rocket at liftoff.
            foreach(var capsule in world.GetComponentsInChildren<CapsuleCollider>())if(capsule.name=="Launch platform")
            {
                capsule.enabled=false;var mesh=capsule.gameObject.AddComponent<MeshCollider>();
                mesh.sharedMesh=capsule.GetComponent<MeshFilter>().sharedMesh;mesh.sharedMaterial=capsule.sharedMaterial;Destroy(capsule);
            }
        }
        void OnDestroy(){if(runtimeSky)Destroy(runtimeSky);}
        void Environment()
        {
            WorkshopArt.Shape("Garden lawn",PrimitiveType.Cube,world,new Vector3(0,-.12f,7),new Vector3(60,.2f,60),WorkshopArt.Material(new Color(.42f,.59f,.30f)),true);
            WorkshopArt.Shape("Workshop concrete",PrimitiveType.Cube,world,new Vector3(0,0,-.05f),new Vector3(5,.035f,4.3f),WorkshopArt.Material(new Color(.70f,.71f,.59f)),true);
            for(int i=0;i<5;i++)WorkshopArt.Kenney("nature/ground_pathStraight",world,new Vector3(0,.02f,1.7f+i),new Vector3(1.5f,.035f,1));
            WorkshopArt.Shape("Launch platform",PrimitiveType.Cylinder,world,new Vector3(0,.09f,5.5f),new Vector3(1.8f,.10f,1.8f),WorkshopArt.Material(new Color(.29f,.39f,.38f)),true);
            WorkshopArt.Prop("LaunchCradle",world,new Vector3(0,.20f,5.5f),Vector3.one);
            var ring=new Vector3[65];for(int i=0;i<65;i++){float a=i*Mathf.PI/32;ring[i]=new Vector3(Mathf.Cos(a)*.73f,.20f,5.5f+Mathf.Sin(a)*.73f);}
            WorkshopArt.Line("Launch pad painted ring",world,ring,new Color(.88f,.79f,.49f),.024f);
            for(int i=0;i<3;i++)WorkshopArt.Kenney("toy-car/item-cone",world,new Vector3(-1.1f+i*1.1f,.02f,6.5f),Vector3.one*.40f);
            for(int i=0;i<12;i++)WorkshopArt.Kenney("nature/fence_planks",world,new Vector3(-6+i,0,9),new Vector3(1,.75f,.12f));
            for(int i=0;i<14;i++)
            {
                float x=i<7?-5-i%3*1.5f:5+i%3*1.5f;float z=3+(i%7)*2.4f;float h=3+(i%3)*.7f;
                WorkshopArt.Kenney(i%3==0?"nature/tree_oak_dark":i%3==1?"nature/tree_oak":"nature/tree_pineRoundC",world,new Vector3(x,0,z),new Vector3(h*.68f,h,h*.68f));
                if(i%2==0)WorkshopArt.Kenney("nature/stone_largeA",world,new Vector3(x*.72f,.01f,z),new Vector3(.7f,.4f,.8f));
            }
            for(int i=0;i<9;i++)
            {
                float h=4.5f+i%3*.9f;
                WorkshopArt.Kenney("nature/tree_pineRoundC",world,new Vector3(-12+i*3,0,19+i%2*5),new Vector3(h*.60f,h,h*.60f));
            }
            for(int i=0;i<18;i++)
            {
                float x=(i%2==0?-1:1)*(2.05f+(i%4)*.38f);
                WorkshopArt.Kenney("nature/grass_large",world,new Vector3(x,.02f,2.2f+i*.3f),new Vector3(.23f,.19f,.22f));
            }
            for(int i=0;i<12;i++)
            {
                var pos=new Vector3((i%2==0?-1:1)*(2.5f+i%3*.3f),0,2+i/2*1.05f);
                WorkshopArt.Kenney("nature/plant_bush",world,pos,new Vector3(.65f,.5f,.7f));
                WorkshopArt.Kenney(i%2==0?"nature/flower_yellowA":"nature/flower_redA",world,pos+new Vector3(.36f,.01f,-.18f),new Vector3(.22f,.30f,.23f));
            }
            WorkshopArt.Kenney("survival/box-large",world,new Vector3(-2.3f,.03f,.4f),new Vector3(.65f,.40f,.8f));
            WorkshopArt.Kenney("survival/box",world,new Vector3(-2.22f,.43f,.46f),Vector3.one*.38f);
            WorkshopArt.Kenney("survival/barrel",world,new Vector3(2.45f,.02f,.8f),new Vector3(.5f,.72f,.5f));
            WorkshopArt.Kenney("survival/bucket",world,new Vector3(1.95f,.02f,.9f),new Vector3(.3f,.42f,.3f));
            WorkshopArt.Kenney("furniture/bench",world,new Vector3(-3.9f,.02f,4),new Vector3(1.55f,.9f,.65f)).transform.rotation=Quaternion.Euler(0,35,0);

            // Open sky keeps the main game sightline clear. The workbench is the visual focus.
            WorkshopArt.Kenney("survival/signpost-single",world,new Vector3(-3.26f,0,3.45f),new Vector3(.83f,1.76f,.12f));
            WorkshopArt.Shape("Club sign enamel",PrimitiveType.Cube,world,new Vector3(-3.26f,1.62f,3.37f),new Vector3(.70f,.29f,.012f),WorkshopArt.TealMat);
            Text("旧物火箭\n俱乐部",new Vector3(-3.26f,1.62f,3.354f),new Vector2(.64f,.25f),.88f,WorkshopArt.Cream);
        }
        void Bench()
        {
            var table=WorkshopArt.Kenney("furniture/table",world,Vector3.zero,new Vector3(2.65f,.94f,1.16f));
            var collider=table.AddComponent<BoxCollider>();collider.center=new Vector3(0,.91f/table.transform.localScale.y,0);collider.size=new Vector3(2.65f/table.transform.localScale.x,.055f/table.transform.localScale.y,1.16f/table.transform.localScale.z);
            var wood=WorkshopArt.Wood(new Color(.74f,.57f,.37f));
            for(int i=0;i<9;i++)WorkshopArt.Shape("Workbench oak plank",PrimitiveType.Cube,world,new Vector3(-1.17f+i*.292f,.943f,0),new Vector3(.285f,.016f,1.15f),wood);
            WorkshopArt.Shape("Bench fascia",PrimitiveType.Cube,world,new Vector3(0,.84f,-.586f),new Vector3(2.58f,.13f,.028f),WorkshopArt.TealMat);
            Text("旧物火箭俱乐部   /   从再试一次开始",new Vector3(-.15f,.844f,-.607f),new Vector2(1.85f,.10f),.64f,WorkshopArt.Cream);
            WorkshopArt.Shape("Assembly mat",PrimitiveType.Cube,world,new Vector3(0,.963f,.09f),new Vector3(.74f,.018f,.65f),WorkshopArt.Material(new Color(.10f,.30f,.31f)));
            for(int i=0;i<7;i++)
            {
                float t=-.30f+i*.10f;
                WorkshopArt.Line("Mat grid",world,new[]{new Vector3(t,.975f,-.20f),new Vector3(t,.975f,.39f)},new Color(.22f,.42f,.42f),.0012f);
                WorkshopArt.Line("Mat grid",world,new[]{new Vector3(-.34f,.975f,t+.09f),new Vector3(.34f,.975f,t+.09f)},new Color(.22f,.42f,.42f),.0012f);
            }
            WorkshopArt.Shape("Build cradle",PrimitiveType.Cylinder,world,new Vector3(0,1.015f,.1f),new Vector3(.27f,.035f,.27f),WorkshopArt.CreamMat);
            WorkshopArt.Shape("Parts tray",PrimitiveType.Cube,world,new Vector3(-.84f,.97f,.20f),new Vector3(.70f,.045f,.61f),WorkshopArt.Material(new Color(.84f,.80f,.65f)));
            WorkshopArt.Kenney("survival/tool-hammer",world,new Vector3(.55f,.95f,.50f),new Vector3(.13f,.22f,.06f)).transform.rotation=Quaternion.Euler(0,0,80);
            WorkshopArt.Line("Pump hose",world,new[]{new Vector3(1.04f,1,.3f),new Vector3(1.36f,.5f,.7f),new Vector3(1.4f,.08f,1.3f),new Vector3(1.4f,.08f,4.9f),new Vector3(0,.2f,5.5f)},WorkshopArt.Ink,.018f);
        }
        public GameObject BuildStatic(bool bench)
        {
            world=new GameObject(bench?"Workbench":"Garden environment").transform;
            if(bench)Bench();else Environment();return world.gameObject;
        }
        void Parts()
        {
            if(heightProgression&&xrTabletop)return; // The holographic catalogue supplies XR samples.
            int fin=0;
            foreach(var def in WorkshopAssets.Parts())
            {
                if(!def.id.StartsWith("01")&&!def.id.StartsWith("03")&&!def.id.StartsWith("04")&&!def.id.StartsWith("06"))continue;
                int count=def.kind==PartKind.Fin?3:1;
                for(int i=0;i<count;i++)
                {
                    var home=def.kind==PartKind.Bottle?new Vector3(-.84f,1.18f,.17f):def.kind==PartKind.Fin?new Vector3(-1.09f+fin++*.20f,1.12f,.34f):def.kind==PartKind.Nozzle?new Vector3(-.87f,1.04f,-.02f):new Vector3(-.57f,1.06f,.01f);
                    WorkshopPart.Spawn(def,session,home);
                }
            }
        }
        void Controls()
        {
            flow.dashboard=Instantiate(assets.dashboardPrefab,world).GetComponent<WorkshopDashboard>();flow.dashboard.Setup(flow);
            flow.trayLabel=Text("取料",new Vector3(-.84f,.993f,-.025f),new Vector2(.49f,.06f),.25f,WorkshopArt.Ink);flow.trayLabel.transform.rotation=Quaternion.Euler(90,0,0);
            var points=new Vector3[33];for(int i=0;i<33;i++){float a=i*Mathf.PI/16;points[i]=new Vector3(Mathf.Cos(a)*.08f,0,Mathf.Sin(a)*.08f);}
            flow.trayRing=WorkshopArt.Line("Next part marker",world,points,new Color(.96f,.73f,.25f),.008f).transform;

            flow.primary=Button("试 射",new Vector3(0,.973f,-.43f),WorkshopArt.OrangeMat,flow.Advance);flow.primary.transform.localScale=Vector3.one*.75f;session.launchButton=flow.primary.transform;
            flow.undoButton=Button("撤销",new Vector3(-.288f,.967f,-.43f),WorkshopArt.InkMat,session.UndoDesign);flow.undoButton.transform.localScale=Vector3.one*.55f;
            flow.resetButton=Button("重置",new Vector3(.288f,.967f,-.43f),WorkshopArt.TealMat,session.ResetDesign);flow.resetButton.transform.localScale=Vector3.one*.55f;
            flow.flightPresentation=new GameObject("Flight targets and cues").AddComponent<WorkshopFlightPresentation>();
            flow.flightPresentation.transform.SetParent(world,false);flow.flightPresentation.Setup(session);
            var pumpGo=new GameObject("Hand pump");pumpGo.transform.SetParent(world,false);pumpGo.transform.position=new Vector3(1.50f,.96f,.45f);session.pump=pumpGo.AddComponent<WorkshopPump>();session.pump.Setup(session);
            var gauge=new GameObject("Pressure gauge").transform;gauge.SetParent(world,false);gauge.position=new Vector3(1.44f,1.25f,.20f);flow.gauge=gauge.gameObject;
            var gaugeMetal=WorkshopArt.Material(new Color(.48f,.53f,.54f));gaugeMetal.SetFloat("_Metallic",.8f);gaugeMetal.SetFloat("_Smoothness",.65f);
            WorkshopArt.Shape("Gauge steel rim",PrimitiveType.Cylinder,gauge,new Vector3(0,0,.014f),new Vector3(.269f,.034f,.269f),gaugeMetal).transform.rotation=Quaternion.Euler(90,0,0);
            WorkshopArt.Shape("Gauge face",PrimitiveType.Cylinder,gauge,Vector3.zero,new Vector3(.25f,.025f,.25f),WorkshopArt.CreamMat).transform.rotation=Quaternion.Euler(90,0,0);
            for(int i=0;i<11;i++){float a=(125-i*25)*Mathf.Deg2Rad;var tick=WorkshopArt.Shape("Gauge tick",PrimitiveType.Cube,gauge,new Vector3(-Mathf.Sin(a)*.093f,Mathf.Cos(a)*.093f,-.028f),new Vector3(.01f,.02f,.008f),i<6?WorkshopArt.TealMat:i<9?WorkshopArt.OrangeMat:WorkshopArt.PurpleMat);tick.transform.localRotation=Quaternion.Euler(0,0,125-i*25);}
            session.pressureNeedle=new GameObject("Needle").transform;session.pressureNeedle.SetParent(gauge,false);session.pressureNeedle.localPosition=Vector3.back*.030f;
            WorkshopArt.Shape("Needle arm",PrimitiveType.Cube,session.pressureNeedle,new Vector3(0,.035f,0),new Vector3(.014f,.10f,.008f),WorkshopArt.OrangeMat);
            session.pressureText=Text("0",new Vector3(1.44f,1.215f,.165f),new Vector2(.20f,.06f),.24f,WorkshopArt.Ink);session.pressureText.transform.SetParent(gauge,true);gauge.localScale=Vector3.one*.70f;
        }
        void Shop()
        {
            var root=Instantiate(assets.shelfPrefab,world);root.name="分类取料架";flow.catalogRoot=root;
            session.shop=root.AddComponent<WorkshopShop>();session.shop.Setup(session);session.shop.displayStand=root.transform.Find("Display deck");
            session.shop.display=root.GetComponentInChildren<TMP_Text>();
            var old=world;world=root.transform;
            var category=Button("瓶体 ›",Vector3.zero,WorkshopArt.InkMat,session.shop.CycleCategory);category.transform.localPosition=new Vector3(-.48f,.68f,-.32f);category.transform.localScale=Vector3.one*.85f;session.shop.categoryButton=category;
            var page=Button("下一页",Vector3.zero,WorkshopArt.InkMat,session.shop.Next);page.transform.localPosition=new Vector3(.48f,.68f,-.32f);page.transform.localScale=Vector3.one*.85f;session.shop.pageButton=page;
            world=old;
            session.shop.inspector=Instantiate(assets.partInfoPrefab,world).GetComponent<WorkshopPartCard>();
            session.shop.inspector.Setup(session.shop,assets.parts[0],true);
            session.shop.inspectorMotion=session.shop.inspector.gameObject.AddComponent<WorkshopMovablePanel>();session.shop.inspectorMotion.Setup(session);session.shop.inspector.gameObject.SetActive(false);
        }
        void Liquids()
        {
            var stand=WorkshopArt.Kenney("furniture/table",world,new Vector3(1.86f,0,.25f),new Vector3(.75f,1.03f,.65f));
            var top=stand.AddComponent<BoxCollider>();top.center=new Vector3(0,1.01f/stand.transform.localScale.y,0);top.size=new Vector3(.75f/stand.transform.localScale.x,.055f/stand.transform.localScale.y,.65f/stand.transform.localScale.z);
            WorkshopArt.Shape("Liquid info enamel",PrimitiveType.Cube,world,new Vector3(1.99f,1.62f,.65f),new Vector3(.57f,.25f,.025f),WorkshopArt.CreamMat);
            session.liquidInfoText=Text("液体补给",new Vector3(1.99f,1.62f,.625f),new Vector2(.53f,.22f),.34f,WorkshopArt.Ink);
            for(int i=0;i<assets.liquids.Length;i++)
            {
                var def=assets.liquids[i];var location=new Vector3(1.82f+i*.17f,1.18f,.45f);
                var can=Instantiate(def.containerPrefab,world).GetComponent<WorkshopLiquidContainer>();can.Setup(session,def,location);
            }
        }
        WorkshopButton Button(string title,Vector3 pos,Material material,System.Action<UnityEngine.XR.XRNode?> action)
        {
            var go=Instantiate(title=="试 射"&&assets.launchButtonPrefab?assets.launchButtonPrefab:assets.buttonPrefab,world);go.name=title;go.transform.position=pos;
            var button=go.GetComponent<WorkshopButton>();button.Configure(action,session.feedback);
            button.SetPaint(material);
            ClubLocaleView.Set(button.label,title);
            var glyph=button.cap.Find("Glyph Launch")??button.cap.Find("Glyph Undo");bool emblem=title=="试 射"||title=="撤销"||title=="重置";
            if(glyph){glyph.gameObject.SetActive(emblem);if(title=="重置"){glyph.Find("Undo arrow").gameObject.SetActive(false);glyph.Find("Reset arrow").gameObject.SetActive(true);}}
            if(emblem)
            {
                bool launch=title=="试 射";button.label.transform.localPosition=new Vector3(launch?.054f:0,.023f,launch?-.006f:-.052f);button.label.rectTransform.sizeDelta=new Vector2(launch?.28f:.26f,launch?.13f:.07f);button.label.fontSizeMax=launch?.82f:.58f;
                if(glyph){if(launch)glyph.localRotation=Quaternion.Euler(0,35,0);else glyph.localPosition=new Vector3(0,.026f,.043f);}
            }
            return button;
        }
        TMP_Text Board(string title,Vector3 pos,Vector2 size,float font)
        {
            WorkshopArt.Shape("Wood guide frame",PrimitiveType.Cube,world,pos+Vector3.forward*.04f,new Vector3(size.x+.10f,size.y+.10f,.045f),WorkshopArt.Material(new Color(.40f,.28f,.19f)));
            WorkshopArt.Shape("Chalk guide face",PrimitiveType.Cube,world,pos+Vector3.forward*.013f,new Vector3(size.x+.025f,size.y+.025f,.026f),WorkshopArt.Material(new Color(.16f,.23f,.22f)));
            return Text(title,pos-Vector3.forward*.005f,size,font,WorkshopArt.Cream);
        }
        TMP_Text Text(string text,Vector3 pos,Vector2 size,float font,Color color)
        {
            var go=new GameObject("Label "+text);go.transform.SetParent(world,false);go.transform.position=pos;
            var tmp=go.AddComponent<TextMeshPro>();tmp.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese")??TMP_Settings.defaultFontAsset;ClubLocaleView.Set(tmp,text);tmp.fontSize=font;tmp.color=color;tmp.alignment=TextAlignmentOptions.Center;tmp.textWrappingMode=TextWrappingModes.Normal;tmp.rectTransform.sizeDelta=size;
            tmp.enableAutoSizing=true;tmp.fontSizeMin=font*.65f;tmp.fontSizeMax=font;return tmp;
        }
    }
}
