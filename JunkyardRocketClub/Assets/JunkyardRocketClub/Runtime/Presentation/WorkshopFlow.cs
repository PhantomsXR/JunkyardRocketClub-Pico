using TMPro;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    // One primary action follows the phase; optional tools remain available on demand.
    public sealed class WorkshopFlow:MonoBehaviour
    {
        public WorkshopSession session;
        public WorkshopButton missionButton,designButton,storeButton,loadButton,renameButton,angleButton;
        public WorkshopFlightPresentation flightPresentation;
        public WorkshopButton primary,secondary,pumpStroke,catalogButton,undoButton,resetButton;
        public TMP_Text guide,target;
        public string instruction;
        public WorkshopDashboard dashboard;
        public TMP_Text trayLabel;
        public Transform trayRing;
        public GameObject toolsRoot,catalogRoot,waterButton,gauge;
        bool toolsOpen;
        float timer;
        public void ToggleTools(XRNode? hand=null){toolsOpen=!toolsOpen;if(toolsRoot)toolsRoot.SetActive(toolsOpen);}
        public void ToggleCatalog(XRNode? hand=null){if(!session.CanEdit)return;session.rig.Teleport(new Vector3(-1.55f,0,-.10f));session.shop.Refresh();}
        public void CloseCatalog(){}
        public void Advance(XRNode? hand=null)
        {
            if(session.heightWorkshop){session.heightWorkshop.Advance(hand);return;}
            if(session.phase==SessionPhase.Build)
            {
                var spec=session.Evaluate();
                if(!session.bottle){session.feedback.Play("fail",session.buildPosition,hand);return;}
                session.QuickLaunch(hand);
            }
            else if(session.phase==SessionPhase.Mounted||session.phase==SessionPhase.Pumping){if(session.pressure>=12)session.Launch(hand);}
            else if(session.phase==SessionPhase.Countdown)session.Launch(hand);
            else if(session.phase==SessionPhase.Result)session.Retry(hand);
        }
        public void Back(XRNode? hand=null){session.Vent(hand);}
        void Update(){timer+=Time.deltaTime;if(timer<.08f)return;timer=0;Refresh();}
        public void Refresh()
        {
            if(session.heightWorkshop){session.heightWorkshop.RefreshFlow();return;}
            var spec=session.Evaluate();var phase=session.phase;bool build=phase==SessionPhase.Build,air=phase==SessionPhase.Mounted||phase==SessionPhase.Pumping;
            bool ready=session.bottle!=null;
            primary.SetAvailable(!session.Repeating&&!session.IsTransferring&&((build&&ready&&(!session.inspection||!session.inspection.Pending))||(air&&session.pressure>=12&&!session.autoPreparing)||phase==SessionPhase.Countdown||phase==SessionPhase.Result));
            primary.attention=primary.Available;
            ClubLocaleView.Set(primary.label,phase==SessionPhase.Flying?"飞行中":session.Repeating||session.IsTransferring||session.autoPreparing?"准备中":build?"发射":phase==SessionPhase.Countdown?"取消发射":phase==SessionPhase.Result?(session.CanContinueMission?"继续下一项":"返回拼装"):"发 射");
            if(secondary)secondary.gameObject.SetActive(air);if(waterButton)waterButton.SetActive(build);gauge.SetActive(true);if(pumpStroke)pumpStroke.gameObject.SetActive(air);
            if(catalogButton)catalogButton.gameObject.SetActive(build);
            if(undoButton)undoButton.SetAvailable(session.CanUndo);if(resetButton)resetButton.SetAvailable(session.CanReset);
            int goal=session.progress==null?0:session.progress.data.goals;
            if(target)ClubLocaleView.Set(target,session.Mission.title+" · "+session.Mission.RuleText);
            if(build)
            {
                instruction=!session.bottle?"放入瓶体即可试射；喷嘴、尾翼、头锥均为可选。":spec.stability<.65f?"可以试射。尾翼靠近尾部、环绕均匀会飞得更稳。":"瓶体已就绪；配件可选，按发射即可试射。";
            }
            else if(air)instruction=session.autoPreparing?"发射架正在自动供气。":session.pressure>spec.strength?"压力危险，放气或立即发射。":"手动调校：打气增加压力，按发射开始倒计时。";
            else if(phase==SessionPhase.Countdown)instruction="抬头看发射架；按取消可返回拼装。";
            else if(phase==SessionPhase.Flying)instruction=flightPresentation?flightPresentation.StateLabel:"看火箭飞行，落地后查看设计报告。";
            else instruction=session.LastReport!=null?session.LastReport.Advice(session.Mission):ClubText.Advice(session.LastFailure);
            if(build&&session.Notice!=null&&System.Text.RegularExpressions.Regex.IsMatch(session.Notice,"[\\u4e00-\\u9fff]"))instruction=session.Notice;
            if(build&&!session.bottle&&session.rig.desktop)instruction="点击瓶体放到底座即可试射；拖动自由摆放。";
            if(session.IsTransferring)instruction=build?"设计正在返回工作台。":"火箭正在移至发射架。";
            if(dashboard){dashboard.Refresh(spec);dashboard.RefreshControls();}
            WorkshopPart nextPart=null;
            foreach(var part in session.parts)
            {
                bool next=build&&!ready&&!part.attached&&
                    (!session.bottle?part.definition.kind==PartKind.Bottle:
                     !spec.hasNozzle?part.definition.kind==PartKind.Nozzle:
                     spec.finCount<3?part.definition.kind==PartKind.Fin:false);
                part.Guide(next);part.Lock(!build||session.IsTransferring);
                // An item already grabbed or lying on the bench must remain physically present.
                if(next&&nextPart==null)nextPart=part;
            }
            trayLabel.gameObject.SetActive(build);ClubLocaleView.Set(trayLabel,nextPart?ClubText.Part(nextPart.definition):"自由取料 · 自由拼装");
            trayRing.gameObject.SetActive(nextPart!=null);
            if(nextPart)trayRing.position=new Vector3(nextPart.home.x,1.001f,nextPart.home.z);
        }
    }
}
