using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        ClubSave helpSave;
        float helpNudgeUntil;
        bool helpNudgeVisible;

        void SetupHelpNudge()
        {root.RegisterCallback<PointerDownEvent>(_=>{if(helpNudgeVisible)AcknowledgeHelpNudge();},TrickleDown.TrickleDown);}

        // Use the existing status line and button footprint. Never open a modal on first entry.
        void RefreshHelpNudge()
        {
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("JRC.WaterRocketHelpFixtureBoot",false))return;
#endif
            if(helpSave!=S.progress.data)
            {
                helpSave=S.progress.data;
                helpNudgeUntil=helpSave.waterRocketHelpIntroduced?0:Time.unscaledTime+12;
                if(!helpSave.waterRocketHelpIntroduced)
                {helpSave.waterRocketHelpIntroduced=true;S.progress.Save();}
            }
            bool show=Time.unscaledTime<helpNudgeUntil&&owner.CanAssemble&&!ContextOpen&&!ModalOpen&&!CollectionOpen;
            root.Q("settings-open").EnableInClassList("help-new",show);
            if(show&&Time.unscaledTime>=mobileStatusUntil)Text("autosave","第一次？点右上角 ? 看原理");
            else if(helpNudgeVisible&&!Touch)Text("autosave","蓝图自动保存 · 材料按库存结算");
            helpNudgeVisible=show;
        }
        void AcknowledgeHelpNudge(){helpNudgeUntil=0;}

        public void OpenWaterRocketPrinciples(bool fromSettings=false)
        {
            AcknowledgeHelpNudge();
            var body=OpenModal("水火箭为什么能飞？");
            root.Q("modal-dialog").AddToClassList("principles-dialog");
            Show("modal-dismiss",true);
            body.Add(new HeightWaterRocketLesson(Mathf.Clamp(S.fill,.05f,.85f),ReduceMotion));
            if(fromSettings)ModalAction("帮助与设置",Settings,"principles-back");
            ModalAction("资料来源",WaterRocketSources,"principles-sources");
            ModalAction("回到实验",CloseModal,"modal-close",true);
        }
        void WaterRocketSources()
        {
            var body=OpenModal("原理与资料来源");
            Show("modal-dismiss",true);
            Label(body,"NASA Glenn · Flight of a Water Rocket","modal-subheading");
            Label(body,"压缩空气推动水排出；空气膨胀时压力降低。喷射结束后，火箭还会依靠惯性继续上升，再受重力与阻力影响回落。","modal-copy");
            ActionButton(body,"打开 NASA 水火箭原理 ↗",()=>Application.OpenURL("https://www1.grc.nasa.gov/beginners-guide-to-aeronautics/flight-of-a-water-rocket/"),"source-nasa-flight","secondary-button");
            Label(body,"NASA · Optimize a Water Rocket Engine","modal-subheading");
            Label(body,"通过控制变量，对比水量与充气条件。游戏里也可以保持瓶体、喷嘴和压力相同，每次只改水量，再比较实际试飞记录。","modal-copy");
            ActionButton(body,"打开 NASA 实验活动 ↗",()=>Application.OpenURL("https://www.nasa.gov/stem-content/activity-four-optimize-a-water-rocket-engine/"),"source-nasa-experiment","secondary-button");
            Label(body,"动画为原理示意。游戏压力采用虚构标定，液体与零件属性按游戏规则平衡。","modal-copy");
            ModalAction("返回原理",()=>OpenWaterRocketPrinciples(),"principles-return");
            ModalAction("关闭",CloseModal,"modal-close");
        }
    }
}
