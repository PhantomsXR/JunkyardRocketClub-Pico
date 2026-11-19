using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        const float ApproachEnter=.065f,ApproachExit=.09f;
        readonly List<XRPartHoverTarget> partApproachTargets=new();NearFarInteractor[] gripHands;
        Surface approachTip;XRPartHoverTarget approachTarget;XRToolkitPriceTag approachShape;float approachSince,nextApproachStatus;
        LineRenderer approachTether;Material approachMaterial;readonly Vector3[] approachLine=new Vector3[25];
        string approachTitle,approachAction;bool approachAllowed;float approachLastContact;XRSpatialPartToken stowPressedTarget;Button approachStow;
        public XRPartHoverTarget ApproachedPart=>approachTarget;
        public Surface PartApproachTip=>approachTip;
        public LineRenderer PartApproachTether=>approachTether;
        public string PartApproachAction=>approachAction;
        public void RegisterPartApproach(XRPartHoverTarget target){if(!partApproachTargets.Contains(target))partApproachTargets.Add(target);}
        public void UnregisterPartApproach(XRPartHoverTarget target){partApproachTargets.Remove(target);if(approachTarget==target)ClearPartApproach();}
        void ClearPartApproach()
        {if(approachTarget)approachTarget.Highlight(false,Color.clear);approachTarget=null;approachTitle=approachAction=null;stowPressedTarget=null;if(approachTip!=null&&approachTip.Document)Show(approachTip,false);if(approachTether)approachTether.enabled=false;}
        void CreateApproachTip()
        {
            approachTip=NewSurface("part-approach-tip",new Vector2(276,112));approachTip.Passive=true;approachTip.Transform.localScale*=.82f;
            approachTip.Root.AddToClassList("material-tag");approachTip.Root.AddToClassList("part-approach-tip");
            approachShape=TooltipShell(approachTip,"part-approach-tag");
            var status=new VisualElement{pickingMode=PickingMode.Ignore};status.AddToClassList("part-approach-status");approachTip.Root.Add(status);Theme(status,XRUIColorRole.WindowSection,1);
            Text(approachTip.Root,"part-approach-title","",19).AddToClassList("tag-title");Text(approachTip.Root,"part-approach-action","",16,true).AddToClassList("part-approach-action");
            approachStow=Button(approachTip.Root,"part-stow","收起",()=>
            {
                var token=approachTarget?approachTarget.Token:null;
                if(token&&token==stowPressedTarget&&token.CanStow&&Table.Spatial.Materials.Stow(token)){stowPressedTarget=null;ClearPartApproach();}
            });
            approachStow.AddToClassList("part-stow");((XRNearClickable)approachStow.clickable).BeforePress=()=>stowPressedTarget=approachTarget?approachTarget.Token:null;
            approachStow.style.display=DisplayStyle.None;
            SetInputReady(approachTip,false);Show(approachTip,false);
            var go=new GameObject("Part approach · object tether");go.layer=2;go.transform.SetParent(transform,false);approachTether=go.AddComponent<LineRenderer>();
            approachMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));approachTether.sharedMaterial=approachMaterial;approachTether.useWorldSpace=true;approachTether.positionCount=approachLine.Length;approachTether.startWidth=approachTether.endWidth=.0007f;approachTether.numCapVertices=4;
            approachTether.shadowCastingMode=ShadowCastingMode.Off;approachTether.receiveShadows=false;approachTether.enabled=false;
        }
        void RefreshApproachStatus()
        {
            var target=approachTarget;int quantity=target.Mounted?Controller.DetachmentCount(target.Part):target.Token.AssemblyQuantity;
            approachAllowed=true;
            approachTitle=target.Definition.title+(quantity>1&&(!target.Mounted||XRPartGeometry.Grouped(target.Definition))?" ×"+quantity:"");
            bool held=target.Token&&Table.Spatial.Held==target.Token;
            bool recycling=held&&Table.Spatial.Materials.IsOverRecycle(target.Token);
            string finHint=held&&!recycling?Table.Spatial.FinPlacementHint:null;
            string bottleHint=held&&!recycling?Table.Spatial.BottlePlacementHint:null;
            approachAction=held?(recycling?"松手回收":bottleHint??finHint??(Table.Spatial.SocketReady?"松手安装":"靠近亮色接口")):
                !approachAllowed?"待取位需空出 "+quantity+" 位":target.Mounted?(quantity>1?"抓取 / 捏合整组拆下":"抓取 / 捏合拆下"):"抓取 / 捏合";
            var role=held&&!recycling&&target.Definition.kind==PartKind.Fin?Table.Spatial.FinPreviewRole:
                bottleHint!=null?(Table.Spatial.SocketReady?XRUIColorRole.SocketReady:XRUIColorRole.SocketCandidate):
                approachAllowed?XRUIColorRole.WindowMuted:XRUIColorRole.PressureWarning;
            var status=approachTip.Root.Q("part-approach-action");
            var statusColor=Colour(role);
            status.style.color=role==XRUIColorRole.PressureDanger?Color.Lerp(statusColor,Color.white,.35f):statusColor;
            Set("part-approach-title",approachTitle);Set("part-approach-action",approachAction);nextApproachStatus=Time.unscaledTime+.1f;
        }
        Transform PartHandRoot(Transform source)
        {
            var rig=S.rig;if(rig.NativeLeftHand&&source.IsChildOf(rig.NativeLeftHand))return rig.NativeLeftHand;
            if(rig.NativeRightHand&&source.IsChildOf(rig.NativeRightHand))return rig.NativeRightHand;
            if(rig.NativeLeft&&source.IsChildOf(rig.NativeLeft))return rig.NativeLeft;
            if(rig.NativeRight&&source.IsChildOf(rig.NativeRight))return rig.NativeRight;return null;
        }
        void RefreshPartApproach()
        {
            if(CarryingRoomRocket||TutorialActive||!Table.Spatial||!CanEditMaterials||PopoverOpen||Controller.InputBlocked||ArchiveOpen){ClearPartApproach();return;}
            gripHands??=S.rig.NativeOrigin.GetComponentsInChildren<NearFarInteractor>(true);
            var held=Table.Spatial.Held;XRPartHoverTarget candidate=null;
            if(held)
            {
                bool tracked=false;foreach(var hand in held.Grab.interactorsSelecting)if(hand is not XRSocketInteractor&&S.rig.IsInteractorTracked(hand.transform)){tracked=true;break;}
                if(!tracked||!held.Grab.isSelected){ClearPartApproach();return;}candidate=held.GetComponent<XRPartHoverTarget>();
            }
            else
            {
                float closest=ApproachEnter,currentDistance=float.PositiveInfinity;bool anyHand=false;
                void Consider(Vector3 point)
                {
                    anyHand=true;
                    if(approachTarget&&approachTarget.Available&&approachTarget.Token&&approachTip!=null&&approachTip.Visible&&approachStow!=null&&approachStow.enabledInHierarchy)
                    {
                        var local=approachTip.Transform.InverseTransformPoint(point);var p=new Vector2(local.x*500+approachTip.Size.x*.5f,approachTip.Size.y*.5f-local.y*500);
                        var rect=approachStow.worldBound;var pixels=approachTip.Root.LocalToWorld(p);float margin=.025f/approachTip.Transform.lossyScale.x*500;
                        rect.xMin-=margin;rect.xMax+=margin;rect.yMin-=margin;rect.yMax+=margin;
                        if(Mathf.Abs(local.z*approachTip.Transform.lossyScale.z)<.06f&&rect.Contains(pixels)){currentDistance=closest=0;candidate=approachTarget;approachLastContact=Time.unscaledTime;return;}
                    }foreach(var target in partApproachTargets)
                    {
                        if(!target||!target.Available)continue;float distance=target.Distance(point);
                        if(target==approachTarget)currentDistance=Mathf.Min(currentDistance,distance);
                        if(distance<closest){closest=distance;candidate=target;}
                    }
                }
                foreach(var poke in pokes)if(poke&&poke.isActiveAndEnabled&&S.rig.IsInteractorTracked(poke.transform)&&(!BlocksObjectInteraction(poke)||approachTip!=null&&approachTip.Visible&&HitSurface(approachTip,poke.GetAttachTransform(null).position)))Consider(poke.GetAttachTransform(null).position);
                foreach(var grip in gripHands)if(grip&&grip.isActiveAndEnabled&&S.rig.IsInteractorTracked(grip.transform))
                {
                    bool finger=false;foreach(var poke in pokes)if(poke&&poke.isActiveAndEnabled&&S.rig.IsInteractorTracked(poke.transform)&&PartHandRoot(poke.transform)!=null&&PartHandRoot(poke.transform)==PartHandRoot(grip.transform)){finger=true;break;}
                    if(!finger)Consider(grip.GetAttachTransform(null).position);
                }
                if(!anyHand){ClearPartApproach();return;}
                if(approachTarget&&approachTarget.Available&&currentDistance<ApproachExit&&(candidate==null||currentDistance<=closest+.012f))candidate=approachTarget;
            }
            if(candidate)approachLastContact=Time.unscaledTime;
            // A short bridge lets the finger move from the object to its button.
            // It never keeps the target after it is picked, hidden or stowed.
            if(!candidate&&approachTarget&&approachTarget.Available&&approachTarget.Token&&Time.unscaledTime-approachLastContact<.7f)candidate=approachTarget;
            if(!candidate){ClearPartApproach();return;}
            if(candidate!=approachTarget)
            {ClearPartApproach();approachTarget=candidate;approachSince=Time.unscaledTime-(held?.22f:0);if(approachTip==null)CreateApproachTip();RefreshApproachStatus();}
            if(held||Time.unscaledTime>=nextApproachStatus)RefreshApproachStatus();
            var tint=Colour(approachAllowed?XRUIColorRole.SocketAvailable:XRUIColorRole.SocketCandidate);candidate.Highlight(!held,tint);approachMaterial.SetColor("_BaseColor",Colour(XRUIColorRole.WindowIcon));
            var scale=Vector3.one*.32f*.82f*PresentationScale;if(approachTip.Transform.localScale!=scale)approachTip.Transform.localScale=scale;
            var shape=candidate.Shape.bounds;var frame=Table.Layout.playSpaceAnchor;
            float halfWidth=approachTip.Size.x*approachTip.Transform.lossyScale.x/1000;
            float Side(Bounds bounds,bool left)
            {float extent=Vector3.Dot(new Vector3(Mathf.Abs(frame.right.x),Mathf.Abs(frame.right.y),Mathf.Abs(frame.right.z)),bounds.extents);return Vector3.Dot(bounds.center,frame.right)+(left?-extent:extent);}
            float edge=Side(shape,candidate.Mounted);
            if(candidate.Mounted)foreach(var part in partApproachTargets)if(part&&part.Mounted&&part.Shape&&part.Shape.enabled&&part.gameObject.activeInHierarchy)edge=Mathf.Min(edge,Side(part.Shape.bounds,true));
            var side=shape.center+frame.right*(edge-Vector3.Dot(shape.center,frame.right));
            float workspace=XRDisplayPolicy.WorkspaceScale;
            var bottom=side+frame.rotation*new Vector3((candidate.Mounted?-1:1)*(halfWidth+.035f*workspace),.045f*workspace,.035f*workspace);
            var location=bottom+Vector3.up*(approachTip.Size.y*approachTip.Transform.lossyScale.y/1000);var rotation=UserFacingRotation(location);
            if(approachTip.Transform.position!=location||approachTip.Transform.rotation!=rotation)approachTip.Transform.SetPositionAndRotation(location,rotation);
            float elapsed=Time.unscaledTime-approachSince;
            bool stowable=!held&&candidate.Token&&candidate.Token.CanStow;
            approachTip.Passive=!stowable;approachStow.style.display=stowable?DisplayStyle.Flex:DisplayStyle.None;approachStow.SetEnabled(stowable);
            approachTip.Root.EnableInClassList("has-stow",stowable);
            SetInputReady(approachTip,stowable&&elapsed>=.40f);Show(approachTip,elapsed>=.25f||held);approachTip.Root.style.opacity=S.progress.data.uiReduceMotion||held?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-.25f)/.10f));
            if(approachShape.RightEyelet!=candidate.Mounted){approachShape.RightEyelet=candidate.Mounted;approachShape.MarkDirtyRepaint();}
            float hookX=candidate.Mounted?approachTip.Size.x-18:18;
            var hook=approachTip.Transform.TransformPoint(new Vector3((hookX-approachTip.Size.x*.5f)/500,(18-approachTip.Size.y*.5f)/500,0));var anchor=candidate.LinkPoint(hook);
            for(int i=0;i<approachLine.Length;i++){float t=i/(float)(approachLine.Length-1);approachLine[i]=Vector3.Lerp(anchor,hook,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.009f);}
            approachTether.SetPositions(approachLine);approachTether.enabled=approachTip.Visible;
        }
        void DisposePartApproach(){ClearPartApproach();if(approachTether)Destroy(approachTether.gameObject);if(approachMaterial)Destroy(approachMaterial);}
    }
}
