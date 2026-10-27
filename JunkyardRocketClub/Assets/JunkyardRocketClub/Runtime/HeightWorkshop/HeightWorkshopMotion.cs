using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        sealed class EntryMotion {public VisualElement element;public float time;}
        readonly List<EntryMotion> entryMotion=new List<EntryMotion>();int countdownBeat=-1;
        static readonly HashSet<string> MotionPanels=new HashSet<string>{"part-context","power-panel","modal-dialog","result-panel","flight-panel","toast"};
        void EnterMotion(VisualElement element)
        {
            // Only the dialog moves; translating the full-screen mask exposes an edge during entry.
            if(element.name=="modal-layer")element=root.Q("modal-dialog");
            if(ReduceMotion||!MotionPanels.Contains(element.name))return;
            entryMotion.RemoveAll(m=>m.element==element);entryMotion.Add(new EntryMotion{element=element});
            element.style.opacity=0;element.style.translate=new Translate(0,9,0);
        }
        void UpdateMotion()
        {
            hud.EnableInClassList("reduced-motion",ReduceMotion);
            for(int i=entryMotion.Count-1;i>=0;i--)
            {
                var motion=entryMotion[i];motion.time+=Time.unscaledDeltaTime;float t=ReduceMotion?1:Mathf.Clamp01(motion.time/.18f),ease=1-Mathf.Pow(1-t,3);
                motion.element.style.opacity=ease;motion.element.style.translate=new Translate(0,9*(1-ease),0);
                if(t>=1){motion.element.style.translate=StyleKeyword.Null;entryMotion.RemoveAt(i);}
            }
            if(S.phase==SessionPhase.Countdown)
            {int beat=Mathf.CeilToInt(S.CountdownRemaining);var label=root.Q("countdown");if(beat!=countdownBeat){countdownBeat=beat;label.style.scale=new Scale(Vector3.one*(ReduceMotion?1:1.10f));}else label.style.scale=new Scale(Vector3.Lerp(label.resolvedStyle.scale.value,Vector3.one,1-Mathf.Exp(-Time.unscaledDeltaTime*18)));}
            else countdownBeat=-1;
        }
    }
}
