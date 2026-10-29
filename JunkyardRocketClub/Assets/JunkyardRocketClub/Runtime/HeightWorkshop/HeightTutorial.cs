using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightTutorial:MonoBehaviour
    {
        HeightWorkshop owner;VisualElement panel;Label text;string ignoredFlightId;float completionUntil;
        public bool JustCompleted=>Time.unscaledTime<completionUntil;
        public int Step=>owner.session.progress?.data.tutorialStep??0;
        public bool Visible=>panel.resolvedStyle.display!=DisplayStyle.None;
        public void Setup(HeightWorkshop workshop,VisualElement root)
        {
            owner=workshop;panel=new VisualElement{name="tutorial-panel"};panel.AddToClassList("card");panel.AddToClassList("tutorial-panel");root.Q("height-hud").Add(panel);
            text=new Label{enableRichText=false};text.style.flexGrow=1;panel.Add(text);
            panel.Add(new Button(()=>{owner.session.progress.data.tutorialSkipped=true;owner.session.progress.Save();}){name="tutorial-skip",text="跳过引导"});
        }
        public void Restart()
        {var data=owner.session.progress.data;data.tutorialSkipped=false;data.tutorialStep=0;data.tutorialFirstFlightId=null;data.tutorialCompletionSeen=false;ignoredFlightId=owner.session.LastReport?.flightId;completionUntil=0;owner.session.progress.Save();}
        void Advance(int step)
        {if(Step>=step)return;owner.session.progress.data.tutorialStep=step;owner.session.progress.Save();}
        void Update()
        {
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("JRC.TutorialFixtureBoot",false)){panel.style.display=DisplayStyle.None;return;}
#endif
            var s=owner.session;if(s.progress==null){panel.style.display=DisplayStyle.None;return;}
            if(Step==0&&s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)>=2)Advance(1);
            if(Step==1&&owner.Step==HeightStep.Power&&s.fill>.01f)Advance(2);
            if(Step==2&&owner.CanMount)Advance(3);
            if(Step==3&&s.phase==SessionPhase.Flying)Advance(4);
            if(!s.progress.data.tutorialSkipped&&s.phase==SessionPhase.Result&&s.LastReport?.HasFlight==true&&s.LastReport.flightId!=ignoredFlightId)
            {
                if(Step<5){s.progress.data.tutorialFirstFlightId=s.LastReport.flightId;Advance(5);}
                else if(Step==5)
                {
                    // Migrate an old step-5 save without making a new purchase mandatory.
                    if(string.IsNullOrEmpty(s.progress.data.tutorialFirstFlightId)){s.progress.data.tutorialFirstFlightId=s.PreviousReport?.flightId??s.LastReport.flightId;s.progress.Save();}
                    if(s.progress.data.tutorialFirstFlightId!=s.LastReport.flightId)Advance(6);
                }
            }
            if(!s.progress.data.tutorialSkipped&&Step>=6&&!s.progress.data.tutorialCompletionSeen&&owner.FlightCamera.ResultsReady&&!owner.UI.ModalOpen)
            {completionUntil=Time.unscaledTime+7;s.progress.data.tutorialCompletionSeen=true;s.progress.Save();owner.UI.Toast("已掌握试飞技巧！改一个变量，比较下一次高度。");}
            bool show=!owner.UI.ContextOpen&&!owner.UI.ModalOpen&&s.phase!=SessionPhase.Result&&!owner.UI.CollectionOpen&&!s.progress.data.tutorialSkipped&&Step<6&&s.phase!=SessionPhase.Flying&&s.phase!=SessionPhase.Countdown;
            panel.style.display=show?DisplayStyle.Flex:DisplayStyle.None;
            string[] instructions={"01 · 给半成品装 2–4 片尾翼，试试对称安装。","02 · 按组装完成，在动力面板加水。","03 · 使用自动充气，观察质量与结构风险。","04 · 送上发射台，再点火。起飞后只能观看。","05 · 观察最高点，落地后查看原因。","06 · 改一点水量、气压或部件，再试飞一次；材料可以重复使用。"};
            if(show)ClubLocaleView.Set(text,instructions[Mathf.Clamp(Step,0,5)]);
        }
    }
}
