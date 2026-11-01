using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;

namespace JunkyardRocketClub
{
    // Spatial presentation only. The production workshop remains the authority for all edits.
    public sealed class XRSoloWorkspace:MonoBehaviour
    {
        XRTabletopWorkshop table;HeightWorkshopUI ui;Transform tablet,handle;
        XRKeyboard keyboard;TextField editing;GameObject keyboardObject;float next;bool preferencesReady;
        readonly Dictionary<string,GameObject> targets=new Dictionary<string,GameObject>();
        Material targetMaterial;
        readonly List<Material> materials=new List<Material>();
        public XRSimpleInteractable CloseLatch {get;private set;}
        public XRKeyboard Keyboard=>keyboard;
        public Transform Tablet=>tablet;
        public int TargetCount=>targets.Count;
        public void Setup(XRTabletopWorkshop value,GameObject keyboardPrefab)
        {
            table=value;ui=table.Session.heightWorkshop.UI;ui.ConfigureXRWorkspace();
            tablet=new GameObject("XR single player · movable work tablet").transform;tablet.SetParent(transform,false);
            Recenter();ui.Document.transform.SetParent(tablet,false);ui.Document.transform.localPosition=Vector3.zero;ui.Document.transform.localRotation=Quaternion.identity;
            var body=tablet.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            var grab=tablet.gameObject.AddComponent<XRGrabInteractable>();grab.enabled=false;grab.movementType=XRBaseInteractable.MovementType.Kinematic;grab.throwOnDetach=false;grab.useDynamicAttach=true;
            var mat=WorkshopArt.Material(new Color(.16f,.32f,.49f));materials.Add(mat);targetMaterial=WorkshopArt.Material(new Color(.14f,.65f,.72f));materials.Add(targetMaterial);
            handle=WorkshopArt.Shape("Grab to move tablet",PrimitiveType.Cube,tablet,new Vector3(0,.45f,0),new Vector3(.36f,.045f,.035f),mat,true).transform;
            // The handle alone owns the tablet grab collider; document and close latch stay independent.
            var collider=handle.GetComponent<BoxCollider>()??handle.gameObject.AddComponent<BoxCollider>();grab.colliders.Clear();grab.colliders.Add(collider);
            var close=WorkshopArt.Shape("Close dossier latch",PrimitiveType.Cube,tablet,new Vector3(.40f,.44f,0),new Vector3(.065f,.055f,.035f),mat,true);
            CloseLatch=close.AddComponent<XRSimpleInteractable>();CloseLatch.selectEntered.AddListener(_=>{if(table.ToolsOpen)table.ToggleTools();});
            var closeText=XRTabletopWorkshop.Text(tablet,"合上档案",.016f,new Vector2(.20f,.04f),Color.white);closeText.transform.localPosition=new Vector3(.40f,.49f,0);
            grab.enabled=true;
            var caption=XRTabletopWorkshop.Text(tablet,"抓住把手移动工作面板",.018f,new Vector2(.56f,.04f),Color.white);caption.transform.localPosition=new Vector3(0,.48f,0);
            if(keyboardPrefab)
            {
                if(!EventSystem.current){var events=new GameObject("XR native UGUI input",typeof(EventSystem),typeof(XRUIInputModule));events.transform.SetParent(transform,false);}

                keyboardObject=Instantiate(keyboardPrefab,transform);keyboardObject.name="XRI Spatial Keyboard · official prefab";
                keyboard=keyboardObject.GetComponentInChildren<XRKeyboard>(true);
                foreach(var canvas in keyboardObject.GetComponentsInChildren<Canvas>(true))canvas.worldCamera=table.Session.rig.view;
                if(keyboard)
                {
                    keyboard.onTextUpdated.AddListener(e=>ApplyKeyboardText(e.keyboardText));
                    keyboard.onTextSubmitted.AddListener(e=>{ApplyKeyboardText(e.keyboardText);editing?.Blur();CloseKeyboard();});
                    keyboard.onClosed.AddListener(_=>editing=null);keyboard.Close();
                }
            }
            ui.XRTextRequested=OpenKeyboard;
        }
        public void Recenter()
        {
            if(!tablet)return;bool left=table.Session.progress?.data.uiLeftHanded==true;
            tablet.SetPositionAndRotation(new Vector3(left?.72f:-.72f,1.48f,.25f),Quaternion.Euler(0,left?-28:28,0));
        }
        public void OpenKeyboard(TextField field)
        {
            if(!keyboard||field==null)return;editing=field;
            // Opening positions the keyboard once; it never follows the head or hands.
            var view=table.Session.rig.view.transform;var forward=Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            keyboardObject.transform.SetPositionAndRotation(view.position+forward*.42f-Vector3.up*.15f,Quaternion.LookRotation(forward));
            keyboard.Open(field.value??"");
        }
        public void SyncKeyboard(TextField field){if(editing==field&&keyboard)keyboard.Open(field.value??"");}
        public void ApplyKeyboardText(string value)
        {if(editing==null||editing.panel==null||!editing.enabledInHierarchy)return;editing.value=editing.maxLength>=0&&value.Length>editing.maxLength?value.Substring(0,editing.maxLength):value;}
        public void CloseKeyboard(){editing=null;if(keyboard)keyboard.Close();}
        void Update()
        {
            if(!table||table.Session.progress==null)return;
            if(tablet){foreach(var r in tablet.GetComponentsInChildren<Renderer>())r.forceRenderingOff=!table.ToolsOpen;foreach(var c in tablet.GetComponentsInChildren<Collider>())c.enabled=table.ToolsOpen;}
            if(!preferencesReady){preferencesReady=true;Recenter();}
            if(editing!=null&&(editing.panel==null||!HeightWorkshopUI.Visible(editing)))CloseKeyboard();
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.12f;
            var live=table.Spatial?new List<HeightWorkshopUI.XRSocket>():ui.XRTargets().ToList();
            foreach(var key in targets.Keys.Where(k=>!live.Any(t=>t.key==k)).ToArray()){Destroy(targets[key]);targets.Remove(key);}
            int index=0;
            foreach(var target in live)
            {
                if(!targets.TryGetValue(target.key,out var proxy))
                {
                    proxy=new GameObject("XR socket · "+target.label);proxy.transform.SetParent(transform,false);
                    WorkshopArt.Shape("Visible interface target",PrimitiveType.Sphere,proxy.transform,Vector3.zero,Vector3.one*.045f,targetMaterial);
                    var c=proxy.AddComponent<SphereCollider>();c.radius=.030f;
                    var interaction=proxy.AddComponent<XRSimpleInteractable>();interaction.colliders.Add(c);string key=target.key;
                    interaction.selectEntered.AddListener(_=>{ui.ActivateXRTarget(key);table.OpenWorkspace();});
                    var label=XRTabletopWorkshop.Text(proxy.transform,target.label,.016f,new Vector2(.20f,.08f),Color.white);label.transform.localPosition=new Vector3(0,.05f,0);
                    targets.Add(key,proxy);
                }
                // Targets sit beside dense physical interfaces, joined by a leader line.
                float angle=index++*2.39996f;var offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.075f;
                proxy.transform.position=target.position+offset;
                var line=proxy.GetComponentInChildren<LineRenderer>();if(!line){line=WorkshopArt.Line("Interface leader",proxy.transform,new[]{Vector3.zero,-offset},new Color(.14f,.65f,.72f),.0015f);line.useWorldSpace=false;materials.Add(line.sharedMaterial);}
                line.SetPosition(0,Vector3.zero);line.SetPosition(1,-offset);
                foreach(var label in proxy.GetComponentsInChildren<TMPro.TMP_Text>())label.transform.rotation=table.Session.rig.view.transform.rotation;
            }
            foreach(var part in table.Session.parts.Where(p=>p&&p.attached))
            {if(part.grab){part.grab.trackPosition=false;part.grab.trackRotation=false;part.grab.throwOnDetach=false;}}

        }
        void OnDestroy(){if(ui)ui.XRTextRequested=null;if(tablet)Destroy(tablet.gameObject);if(keyboardObject)Destroy(keyboardObject);foreach(var p in targets.Values)if(p)Destroy(p);foreach(var m in materials)if(m)Destroy(m);}
    }
}
