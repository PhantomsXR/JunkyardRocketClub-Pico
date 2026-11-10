#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyWindowViewFit(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            const string hKey="JRC.XR.FOVPreview.H",vKey="JRC.XR.FOVPreview.V";
            bool hadH=EditorPrefs.HasKey(hKey),hadV=EditorPrefs.HasKey(vKey);float oldH=EditorPrefs.GetFloat(hKey,90),oldV=EditorPrefs.GetFloat(vKey,70),oldScale=s.progress.data.uiScale;
            var head=s.rig.view;var pose=new Pose(head.transform.position,head.transform.rotation);var projection=head.projectionMatrix;
            var table=ui.Surfaces.Where(p=>p.TableAligned).ToDictionary(p=>p,p=>(p.Size,p.Offset,p.Transform.localScale));
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWindowFov"));Directory.CreateDirectory(folder);
            var views=new List<XRUIFieldOfView.View>();
            bool Inside(Vector2 size,Vector3 center,Vector3 right,Vector3 up,IEnumerable<XRUIFieldOfView.View> eyes)
            {
                foreach(var eye in eyes)foreach(float x in new[]{-.5f,.5f})foreach(float y in new[]{-.5f,.5f})
                {
                    var p=center+right*(size.x*x)+up*(size.y*y);var clip=eye.projection*eye.view*new Vector4(p.x,p.y,p.z,1);
                    if(clip.w<=0||Mathf.Abs(clip.x/clip.w)>XRUIFieldOfView.SafeViewport+.0001f||Mathf.Abs(clip.y/clip.w)>XRUIFieldOfView.SafeViewport+.0001f)return false;
                }
                return true;
            }
            bool WindowInside(XRToolkitWorkshopUI.Surface window)
            {return XRUIFieldOfView.TryRead(head,views,out _)&&Inside(window.Size,window.Transform.position,window.Transform.TransformVector(Vector3.right/500),window.Transform.TransformVector(Vector3.up/500),views);}
            void Press(string id)
            {var button=ui.Buttons[id];typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});}
            try
            {
                float aspect=Mathf.Tan(22.5f*Mathf.Deg2Rad)/Mathf.Tan(15*Mathf.Deg2Rad);var left=Matrix4x4.Perspective(30,aspect,.01f,50);var right=left;left.m02=.12f;right.m02=-.08f;
                Matrix4x4 Eye(float x)=>Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(new Vector3(x,0,0),Quaternion.identity,Vector3.one).inverse;
                var stereo=new[]{new XRUIFieldOfView.View(left,Eye(-.032f)),new XRUIFieldOfView.View(right,Eye(.032f))};
                float pixel=.32f*.82f/500;var center=Vector3.forward*.42f;
                var fit=XRUIFieldOfView.FitWindow(stereo,center,Vector3.right*pixel,Vector3.up*pixel,new Vector2(640,560),new Vector2(480,320),.02f/(44*pixel));
                check(fit.inside&&Inside(fit.size,center,Vector3.right*pixel*fit.scale,Vector3.up*pixel*fit.scale,stereo),"Asymmetric left/right projections and eye separation constrain every window corner to both eyes");
                check(fit.size.y<560&&44*pixel*fit.scale>=.01999f,"Narrow FOV reduces the viewport while keeping action buttons at least 20 mm high");
                check(!XRUIFieldOfView.Valid(Matrix4x4.zero),"Unavailable or invalid projection data cannot be mistaken for a real headset FOV");
                var invalid=left;invalid.m02=float.NaN;check(!XRUIFieldOfView.Valid(invalid),"Nonfinite lens offsets are rejected while the XR provider initializes");
                var offscreen=XRUIFieldOfView.FitWindow(stereo,new Vector3(5,0,.42f),Vector3.right*pixel,Vector3.up*pixel,new Vector2(640,560),new Vector2(480,320),.8f);
                check(!offscreen.centerVisible&&offscreen.scale==1&&offscreen.size==new Vector2(640,560),"An off-gaze world anchor is preserved instead of moving or endlessly shrinking its window");
                EditorPrefs.SetFloat(hKey,100);EditorPrefs.SetFloat(vKey,90);s.progress.data.uiScale=1;
                ui.OpenUtility("settings-open");await Frames(20);var window=ui.Popup;
                check(window.ViewFitSource=="Editor FOV simulation"&&window.Size==new Vector2(640,560)&&Vector3.Distance(window.Transform.localScale,window.AuthoredScale)<.00001f,"Wide FOV keeps the authored window size and explicitly identifies simulated data");
                ui.ClosePopover();await Frames(5);EditorPrefs.SetFloat(hKey,45);EditorPrefs.SetFloat(vKey,30);
                ui.OpenUtility("settings-open");await Frames(20);window=ui.Popup;
                check(!window.ViewFitPending&&window.ViewFitInside&&WindowInside(window)&&window.Size.y<window.AuthoredSize.y,"A real shared help window automatically fits the simulated narrow FOV when opened");
                check(Vector3.Distance(head.transform.position,window.Transform.position)>.419f&&Vector3.Distance(head.transform.position,window.Transform.position)<.421f,"FOV adaptation retains the existing 42 cm window distance");
                var frozen=new Pose(window.Transform.position,window.Transform.rotation);var size=window.Size;var scale=window.Transform.localScale;
                head.transform.SetPositionAndRotation(pose.position+new Vector3(.12f,.04f,0),pose.rotation*Quaternion.Euler(8,18,0));await Frames(12);
                check(window.Size==size&&window.Transform.localScale==scale&&window.Transform.position==frozen.position&&Quaternion.Angle(window.Transform.rotation,frozen.rotation)<.001f,"Head motion never makes an open window follow, resize, or zoom");
                head.transform.SetPositionAndRotation(pose.position,pose.rotation);s.progress.data.uiScale=1.5f;ui.Refresh();await Frames(12);
                check(WindowInside(window)&&window.Transform.position==frozen.position&&window.Transform.lossyScale.y*44/500>=.01999f,"Explicit accessibility enlargement is fitted again at the fixed anchor without making buttons too small");
                Press("settings-tab-1");await Frames(15);var scroll=window.Root.Q<ScrollView>("modal-body");
                check(scroll!=null&&scroll.contentViewport.layout.height>30&&scroll.contentContainer.layout.height>scroll.contentViewport.layout.height,"The existing settings scroll region retains a usable viewport and exposes overflow");
                var button=ui.Buttons["settings-scale-1"];var target=scroll.contentContainer.WorldToLocal(button.LocalToWorld(button.contentRect.center));
                scroll.scrollOffset=new Vector2(0,Mathf.Clamp(target.y-scroll.contentViewport.layout.height*.5f,0,scroll.contentContainer.layout.height-scroll.contentViewport.layout.height));await Frames(6);var picked=button.panel.Pick(button.worldBound.center);
                File.WriteAllText(Path.Combine(folder,"picking.txt"),"picked="+picked?.name+"/"+picked?.GetType().Name+"\nbutton="+button.worldBound+"\nviewport="+scroll.contentViewport.worldBound+"\ncontent="+scroll.contentContainer.worldBound+"\noffset="+scroll.scrollOffset+"\nwindow="+window.Size+"\ndialog="+window.Root.Q("modal-dialog").worldBound+"\nroot="+window.Root.worldBound);
                check(picked==button||button.Contains(picked),"Picking still reaches the original button after FOV fitting and scrolling");
                var collider=window.Document.GetComponent<BoxCollider>();Physics.SyncTransforms();
                check(Mathf.Abs(collider.size.x-window.Size.x/500)<.00001f&&Mathf.Abs(collider.size.y-window.Size.y/500)<.00001f&&collider.bounds.Contains(ui.ButtonWorldPoint("settings-scale-1")),"The world collider and hit coordinates match the fitted document");
                check((bool)typeof(XRToolkitWorkshopUI).GetMethod("HitSurface",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ui,new object[]{window,ui.ButtonWorldPoint("settings-scale-1")}),"The native hand hit filter accepts the fitted and scrolled button");
                float previous=s.progress.data.uiScale;Press("settings-scale-1");await Frames(8);
                check(s.progress.data.uiScale!=previous,"The original settings action still executes after automatic FOV adaptation");
                ui.ClosePopover();await Frames(8);s.progress.data.uiScale=1;
                var native=ui.Window("视野验证",540,480);await Frames(20);
                check(native.ViewFitInside&&WindowInside(native)&&native.InputReady,"Native confirmations use the same fitting path and complete their original entrance animation");
                ui.ClosePopover();await Frames(15);
                foreach(string id in new[]{"collection-open","goal-open","friends-open"})
                {
                    ui.OpenUtility(id);await Frames(20);var page=ui.Popup;
                    check(page!=null&&page.ViewFitInside&&WindowInside(page),"The existing page fits narrow FOV without changing its opening anchor: "+id);
                    if(id=="friends-open")
                    {
                        Press("friends-host");await Frames(20);var leftColumn=page.Root.Q("friends-create-modes");var rightColumn=page.Root.Q("friends-create-details");
                        check(leftColumn!=null&&rightColumn!=null&&leftColumn.worldBound.xMax<=rightColumn.worldBound.xMin+.001f,"Room creation retains its left/right layout inside the fitted frame");
                        var modes=page.Root.Q<ScrollView>("modal-body");var last=ui.Buttons["friends-mode-ClassicBudget"];var local=modes.contentContainer.WorldToLocal(last.LocalToWorld(last.contentRect.center));
                        modes.scrollOffset=new Vector2(0,Mathf.Clamp(local.y-modes.contentViewport.layout.height*.5f,0,Mathf.Max(0,modes.contentContainer.layout.height-modes.contentViewport.layout.height)));await Frames(6);
                        var hit=last.panel.Pick(last.worldBound.center);check(hit==last||last.Contains(hit),"The last room-mode button remains reachable by the original scroll region in narrow FOV");
                    }
                    ui.ClosePopover();await Frames(12);
                }
                var tag=ui.Window("tooltip fixture",180,276,true);await Frames(15);
                check(tag.ViewFitSource==null&&tag.Size==new Vector2(276,180),"Contextual material tooltips are excluded from window fitting");ui.ClosePopover();await Frames(12);
                check(table.All(p=>p.Key.Size==p.Value.Item1&&p.Key.Offset==p.Value.Item2&&p.Key.Transform.localScale==p.Value.Item3),"Tabletop buttons, row offsets and rotation controls retain their authored geometry");
                check(head.projectionMatrix==projection,"Automatic fitting never writes the camera projection");
                File.WriteAllText(Path.Combine(folder,"fitted-window.json"),JsonUtility.ToJson(new Vector3(window.Size.x,window.Size.y,window.Transform.localScale.x),true));
            }
            finally
            {
                ui.ClosePopover();s.progress.data.uiScale=oldScale;head.transform.SetPositionAndRotation(pose.position,pose.rotation);
                if(hadH)EditorPrefs.SetFloat(hKey,oldH);else EditorPrefs.DeleteKey(hKey);if(hadV)EditorPrefs.SetFloat(vKey,oldV);else EditorPrefs.DeleteKey(vKey);
            }
        }
    }
}
#endif
