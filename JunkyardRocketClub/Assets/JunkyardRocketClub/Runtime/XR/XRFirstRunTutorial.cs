using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // A separate, disposable practice session. Mobile tutorial progress is untouched.
    public sealed class XRFirstRunTutorial:MonoBehaviour
    {
        public enum Stage { None,Welcome,Materials,Bottle,Take,Grab,Attach,Nozzle,Fins,Rotate,Assembly,Water,Air,Launch,Flight,Complete }
        public Stage Step {get;private set;}
        public bool Active=>Step!=Stage.None;
        public bool Practicing=>Active&&Step!=Stage.Welcome;
        public bool AllowsPrimary=>Step==Stage.Assembly||Step==Stage.Launch;
        public string TargetPart=>Step<=Stage.Attach?"B01":Step==Stage.Nozzle?"P01":Step==Stage.Fins?"F01":null;
        XRTabletopWorkshop table;WorkshopSession S=>table.Session;HeightWorkshop Club=>S.heightWorkshop;
        XRToolkitWorkshopUI UI=>table.Workspace.UI.Toolkit;
        ClubProgress permanent,practice;Action restore,restoreStock;PartKind returnCategory;int returnQuantity;float returnYaw;string practiceFolder;bool checkedEntry,replay,restoring;float readyAt,yaw;
        public void Setup(XRTabletopWorkshop owner){table=owner;readyAt=Time.unscaledTime+.6f;}
        public bool NeedsFirstRun=>S.progress!=null&&!S.progress.data.xrTutorialCompleted&&!S.progress.data.xrTutorialSkipped;
        public bool Offer(bool repeat=false)
        {
            if(Active||table.FreeRoom&&table.FreeRoom.Placing||Club.Friends.Active||Club.Rankings.Participating||!S.CanEdit||table.Spatial.Held||table.Spatial.PreparationHeld||UI.PowerDragging||S.EditingAssemblyPose||UI.AvatarEditing)return false;
            checkedEntry=true;replay=repeat;Step=Stage.Welcome;UI.ShowTutorialWelcome(repeat);return true;
        }
        public void BeginPractice()
        {
            if(Step!=Stage.Welcome||table.Spatial.Held)return;
            permanent=S.progress;restore=S.CaptureXRTutorialReturn();restoreStock=table.Spatial.Materials.SuspendForTutorial();returnCategory=table.Workspace.Controller.Category;returnQuantity=table.Workspace.Controller.QuantityPreference;returnYaw=table.Assembly.ViewYaw;
            practiceFolder=Path.Combine(Application.temporaryCachePath,"jrc-xr-tutorial-"+Guid.NewGuid().ToString("N"));
            try
            {
                practice=new ClubProgress(Path.Combine(practiceFolder,"practice.json"),true);practice.IsolateEconomy();
                practice.data=JsonUtility.FromJson<ClubSave>(JsonUtility.ToJson(permanent.data));
                practice.data.coins=0;practice.data.best=0;practice.data.blueprint.Clear();practice.data.buildNodes.Clear();practice.data.library.Clear();practice.data.exhibits.Clear();practice.data.settled.Clear();
                practice.data.tutorialSkipped=true;practice.data.waterRocketHelpIntroduced=true;practice.data.xrTutorialSkipped=true;
                practice.data.owned=new System.Collections.Generic.List<string>{"B01","P01","F01"};practice.data.gasId="air";practice.data.water=0;practice.data.preparedPressure=0;practice.data.supportActive=false;practice.data.pendingMaterials=null;
                S.progress=practice;S.ClearAssembly();S.phase=SessionPhase.Build;S.bestHeight=0;S.fill=0;S.pressure=0;S.gasId="air";S.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");
                Club.Back();Club.ResetAirCharge();S.ResetDesignHistory();S.ReloadFlightReports();
                table.Spatial.Materials.Clear();table.Workspace.Controller.CancelSelection();table.Workspace.Controller.ChooseCategory(PartKind.Bottle);table.Workspace.Controller.SetQuantity(3);
                UI.ResetTutorialNavigation();Set(Stage.Materials);
            }
            catch {End(false);throw;}
        }
        void Set(Stage value){if(Step==value)return;Step=value;if(value==Stage.Rotate)yaw=table.Assembly.ViewYaw;UI.RefreshTutorial();S.feedback.UIAudio("ui-on");}
        void Update()
        {
            if(!table||!table.Spatial||S.progress==null)return;
            if(!checkedEntry&&Time.unscaledTime>=readyAt&&table.Layout.gameObject.activeInHierarchy)
            {
#if UNITY_EDITOR
                if(UnityEditor.SessionState.GetBool("JRC.XR.TraceGestureFixture",false)||UnityEditor.SessionState.GetBool("JRC.TutorialFixtureBoot",false))return;
#endif
                checkedEntry=true;if(NeedsFirstRun)Offer();
            }
            if(!Active)return;
            if(Step==Stage.Welcome){if(!UI.TutorialWelcomeOpen)End(false);return;}
            if(Club.Friends.Active){End(false);return;}
            if(Step>=Stage.Fins&&Step<=Stage.Assembly&&!S.HasCustomNozzle)Set(S.bottle?Stage.Nozzle:Stage.Attach);
            else if(Step>Stage.Fins&&Step<=Stage.Assembly&&S.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)<3)Set(Stage.Fins);
            switch(Step)
            {
                case Stage.Materials:if(UI.MaterialsExpanded)Set(Stage.Bottle);break;
                case Stage.Bottle:if(UI.MaterialPopover&&table.Workspace.Controller.Selected?.id=="B01")Set(Stage.Take);break;
                case Stage.Take:if(table.Spatial.Materials.Tokens.Any(t=>t&&t.Definition.id=="B01"))Set(Stage.Grab);else if(!UI.MaterialPopover)Set(Stage.Bottle);break;
                case Stage.Grab:if(table.Spatial.Held?.Definition.id=="B01")Set(Stage.Attach);else if(S.bottle)Set(Stage.Nozzle);break;
                case Stage.Attach:if(S.bottle)Set(Stage.Nozzle);break;
                case Stage.Nozzle:if(!S.bottle)Set(Stage.Attach);else if(S.HasCustomNozzle)Set(Stage.Fins);break;
                case Stage.Fins:if(!S.HasCustomNozzle)Set(Stage.Nozzle);else if(S.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)>=3)Set(Stage.Rotate);break;
                case Stage.Rotate:if(Mathf.Abs(Mathf.DeltaAngle(yaw,table.Assembly.ViewYaw))>=15)Set(Stage.Assembly);break;
                case Stage.Assembly:if(Club.CanAddPower)Set(Stage.Water);break;
                case Stage.Water:if(Club.Step==HeightStep.Assembly)Set(Stage.Assembly);else if(S.fill>=.25f&&S.fill<=.4f)Set(Stage.Air);break;
                case Stage.Air:if(Club.Step==HeightStep.Assembly)Set(Stage.Assembly);else if(S.fill<.25f||S.fill>.4f)Set(Stage.Water);else if(Club.PreparedPressure>=28&&Club.PreparedPressure<=Mathf.Min(48,Club.WeakestBottle*.85f))Set(Stage.Launch);break;
                case Stage.Launch:if(S.phase==SessionPhase.Countdown||S.phase==SessionPhase.Flying)Set(Stage.Flight);else if(S.fill<.25f||S.fill>.4f)Set(Stage.Water);else if(Club.PreparedPressure<28||Club.PreparedPressure>Mathf.Min(48,Club.WeakestBottle*.85f))Set(Stage.Air);break;
                case Stage.Flight:
                    if(S.phase==SessionPhase.Result&&UI.ResultReady){UI.Refresh();Set(Stage.Complete);UI.ShowTutorialComplete();}
                    else if(S.phase==SessionPhase.Build&&Club.CanAddPower)Set(Stage.Water);
                    break;
            }
        }
        public string Instruction=>Step switch
        {
            Stage.Materials=>"用食指轻触“材料”。",
            Stage.Bottle=>"轻触 330 mL 瓶体，查看材料卡。",
            Stage.Take=>"轻触“取用”，让瓶体出现在身前。",
            Stage.Grab=>"捏住或抓住身前悬浮的瓶体。",
            Stage.Attach=>"移到圆盘亮起的接口，松手安装。",
            Stage.Nozzle=>"切换到喷嘴，取出并装到瓶口接口。",
            Stage.Fins=>"切换到尾翼，取出三片并装到瓶身。",
            Stage.Rotate=>"拖动圆盘，转一转火箭。",
            Stage.Assembly=>"轻触“组装完成”。",
            Stage.Water=>"拖动液体滑条，将水量调到 30% 左右。",
            Stage.Air=>"拖动气体滑条，将压力调到 35 格左右。",
            Stage.Launch=>"轻触“送上发射台”，开始试飞。",
            Stage.Flight=>"观察火箭，等待试飞结束。",
            _=>""
        };
        public void End(bool completed)
        {
            if(restoring||!Active)return;restoring=true;
            try
            {
                bool wasPractice=practice!=null;Step=Stage.None;UI.CloseTutorialUI();
                if(wasPractice)
                {
                    var held=table.Spatial.Held;
                    if(held){foreach(var actor in held.Grab.interactorsSelecting.ToArray())held.Grab.interactionManager.SelectExit(actor,held.Grab);table.Spatial.ReleaseMaterial(held);}
                    table.Spatial.Materials.Clear();table.Workspace.Controller.CancelSelection();S.ClearAssembly();S.phase=SessionPhase.Build;Club.Back();Club.FlightCamera.ReturnToBench(true);
                    restore?.Invoke();restore=null;restoreStock?.Invoke();restoreStock=null;table.Workspace.Controller.ChooseCategory(returnCategory);table.Workspace.Controller.SetQuantity(returnQuantity);table.Assembly.RotateView(returnYaw-table.Assembly.ViewYaw);UI.ResetTutorialNavigation();
                }
                var data=(permanent??S.progress).data;
                if(completed){data.xrTutorialCompleted=true;data.xrTutorialSkipped=false;}
                else if(!replay&&!data.xrTutorialCompleted)data.xrTutorialSkipped=true;
                (permanent??S.progress).Save();UI.Refresh();
            }
            finally {practice=permanent=null;restore=restoreStock=null;restoring=false;CleanPractice();}
        }
        void CleanPractice(){if(string.IsNullOrEmpty(practiceFolder))return;try{if(Directory.Exists(practiceFolder))Directory.Delete(practiceFolder,true);}catch(IOException){}catch(UnauthorizedAccessException){}practiceFolder=null;}
        void OnDestroy(){if(practice!=null&&table&&table.Session)table.Session.progress=permanent;CleanPractice();}
    }
}
