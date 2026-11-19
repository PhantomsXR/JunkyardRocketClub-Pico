using System;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        const float NotificationEnter=.24f,NotificationExit=.18f;
        Surface notificationSurface;HeightIcon notificationIcon;Label notificationLabel;
        WorkshopSession notificationSession;string pendingNotification,notificationText;
        float notificationElapsed,notificationHold;bool notificationActive;
        public Surface NotificationTip=>notificationSurface;
        public string NotificationText=>notificationActive?notificationText:null;
        public float NotificationHoldSeconds=>notificationHold;

        void BindNotifications()
        {
            notificationSession=S;notificationSession.NotificationPosted+=ReceiveNotification;
            if(!string.IsNullOrWhiteSpace(S.Notice))ReceiveNotification(S.Notice);
        }
        // Keep this callback data-only; any producer can post without touching
        // UI Toolkit off the main thread. There is exactly one pending message.
        void ReceiveNotification(string message)=>Interlocked.Exchange(ref pendingNotification,message);

        void CreateNotification()
        {
            notificationSurface=NewSurface("brief-notification",new Vector2(320,64));notificationSurface.Passive=true;
            var root=notificationSurface.Root;root.style.backgroundColor=TooltipFill();
            root.style.borderTopLeftRadius=root.style.borderTopRightRadius=root.style.borderBottomLeftRadius=root.style.borderBottomRightRadius=18;
            root.style.borderLeftWidth=root.style.borderRightWidth=root.style.borderTopWidth=root.style.borderBottomWidth=1;Theme(root,XRUIColorRole.WindowRule,2);
            root.style.overflow=Overflow.Visible;
            notificationIcon=new HeightIcon("info"){name="notification-icon"};root.Add(notificationIcon);Absolute(notificationIcon,new Vector2(18,19),new Vector2(26,26));Theme(notificationIcon,XRUIColorRole.WindowIcon);
            notificationLabel=Text(root,"notification-text","",19);Absolute(notificationLabel,new Vector2(58,16),new Vector2(246,32));notificationLabel.style.marginTop=notificationLabel.style.marginBottom=0;
            notificationLabel.style.unityTextAlign=TextAnchor.MiddleLeft;notificationLabel.style.whiteSpace=WhiteSpace.NoWrap;notificationLabel.style.textOverflow=TextOverflow.Ellipsis;notificationLabel.style.overflow=Overflow.Hidden;
            SetInputReady(notificationSurface,false);Show(notificationSurface,false);
        }

        string BriefNotification(string raw,out bool attention)
        {
            string text=(raw??"").Trim();
            // Classify the producer's canonical message before localization, so
            // changing interface language cannot turn damage into a short success.
            attention=(!string.IsNullOrEmpty(S.LastLaunchBlockReason)&&text==S.LastLaunchBlockReason)||new[]{"损坏","失败","不足","无法","不能","已满","危险","爆裂","未找回","缺少"}.Any(text.Contains)||new[]{"fail","damage","danger","burst"}.Any(word=>text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0);
            if(text.Contains("瓶体")&&text.Contains("损坏"))return "瓶体损坏";
            if(text.Contains("损坏"))return "部件损坏";
            if(text.Contains("蓝图")&&text.Contains("保存"))return "蓝图已保存";
            if(text.Contains("加入")&&text.Contains("失败"))return "加入房间失败";
            if(text.Contains("创建")&&text.Contains("失败"))return "创建房间失败";
            if(text.Contains("材料区")&&(text.Contains("已满")||text.Contains("最多"))){attention=true;return "材料已满";}
            if(text=="已返回组装"&&S.LastReport?.researchCompleted?.Count>0)
            {
                var research=HeightCareerRules.Active.research.FirstOrDefault(r=>S.LastReport.researchCompleted.Contains(r.id));
                if(research!=null)return research.id=="water-control"?"液量对照完成":"研究完成";
            }
            // Explanations stay in their existing tooltip/result. The banner is
            // one phrase, never a second paragraph or another set of actions.
            text=ClubLocale.Translate(text);var pieces=text.Split(new[]{'\n','\r','·','•','；','。'},StringSplitOptions.RemoveEmptyEntries);
            return pieces.Length>0?pieces[0].Trim():text;
        }

        void TickNotification()
        {
            var posted=Interlocked.Exchange(ref pendingNotification,null);
            bool inFlight=S.phase==SessionPhase.Flying||S.phase==SessionPhase.Countdown;
            if(TutorialActive||AvatarEditing||inFlight)
            {notificationActive=false;if(notificationSurface!=null)Show(notificationSurface,false);return;}
            if(posted!=null)
            {
                string brief=BriefNotification(posted,out bool attention);
                if(string.IsNullOrWhiteSpace(brief))notificationActive=false;
                else if(!notificationActive||brief!=notificationText)
                {
                    if(notificationSurface==null)CreateNotification();
                    notificationText=brief;notificationHold=attention?5:3;notificationElapsed=0;notificationActive=true;
                    ClubLocaleView.Set(notificationLabel,brief);notificationIcon.SetSymbol(attention?"warning":"check");
                    themed.RemoveAll(t=>t.element==notificationIcon);Theme(notificationIcon,attention?XRUIColorRole.PressureWarning:XRUIColorRole.SocketReady);
                }
            }
            if(notificationSurface==null)return;
            bool closingWindow=surfaces.Any(s=>s.Closing&&(s.Root.ClassListContains("window")||s==mobileSurface));
            bool canShow=notificationActive&&DesktopUIVisible&&!WindowFocused&&!ArchiveOpen&&!closingWindow&&!(Result!=null&&Result.Visible)&&Table.Layout.gameObject.activeInHierarchy;
            Show(notificationSurface,canShow);if(!notificationSurface.Visible)return;
            // Only visible time counts; a full window owns focus while open.
            float enter=S.progress.data.uiReduceMotion?0:NotificationEnter;
            float exit=S.progress.data.uiReduceMotion?0:NotificationExit;
            float opacity=1,offset=0;
            if(enter>0&&notificationElapsed<enter)
            {float t=Mathf.Clamp01(notificationElapsed/enter),e=1-Mathf.Pow(1-t,3);opacity=e;offset=-22*(1-e);}
            else if(notificationElapsed>=enter+notificationHold)
            {float t=exit>0?Mathf.Clamp01((notificationElapsed-enter-notificationHold)/exit):1;opacity=1-t;offset=-12*t;}
            notificationSurface.Root.style.opacity=opacity;notificationSurface.Root.style.translate=new Translate(0,offset,0);
            notificationSurface.Root.style.backgroundColor=TooltipFill();PositionNotification();
            notificationElapsed+=Time.unscaledDeltaTime;
            if(notificationElapsed>=enter+notificationHold+exit){notificationActive=false;Show(notificationSurface,false);}
        }

        void PositionNotification()
        {
            float uiScale=PresentationScale,scale=.32f*.82f*uiScale;
            var pose=GoalPose(uiScale);float goalHeight=assemblyGoal?.Size.y??172;
            var offset=Vector3.up*((goalHeight*.5f+notificationSurface.Size.y*.5f+16)*scale/500);
            notificationSurface.Transform.localScale=Vector3.one*scale;
            notificationSurface.Transform.SetPositionAndRotation(pose.position+pose.rotation*offset,pose.rotation);
        }
        void DisposeNotifications()
        {if(notificationSession)notificationSession.NotificationPosted-=ReceiveNotification;notificationSession=null;pendingNotification=null;}
    }
}
