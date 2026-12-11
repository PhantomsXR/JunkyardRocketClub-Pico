using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        public bool RelocationPromptOpen=>Popup?.Root.name=="tabletop-relocation";
        public void ShowRelocationPrompt()
        {
            var window=Window("重新定位",190,360);window.Root.name="tabletop-relocation";
            Text(Body(window),"relocation-progress","双手平放，保持 3 秒",19);
            // Reuse the existing window's close control and original transitions.
            Buttons["popover-close"].clicked+=()=>Table.Relocation.Cancel();ApplyWindowFocus();
        }
        public void SetRelocationProgress(float elapsed)
        {if(RelocationPromptOpen)Set("relocation-progress",elapsed>0?"保持静止  "+Mathf.Min(3,elapsed).ToString("F1")+" / 3":"双手平放，保持 3 秒");}
        public void CloseRelocationPrompt(){if(RelocationPromptOpen)ClosePopover();}
        public void RelocateStationWindows(Pose before,Pose after)
        {
            if(Result==null||FreeRoomActive)return;
            var turn=after.rotation*Quaternion.Inverse(before.rotation);
            Result.Transform.SetPositionAndRotation(after.position+turn*(Result.Transform.position-before.position),WithoutRoll(turn*Result.Transform.rotation));
        }
    }
}
