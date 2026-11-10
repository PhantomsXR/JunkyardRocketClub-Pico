using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;

namespace JunkyardRocketClub
{
    // Owns the XR-only UI, native input module and official spatial keyboard.
    public sealed class XRSoloWorkspace:MonoBehaviour
    {
        XRTabletopWorkshop table;Transform tablet;XRKeyboard keyboard;GameObject keyboardObject,pendingKeyboardPrefab;
        Action<string> edit;Func<bool> editValid;
        public XRWorkshopController Controller {get;private set;}
        public XRWorkshopUI UI {get;private set;}
        public XRSimpleInteractable CloseLatch=>null;
        public XRKeyboard Keyboard=>keyboard;
        public Transform Tablet=>tablet;
        public int TargetCount=>0;
        public void Setup(XRTabletopWorkshop value,GameObject keyboardPrefab,bool deferKeyboard=false)
        {
            table=value;tablet=new GameObject("XR tabletop · independent near-touch UI").transform;
            tablet.SetParent(table.Layout&&table.Layout.playSpaceAnchor?table.Layout.playSpaceAnchor:transform,false);Recenter();
            var events=EventSystem.current;if(!events){var go=new GameObject("XR native UI EventSystem",typeof(EventSystem));go.transform.SetParent(transform,false);events=go.GetComponent<EventSystem>();}
            foreach(var input in events.GetComponents<BaseInputModule>())if(input is not XRUIInputModule)input.enabled=false;
            var module=events.GetComponent<XRUIInputModule>();if(!module)module=events.gameObject.AddComponent<XRUIInputModule>();module.enabled=true;module.bypassUIToolkitEvents=true;
            events.SetSelectedGameObject(null);
            if(!events.GetComponent<XRUIToolkitManager>())events.gameObject.AddComponent<XRUIToolkitManager>();
            // Reuse the boot-owned configuration. Adding a second component makes
            // Unity disable it, so configuring that duplicate has no effect.
            var toolkitInput=UnityEngine.Object.FindAnyObjectByType<PanelInputConfiguration>();if(!toolkitInput)toolkitInput=events.gameObject.AddComponent<PanelInputConfiguration>();toolkitInput.enabled=true;
            toolkitInput.panelInputRedirection=PanelInputConfiguration.PanelInputRedirection.Never;toolkitInput.processWorldSpaceInput=true;
            // XRI's document-local poke pick and UI Toolkit's global pointer pick
            // must see the same UI surfaces. Hidden simulation geometry, hands and
            // tabletop props must never occlude the final native pointer dispatch.
            toolkitInput.interactionLayers=1<<LayerMask.NameToLayer("UI");toolkitInput.maxInteractionDistance=12;
            foreach(var poke in table.Session.rig.NativeOrigin.GetComponentsInChildren<XRPokeInteractor>(true)){poke.enableUIInteraction=true;poke.clickUIOnDown=false;poke.uiDocumentTriggerInteraction=QueryUIDocumentInteraction.Collide;}
            foreach(var near in table.Session.rig.NativeOrigin.GetComponentsInChildren<NearFarInteractor>(true)){near.enableUIInteraction=false;near.enableFarCasting=false;near.enableNearCasting=true;if(!near.GetComponent<XRNativePartCaster>())near.gameObject.AddComponent<XRNativePartCaster>();}
            Controller=gameObject.AddComponent<XRWorkshopController>();UI=gameObject.AddComponent<XRWorkshopUI>();Controller.Setup(table,UI);table.Session.heightWorkshop.XRUI=UI;UI.Setup(Controller,tablet);
            var rig=table.Session.rig;
            foreach(var pair in new[]{(rig.NativeLeftHand,true),(rig.NativeRightHand,false)})
                if(pair.Item1)foreach(var near in pair.Item1.GetComponentsInChildren<NearFarInteractor>(true))
                {var grab=near.GetComponent<XRHandGrabSelect>()??near.gameObject.AddComponent<XRHandGrabSelect>();grab.Setup(rig,pair.Item2);}
            foreach(var hand in new[]{rig.NativeLeftHand,rig.NativeRightHand,rig.NativeLeft,rig.NativeRight})
            {
                if(!hand)continue;var poke=hand.GetComponentInChildren<XRPokeInteractor>(true);if(!poke)continue;
                foreach(var interactor in hand.GetComponentsInChildren<XRBaseInteractor>(true))
                {
                    if(interactor is not NearFarInteractor&&interactor is not XRDirectInteractor&&interactor!=poke||interactor.GetComponent<XRUIObjectPriority>())continue;
                    var priority=interactor.gameObject.AddComponent<XRUIObjectPriority>();priority.Setup(UI,poke,interactor);
                    // Preserve the prefab's group overrides outside UI. This filter
                    // also covers cold, inactive hands before their native group runs Awake.
                }
            }
            pendingKeyboardPrefab=keyboardPrefab;if(!deferKeyboard)InitializeKeyboard();
        }
        public void InitializeKeyboard()
        {
            if(keyboardObject||!pendingKeyboardPrefab)return;
            {
                keyboardObject=Instantiate(pendingKeyboardPrefab,transform);keyboardObject.name="XRI Spatial Keyboard · official prefab";keyboard=keyboardObject.GetComponentInChildren<XRKeyboard>(true);
                foreach(var canvas in keyboardObject.GetComponentsInChildren<Canvas>(true)){canvas.worldCamera=table.Session.rig.view;UI.RegisterInputCanvas(canvas);}
                if(keyboard){keyboard.onTextUpdated.AddListener(e=>ApplyKeyboardText(e.keyboardText));keyboard.onTextSubmitted.AddListener(e=>{ApplyKeyboardText(e.keyboardText);CloseKeyboard();});keyboard.onClosed.AddListener(_=>EndEditing());keyboard.Close();}
            }
        }
        public void Recenter()
        {if(!tablet)return;tablet.SetLocalPositionAndRotation(new Vector3(0,.004f,-.29f),Quaternion.Euler(90,0,0));}
        void BeginEditing(string value,Action<string> apply,Func<bool> valid)
        {
            if(!keyboard)return;EndEditing();edit=apply;editValid=valid;
            var view=table.Session.rig.view.transform;var forward=Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            keyboardObject.transform.SetPositionAndRotation(view.position+forward*.42f-Vector3.up*.15f,Quaternion.LookRotation(forward));keyboard.Open(value??"");
        }
        public void OpenKeyboard(TMP_InputField field){if(field&&field.interactable)BeginEditing(field.text,v=>{if(field)field.text=v;},()=>field&&field.gameObject.activeInHierarchy);}
        // Compatibility signatures for non-XR callers; this mode creates no mobile document.
        public void OpenKeyboard(TextField field){if(field!=null&&field.panel!=null)BeginEditing(field.value,v=>field.value=v,()=>field.panel!=null);}
        public void SyncKeyboard(TextField field){}
        public void ApplyKeyboardText(string value){if(editValid?.Invoke()==true)edit?.Invoke(value);}
        void EndEditing(){edit=null;editValid=null;if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);}
        public void CloseKeyboard(){EndEditing();if(keyboard)keyboard.Close();}
        void Update(){if(editValid!=null&&!editValid())CloseKeyboard();}
        void OnDestroy(){if(tablet)Destroy(tablet.gameObject);if(keyboardObject)Destroy(keyboardObject);}
    }
}
