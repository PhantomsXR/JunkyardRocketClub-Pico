using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub
{
    // Low-frequency hardware evidence; no debug UI and no per-frame hierarchy scans.
    public sealed class XRQuestUIDiagnostics:MonoBehaviour
    {
        XRToolkitWorkshopUI ui;WorkshopSession session;XRPokeInteractor[] fingers;
        float next,maxFrame,total;int frames;
        [Serializable]sealed class Sample
        {
            public bool focused,deviceActive,leftHand,rightHand,toolkit;
            public int pointers,moves,presses,releases,received,clicks,frames;
            public float frameMs,maxFrameMs;
            public string hands,documents,inputConfiguration;
        }
        public void Setup(XRToolkitWorkshopUI owner,WorkshopSession s)
        {ui=owner;session=s;fingers=s.rig.NativeOrigin.GetComponentsInChildren<XRPokeInteractor>(true);next=Time.unscaledTime+3;}
        void Update()
        {
            if(!ui)return;float dt=Time.unscaledDeltaTime;frames++;total+=dt;maxFrame=Mathf.Max(maxFrame,dt);
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+5;
            var state=session.rig.NativePresentation.State;
            var sample=new Sample{focused=Application.isFocused,deviceActive=UnityEngine.XR.XRSettings.isDeviceActive,leftHand=state.leftHand,rightHand=state.rightHand,
                toolkit=XRUIToolkitManager.supportEnabled,pointers=XRUIToolkitManager.registeredPointers,moves=XRUIToolkitManager.pointerMoves,
                presses=XRUIToolkitManager.pointerPresses,releases=XRUIToolkitManager.pointerReleases,received=ui.PointerDownCount,clicks=ui.Clicks.Values.Sum(),
                frames=frames,frameMs=1000*total/Mathf.Max(1,frames),maxFrameMs=1000*maxFrame};
            sample.inputConfiguration=string.Join(";",UnityEngine.Object.FindObjectsByType<PanelInputConfiguration>(FindObjectsSortMode.None).Select(c=>c.name+" enabled="+c.isActiveAndEnabled+" world="+c.processWorldSpaceInput+" mask="+c.interactionLayers.value+" redirection="+c.panelInputRedirection));
            sample.hands=string.Join(";",fingers.Select(p=>{
                var point=p.GetAttachTransform(null).position;
                var nearest=ui.Surfaces.Where(s=>s.Visible).OrderBy(s=>(point-s.Transform.position).sqrMagnitude).FirstOrDefault();
                return p.transform.parent.name+":"+p.name+" active="+p.gameObject.activeInHierarchy+" enabled="+p.enabled+" ui="+p.enableUIInteraction+
                    " tracked="+session.rig.IsInteractorTracked(p.transform)+" blocked="+p.IsBlockedByInteractionWithinGroup()+" strength="+p.pokeStateData.Value.interactionStrength+
                    " hover="+string.Join(",",p.interactablesHovered.Select(h=>h.transform.name))+" native="+XRUIToolkitManager.PointerHit(p)+
                    " nearest="+nearest?.Root.name+" local="+(nearest!=null?nearest.Transform.InverseTransformPoint(point)*nearest.Transform.lossyScale.z:Vector3.zero);
            }));
            sample.documents=string.Join(";",ui.Surfaces.Where(s=>s.Visible).Select(s=>s.Root.name+" size="+s.Root.layout.size+
                " collider="+s.Document.GetComponent<BoxCollider>().enabled+" icons="+string.Join(",",s.Root.Query<HeightIcon>().ToList().Select(i=>i.Symbol+":"+i.DrawCount+":"+i.layout.size))));
            Debug.Log("JRC_Q3S_UI "+JsonUtility.ToJson(sample));frames=0;total=maxFrame=0;
        }
    }
}
