#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using JunkyardRocketClub.Multiplayer;
using XRObserver;
using XRObserver.Transport;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string ObserverArmed="JRC.XR.ObserverValidation";
        [InitializeOnLoadMethod]static void RegisterObserverValidation()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(ObserverArmed,false)){SessionState.SetBool(ObserverArmed,false);EditorApplication.delayCall+=RunObserverValidation;}
                if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool(ObserverArmed+".restore",false))
                {SessionState.SetBool(ObserverArmed+".restore",false);string scene=SessionState.GetString(ObserverArmed+".scene","");if(!string.IsNullOrEmpty(scene))EditorSceneManager.OpenScene(scene);}
            };
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Shared card and phone observer/Validate observer (no build)")]
        public static void ValidateObserverMenu()=>ValidateObserver("menu");
        static void ValidateObserver(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Save the current scene before this isolated validation");
            SessionState.SetString(ObserverArmed+".scene",scene.path);SessionState.SetString(ObserverArmed+".id",id);SessionState.SetBool(ObserverArmed+".restore",true);
            EditorSceneManager.OpenScene(XRObserverSetup.Scene);SessionState.SetBool(ObserverArmed,true);busy=true;EditorApplication.isPlaying=true;
        }
        sealed class HeadsetSceneFixture
        {
            public GameObject Root;public HeightLanSession Network;public XRAssemblySceneLayout Layout;public XRSharedArenaLayout Arena;public JrcRemoteWorkstations Renderer;
            public JrcObserverWorkstation Seat(int seat)
            {
                int slot=Arena.SlotForSeat(seat);if(slot<0)return null;
                return new JrcObserverWorkstation{roomId=Network.State.roomId,position=Arena.workstations[slot].position,rotation=Layout.playSpaceAnchor.rotation*Arena.SeatRotation(slot),scale=Root.transform.lossyScale};
            }
        }
        static HeadsetSceneFixture CreateHeadsetSceneFixture(HeightLanSession network,RocketPartDefinition[] catalog)
        {
            int own=network.State.members.Single(m=>m.id==network.ClientId).seat;
            var h=new HeadsetSceneFixture{Network=network,Root=new GameObject("Headset scene fixture "+own)};h.Root.SetActive(false);h.Root.transform.SetPositionAndRotation(new Vector3(own*2-5,.2f,3+own),Quaternion.Euler(0,own*23,0));h.Root.transform.localScale=Vector3.one*(own%2==0?.7f:1f);
            h.Layout=h.Root.AddComponent<XRAssemblySceneLayout>();h.Layout.playSpaceAnchor=new GameObject("Player presentation frame").transform;h.Layout.playSpaceAnchor.SetParent(h.Root.transform,false);
            h.Layout.assemblyAnchor=new GameObject("Own assembly anchor").transform;h.Layout.assemblyAnchor.SetParent(h.Layout.playSpaceAnchor,false);h.Layout.assemblyAnchor.localPosition=new Vector3(-.04f,.03f,-.05f);
            h.Arena=h.Root.AddComponent<XRSharedArenaLayout>();h.Arena.landscapeCenter=new GameObject("Existing arena frame").transform;h.Arena.landscapeCenter.SetParent(h.Layout.playSpaceAnchor,false);h.Arena.workstations[0]=h.Layout.assemblyAnchor;
            for(int slot=1;slot<4;slot++){h.Arena.workstations[slot]=new GameObject("Existing remote seat "+slot).transform;h.Arena.workstations[slot].SetParent(h.Layout.playSpaceAnchor,false);}
            h.Arena.SetParticipants(network.State.members.Select(m=>m.seat).ToArray(),own);
            var effects=h.Root.AddComponent<XRTabletopEffects>();effects.SetupObservation(h.Root.transform);
            h.Renderer=h.Root.AddComponent<JrcRemoteWorkstations>();h.Renderer.Setup(catalog,effects,h.Seat);h.Renderer.Bind(network);h.Root.SetActive(true);return h;
        }
        static async Task VerifyHeadsetProductionWithoutObserver(JrcObserverFixtureSource upstream,List<HeadsetSceneFixture> headsets,RocketPartDefinition[] catalog,Action<bool,string> check)
        {
            var root=new GameObject("Production publish without spectator");root.SetActive(false);
            void Property(object target,string name,object value)=>target.GetType().GetProperty(name).GetSetMethod(true).Invoke(target,new[]{value});
            void Field(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
            try
            {
                var session=root.AddComponent<WorkshopSession>();session.enabled=false;session.shop=root.AddComponent<WorkshopShop>();session.shop.enabled=false;session.shop.catalog=catalog;
                var table=root.AddComponent<XRTabletopWorkshop>();table.enabled=false;Property(table,"Session",session);
                var layout=root.AddComponent<XRAssemblySceneLayout>();layout.enabled=false;layout.assemblyAnchor=layout.playSpaceAnchor=root.transform;Property(table,"Layout",layout);
                var assembly=root.AddComponent<XRAssemblyPresentation>();assembly.enabled=false;Property(table,"Assembly",assembly);var display=new GameObject("Empty own assembly").transform;display.SetParent(root.transform,false);display.gameObject.SetActive(false);Property(assembly,"DisplayRoot",display);
                var bench=root.AddComponent<XRSpatialWorkbench>();bench.enabled=false;Property(table,"Spatial",bench);var materials=root.AddComponent<XRDesktopMaterials>();materials.enabled=false;Property(bench,"Materials",materials);
                var presence=root.AddComponent<XRTabletopPresence>();presence.enabled=false;
                var source=root.AddComponent<JrcWorkshopObservation>();source.enabled=false;Field(source,"table",table);Field(source,"presence",presence);Field(source,"connection",upstream.network);
                upstream.contributing=false;await Task.Delay(180);root.SetActive(true);
                typeof(JrcWorkshopObservation).GetMethod("PublishWhenDue",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{upstream.network});
                await Until(()=>headsets.Where(h=>h.Network!=upstream.network).All(h=>h.Renderer.PartCount==6&&h.Network.WorkstationScenes.TryGetValue(upstream.network.ClientId,out var data)&&data.Frame.entities.Length==0),"Production publish without a phone observer",8);
                check(upstream.network.SpectatorViewerCount==0&&headsets.Single(h=>h.Network==upstream.network).Renderer.PartCount==9,"The actual "+(upstream.network.IsHost?"host":"guest")+" publisher updates other headsets with no spectator and no registration provider");
            }
            finally{upstream.contributing=true;UnityEngine.Object.Destroy(root);}
            await Until(()=>headsets.All(h=>h.Renderer.PartCount==9),"Restore fixture scene after production publish",7);
        }
        static async Task VerifyUnregisteredSceneCapture(JrcObserverFixtureSource upstream,XRPhoneObserver phone,Dictionary<int,JrcObserverWorkstation> seats,RocketPartDefinition[] catalog,List<HeadsetSceneFixture> headsets,Action<bool,string> check)
        {
            var root=new GameObject("Unregistered production capture fixture");root.SetActive(false);var oldSource=upstream.publisher.sceneSource;
            void Property(object target,string name,object value)=>target.GetType().GetProperty(name).GetSetMethod(true).Invoke(target,new[]{value});
            void Field(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
            int seat=upstream.network.State.members.Single(m=>m.id==upstream.network.ClientId).seat;var targetSeat=seats[seat];
            JrcWorkshopObservation capture=null;
            var local=upstream.workstation;root.transform.SetPositionAndRotation(local.position,local.rotation);root.transform.localScale=local.scale;
            try
            {
                var session=root.AddComponent<WorkshopSession>();session.enabled=false;session.shop=root.AddComponent<WorkshopShop>();session.shop.enabled=false;session.shop.catalog=catalog;
                var club=root.AddComponent<HeightWorkshop>();typeof(HeightWorkshop).GetMethod("SetupVerification",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(club,new object[]{session});session.heightWorkshop=club;
                var table=root.AddComponent<XRTabletopWorkshop>();table.enabled=false;Property(table,"Session",session);
                var layout=root.AddComponent<XRAssemblySceneLayout>();layout.enabled=false;layout.playSpaceAnchor=layout.assemblyAnchor=root.transform;Property(table,"Layout",layout);
                var assembly=root.AddComponent<XRAssemblyPresentation>();assembly.enabled=false;Property(table,"Assembly",assembly);
                var display=new GameObject("Fixture assembly visuals").transform;display.SetParent(root.transform,false);Property(assembly,"DisplayRoot",display);
                var bench=root.AddComponent<XRSpatialWorkbench>();bench.enabled=false;Property(table,"Spatial",bench);
                var materials=root.AddComponent<XRDesktopMaterials>();materials.enabled=false;Property(bench,"Materials",materials);
                var attached=display.gameObject.AddComponent<WorkshopPart>();attached.enabled=false;attached.definition=catalog.Single(p=>p.id=="B01");attached.attached=true;session.parts.Add(attached);session.bottle=attached;
                var visual=new GameObject("Observed attached bottle").transform;visual.SetParent(display,false);visual.localPosition=new Vector3(0,.12f,0);visual.localScale=Vector3.one*.65f;
                var copies=(Dictionary<WorkshopPart,Transform>)typeof(XRAssemblyPresentation).GetField("copies",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(assembly);copies[attached]=visual;
                var looseObject=new GameObject("Observed loose fins");looseObject.transform.SetParent(root.transform,false);looseObject.transform.localPosition=new Vector3(.28f,.14f,0);looseObject.transform.localScale=Vector3.one*.65f;
                var token=looseObject.AddComponent<XRSpatialPartToken>();token.enabled=false;Property(token,"Definition",catalog.Single(p=>p.id=="F01"));token.AssemblyQuantity=3;
                var tokens=(List<XRSpatialPartToken>)materials.Tokens;tokens.Add(token);
                var tracker=root.AddComponent<JrcWorkshopReference>();tracker.enabled=false;tracker.Setup(root.transform);
                var presence=root.AddComponent<XRTabletopPresence>();presence.enabled=false;
                capture=root.AddComponent<JrcWorkshopObservation>();capture.enabled=false;Field(capture,"presence",presence);Field(capture,"publisher",upstream.publisher);Field(capture,"table",table);Field(capture,"connection",upstream.network);Field(capture,"tracker",tracker);Property(capture,"PhysicalRoomId",upstream.network.State.roomId);
                root.SetActive(true);upstream.contributing=false;upstream.publisher.RestartStream();upstream.publisher.sceneSource=capture;
                await Task.Delay(180); // Drain the fixture sender before the one-shot production publish.
                var capturedWorkstation=(JrcObserverWorkstation)typeof(JrcWorkshopObservation).GetMethod("CaptureLocalWorkstation",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(capture,null);
                check(capturedWorkstation.ValidScene(upstream.publisher.Capture(),catalog),"The production publisher creates a valid workstation envelope before registration");
                typeof(JrcWorkshopObservation).GetMethod("PublishWhenDue",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(capture,new object[]{upstream.network});
                string bottleId="assembly-"+attached.GetEntityId(),pickupId="pickup-"+token.GetEntityId();
                ObserverSnapshot Current()=>phone.Viewer.Snapshots.TryGetValue(upstream.network.ClientId,out var current)?current:null;
                await Until(()=>Current()?.entities.Any(e=>e.id==pickupId)==true&&phone.Visual.PartCount==12,"Production unregistered material capture",8);
                upstream.contributing=true;
                await Until(()=>headsets.Where(h=>h.Network!=upstream.network).All(h=>h.Renderer.PartCount==8),"Production scene reaches other headsets",8);
                check(headsets.Single(h=>h.Network==upstream.network).Renderer.PartCount==9,"The real production publisher works without registration and excludes its own local assembly from replicas");
                check(!tracker.Ready&&Current().entities.Any(e=>e.id==bottleId)&&JsonUtility.FromJson<JrcObservedPart>(Current().entities.Single(e=>e.id==pickupId).payload).quantity==3,"The real production capture publishes an attached rocket and three loose fins before any card registration");
                token.transform.localPosition=new Vector3(.42f,.22f,-.18f);var expected=targetSeat.position+targetSeat.rotation*(token.transform.localPosition*targetSeat.scale.x);
                await Until(()=>Current()?.entities.Any(e=>e.id==pickupId&&Vector3.Distance(e.position,expected)<.002f)==true&&Vector3.Distance(phone.Viewer.World.SourceFrame(upstream.network.ClientId).Find("Observed · "+pickupId).position,expected)<.01f,"Moving virtual material",5);
                check(Vector3.Distance(phone.Viewer.World.SourceFrame(upstream.network.ClientId).Find("Observed · "+pickupId).position,expected)<.03f,"Moving material is continuously remapped into the remote seat");
                var fin=display.gameObject.AddComponent<WorkshopPart>();fin.enabled=false;fin.definition=token.Definition;fin.attached=true;session.parts.Add(fin);
                var finVisual=new GameObject("Observed attached fins").transform;finVisual.SetParent(display,false);finVisual.localPosition=new Vector3(.04f,.1f,0);finVisual.localScale=Vector3.one*.65f;copies[fin]=finVisual;tokens.Remove(token);
                string finId="assembly-"+fin.GetEntityId();
                await Until(()=>Current()?.entities.Any(e=>e.id==finId)==true&&!Current().entities.Any(e=>e.id==pickupId),"Live virtual assembly change",5);
                await Until(()=>headsets.Where(h=>h.Network!=upstream.network).All(h=>h.Renderer.World.SourceFrame(upstream.network.ClientId).Find("Observed · "+finId)&&!h.Renderer.World.SourceFrame(upstream.network.ClientId).Find("Observed · "+pickupId)),"Assembly replaces pickup on headsets",5);
                check(phone.Visual.PartCount==12&&Current().entities.Single(e=>e.id==finId).visualKey=="F01","Assembly consumes the loose material and displays the attached part without a duplicate pickup");
                session.parts.Remove(fin);copies.Remove(fin);tokens.Add(token);token.AssemblyQuantity=2;
                await Until(()=>Current()?.entities.Any(e=>e.id==pickupId)==true&&!Current().entities.Any(e=>e.id==finId)&&JsonUtility.FromJson<JrcObservedPart>(Current().entities.Single(e=>e.id==pickupId).payload).quantity==2,"Live virtual disassembly",5);
                check(phone.Visual.PartCount==12,"Disassembly and material quantity changes replace the observed geometry in place");
                tokens.Clear();await Until(()=>Current()?.entities.Length==1&&phone.Visual.PartCount==11,"Virtual material recycle",5);
                await Until(()=>headsets.Where(h=>h.Network!=upstream.network).All(h=>h.Renderer.PartCount==7),"Material recycle reaches headsets",5);
                check(Current().entities[0].id==bottleId,"Recycling a material removes its observer replica while preserving the assembled rocket");
                display.gameObject.SetActive(false);await Until(()=>Current()?.entities.Length==0&&phone.Visual.PartCount==10,"Hidden assembly clears virtual source",5);
                await Until(()=>headsets.Where(h=>h.Network!=upstream.network).All(h=>h.Renderer.PartCount==6),"Assembly clearing reaches headsets",5);
                check(!Current().entities.Any(),"Hiding the rocket presentation clears its old observed geometry");
                // Switch to an independently registered stream, then back to a
                // virtual seat, using the same source ID and full-state replacement.
                upstream.publisher.sceneSource=oldSource;
                var registered=root.AddComponent<ExternalObserverAlignment>();registered.enabled=false;registered.referenceId=XRWorkshopCard.ReferenceId;registered.Alignment.MinimumSeconds=0;
                var reference=new Pose(new Vector3(2,.8f,-1),Quaternion.Euler(0,81,0));for(int n=0;n<4;n++)registered.Alignment.Observe(reference,n*.1f);
                upstream.publisher.alignment=registered;upstream.workstation=null;upstream.publisher.RestartStream();
                await Until(()=>phone.Visual.PartCount==13&&Current()?.entities.Length==3&&Quaternion.Angle(Current().worldOriginRotation,Quaternion.Inverse(reference.rotation))<.1f,"Virtual to registered scene source",7);
                check(Current().sourceWorldSpace&&phone.Viewer.Snapshots.Count==4,"Registration replaces the virtual source without a second copy or extra player source");
                upstream.publisher.alignment=null;upstream.workstation=local;upstream.publisher.RestartStream();
                await Until(()=>Current()?.entities.Any(e=>e.id=="bottle"&&Vector3.Distance(e.position,targetSeat.position+targetSeat.rotation*(new Vector3(0,.12f,0)*targetSeat.scale.x))<.002f)==true,"Registered to virtual scene source",7);
                await Until(()=>headsets.All(h=>h.Renderer.PartCount==9),"Headset geometry restored after source transitions",6);
                check(phone.Visual.PartCount==13&&phone.Viewer.Snapshots.Count==4,"Tracking fallback restores the existing virtual seat without stale registered geometry");
            }
            finally{upstream.contributing=true;if(capture)Field(capture,"publisher",null);upstream.publisher.sceneSource=oldSource;upstream.publisher.alignment=null;upstream.workstation=local;UnityEngine.Object.Destroy(root);}
            await Frames(3);
        }
        static async void RunObserverValidation()
        {
            var report=new CameraReport();string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSharedObserver"));Directory.CreateDirectory(folder);
            void Save()=>File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);Save();}
            var sessions=new List<HeightLanSession>();var viewers=new List<ObserverViewer>();var headsets=new List<HeadsetSceneFixture>();Application.LogCallback log=(m,st,t)=>{if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)report.errors.Add(m);};Application.logMessageReceived+=log;
            var previousPipeline=QualitySettings.renderPipeline;
            try
            {
                await Frames(5);var phone=UnityEngine.Object.FindAnyObjectByType<XRPhoneObserver>();Check(phone&&phone.Visual&&phone.Tracker,"The authored phone scene initializes the real AR observer and read-only renderer");
                var overlay=phone.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
                var joinPanel=overlay.Q("observer-join-panel");var joinForm=overlay.Q("observer-join-scroll");
                Check(!phone.Viewer.followReferenceRotation&&overlay.Q("observer-card-direction")==null,"MR phone viewing preserves physical world alignment without a saved card-direction override");
                Check(joinPanel.worldBound.width<=overlay.worldBound.width*.65f||joinPanel.worldBound.height<=overlay.worldBound.height*.48f,"The join panel preserves the camera centre instead of covering the phone viewport");
                Check(overlay.Q<UnityEngine.UIElements.Label>("observer-status").resolvedStyle.fontSize>=22&&overlay.Q<UnityEngine.UIElements.TextField>("observer-invite").Q(className:"unity-text-field__input").resolvedStyle.color.r>.9f,"Phone status and editable values have explicit readable type size and light text");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRObserverPlacementFixes/phone-join.png")));await Frames(4);
                var poseInputs=UnityEngine.Object.FindObjectsByType<UnityEngine.XR.ARFoundation.ARInputManager>(FindObjectsInactive.Include);
                Check(poseInputs.Length==1&&poseInputs[0].isActiveAndEnabled&&poseInputs[0].GetComponent<UnityEngine.XR.ARFoundation.ARSession>(),"Phone AR session has one enabled input manager to start device pose tracking");
                var poseDriver=phone.origin.Camera.GetComponent<TrackedPoseDriver>();
                Check(poseDriver&&poseDriver.isActiveAndEnabled&&poseDriver.trackingType==TrackedPoseDriver.TrackingType.RotationAndPosition&&poseDriver.positionInput.action.bindings.Any(b=>b.path=="<HandheldARInputDevice>/devicePosition")&&poseDriver.rotationInput.action.bindings.Any(b=>b.path=="<HandheldARInputDevice>/deviceRotation"),"Phone camera consumes handheld AR position and rotation through the enabled pose driver");
                var card=Resources.Load<XRWorkshopCard>(XRWorkshopCard.Resource);Check(card&&card.images.Any(i=>i.name==XRWorkshopCard.ReferenceId&&i.specifySize&&Vector2.Distance(i.size,new Vector2(.24f,.18f))<.00001f)&&card.images.Any(i=>i.name==XRWorkshopCard.PreferredImageName&&i.specifySize&&Mathf.Abs(i.size.y/i.size.x-996f/1578f)<.00001f)&&card.ImageReferences()[0].imageName==XRWorkshopCard.PreferredImageName,"The new card is preferred, both sized image identities remain available, and the new source aspect ratio is preserved");
                Check(card.images.dataStore.TryGetValue("com.rokid.openxr.arfoundation",out var db)&&db.Length>1000,"Official Rokid tools produced a nonempty serialized native image database");
                Check(AssetDatabase.LoadAssetAtPath<BuildProfile>(XRObserverSetup.AndroidProfile).scriptingDefines.SequenceEqual(new[]{"JRC_SPECTATOR"})&&AssetDatabase.LoadAssetAtPath<BuildProfile>(XRObserverSetup.IOSProfile).scenes.Single().path==XRObserverSetup.Scene,"Separate Android/iOS phone profiles contain only the observer scene");
                Check(!UnityEngine.Object.FindObjectsByType<WorkshopSession>(FindObjectsInactive.Include).Any()&&!UnityEngine.Object.FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include).Any(),"Phone scene has no gameplay session, player avatar or XR input interactable");
                var alignment=new StableObserverReference();var cardPose=new Pose(new Vector3(.2f,.65f,.3f),Quaternion.Euler(0,37,0));
                for(int i=0;i<7;i++)alignment.Observe(cardPose,i*.1f);Check(!alignment.Ready,"One image or less than 0.75 seconds cannot lock the reference");alignment.Observe(cardPose,.8f);Check(alignment.Ready,"Repeated stable horizontal observations lock a stationary reference");
                var local=new Vector3(.3f,.15f,-.2f);Check(Vector3.Distance(alignment.ToReference(cardPose.position+cardPose.rotation*local),local)<.00001f,"World/card transforms preserve metric positions and orientation");
                var locked=alignment.Pose;alignment.Observe(new Pose(Vector3.zero,Quaternion.identity),2);Check(alignment.Pose==locked,"After locking, loss or movement of the physical card cannot drag the fixed spectator view");
                alignment.Reset();var screenPose=new Pose(new Vector3(.1f,1.1f,.8f),Quaternion.Euler(90,23,0));
                for(int i=0;i<9;i++)alignment.Observe(screenPose,i*.1f);Check(alignment.Ready,"A stationary upright screen card establishes the same full-pose reference as a printed card");
                var worldPoint=new Vector3(.3f,.7f,.2f);var worldRotation=Quaternion.Euler(0,48,0);
                Check(Vector3.Distance(screenPose.position+screenPose.rotation*alignment.ToReference(worldPoint),worldPoint)<.00001f&&Quaternion.Angle(screenPose.rotation*alignment.ToReference(worldRotation),worldRotation)<.01f,"An upright reference preserves world geometry and the horizontal landscape orientation");
                alignment.Reset();
                for(int i=0;i<20;i++)alignment.Observe(new Pose(new Vector3(i*.02f,.5f,0),Quaternion.identity),3+i*.1f);Check(!alignment.Ready,"Large tracking jitter never establishes alignment");
                var qrRotation=cardPose.rotation*Quaternion.Inverse(card.questQrAxes);var qrPosition=cardPose.position+cardPose.rotation*card.qrCentreInCard;var reconstructedRotation=qrRotation*card.questQrAxes;
                Check(Vector3.Distance(qrPosition-reconstructedRotation*card.qrCentreInCard,cardPose.position)<.00001f&&Quaternion.Angle(reconstructedRotation,cardPose.rotation)<.001f,"Quest QR centre/axes map to the same full-card origin as AR Foundation");
                var stageAsset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JunkyardRocketClub/Prefabs/Tabletop/XRAssemblyStage.prefab");
                var fixture=UnityEngine.Object.Instantiate(stageAsset);var layout=fixture.GetComponentInChildren<XRAssemblySceneLayout>();var arena=layout.GetComponent<XRSharedArenaLayout>();
                var assemblyPose=new Pose(layout.assemblyAnchor.position,layout.assemblyAnchor.rotation);var materialPose=new Pose(layout.materialAnchor.position,layout.materialAnchor.rotation);var framePose=new Pose(layout.playSpaceAnchor.position,layout.playSpaceAnchor.rotation);
                var target=new Pose(new Vector3(.4f,.68f,.2f),Quaternion.Euler(0,51,0));arena.SetParticipants(new[]{1,2,3,4},3);arena.SetSharedCardFrame(target,Vector3.one*1.45f,true);
                Check(Vector3.Distance(layout.diorama.Root.position,target.position)<.00001f&&Quaternion.Angle(layout.diorama.Root.rotation,target.rotation)<.001f&&(layout.diorama.Root.lossyScale-Vector3.one*1.45f).magnitude<.00001f,"The shared card aligns public landscape position, yaw and physical scale");
                var slot=arena.SlotForSeat(1);var expectedPad=layout.diorama.Root.TransformPoint(new Vector3(0,.081f,-.355f));Check(Vector3.Distance(arena.launchPads[slot].position,expectedPad)<.00001f,"Seat one maps to the same physical launch position even when the local seat is three");
                Check(new Pose(layout.assemblyAnchor.position,layout.assemblyAnchor.rotation)==assemblyPose&&new Pose(layout.materialAnchor.position,layout.materialAnchor.rotation)==materialPose&&new Pose(layout.playSpaceAnchor.position,layout.playSpaceAnchor.rotation)==framePose,"Card alignment preserves the personal assembly, material/UI anchors and tracking origin");
                arena.SetSharedCardFrame(default,Vector3.one,false);Check(!arena.SharedCardAligned,"Leaving shared alignment restores the original layout path");fixture.SetActive(false);UnityEngine.Object.Destroy(fixture);await Frames(2);
                var marker=XRQuestCardFeature.ConvertMarkerPose(new Pose(new Vector3(1,2,3),Quaternion.identity),new Vector4(.01f,.02f,.12f,.12f),true);
                Check(Vector3.Distance(marker.position,new Vector3(1.07f,2.08f,-3))<.00001f&&Quaternion.Angle(marker.rotation,Quaternion.Euler(0,180,0))<.001f,"Native QR bounds use the actual code centre with the official right/left-handed conversion");
                var native=typeof(XRQuestCardFeature).GetNestedType("Native",BindingFlags.NonPublic);
                Check(Marshal.SizeOf(native.GetNestedType("Trackable",BindingFlags.NonPublic))==144&&Marshal.SizeOf(native.GetNestedType("Listener",BindingFlags.NonPublic))==104,"Quest C ABI structure layouts match official MRUK 83 on 64-bit platforms");
                for(int i=0;i<9;i++)phone.Tracker.Alignment.Observe(new Pose(new Vector3(0,.6f,0),Quaternion.identity),i*.1f);
                var camera=phone.origin.Camera;camera.GetComponent<TrackedPoseDriver>().enabled=false;camera.transform.SetPositionAndRotation(new Vector3(1.3f,1.45f,-1.5f),Quaternion.LookRotation(new Vector3(0,.85f,.1f)-new Vector3(1.3f,1.45f,-1.5f)));camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.3f,.32f,.32f);
                var catalog=new GameObject("Observer validation catalog").AddComponent<HeightPartCatalog>().Load(phone.assets.parts);
                HeightLanSession Peer(){var net=new GameObject("TLS validation endpoint").AddComponent<HeightLanSession>();net.Configure(catalog,phone.assets.matchWorld,Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource));sessions.Add(net);return net;}
                var host=Peer();await host.Host("房主","1234",HeightMatchMode.HeightChallenge);await Until(()=>host.Connected||host.Failure!=null,"Host hello",15);Check(host.Connected,"Host connected: "+host.Failure);
                for(int i=0;i<3;i++){var peer=Peer();await peer.Join(host.Invite,"玩家"+(i+2),"1234");await Until(()=>peer.Connected,"Player hello",12);}
                await Until(()=>host.State.members.Count==4,"Four gameplay seats",5);Check(host.State.members.Count==4,"Four real TLS players occupy the original four seats");
                await Until(()=>phone.AvailableRooms.Any(r=>r.Invite==host.SpectatorInvite),"Full-room package discovery",12);
                Check(phone.AvailableRooms.Any(r=>r.Invite==host.SpectatorInvite),"Package discovery finds the dedicated observer endpoint in a full four-player room");
                Check(phone.GetComponent<HeightLanSession>()==null&&phone.Viewer is ObserverViewer,"The phone directly uses Package Viewer without a gameplay network session");
                ObserverEntityState Part(string id,string key,Vector3 position,JrcObservedPart payload)=>new ObserverEntityState{id=id,visualKey=key,position=position,rotation=Quaternion.identity,scale=Vector3.one*.65f,payload=JsonUtility.ToJson(payload),variant=key+"/"+payload.pickup+"/"+payload.quantity};
                var sample=new[]{Part("bottle","B01",new Vector3(0,.12f,0),new JrcObservedPart{parentDefinitionId="B01",liquid=.35f}),Part("fins","F01",new Vector3(.28f,.14f,0),new JrcObservedPart{pickup=true,quantity=3}),Part("nozzle",catalog.First(d=>d.kind==PartKind.Nozzle).id,new Vector3(0,.10f,0),new JrcObservedPart{parentDefinitionId="B01",jetRate=60})};
                var sources=new List<JrcObserverFixtureSource>();
                var virtualSeats=new Dictionary<int,JrcObserverWorkstation>();
                foreach(var member in host.State.members)virtualSeats[member.seat]=new JrcObserverWorkstation{roomId=host.State.roomId,position=new Vector3(member.seat*.5f,.7f,-member.seat*.3f),rotation=Quaternion.Euler(0,-90*(member.seat-1),0),scale=Vector3.one*.7f};
                host.SpectatorSeatFrame=seat=>virtualSeats.GetValueOrDefault(seat);

                foreach(var net in sessions.Take(4))
                {
                    var source=net.gameObject.AddComponent<JrcObserverFixtureSource>();source.entities=JsonUtility.FromJson<EntityFixture>(JsonUtility.ToJson(new EntityFixture{entities=sample})).entities;
                    if(net.IsHost)source.entities=source.entities.Append(new ObserverEntityState{id="landscape",visualKey=JrcObserverContent.LandscapeKey,scale=Vector3.one*1.5f,payload=JsonUtility.ToJson(new JrcObservedLandscape{seats=new[]{1,2,3,4}})}).ToArray();
                    var publisher=net.IsHost?net.SpectatorPublisher:net.gameObject.AddComponent<ObserverPublisher>();publisher.SetSourceId(net.ClientId);publisher.publishSourceWorld=true;publisher.alignment=null;publisher.sceneSource=source;source.network=net;source.publisher=publisher;
                    if(!net.IsHost)
                    {
                        int seat=net.State.members.Single(m=>m.id==net.ClientId).seat;
                        source.workstation=new JrcObserverWorkstation{roomId=host.State.roomId,position=new Vector3(4+seat*.3f,1,-2),rotation=Quaternion.Euler(0,seat*53,0),scale=Vector3.one*(seat==2?.7f:1f)};
                        foreach(var entity in source.entities){entity.position=source.workstation.position+source.workstation.rotation*(entity.position*source.workstation.scale.x);entity.rotation=source.workstation.rotation*entity.rotation;entity.scale*=source.workstation.scale.x;}
                    }
                    source.roomCatalog=catalog;source.roomWorkstation=net.IsHost?new JrcObserverWorkstation{roomId=host.State.roomId}:source.workstation;
                    sources.Add(source);
                }
                foreach(var source in sources)headsets.Add(CreateHeadsetSceneFixture(source.network,catalog));
                await Until(()=>headsets.All(h=>h.Network.WorkstationScenes.Count==3&&h.Renderer.PartCount==9),"Four unregistered headset scene consumers",15);
                Check(host.SpectatorViewerCount==0&&!phone.Viewer.Connected&&sources.All(s=>!s.publisher.HasPhysicalReference),"Four player scene streams work without a phone observer or a registered image on any publisher");
                foreach(var h in headsets)
                {
                    Check(h.Network.WorkstationScenes.Keys.All(id=>id!=h.Network.ClientId)&&h.Renderer.World.ReferenceRoot.childCount==3,"Each headset displays the other three workstations without replicating its own assembly");
                    foreach(var peer in sources.Where(s=>s.network!=h.Network))
                    {
                        int remoteSeat=peer.network.State.members.Single(m=>m.id==peer.network.ClientId).seat;var localSeat=h.Seat(remoteSeat);var point=localSeat.position+localSeat.rotation*(sample[0].position*localSeat.scale.x);
                        await Until(()=>Vector3.Distance(h.Renderer.World.SourceFrame(peer.network.ClientId).Find("Observed · bottle").position,point)<.003f,"Local headset virtual seat pose",5);
                        Check(Quaternion.Angle(h.Renderer.World.SourceFrame(peer.network.ClientId).rotation,localSeat.rotation)<.1f,"Remote geometry uses the existing local roster seat orientation");
                    }
                    Check(!h.Renderer.World.ReferenceRoot.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled)&&!h.Renderer.World.ReferenceRoot.GetComponentsInChildren<XRBaseInteractable>(true).Any(i=>i.enabled),"Remote headset geometry cannot capture local UI or material interactions");
                }
                await VerifyHeadsetProductionWithoutObserver(sources[0],headsets,catalog,Check);
                await VerifyHeadsetProductionWithoutObserver(sources[1],headsets,catalog,Check);
                headsets[0].Renderer.enabled=false;
                Check(headsets[0].Renderer.PartCount==0&&!headsets[0].Renderer.World.ReferenceRoot.gameObject.activeSelf,"Disabling headset presentation immediately clears its detached read-only visual root");
                headsets[0].Renderer.enabled=true;await Until(()=>headsets.All(h=>h.Renderer.PartCount==9),"Headset presentation resume",6);
                Check(host.SpectatorViewerCount==0,"Re-enabling headset presentation restores current remote scenes without starting a phone observer");
                var frozen=sources[1];frozen.contributing=false;await Task.Delay(180);
                var relocated=headsets[0];var oldPosition=relocated.Layout.playSpaceAnchor.position;var oldRotation=relocated.Layout.playSpaceAnchor.rotation;
                relocated.Layout.playSpaceAnchor.SetPositionAndRotation(oldPosition+new Vector3(.15f,0,.1f),oldRotation*Quaternion.Euler(0,17,0));relocated.Arena.ApplyDimensions();
                int frozenSeat=frozen.network.State.members.Single(m=>m.id==frozen.network.ClientId).seat;var movedSeat=relocated.Seat(frozenSeat);
                await Until(()=>Vector3.Distance(relocated.Renderer.World.SourceFrame(frozen.network.ClientId).position,movedSeat.position)<.003f,"Station follows local scene relocation",.8);
                Check(frozen.contributing==false,"Local seat relocation rebases remote geometry without waiting for another source packet");
                relocated.Layout.playSpaceAnchor.SetPositionAndRotation(oldPosition,oldRotation);relocated.Arena.ApplyDimensions();
                await Until(()=>headsets.Where(h=>h.Network!=frozen.network).All(h=>h.Renderer.PartCount==6),"Player scene stale timeout",5);
                Check(headsets.Single(h=>h.Network==frozen.network).Renderer.PartCount==9,"A stale source removes only its remote geometry while other workstations remain visible");
                frozen.contributing=true;await Until(()=>headsets.All(h=>h.Renderer.PartCount==9),"Player scene recovery",8);
                Check(host.SpectatorViewerCount==0,"Player scene recovery remains independent of spectator presence and capacity");
                sources[0].publisher.alignment=phone.Tracker;
                await phone.Connect(host.SpectatorInvite,"1234");await Until(()=>phone.Viewer.Connected&&host.SpectatorHost.ViewerCount==1,"Package observer hello",10);
                await Until(()=>joinForm.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.None,"Compact connected observer UI",4);
                await Frames(4);
                File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRObserverPlacementFixes/phone-layout.txt")),"viewport="+overlay.worldBound+" panel="+joinPanel.worldBound+" max="+joinPanel.resolvedStyle.maxHeight+" status="+overlay.Q<UnityEngine.UIElements.Label>("observer-status").text+" disconnect="+overlay.Q<UnityEngine.UIElements.Button>("disconnect").resolvedStyle.display);
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRObserverPlacementFixes/phone-connected.png")));await Frames(4);
                Check(joinPanel.worldBound.height<overlay.worldBound.height*.3f&&overlay.Q<UnityEngine.UIElements.Button>("disconnect").resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.Flex,"Connecting removes the join form and leaves only compact status and the existing disconnect control");
                Check(host.State.members.Count==4,"Package Viewer joins without occupying a gameplay seat");
                Check(typeof(ObserverViewer).GetMethod("SendCommand")==null,"Package Viewer exposes no gameplay command API");
                var address=ObserverInvite.Parse(host.SpectatorInvite);using(var raw=await ObserverTlsConnection.Connect(address.Address,address.Port,address.Pin,System.Threading.CancellationToken.None))
                {
                    await raw.Send("{\"type\":\"hello\",\"protocol\":"+ObserverProtocol.Version+",\"applicationId\":\""+phone.Viewer.catalog.applicationId+"\",\"signature\":\""+phone.Viewer.catalog.Signature+"\",\"password\":\"1234\"}");
                    await Until(()=>host.SpectatorHost.ViewerCount==2,"Raw spectator hello",5);await raw.Send("{\"type\":\"command\",\"protocol\":"+ObserverProtocol.Version+"}");await Until(()=>raw.Closed,"Read-only server rejection",5);
                }
                Check(phone.Viewer.Connected&&host.State.phase==HeightMatchPhase.Lobby,"Package server rejects injected commands without affecting players or another viewer");
                ObserverViewer Viewer(){var v=new GameObject("Package viewer validation").AddComponent<ObserverViewer>();v.catalog=phone.Viewer.catalog;v.gameObject.AddComponent<JrcObserverPresentation>().Setup(v,catalog,card);viewers.Add(v);return v;}
                var second=Viewer();await second.Connect(host.SpectatorInvite,"1234");await Until(()=>second.Connected&&host.SpectatorHost.ViewerCount==2,"Second viewer",8);
                var excess=Viewer();await excess.Connect(host.SpectatorInvite,"1234");await Until(()=>excess.Failure!=null,"Viewer cap",8);Check(!excess.Connected&&host.State.members.Count==4,"Package capacity remains independent of the four gameplay seats");second.Disconnect();excess.Disconnect();await Until(()=>host.SpectatorHost.ViewerCount==1,"Second viewer cleanup",5);
                await Until(()=>phone.Viewer.Snapshots.Count==4&&phone.Visual.PartCount==13,"Four Package source snapshots",12);
                Check(phone.Viewer.Snapshots.Count==4&&phone.Visual.PartCount==13,"All four authenticated sources and the host landscape arrive through Package Host/Viewer");
                foreach(var remote in sources.Skip(1))
                {
                    int seat=remote.network.State.members.Single(m=>m.id==remote.network.ClientId).seat;var remoteSeat=virtualSeats[seat];var expected=remoteSeat.position+remoteSeat.rotation*(sample[0].position*remoteSeat.scale.x);
                    await Until(()=>Vector3.Distance(phone.Viewer.World.SourceFrame(remote.network.ClientId).Find("Observed · bottle").position,expected)<.002f,"Unregistered guest workstation",5);
                    Check(!remote.publisher.HasPhysicalReference&&phone.Viewer.Snapshots[remote.network.ClientId].physicalReference,"A guest that never scanned a card contributes its live assembly and materials through the authenticated host seat mapping: "+seat);
                }
                await VerifyUnregisteredSceneCapture(sources[1],phone,virtualSeats,catalog,headsets,Check);
                await Frames(8);Check(!phone.Visual.GetComponentsInChildren<Collider>(true).Any()&&!phone.Visual.GetComponentsInChildren<Rigidbody>(true).Any()&&!phone.Visual.GetComponentsInChildren<XRBaseInteractable>(true).Any(),"All replicated visuals remain noninteractive");
                var restored=phone.Viewer.World.SourceFrame(host.ClientId);var known=restored.Find("Observed · bottle");Check(known&&Vector3.Distance(known.position,sample[0].position)<.001f&&Vector3.Distance(restored.position,Vector3.zero)<.001f,"Package MR restores the headset world origin and its original scene positions, rather than placing content on the image");
                host.SpectatorPublisher.Emit("APOGEE",phone.Tracker.Alignment.Pose.position+Vector3.up*.3f,Quaternion.identity,"record");await Until(()=>phone.Visual.Effects.RecordCount==1,"Visual event",5);
                Check(phone.Visual.Effects.RecordCount==1,"The Package event channel triggers existing record confetti");await Frames(15);Check(phone.Visual.Effects.RecordCount==1,"Repeated event snapshots do not replay a one-shot effect");
                // The host scene is also the observation source for remote
                // virtual seats whose users have never registered a card.
                var neutralJoints=new Vector3[26];XRAvatarHand.Neutral(true,neutralJoints);var packedJoints=XRAvatarHandCodec.Encode(neutralJoints,XRAvatarHandCodec.AllJoints);
                var hostScene=sources[0];var originals=hostScene.entities;var seatAvatars=new List<ObserverEntityState>();
                foreach(var member in host.State.members)
                {
                    var turn=Quaternion.Euler(0,-90*(member.seat-1),0);var origin=new Vector3(.2f*(member.seat-1),.7f,-.2f*(member.seat-1));
                    var gameplay=new XRTabletopPose{avatarId="crew",reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,.5f,0),left=new Vector3(-.2f,.2f,.1f),right=new Vector3(.2f,.2f,.1f),leftJoints=packedJoints,rightJoints=packedJoints,leftJointMask=XRAvatarHandCodec.AllJoints,rightJointMask=XRAvatarHandCodec.AllJoints};
                    var observed=JsonUtility.FromJson<XRTabletopPose>(JsonUtility.ToJson(gameplay));observed.space=XRSharedPoseFrame.Capture(host.State.roomId,XRWorkshopCard.ReferenceId,card.CalibrationSignature(),phone.Tracker.Alignment.Pose,new Pose(origin,turn),Vector3.one*.7f);
                    seatAvatars.Add(new ObserverEntityState{id="virtual-seat-"+member.id,visualKey=JrcObserverContent.AvatarKey,position=origin,rotation=turn,scale=Vector3.one*.7f,variant="crew",payload=JsonUtility.ToJson(new JrcObservedAvatar{id=member.id,name=member.name,seat=member.seat,pose=observed})});
                    Check(gameplay.space==null,"Host scene observation leaves the unlocalized gameplay pose unchanged: "+member.seat);
                }
                hostScene.entities=originals.Concat(seatAvatars).ToArray();
                Check(JrcObserverContent.Valid(host.SpectatorPublisher.Capture(),catalog,true),"The host scene snapshot accepts its own avatar and three remote virtual-seat avatars");
                await Until(()=>phone.Visual.GetComponentsInChildren<XRTabletopAvatar>(true).Count(a=>a.Fresh)==4,"Four observed seat avatars",15);
                var observedAvatars=phone.Visual.GetComponentsInChildren<XRTabletopAvatar>(true);
                Check(observedAvatars.Length==4&&phone.Visual.PartCount==17,"The real Package viewer and avatar factory display all four room members alongside the existing scene");
                foreach(var entity in seatAvatars)
                {
                    var restoredAvatar=observedAvatars.Single(a=>Vector3.Distance(a.transform.position,entity.position)<.001f);
                    Check(restoredAvatar.Target.leftJointMask==XRAvatarHandCodec.AllJoints&&restoredAvatar.Target.rightJointMask==XRAvatarHandCodec.AllJoints&&Quaternion.Angle(restoredAvatar.transform.rotation,entity.rotation)<.1f&&(restoredAvatar.transform.lossyScale-entity.scale).sqrMagnitude<.00001f,"Actual observed avatar keeps its seat pose, scale and finger synchronization: "+entity.id);
                }
                hostScene.entities=originals;await Until(()=>phone.Visual.PartCount==13,"Observed avatar cleanup",6);
                var malformed=host.SpectatorPublisher.Capture();malformed.entities[0]=JsonUtility.FromJson<ObserverEntityState>(JsonUtility.ToJson(sample[0]));malformed.entities[0].position.x=float.NaN;Check(!malformed.Valid(),"Non-finite generic snapshots are rejected");
                malformed=host.SpectatorPublisher.Capture();malformed.entities[0]=JsonUtility.FromJson<ObserverEntityState>(JsonUtility.ToJson(sample[0]));malformed.entities[1]=JsonUtility.FromJson<ObserverEntityState>(JsonUtility.ToJson(sample[0]));Check(!malformed.Valid(),"Duplicate entity identifiers are rejected");
                var physicalPose=new XRTabletopPose{avatarId="crew",reference=1,sequence=70,headTracked=true,head=new Vector3(.1f,.6f,.3f),space=new XRSharedPoseFrame{roomId=host.State.roomId,referenceId=XRWorkshopCard.ReferenceId,calibrationId=card.CalibrationSignature(),origin=new Vector3(1,.7f,-.3f),rotation=Quaternion.Euler(0,73,0)}};
                await sessions[2].SendTabletopPose(physicalPose);await Until(()=>host.TryGetTabletopPose(sessions[2].ClientId,out var current)&&current.sequence==70,"Physical peer pose",5);
                Check(host.TryGetTabletopPose(sessions[2].ClientId,out var received)&&received.space==null&&Vector3.Distance(received.head,physicalPose.head)<.00001f,"Gameplay pose networking retains workstation coordinates and excludes observer-only spatial metadata");
                await Task.Delay(120);physicalPose.sequence++;physicalPose.space.roomId="wrong-room";await sessions[2].SendTabletopPose(physicalPose);await Until(()=>host.TryGetTabletopPose(sessions[2].ClientId,out var current)&&current.sequence==71,"Observer metadata cannot gate gameplay pose",5);
                Check(host.TryGetTabletopPose(sessions[2].ClientId,out received)&&received.sequence==71&&received.space==null,"Ignored observer metadata cannot change or block gameplay pose transport");
                var anchor=new SharedTabletopAnchor{roomId=host.State.roomId,referenceId=XRWorkshopCard.ReferenceId,calibrationId=card.CalibrationSignature(),position=new Vector3(.1f,0,.2f),rotation=Quaternion.Euler(0,30,0),scale=Vector3.one*1.5f};await host.SendSharedTabletopAnchor(anchor);await Until(()=>sessions[1].SharedTabletopAnchor!=null,"Shared tabletop",5);
                Check(sessions[1].SharedTabletopAnchor.playerId==host.ClientId,"Shared tabletop gameplay state retains host authority without an observer DTO");
                foreach(var peer in sessions.Skip(1).Take(3)){await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending,"Confirm",5);}await host.SendCommand("start");await Until(()=>host.State.phase==HeightMatchPhase.Building,"Start",6);
                Check(host.State.members.Count==4&&host.State.phase==HeightMatchPhase.Building,"Observers do not block gameplay confirmation or match start");
                await Until(()=>phone.AvailableRooms.Any(r=>r.Invite==host.SpectatorInvite),"In-progress Package discovery",10);Check(phone.AvailableRooms.Any(r=>r.Invite==host.SpectatorInvite),"Package discovery remains available during the running match");
                phone.Disconnect();await Frames(10);Check(host.State.phase==HeightMatchPhase.Building&&host.State.members.All(m=>m.connected),"Viewer disconnect does not disconnect a gameplay member");await phone.Connect(host.SpectatorInvite,"1234");await Until(()=>phone.Viewer.Connected&&phone.Viewer.Snapshots.Count==4&&phone.Visual.PartCount==13,"Late viewer",10);
                Check(phone.Viewer.Snapshots.Count==4,"A late Package viewer receives full state from all active sources");
                await Until(()=>phone.Visual.CardRoot.gameObject.activeInHierarchy&&phone.Visual.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled),"Visible frame",5);await Frames(4);CaptureObserver(camera,Path.Combine(folder,"editor-observer.png"));
                var removed=sources[3];removed.contributing=false;await Until(()=>!phone.Viewer.Snapshots.ContainsKey(sessions[3].ClientId)&&phone.Visual.PartCount==10,"Stale upstream cleanup",5);Check(phone.Visual.PartCount==10,"Stale upstreams are removed by the Package source manifest");removed.contributing=true;await Until(()=>phone.Visual.PartCount==13,"Source recovery",5);
                sources[2].publisher.RestartStream();await Until(()=>phone.Viewer.Snapshots[sessions[2].ClientId].streamId==sources[2].publisher.Capture().streamId,"Source stream restart",5);await Frames(5);Check(phone.Visual.PartCount==13,"A restarted source replaces its previous visuals without duplication");
                phone.Disconnect();await Frames(5);Check(phone.Visual.PartCount==0,"Package disconnect clears all replicas");
                var wrong=Viewer();await wrong.Connect(host.SpectatorInvite,"wrong");await Until(()=>wrong.Failure!=null,"Password rejection",8);Check(!wrong.Connected&&host.State.members.Count==4,"Package authentication enforces the existing room password");
                var nextRoom=Peer();await nextRoom.Host("另一个空间","1234",HeightMatchMode.HeightChallenge);await Until(()=>nextRoom.Connected,"Another physical room",10);
                Check(phone.Tracker.Ready,"Disconnecting from the same physical session does not destroy its localization");
                await phone.Connect(nextRoom.SpectatorInvite,"1234");await Until(()=>phone.Viewer.Connected&&!phone.Tracker.Ready,"Another room requires its own localization",8);
                Check(phone.Visual.PartCount==0,"Switching rooms clears old observed content and cannot silently reuse the previous room's localization");
                Check(report.errors.Count==0,"No runtime errors during the observer integration checks");report.passed=true;File.WriteAllText(Path.Combine(folder,"network-diagnostics.txt"),"PASS\n"+string.Join("\n\n",sessions.Select(n=>n.Diagnostics)));
            }
            catch(Exception e){report.failure=e.ToString();File.WriteAllText(Path.Combine(folder,"network-diagnostics.txt"),string.Join("\n\n",sessions.Select(n=>n.Diagnostics+" failure="+n.Failure)));}
            finally
            {
                foreach(var h in headsets)if(h.Root)UnityEngine.Object.Destroy(h.Root);
                foreach(var viewer in viewers)if(viewer){viewer.Disconnect();UnityEngine.Object.Destroy(viewer.gameObject);}
                foreach(var net in sessions)if(net)net.Dispose();QualitySettings.renderPipeline=previousPipeline;Application.logMessageReceived-=log;Save();busy=false;Write(new Job{id=SessionState.GetString(ObserverArmed+".id","menu"),command="validate-phone-observer"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
        [Serializable]sealed class EntityFixture{public ObserverEntityState[] entities;}
        static void CaptureObserver(Camera camera,string path)
        {
            var target=new RenderTexture(1280,900,24);target.Create();var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};RenderPipeline.SubmitRenderRequest(camera,request);var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.Destroy(image);target.Release();UnityEngine.Object.Destroy(target);
        }
    }
}
#endif
