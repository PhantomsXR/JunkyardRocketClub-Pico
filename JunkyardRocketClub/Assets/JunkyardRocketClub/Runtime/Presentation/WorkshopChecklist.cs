using TMPro;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class WorkshopChecklist:MonoBehaviour
    {
        public TMP_Text label;
        WorkshopSession session;float timer;bool phoneFormatted;
        void Update()
        {
            timer+=Time.deltaTime;if(timer<.15f)return;timer=0;
            if(!session)session=FindAnyObjectByType<WorkshopSession>();if(!session||!label)return;
            var spec=session.Evaluate();
            label.text="制作清单\n\n"+(session.bottle?"✓":"○")+" 瓶体即可试射\n"+(session.HasCustomNozzle?"✓":"○")+" 喷嘴（可选）\n"+(spec.finCount>0?"✓":"○")+" 尾翼（可选）\n"+(session.fill>0?"✓":"○")+" 液体（可选）\n\n其他配件均可选装\n让想法飞起来！";
            if(session.rig.touch&&!phoneFormatted)
            {
                phoneFormatted=true;label.enableAutoSizing=true;label.fontSizeMin=.16f;label.fontSizeMax=.22f;
                label.rectTransform.sizeDelta=new Vector2(.26f,.29f);label.transform.localPosition=new Vector3(0,-.025f,0);
            }
            if(session.rig.touch)label.text="工坊手记\n点选部件 · 查看参数\n装入 / 再装一件 · 连续拼装\n「组件」· 按编号选中\n「调整」· 移动 / 自由旋转\n「卸下」· 保留原件\n\n空白处拖动 · 环顾\n双指开合 · 拉近拉远";
        }
    }
}
