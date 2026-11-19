using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly List<XRUIFieldOfView.View> windowViews=new();
        void PlaceWindowAtAssembly(Surface surface)
        {
            var head=S.rig.view.transform;var assembly=Table.Layout.assemblyAnchor.position;
            var towardUser=Vector3.ProjectOnPlane(head.position-assembly,Vector3.up);
            if(towardUser.sqrMagnitude<.0001f)towardUser=-Vector3.ProjectOnPlane(head.forward,Vector3.up);
            if(towardUser.sqrMagnitude<.0001f)towardUser=Vector3.back;
            towardUser.Normalize();
            // Reading height is relative to the person, not the device's 70%
            // landscape scale. Leave the assembly disk behind the window.
            var point=assembly+towardUser*.12f;point.y=Mathf.Max(assembly.y+.24f,head.position.y-.16f);
            var horizontal=Vector3.ProjectOnPlane(point-head.position,Vector3.up);
            float reach=Mathf.Clamp(horizontal.magnitude,.32f,.48f);
            point=head.position-towardUser*reach+Vector3.up*(point.y-head.position.y);
            surface.Transform.SetPositionAndRotation(point,Quaternion.LookRotation(point-head.position,Vector3.up));
        }
        void SetWindowGeometry(Surface surface,Vector2 size,Vector3 scale)
        {
            surface.Size=size;surface.Document.worldSpaceSize=size;surface.Root.style.width=size.x;surface.Root.style.height=size.y;surface.Transform.localScale=scale;
            var hit=surface.Document.GetComponent<BoxCollider>();hit.size=new Vector3(size.x/500,size.y/500,.05f/surface.Transform.lossyScale.z);hit.center=new Vector3(0,0,-.01f/surface.Transform.lossyScale.z);
            surface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();
        }
        void PrepareWindowViewFit(Surface surface)
        {
            surface.ViewFitPending=false;
            if(surface.TableAligned||surface.Passive||surface==Popup&&MaterialPopover||surface.Root.ClassListContains("material-tag"))return;
            if(!surface.WindowAnchored)PlaceWindowAtAssembly(surface);
            surface.AuthoredSize=surface.Size;surface.AuthoredScale=surface.Transform.localScale;surface.ViewFitPending=true;
            TryFitWindow(surface);
        }
        bool TryFitWindow(Surface surface)
        {
            if(!XRUIFieldOfView.TryRead(S.rig.view,windowViews,out string source))return false;
            // Use actual world pixels, including the device content scale. Never
            // shorten the document to make its outline fit: that crushes the body.
            var authoredMatrix=surface.Transform.parent.localToWorldMatrix*Matrix4x4.TRS(surface.Transform.localPosition,surface.Transform.localRotation,surface.AuthoredScale);
            var right=authoredMatrix.MultiplyVector(Vector3.right/500);var up=authoredMatrix.MultiplyVector(Vector3.up/500);
            float pixel=Mathf.Min(right.magnitude,up.magnitude),distance=Vector3.Distance(S.rig.view.transform.position,surface.Transform.position);
            // Retain a physical touch target and Rokid's minimum text angle.
            // This is a fitting floor, not a claim about the eyepiece focal plane.
            float minimum=Mathf.Min(1,Mathf.Max(.012f/(44*pixel),2*distance*Mathf.Tan(.165f*Mathf.Deg2Rad)/(12*pixel)));
            var fit=XRUIFieldOfView.FitWindowPose(windowViews,surface.Transform.position,right,up,surface.AuthoredSize,minimum,!surface.WindowAnchored,Table.Layout.assemblyAnchor.position.y+.24f);
            if(!fit.inside&&!surface.WindowAnchored)
            {
                // A low opening gaze may need a closer reachable plane, rather
                // than undoing the height lift or crushing the document body.
                var towardUser=Vector3.ProjectOnPlane(S.rig.view.transform.position-surface.Transform.position,Vector3.up).normalized;
                for(int step=1;step<=4&&!fit.inside;step++)
                    fit=XRUIFieldOfView.FitWindowPose(windowViews,surface.Transform.position+towardUser*(step*.03f),right,up,surface.AuthoredSize,minimum,true,Table.Layout.assemblyAnchor.position.y+.24f);
            }
            if(fit.inside)
            {
                surface.Transform.position=fit.center;
                SetWindowGeometry(surface,surface.AuthoredSize,surface.AuthoredScale*fit.scale);
            }
            surface.WindowAnchored=true;
            surface.ViewFitSource=source;surface.ViewFitInside=fit.inside;surface.ViewFitPending=false;return true;
        }
        void FitPendingWindows()
        {
            foreach(var surface in surfaces)
                if(surface.ViewFitPending&&!surface.Closing&&surface.Visible&&TryFitWindow(surface))surface.IntroAt=Time.unscaledTime;
        }
        void RestoreWindowGeometry(Surface surface)
        {
            if(surface.AuthoredSize.x>0)SetWindowGeometry(surface,surface.AuthoredSize,surface.AuthoredScale);
            surface.ViewFitPending=false;surface.ViewFitSource=null;surface.WindowAnchored=false;
        }
    }
}
