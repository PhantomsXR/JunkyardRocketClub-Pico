#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;

namespace JunkyardRocketClub.Editor
{
    public static partial class ClubEconomyValidation
    {
        const string FlatKey="JRC.Economy.Flat";
        static void StartFlat(bool phone)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before a flat UI check");
            var scene=EditorSceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Current scene has unsaved edits; left untouched");
            SessionState.SetString(FlatKey+".restore",scene.path);SessionState.SetBool(FlatKey+".oldPreview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey));
            SessionState.SetBool(FlatKey+".phone",phone);SessionState.SetBool(FlatKey,true);
            EditorSceneManager.OpenScene(HeightWorkshopEditor.Scene);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            EditorApplication.isPlaying=true;
        }
        static void FlatStateChanged(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(FlatKey,false))
            {SessionState.SetBool(FlatKey,false);EditorApplication.delayCall+=RunFlat;}
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                string scene=SessionState.GetString(FlatKey+".restore","");if(string.IsNullOrEmpty(scene))return;
                SessionState.SetString(FlatKey+".restore","");EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool(FlatKey+".oldPreview",false));
                if(EditorSceneManager.GetActiveScene().path!=scene)EditorSceneManager.OpenScene(scene);
            }
        }
        static async void RunFlat()
        {
            var result=new Report();bool phone=SessionState.GetBool(FlatKey+".phone",false);string folder=Path.GetFullPath("../Design/SuppliesV1/"+(phone?"Phone":"PC"));Directory.CreateDirectory(folder);
            WorkshopSession session=null;ClubProgress original=null;Mouse mouse=null;Touchscreen touch=null;
            var oldBackground=InputSystem.settings.backgroundBehavior;var oldInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            var errors=new System.Collections.Generic.List<string>();Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception)errors.Add(message);};Application.logMessageReceived+=log;
            void Save()=>File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));
            void Check(bool value,string message){if(!value)throw new Exception(message);result.checks.Add(message);Save();}
            async Task Frames(int count=6){for(int i=0;i<count;i++)await Task.Yield();await Task.Delay(150);}
            try
            {
                for(int i=0;i<100;i++){session=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();if(session?.heightWorkshop?.UI?.Document!=null&&session.progress!=null)break;await Task.Delay(100);}
                Check(session?.heightWorkshop?.UI!=null,"Production flat workshop initialized");original=session.progress;
                var wallet=new ClubProgress(Path.Combine(Path.GetTempPath(),"economy-flat-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);
                wallet.data.tutorialSkipped=true;wallet.data.waterRocketHelpIntroduced=true;session.progress=wallet;
                var ui=session.heightWorkshop.UI;ui.CloseModal();ui.Refresh();await Frames();Check(ui.Touch==phone,"The requested PC/phone input mode is active");
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                if(phone)touch=InputSystem.AddDevice<Touchscreen>("Economy validation touch");else{mouse=InputSystem.AddDevice<Mouse>("Economy validation mouse");mouse.MakeCurrent();}
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();await Frames();
                async Task Tap(string id)
                {
                    var e=ui.Document.rootVisualElement.Q(id);Check(e!=null&&HeightWorkshopUI.Visible(e)&&e.enabledInHierarchy,"Reachable flat UI action: "+id);
                    e.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(e);await Frames();Vector2 at=ui.ElementScreenPoint(e);
                    if(phone){InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=Phase.Began,position=at,pressure=1});await Frames(3);InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=Phase.Ended,position=at});}
                    else{InputSystem.QueueStateEvent(mouse,new MouseState{position=at});await Frames(2);InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=1});await Frames(3);InputSystem.QueueStateEvent(mouse,new MouseState{position=at});}
                    await Frames();
                }
                void Capture(string name){var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);}
                await Tap("points");Check(ui.ModalOpen&&ui.Document.rootVisualElement.Q("economy-balance")!=null,"Mouse/touch wallet opens the production commission and shop interface");Capture("01-commissions");
                await Tap("economy-tab-1");await Tap("economy-material-B03");await Tap("economy-buy");await Tap("modal-confirm");
                Check(wallet.data.coins==35-wallet.UnlockPrice(session.shop.catalog.First(p=>p.id=="B03"))&&wallet.StockCount("B03")==1,"Flat native confirmation purchases a material at its physical unit price");Capture("02-material-purchase");
                await Tap("economy-tab-2");await Tap("economy-item-palette:gold");
                Check(ui.Document.rootVisualElement.Q<Image>("economy-avatar-image")?.image!=null,"PC/phone item detail renders the actual modular avatar preview");
                Check(ui.Document.rootVisualElement.Q<Button>("economy-buy")==null,"Insufficient funds never exposes a misleading purchase action");Capture("03-avatar-preview");
                await Tap("economy-wish-add");Check(wallet.data.wishedItem=="palette:gold"&&wallet.data.coins==35-wallet.UnlockPrice(session.shop.catalog.First(p=>p.id=="B03")),"A cosmetic wishlist does not spend the material budget");
                await Tap("economy-tab-3");wallet.data.coins=500;await Tap("economy-item-scene:dusk");await Tap("economy-buy");await Tap("modal-confirm");
                Check(wallet.data.coins==50&&wallet.data.sceneTheme=="dusk","PC/phone scene purchase equips the correct theme and saves its cost");Capture("04-scene-purchase");
                var saved=new ClubProgress(wallet.SavePath,true);Check(saved.data.coins==50&&saved.StockCount("B03")==1&&saved.OwnsTheme("dusk"),"Cross-category purchases persist in the same career wallet");
                await Tap("modal-close");Check(!ui.ModalOpen,"Closing the shop restores the workshop");
                wallet.data.coins=0;await Tap("points");await Tap("support-start");
                Check(wallet.SupportActive&&session.heightWorkshop.Step==HeightStep.Power,"Mouse/touch support action supplies the fixed loan kit without funding a high-risk custom design");Capture("05-support-kit");
                await Tap("points");await Tap("support-end");Check(!wallet.SupportActive,"Mouse/touch support exit returns the borrowed kit and restores the earlier blueprint");
                wallet.data.coins=20;await Tap("points");await Tap("recovery-starter");
                Check(wallet.data.coins==20&&!wallet.Owns(session.shop.catalog.First(p=>p.id=="U06")),"Recovery preset confirmation does not spend coins before acceptance");
                await Tap("modal-confirm");
                Check(wallet.data.coins==15&&wallet.StockCount("U06")==1&&session.CaptureDesign().nodes.Any(n=>n.definitionId=="U06")&&wallet.SelectedContract!=null,"Mouse/touch recovery preset buys one streamer and loads the usable basic blueprint");Capture("06-recovery-starter");
                await Tap("points");await Tap("recovery-starter");await Tap("modal-confirm");
                Check(wallet.data.coins==15&&wallet.StockCount("U06")==1,"Reloading a known recovery preset charges no second purchase");
                await Tap("points");await Tap("economy-tab-1");
                foreach(string id in new[]{"R04","U08"}){await Tap("economy-material-"+id);await Tap("economy-buy");await Tap("modal-confirm");}
                Check(wallet.data.coins==11&&wallet.StockCount("R04")==1&&wallet.StockCount("U08")==1,"Mouse/touch shop buys two functional consumables at two coins each");
                await Tap("modal-close");var paid=HeightWorkshop.RecoveryStarterDesign(session.shop.catalog);paid.tape="R04";paid.gasId="helium";
                paid.nodes.Add(new BuildNode{instanceId="test-impact-pad",definitionId="U08",parentId="root",socket="body"});
                Check(session.RestoreDesign(paid),"Production blueprint installs the bought consumables and selected gas");
                session.heightWorkshop.Advance();await Frames();session.heightWorkshop.SetPressure(48);session.heightWorkshop.Advance();await Frames();
                var labels=ui.Document.rootVisualElement.Query<Label>().ToList();
                Check(ui.ModalOpen&&labels.Any(l=>l.text.Contains("推进剂 1"))&&labels.Any(l=>l.text.Contains("一次性纤维加固带")&&l.text.Contains("蜂窝缓冲垫")),"Mouse/touch launch quote discloses actual gas cost and both owned consumable uses");Capture("07-supply-quote");
                await Tap("modal-close");Check(wallet.data.coins==11&&wallet.StockCount("R04")==1&&wallet.StockCount("U08")==1&&wallet.data.pendingMaterials==null,"Cancelling paid launch confirmation consumes neither cash, gas nor stocked materials");
                session.heightWorkshop.Advance();await Frames();await Tap("modal-confirm");
                for(int i=0;i<240&&session.IsTransferring;i++)await Frames(1);
                Check(session.phase==SessionPhase.Mounted&&wallet.data.coins==11&&wallet.StockCount("R04")==1,"Confirming and mounting does not spend supplies before actual takeoff");
                session.Vent();await Frames();Check(wallet.data.coins==11&&wallet.StockCount("U08")==1&&session.ApprovedPropellantCost==0,"Venting a paid prepared flight clears approval without charging or consuming stock");
                for(int i=0;i<300&&!session.CanEdit;i++)await Frames(1);
                Check(session.CanEdit,"The returned rocket finishes bench transfer before refreshing objectives");
                await Tap("points");await Tap("contract-refresh");Check(wallet.data.coins==11&&wallet.data.contracts.Count>=3,"Mouse/touch refreshes unstarted jobs without charging the wallet");
                Check(errors.Count==0,"No runtime errors during flat economy flows");result.passed=true;
            }
            catch(Exception e){result.error=e.ToString()+"\nphase="+session?.phase+" canEdit="+session?.CanEdit+" transfer="+session?.IsTransferring;Debug.LogException(e);}
            finally
            {
                if(session&&original!=null)session.progress=original;if(mouse!=null)InputSystem.RemoveDevice(mouse);if(touch!=null)InputSystem.RemoveDevice(touch);
                InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldInput;Application.logMessageReceived-=log;
                Save();EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
