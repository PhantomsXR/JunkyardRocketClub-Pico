#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string MobileParityValidation="JRC.XR.MobileParityCorrections";
        static readonly string MobileParityOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMobileParityCorrections"));
        [Serializable]sealed class BurstPerformance{public int pooledObjects;public double burstCpuMilliseconds;public float holdSeconds;}
        static async Task VerifyMobileWindowEntries(WorkshopSession s,Action<bool,string> check)
        {
            Directory.CreateDirectory(MobileParityOutput);var ui=s.Tabletop.Workspace.UI;var head=s.rig.view.transform;var original=new Pose(head.position,head.rotation);
            foreach(var id in new[]{"collection-open","friends-open","goal-open","ranking-open","settings-open"})
            {
                ui.ClosePopover();ui.OpenUtility(id);await Frames(4);var rect=(RectTransform)ui.Popover.transform;var center=rect.TransformPoint(rect.rect.center);var local=head.InverseTransformPoint(center);var pose=new Pose(rect.position,rect.rotation);
                check(local.x*local.x+local.y*local.y<.00001f&&Mathf.Abs(local.z-.42f)<.002f&&!rect.GetComponent<XRHeadFollowPanel>(),"Menu window opens centered with no head-follow component: "+id);
                head.SetPositionAndRotation(original.position+new Vector3(.09f,.04f,.03f),original.rotation*Quaternion.Euler(10,20,0));await Frames(10);
                check(Vector3.Distance(rect.position,pose.position)<.0001f&&Quaternion.Angle(rect.rotation,pose.rotation)<.01f,"Head movement cannot drag the open window: "+id);head.SetPositionAndRotation(original.position,original.rotation);
                CaptureUsabilityDetail(s,id,center,-rect.forward*.36f,MobileParityOutput,60);
            }
            check(ui.Buttons.ContainsKey("help-open")&&ui.Buttons.ContainsKey("settings-guide")&&ui.Buttons.ContainsKey("tutorial-restart")&&Enumerable.Range(0,4).All(i=>ui.Buttons.ContainsKey("settings-tab-"+i))&&!ui.Buttons.ContainsKey("contrast-toggle"),"Help opens on the shipped mobile Help page; Display, Sound and Experiment remain separate tabs");
            ui.Buttons["help-open"].onClick.Invoke();await Frames(4);float fill=s.fill,pressure=s.heightWorkshop.PreparedPressure;ui.Sliders["principles-fill"].value=.8f;await Frames(3);
            check(s.fill==fill&&s.heightWorkshop.PreparedPressure==pressure&&ui.Popover.GetComponentsInChildren<TMP_Text>().Any(t=>t.text==ClubLocale.Translate(HeightWaterRocketLessonContent.Tradeoff(Mathf.Lerp(.05f,.85f,.8f)))) ,"The mobile water-rocket lesson shares its explanation and water tradeoff without changing the real rocket");
            ui.ClosePopover();ui.OpenUtility("ranking-open");await Frames(3);check(Enumerable.Range(0,3).All(i=>ui.Buttons.ContainsKey("club-tab-"+i))&&ui.Popover.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="club-hero"),"Club opens Journey, Research and Achievements rather than substituting the online leaderboard");
            ui.ClosePopover();ui.OpenUtility("goal-open");await Frames(3);check(ui.Buttons.ContainsKey("goal-pick-auto")&&HeightCareerRules.Active.research.All(r=>ui.Buttons.ContainsKey("goal-"+r.id)),"Goals use the same mobile research catalogue, automatic recommendation, conditions and reward data");
            string focus=s.progress.data.heightFocusGoal;int coins=s.progress.data.coins;ui.Buttons["goal-pick-auto"].onClick.Invoke();check(s.progress.data.heightFocusGoal==null&&s.progress.data.coins==coins,"Picking automatic research uses mobile progression and does not grant rewards");s.progress.data.heightFocusGoal=focus;s.progress.Save();
            ui.OpenUtility("friends-open");ui.Buttons["friends-host"].onClick.Invoke();await Frames(3);check(HeightMatchModes.Choices.All(mode=>ui.Buttons.ContainsKey("friends-mode-"+mode)),"Friend creation offers every existing mobile match mode through the shared LAN service");ui.ClosePopover();
        }
        static async Task VerifyStaticDangerAndBurst(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            var ui=s.Tabletop.Workspace.UI;var club=s.heightWorkshop;var table=s.Tabletop;var head=s.rig.view.transform;var headPose=new Pose(head.position,head.rotation);
            var design=s.CaptureDesign();var saved=club.Library.SaveAs("MR mobile parity");check(saved!=null,"The mobile blueprint library saves the current restored assembly");club.Library.Delete(saved.libraryId);
            ui.OpenUtility("collection-open");await Frames(3);check(ui.Buttons["library-undo-delete"].interactable&&ui.Buttons.ContainsKey("library-compare")&&ui.Buttons.ContainsKey("library-share"),"Blueprint management retains mobile comparison, import/share and restore-delete actions");ui.Buttons["library-undo-delete"].onClick.Invoke();check(club.Library.Designs.Any(d=>d.libraryId==saved.libraryId),"Restore delete recovers the same blueprint through the mobile library");ui.ClosePopover();
            int count=club.Library.Designs.Count;check(club.Library.Import(club.Library.Export(saved),out _)&&club.Library.Designs.Count==count+1&&HeightBlueprintLibrary.Same(s.CaptureDesign(),design),"Mobile blueprint import creates an independent copy without replacing the current rocket");
            await tap("primary",false);await Until(()=>club.CanAddPower,"Power preparation",8);club.SetFill(.3f);club.SetPressure(club.WeakestBottle*1.28f);await Frames(5);await tap("primary",false);
            check(ui.PopoverOpen&&s.phase==SessionPhase.Build&&!ui.Popover.GetComponent<XRHeadFollowPanel>(),"Overpressure opens a fixed centered confirmation before mounting");
            var rect=(RectTransform)ui.Popover.transform;var center=head.InverseTransformPoint(rect.TransformPoint(rect.rect.center));var pose=new Pose(rect.position,rect.rotation);
            check(Mathf.Abs(center.x)<.002f&&Mathf.Abs(center.y)<.002f&&Mathf.Abs(center.z-.42f)<.002f,"Danger confirmation is centered in the initial view");head.SetPositionAndRotation(headPose.position+Vector3.right*.1f,headPose.rotation*Quaternion.Euler(0,25,0));await Frames(15);
            check(Vector3.Distance(rect.position,pose.position)<.0001f&&Quaternion.Angle(rect.rotation,pose.rotation)<.01f,"Danger confirmation stays fixed when the head turns or moves");head.SetPositionAndRotation(headPose.position,headPose.rotation);
            int bursts=table.Effects.BurstCount;int PoolObjects()=>table.Layout.playSpaceAnchor.GetComponentsInChildren<ParticleSystem>(true).Count(p=>p.name.StartsWith("Reusable tabletop effect"));int objects=PoolObjects();
            await tap("confirm",false);await Until(()=>s.phase==SessionPhase.Result,"Actual overpressure burst did not finish",15);await Frames(2);
            check(s.LastReport.failure=="BOTTLE BURST"&&table.Effects.BurstCount==bursts+1,"Actual zero-flight-time bottle failure emits the tabletop burst exactly once");
            check(!ui.ResultWindowOpen&&table.Effects.BurstHoldUntil>Time.unscaledTime,"Burst particles play before the settlement window can cover them");
            check(table.Effects.PoolCapacity==16&&objects==16&&PoolObjects()==objects,"The real explosion reuses preallocated emitters instead of creating particle objects at failure time");
            CaptureUsabilityDetail(s,"actual-zero-time-burst",table.Flights[0].MarkerPosition,new Vector3(.17f,.12f,-.3f),MobileParityOutput,55);await Frames(10);
            check(table.Flights[0].VisiblePartCount==0,"A zero-duration burst hides the rocket by real elapsed effect time");await Until(()=>ui.ResultWindowOpen,"Burst settlement never appeared",8);await Frames(4);
            File.WriteAllText(Path.Combine(MobileParityOutput,"burst-performance.json"),JsonUtility.ToJson(new BurstPerformance{pooledObjects=PoolObjects(),burstCpuMilliseconds=table.Effects.LastBurstCpuMilliseconds,holdSeconds=.95f},true));
            var window=new Pose(ui.ResultCanvas.transform.position,ui.ResultCanvas.transform.rotation);head.SetPositionAndRotation(headPose.position+Vector3.right*.1f,headPose.rotation*Quaternion.Euler(0,20,0));await Frames(15);
            check(Vector3.Distance(ui.ResultCanvas.transform.position,window.position)<.0001f&&Quaternion.Angle(ui.ResultCanvas.transform.rotation,window.rotation)<.01f,"The explosion settlement is fixed in space and does not follow the head");head.SetPositionAndRotation(headPose.position,headPose.rotation);
        }
    }
}
#endif
