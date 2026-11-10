using UnityEngine;
namespace JunkyardRocketClub
{
    // The decorative world unfolds from its table plane. Personal UI, rockets,
    // simulation coordinates and horizontal scene scale are never animated.
    [DefaultExecutionOrder(430)]
    public sealed class XRTabletopSceneTransition:MonoBehaviour
    {
        XRTabletopWorkshop table;XRSharedArenaLayout arena;
        public Transform SceneRoot {get;private set;}
        public Vector3 RestScale {get;private set;}
        public bool RequestedVisible {get;private set;}
        public float Visibility {get;private set;}
        public bool Running=>RequestedVisible?Visibility<1:Visibility>0;
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;SceneRoot=owner.Diorama.Root;arena=owner.Layout.GetComponent<XRSharedArenaLayout>();
            RestScale=SceneRoot.localScale;RequestedVisible=!(owner.FreeRoom&&owner.FreeRoom.Active);Visibility=0;
            Apply();SceneRoot.gameObject.SetActive(RequestedVisible);
        }
        public void SetRestScale(Vector3 value){RestScale=value;Apply();}
        public void SetVisible(bool visible)
        {
            if(!SceneRoot||RequestedVisible==visible)return;RequestedVisible=visible;
            if(visible)SceneRoot.gameObject.SetActive(true);
            if(table.Session.progress.data.uiReduceMotion)Finish();
        }
        void Apply()
        {
            if(!SceneRoot)return;float height=Mathf.Lerp(.001f,1,Mathf.SmoothStep(0,1,Visibility));
            SceneRoot.localScale=new Vector3(RestScale.x,RestScale.y*height,RestScale.z);
        }
        void Finish()
        {
            Visibility=RequestedVisible?1:0;Apply();SceneRoot.gameObject.SetActive(RequestedVisible);
            // Re-sample the original launch-pad frames only after the decorative
            // movement finishes. The normal fixed simulation remains untouched.
            if(arena)arena.ApplyDimensions();
        }
        void LateUpdate()
        {
            if(!SceneRoot||!table||!table.Session||!Running||table.Session.IsPaused)return;
            if(!SceneRoot.parent||!SceneRoot.parent.gameObject.activeInHierarchy)return;
            if(table.Session.progress.data.uiReduceMotion){Finish();return;}
            Visibility=Mathf.MoveTowards(Visibility,RequestedVisible?1:0,Time.unscaledDeltaTime/(RequestedVisible?.32f:.22f));
            Apply();if(!Running)Finish();
        }
        void OnDisable(){if(SceneRoot)SceneRoot.localScale=RestScale;}
    }
}
