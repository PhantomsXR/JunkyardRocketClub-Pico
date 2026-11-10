#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyBriefNotifications(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,Action<Vector3> move,Action away,Action<bool,string> check,Func<string,Task> tap)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRBriefNotifications"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var oldTime=Time.timeScale;bool oldReduced=s.progress.data.uiReduceMotion;float oldScale=s.progress.data.uiScale;
            var head=s.rig.view.transform;var headPose=new Pose(head.position,head.rotation);string oldLocale=ClubLocale.Code;
            try
            {
                ui.ClosePopover();await Frames(30);var goal=ui.AssemblyGoalTip;
                var goalPose=new Pose(goal.Transform.position,goal.Transform.rotation);var goalSize=goal.Size;var goalCopy=goal.Root.Query<Label>().ToList().Select(l=>l.name+":"+l.text).ToArray();
                var original=ui.Surfaces.ToDictionary(p=>p,p=>(p.Transform.position,p.Transform.rotation,p.Transform.localScale));
                Time.timeScale=0;s.Notify("瓶体落地损坏 · 请补充瓶体");await Frames(2);
                var tip=ui.NotificationTip;check(tip!=null&&tip.Visible,"A production Notify event creates the single brief notification");
                check(ui.NotificationText=="瓶体损坏"&&ui.NotificationHoldSeconds==5,"Damage is reduced to one short phrase and held for five visible seconds");
                check(tip.Root.style.translate.value.y.value<0&&tip.Root.style.opacity.value<1,"The new notification enters downwards from above while fading in");
                await Until(()=>tip.Root.style.opacity.value>.999f,"Notification entrance did not finish",3);
                check(tip.Root.Query<Label>().ToList().Count==1&&tip.Root.Query<HeightIcon>().ToList().Count==1&&!tip.Root.Query<Button>().ToList().Any(),"The notification contains one icon and one line, without captions or close buttons");
                check(tip.Passive&&!tip.InputReady&&!tip.Document.GetComponent<BoxCollider>().enabled&&!tip.Document.GetComponent<XRSimpleInteractable>().enabled,"The notification is passive with both native targeting components disabled");
                check(tip.IntroAt<0&&!tip.Closing,"The notification uses its own animation without joining existing window animation state");
                var local=Quaternion.Inverse(goal.Transform.rotation)*(tip.Transform.position-goal.Transform.position);float unit=tip.Transform.lossyScale.y/500;
                check(Mathf.Abs(local.x)<.0001f&&Mathf.Abs(local.z)<.0001f&&Mathf.Abs(local.y-(goal.Size.y*.5f+tip.Size.y*.5f+16)*unit)<.0002f,"The card is centered 16 UI pixels above the existing goal tooltip");
                check(goal.Size==goalSize&&Vector3.Distance(goalPose.position,goal.Transform.position)<.0001f&&Quaternion.Angle(goalPose.rotation,goal.Transform.rotation)<.01f,"The goal tooltip keeps its existing size, location and facing");
                check(goalCopy.SequenceEqual(goal.Root.Query<Label>().ToList().Select(l=>l.name+":"+l.text)),"The existing goal content and fields are untouched");
                check(original.All(p=>Vector3.Distance(p.Key.Transform.position,p.Value.position)<.0001f&&Quaternion.Angle(p.Key.Transform.rotation,p.Value.rotation)<.01f&&p.Key.Transform.localScale==p.Value.localScale),"All pre-existing UI surfaces retain their transforms during notification entry");
                move(tip.Transform.position);await Frames(4);check(!ui.BlocksObjectInteraction(poke),"Touching the notification cannot capture the hand or block object interaction");away();
                var label=tip.Root.Q<Label>("notification-text");check(label.style.color.value==table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.WindowText,s.progress.data.uiHighContrast,s.progress.data.uiReduceTransparency),"Notification text uses the active palette");
                var point=(tip.Transform.position+goal.Transform.position)*.5f;CaptureUsabilityDetail(s,"01-damage-notification",point,-tip.Transform.forward*.37f,folder,48);
                float waitedFrom=Time.unscaledTime;await Until(()=>!tip.Visible,"Five-second damage notification did not expire",6.5f);check(Time.unscaledTime-waitedFrom>3.5f,"Damage remains visible beyond the legacy three-second timeout, even while game time is paused");Time.timeScale=oldTime;

                s.Notify("本次发射蓝图已保存");await Frames(3);check(ui.NotificationText=="蓝图已保存"&&ui.NotificationHoldSeconds==3,"Saved blueprints use a short success notification for three seconds");
                s.Notify("加入房间失败，请检查网络后重试");await Frames(3);check(ui.NotificationText=="加入房间失败"&&ui.NotificationHoldSeconds==5,"A new message replaces the old card rather than stacking");
                check(ui.Surfaces.Count(p=>p.Root.name=="brief-notification")==1,"Repeated notifications reuse exactly one surface");
                check(string.IsNullOrEmpty(ui.Surfaces.First(p=>p.Root.name=="rotation-ring").Root.Q<Label>("ring-notice")?.text),"Transient notifications are no longer duplicated in the circular status text");

                foreach(float scale in new[]{1f,1.25f,1.5f})
                {
                    s.progress.data.uiScale=scale;ui.Refresh();await Frames(3);
                    local=Quaternion.Inverse(goal.Transform.rotation)*(tip.Transform.position-goal.Transform.position);unit=tip.Transform.lossyScale.y/500;
                    check(Mathf.Abs(local.x)<.0002f&&local.y>(goal.Size.y+tip.Size.y)*.5f*unit&&Vector3.Distance(tip.Transform.localScale,goal.Transform.localScale)<.0001f,"Notification and original goal stay separated and share scale at "+scale);
                }
                s.progress.data.uiScale=oldScale;ui.Refresh();await Frames(4);
                head.position+=new Vector3(.09f,.035f,0);head.rotation*=Quaternion.Euler(0,17,12);await Frames(3);
                check(Mathf.Abs(Vector3.Dot(tip.Transform.right,Vector3.up))<.001f&&Quaternion.Angle(tip.Transform.rotation,goal.Transform.rotation)<.01f,"The notification follows the goal's user-facing orientation with no roll");head.SetPositionAndRotation(headPose.position,headPose.rotation);

                s.Notify("瓶体落地损坏 · 请补充瓶体");await Frames(5);ui.OpenUtility("goal-open");await Frames(8);
                check(ui.WindowFocused&&!tip.Visible,"A full window hides the notification with all other desktop UI");await Task.Delay(600);ui.ClosePopover();await Until(()=>!ui.WindowFocused,"Goal window did not close",5);await Until(()=>tip.Visible,"Pending single notification did not resume after window close",5);
                check(ui.NotificationText=="瓶体损坏","Closing a window resumes the one retained message without a notification queue");
                await tap("dock-menu");check(ui.MenuExpanded,"The existing native hand-driven menu still activates with a notification present");ui.ToggleMenu();await Frames(8);

                s.progress.data.uiReduceMotion=true;s.Notify("形象已保存");await Frames(3);
                check(tip.Visible&&tip.Root.style.opacity.value==1&&tip.Root.style.translate.value.y.value==0,"Reduced motion presents the same notification without the slide");
                s.Notify("形象已保存");await Frames(3);check(ui.Surfaces.Count(p=>p.Root.name=="brief-notification")==1,"Identical repeated messages never create extra cards");
                check(table.FreeRoom.Choose(true),"Free MR mode can still be selected");await Frames(3);
                s.Notify("本次发射蓝图已保存");await Frames(3);check(tip.Visible&&ui.NotificationText=="蓝图已保存","Free MR uses the same existing left-side notification anchor");check(table.FreeRoom.Choose(false),"Return to tabletop after notification regression");
                ClubLocale.Select("en",false);ui.Refresh();s.Notify("瓶体落地损坏 · 请补充瓶体");await Frames(3);
                check(ui.NotificationHoldSeconds==5&&tip.Root.Q<Label>("notification-text").text=="Bottle damaged","Language changes preserve damage classification, five-second duration and short localized text");
                s.Notify("本次发射蓝图已保存");await Frames(3);check(tip.Root.Q<Label>("notification-text").text=="Blueprint saved"&&ui.NotificationHoldSeconds==3,"Blueprint notifications remain brief in the existing English interface");
                ClubLocale.Select(oldLocale,false);ui.Refresh();
                s.Notify("");await Frames(3);check(!tip.Visible,"Clearing a notice removes the card immediately");
            }
            finally
            {ClubLocale.Select(oldLocale,false);Time.timeScale=oldTime;s.progress.data.uiScale=oldScale;s.progress.data.uiReduceMotion=oldReduced;head.SetPositionAndRotation(headPose.position,headPose.rotation);away();s.Notify("");ui.ClosePopover();await Frames(4);}
        }
    }
}
#endif
