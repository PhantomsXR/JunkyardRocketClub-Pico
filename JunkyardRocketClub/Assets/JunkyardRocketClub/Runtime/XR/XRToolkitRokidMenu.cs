using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly HashSet<UnityEngine.UIElements.Label> rokidMenuCaptions=new();
        readonly List<XRUIFieldOfView.View> rokidMenuViews=new();
        readonly List<Vector3> rokidMenuCorners=new(),rokidPrimaryCorners=new();
        readonly List<Vector3> rokidMenuGuards=new();
        bool rokidMenuPlaced,rokidMenuPending;float rokidMenuScale;
        Vector2 rokidMenuShift;
        public bool RokidMenuPlacementReady=>rokidMenuPlaced&&!rokidMenuPending;
        public bool RokidMenuFitInside {get;private set;}
        public bool RokidMenuComfortFit {get;private set;}
        public float RokidMenuNearestEye {get;private set;}
        public float RokidMenuFarthestEye {get;private set;}
        public string RokidMenuFitSource {get;private set;}
        public Vector2 RokidMenuShift=>rokidMenuShift;
        public int RokidMenuPlacementRevision {get;private set;}
        bool RokidMenuRequested=>XRDisplayPolicy.RokidDevice&&(MenuExpanded||rowMode=="menu"||nextRow=="menu");
        bool MenuContact=>captured.Count>0||Buttons.Values.Any(b=>b.clickable is XRNearClickable click&&click.PhysicalContactActive);
        bool RokidMenuSurface(Surface surface)=>rokidMenuPlaced&&rowMode=="menu"&&row.Contains(surface);
        // Match the material row's authored radius and depth. A menu-only radial
        // normalization made identical controls look as if their size changed.
        Vector3 RokidMenuRest(Surface surface)=>surface.Offset;
        Vector3 DeskOffset(Surface surface)
        {
            if(!RokidMenuSurface(surface))return ScaleDeskOffset(surface.Offset+surface.MotionOffset);
            var offset=ScaleDeskOffset(RokidMenuRest(surface)+surface.MotionOffset);
            return offset+new Vector3(rokidMenuShift.x,0,rokidMenuShift.y);
        }
        Vector3 ScaleDeskOffset(Vector3 value){value.x*=PresentationScale;value.z*=PresentationScale;return value;}
        void RestoreMenuCaptionSizes(){rokidMenuCaptions.Clear();foreach(var surface in dock.Concat(row))foreach(var caption in surface.Root.Query<UnityEngine.UIElements.Label>(className:"tile-caption").ToList())caption.style.fontSize=15;}
        void RefreshMenuCaptionSizes()
        {
            if(!rokidMenuPlaced||rowMode!="menu")return;
            // Opening the menu must not change the authored button typography.
            // FOV fitting owns positions only; physical sizes and captions stay put.
            foreach(var surface in dock.Concat(row))foreach(var caption in surface.Root.Query<UnityEngine.UIElements.Label>(className:"tile-caption").ToList())
                if(rokidMenuCaptions.Add(caption))caption.style.fontSize=15;
        }

        void PrepareRokidMenuPlacement()
        {
            if(!RokidMenuRequested)return;
            // Paging reuses the opening pose; it cannot make the menu chase the
            // user's head or interfere with the existing reveal/page timelines.
            if(!rokidMenuPlaced)rokidMenuPending=true;
            TickRokidMenuPlacement();
        }
        void TickRokidMenuPlacement()
        {
            if(!RokidMenuRequested)
            {
                if(!rokidMenuPlaced&&!rokidMenuPending)return;
                if(MenuContact)return;
                rokidMenuPlaced=rokidMenuPending=false;rokidMenuShift=default;RokidMenuFitInside=false;RokidMenuFitSource=null;RokidMenuComfortFit=false;RestoreMenuCaptionSizes();return;
            }
            if(rowMode!="menu"||rowChanging||WindowFocused||MenuContact)return;
            if(rokidMenuPlaced&&!Mathf.Approximately(rokidMenuScale,PresentationScale))rokidMenuPending=true;
            if(rokidMenuPlaced&&!rokidMenuPending){if(!rowEntering&&!pageSliding)RefreshMenuCaptionSizes();return;}
            if(!XRUIFieldOfView.TryRead(S.rig.view,rokidMenuViews,out string source)){rokidMenuPending=true;return;}
            rokidMenuPlaced=true;rokidMenuPending=false;rokidMenuScale=PresentationScale;rokidMenuShift=default;
            var frame=Table.Layout.playSpaceAnchor;var origin=Table.Layout.assemblyAnchor.position;
            rokidMenuCorners.Clear();rokidPrimaryCorners.Clear();rokidMenuGuards.Clear();
            // A table-plane shift perpendicular to the viewing direction does
            // not change perspective depth. Primary controls never move on open.
            var lateral=Vector3.Cross(Vector3.up,S.rig.view.transform.forward).normalized;if(lateral.sqrMagnitude<.01f)lateral=frame.right;
            foreach(var surface in dock.Concat(row))
            {
                var rest=ScaleDeskOffset(RokidMenuRest(surface));
                var center=origin+frame.rotation*rest;center.y=Table.Layout.materialAnchor.position.y;
                var right=frame.rotation*surface.Rotation*Vector3.right*(surface.Size.x*.32f*PresentationScale/1000);
                var up=frame.rotation*surface.Rotation*Vector3.up*(surface.Size.y*.32f*PresentationScale/1000);
                var minimum=new Vector2(float.PositiveInfinity,float.PositiveInfinity);var maximum=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                for(int i=0;i<4;i++)
                {
                    var point=center+right*((i&1)==0?-1:1)+up*((i&2)==0?-1:1);(dock.Contains(surface)?rokidPrimaryCorners:rokidMenuCorners).Add(point);
                    var local=new Vector2(Vector3.Dot(point-origin,frame.right),Vector3.Dot(point-origin,frame.forward));minimum=Vector2.Min(minimum,local);maximum=Vector2.Max(maximum,local);
                }
                if(dock.Contains(surface))continue;
                var nearest=new Vector2(Mathf.Clamp(0,minimum.x,maximum.x),Mathf.Clamp(0,minimum.y,maximum.y));
                var normal=nearest.sqrMagnitude>.000001f?nearest.normalized:Vector2.down;
                float clearance=Vector2.Dot(normal,nearest)-XRToolkitRing.TabletopRadius(PresentationScale)-.002f;
                rokidMenuGuards.Add(new Vector3(Vector3.Dot(frame.right*normal.x+frame.forward*normal.y,lateral),0,clearance));
            }
            var fit=XRTabletopGroupFit.Fit(rokidMenuViews,rokidMenuCorners,lateral,Vector3.zero,new Rect(-.055f,0,.11f,0),rokidMenuGuards);
            var fixedPrimary=XRTabletopGroupFit.Fit(rokidMenuViews,rokidPrimaryCorners,frame.right,frame.forward,new Rect(0,0,0,0));
            var shift=lateral*fit.shift.x;rokidMenuShift=new Vector2(Vector3.Dot(shift,frame.right),Vector3.Dot(shift,frame.forward));
            RokidMenuFitInside=fit.inside&&fixedPrimary.inside;RokidMenuFitSource=source;
            RokidMenuNearestEye=float.PositiveInfinity;RokidMenuFarthestEye=0;
            foreach(var eye in rokidMenuViews)
            {
                var originEye=eye.view.inverse.MultiplyPoint3x4(Vector3.zero);
                void Measure(List<Vector3> corners,Vector3 offset)
                {
                    for(int start=0;start<corners.Count;start+=4)
                    {
                        var p=corners[start]+offset;var x=corners[start+1]-corners[start];var y=corners[start+2]-corners[start];var nearest=p;
                        if(x.sqrMagnitude>1e-10f)nearest+=x*Mathf.Clamp01(Vector3.Dot(originEye-p,x)/x.sqrMagnitude);
                        if(y.sqrMagnitude>1e-10f)nearest+=y*Mathf.Clamp01(Vector3.Dot(originEye-p,y)/y.sqrMagnitude);
                        RokidMenuNearestEye=Mathf.Min(RokidMenuNearestEye,Vector3.Distance(originEye,nearest));
                        for(int i=0;i<4;i++)RokidMenuFarthestEye=Mathf.Max(RokidMenuFarthestEye,Vector3.Distance(originEye,corners[start+i]+offset));
                    }
                }
                Measure(rokidPrimaryCorners,Vector3.zero);Measure(rokidMenuCorners,shift);
            }
            RokidMenuComfortFit=RokidMenuFitInside&&RokidMenuNearestEye>=XRTabletopComfortFit.MinimumEyeDistance&&RokidMenuFarthestEye<=XRTabletopComfortFit.MaximumEyeReach;
            RefreshMenuCaptionSizes();RokidMenuPlacementRevision++;
        }
    }
}
