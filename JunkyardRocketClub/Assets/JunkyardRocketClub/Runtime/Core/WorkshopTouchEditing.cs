using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        WorkshopPart touchPart;Transform touchParent;Vector3 touchPosition;Quaternion touchRotation;
        bool touchAttached,touchKinematic,touchGravity,touchCollisions;int touchSlot;bool touchEditing;System.Collections.Generic.List<DesignState> touchHistory;
        public bool TouchDragging=>touchPart;
        public bool BeginTouchDrag(WorkshopPart part)
        {
            if(!CanEdit||touchPart||!part||part.session!=this||part.IsHeld)return false;
            inspection?.PrepareGrab(part);
            touchPart=part;touchParent=part.transform.parent;touchPosition=part.transform.localPosition;touchRotation=part.transform.localRotation;
            touchAttached=part.attached;touchSlot=part.slot;touchKinematic=part.body.isKinematic;touchGravity=part.body.useGravity;touchCollisions=part.body.detectCollisions;touchHistory=new System.Collections.Generic.List<DesignState>(history);BeginDesignEdit();touchEditing=true;
            if(part.attached&&part.definition.kind!=PartKind.Bottle)Detach(part);
            part.desktopHeld=true;part.body.isKinematic=true;part.body.useGravity=false;part.body.detectCollisions=false;
            feedback.Play("grab",part.transform.position);return true;
        }
        public void EndTouchDrag(bool cancel)
        {
            var part=touchPart;touchPart=null;if(!part){touchEditing=false;touchHistory=null;return;}
            part.desktopHeld=false;part.body.detectCollisions=touchCollisions;preview.gameObject.SetActive(false);
            if(cancel)
            {
                if(touchAttached&&part.definition.kind!=PartKind.Bottle&&!installed.Contains(part))installed.Add(part);
                part.attached=touchAttached;part.slot=touchSlot;Place(part,touchParent,touchPosition,touchRotation,true);
                part.body.isKinematic=touchKinematic;part.body.useGravity=touchGravity;
                history.Clear();history.AddRange(touchHistory);touchHistory=null;touchEditing=false;
                if(touchAttached)SaveBlueprint();return;
            }
            try
            {
                if(!TryInstall(part,touchAttached&&part.definition.kind==PartKind.Bottle))
                {part.body.isKinematic=false;part.body.useGravity=true;if(!touchAttached){history.Clear();history.AddRange(touchHistory);}}
            }
            finally{touchHistory=null;touchEditing=false;}
        }
    }
}
