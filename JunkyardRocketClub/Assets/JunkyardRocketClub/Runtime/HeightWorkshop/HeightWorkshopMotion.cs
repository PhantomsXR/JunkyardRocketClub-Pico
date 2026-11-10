using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        sealed class EntryMotion {public VisualElement element;public float time;public Translate resting;}
        readonly List<EntryMotion> entryMotion=new List<EntryMotion>();int countdownBeat=-1;
        static readonly HashSet<string> MotionPanels=new HashSet<string>{"part-context","power-panel","modal-dialog","result-panel","flight-panel","toast","friends-panel","friends-inspector","friends-submitted","friends-launch-cue","friends-heights"};
        void EnterMotion(VisualElement element)
        {
            // Only the dialog moves; translating the full-screen mask exposes an edge during entry.
            if(element.name=="modal-layer")element=root.Q("modal-dialog");
            if(ReduceMotion||!MotionPanels.Contains(element.name))return;
            entryMotion.RemoveAll(m=>m.element==element);var motion=new EntryMotion{element=element,resting=element.resolvedStyle.translate};entryMotion.Add(motion);
            if(element.name=="result-panel"&&!xrWorkspace)motion.resting=new Translate(Length.Percent(-50),new Length(0),0);
            element.style.opacity=0;if(!xrWorkspace)ApplyEntryOffset(motion,9);
        }
        static void ApplyEntryOffset(EntryMotion motion,float offset)
        {
            // Keep the stylesheet's centering (for example result-panel's -50% X).
            var rest=motion.resting;float y=rest.y.unit==LengthUnit.Percent?motion.element.layout.height*rest.y.value/100f:rest.y.value;
            motion.element.style.translate=new Translate(rest.x,new Length(y+offset,LengthUnit.Pixel),rest.z);
        }
        void UpdateMotion()
        {
            hud.EnableInClassList("reduced-motion",ReduceMotion);
            for(int i=entryMotion.Count-1;i>=0;i--)
            {
                var motion=entryMotion[i];motion.time+=Time.unscaledDeltaTime;float t=ReduceMotion?1:Mathf.Clamp01(motion.time/.18f),ease=1-Mathf.Pow(1-t,3);
                motion.element.style.opacity=ease;if(!xrWorkspace)ApplyEntryOffset(motion,9*(1-ease));
                if(t>=1){if(!xrWorkspace)motion.element.style.translate=StyleKeyword.Null;entryMotion.RemoveAt(i);}
            }
            bool friendCountdown=friends!=null&&friends.Active&&friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Countdown;
            if(S.phase==SessionPhase.Countdown||friendCountdown)
            {int beat=friendCountdown?Mathf.Max(1,Mathf.CeilToInt((float)(friends.Network.State.deadline-friends.Network.ServerNow))):Mathf.CeilToInt(S.CountdownRemaining);var label=root.Q("countdown");if(beat!=countdownBeat){countdownBeat=beat;label.style.scale=new Scale(Vector3.one*(ReduceMotion?1:1.10f));}else label.style.scale=new Scale(Vector3.Lerp(label.resolvedStyle.scale.value,Vector3.one,1-Mathf.Exp(-Time.unscaledDeltaTime*18)));}
            else countdownBeat=-1;
        }
    }
}
