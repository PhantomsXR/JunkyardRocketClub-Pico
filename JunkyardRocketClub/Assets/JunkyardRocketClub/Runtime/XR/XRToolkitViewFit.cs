using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly List<XRUIFieldOfView.View> windowViews=new();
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
            surface.AuthoredSize=surface.Size;surface.AuthoredScale=surface.Transform.localScale;surface.ViewFitPending=true;
            TryFitWindow(surface);
        }
        bool TryFitWindow(Surface surface)
        {
            if(!XRUIFieldOfView.TryRead(S.rig.view,windowViews,out string source))return false;
            var right=surface.Transform.TransformVector(Vector3.right/500);var up=surface.Transform.TransformVector(Vector3.up/500);
            float pixel=Mathf.Min(right.magnitude,up.magnitude),distance=Vector3.Distance(S.rig.view.transform.position,surface.Transform.position);
            float minimum=Mathf.Min(1,Mathf.Max(.02f/(44*pixel),2*distance*Mathf.Tan(.25f*Mathf.Deg2Rad)/(12*pixel)));
            Vector2 frame=surface==mobileSurface?new Vector2(480,320):surface.Root.name=="settlement"?new Vector2(480,400):new Vector2(360,260);
            var fit=XRUIFieldOfView.FitWindow(windowViews,surface.Transform.position,right,up,surface.AuthoredSize,frame,minimum);
            // World-anchored windows outside the current gaze keep their anchor.
            // Shrinking cannot bring an off-screen center into view.
            if(fit.centerVisible)SetWindowGeometry(surface,fit.size,surface.AuthoredScale*fit.scale);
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
            surface.ViewFitPending=false;surface.ViewFitSource=null;
        }
    }
}
