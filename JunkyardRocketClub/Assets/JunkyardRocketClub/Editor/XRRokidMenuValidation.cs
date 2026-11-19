#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static List<XRToolkitWorkshopUI.Surface> MenuGroup(XRToolkitWorkshopUI ui)=>ui.Surfaces.Where(s=>s.Visible&&(s.Root.name is "primary-plane" or "dock-materials-plane" or "dock-menu-plane" or "ranking-open-plane" or "collection-open-plane" or "friends-open-plane" or "avatar-open-plane" or "settings-open-plane" or "goal-open-plane" or "play-mode-plane" or "menu-page-plane")).ToList();
        static List<Vector3> MenuCorners(IEnumerable<XRToolkitWorkshopUI.Surface> group)
        {
            var result=new List<Vector3>();foreach(var surface in group)for(int i=0;i<4;i++)result.Add(surface.Transform.TransformPoint(new Vector3(((i&1)==0?-1:1)*surface.Size.x/1000,((i&2)==0?-1:1)*surface.Size.y/1000,0)));return result;
        }
        static bool InMenuViews(IEnumerable<Vector3> points,IReadOnlyList<XRUIFieldOfView.View> views)
        {
            foreach(var eye in views)foreach(var p in points){var clip=eye.projection*eye.view*new Vector4(p.x,p.y,p.z,1);if(clip.w<=0||Mathf.Abs(clip.x/clip.w)>XRUIFieldOfView.SafeViewport+.0001f||Mathf.Abs(clip.y/clip.w)>XRUIFieldOfView.SafeViewport+.0001f)return false;}return true;
        }
        static async Task VerifyRokidMenuFov(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRokidMenu"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var frame=table.Layout.playSpaceAnchor;var head=s.rig.view.transform;var oldHead=new Pose(head.position,head.rotation);
            var policy=XRDisplayPolicy.RokidOverride;float oldScale=s.progress.data.uiScale;
            bool hadH=EditorPrefs.HasKey("JRC.XR.FOVPreview.H"),hadV=EditorPrefs.HasKey("JRC.XR.FOVPreview.V");float oldH=EditorPrefs.GetFloat("JRC.XR.FOVPreview.H",90),oldV=EditorPrefs.GetFloat("JRC.XR.FOVPreview.V",70);
            var views=new List<XRUIFieldOfView.View>();
            try
            {
                XRDisplayPolicy.RokidOverride=true;s.progress.data.uiScale=1;ui.ClosePopover();if(ui.MenuExpanded)ui.ToggleMenu();if(ui.MaterialsExpanded)ui.ToggleMaterials();await Task.Delay(1000);
                var origin=table.Layout.assemblyAnchor.position;var viewOrigin=origin;viewOrigin.y=table.Layout.materialAnchor.position.y;
                var menuHead=new Pose(viewOrigin+frame.right*.035f-frame.forward*.35f+Vector3.up*.5f,frame.rotation*Quaternion.Euler(70,0,0));head.SetPositionAndRotation(menuHead.position,menuHead.rotation);
                EditorPrefs.SetFloat("JRC.XR.FOVPreview.H",40.4f);EditorPrefs.SetFloat("JRC.XR.FOVPreview.V",25.6f);
                var ring=ui.Surfaces.Single(p=>p.Root.name=="rotation-ring");var ringPose=new Pose(ring.Transform.position,ring.Transform.rotation);float ringScale=ring.Transform.lossyScale.x,rocketScale=table.Assembly.Scale;
                if(!ui.MaterialsExpanded)ui.ToggleMaterials();await Until(()=>ui.Surfaces.Any(p=>p.Root.name=="part-B01-plane"&&p.Visible&&p.InputReady),"Original materials did not finish entering",8);
                await Until(()=>ui.Surfaces.Where(p=>p.Visible&&(p.Root.name.StartsWith("part-")||p.Root.name.StartsWith("category-")||p.Root.name.StartsWith("material-page"))).All(p=>p.InputReady),"The complete original material reveal did not finish",8);await Frames(5);
                var materials=ui.Surfaces.Where(p=>p.Visible&&(p.Root.name.StartsWith("part-")||p.Root.name.StartsWith("category-")||p.Root.name.StartsWith("material-page"))).ToDictionary(p=>p.Root.name,p=>(p.Transform.position,p.Transform.rotation,p.Transform.localScale,p.Size));
                var fixedDock=ui.Surfaces.Where(p=>p.Root.name is "primary-plane" or "dock-materials-plane" or "dock-menu-plane").ToDictionary(p=>p.Root.name,p=>(p.Transform.position,p.Transform.localScale));
                check(materials.Count>2,"Capture the existing Rokid material row before opening the menu");
                ui.ToggleMenu();await Until(()=>ui.Surfaces.Any(p=>p.Root.name=="ranking-open-plane"),"Menu row was not created",6);await Frames(1);
                var entering=ui.Surfaces.First(p=>p.Root.name=="ranking-open-plane");
                check(entering.Root.style.opacity.value<1&&!entering.InputReady,"Menu still uses the existing staggered reveal with input gated during entrance");
                await Until(()=>ui.RokidMenuPlacementReady&&ui.Surfaces.Any(p=>p.Root.name=="ranking-open-plane"&&p.InputReady),"Rokid menu placement did not settle",8);await Frames(5);
                await Until(()=>MenuGroup(ui).All(p=>p.InputReady),"The original menu reveal did not finish for all entries",8);await Frames(3);
                check(!ui.RokidMenuComfortFit||(ui.RokidMenuNearestEye>=XRTabletopComfortFit.MinimumEyeDistance-.0001f&&ui.RokidMenuFarthestEye<=XRTabletopComfortFit.MaximumEyeReach+.0001f),"A feasible comfort placement protects eye distance without exceeding near-touch reach");
                var group=MenuGroup(ui);var originalCorners=new List<Vector3>();float scale=.32f*.7f;
                foreach(var p in group)
                {
                    var center=origin+frame.rotation*(p.Offset*.7f);center.y=table.Layout.materialAnchor.position.y;
                    for(int i=0;i<4;i++)originalCorners.Add(center+frame.rotation*p.Rotation*new Vector3(((i&1)==0?-1:1)*p.Size.x*scale/1000,((i&2)==0?-1:1)*p.Size.y*scale/1000,0));
                }
                check(XRUIFieldOfView.TryRead(s.rig.view,views,out _)&&ui.RokidMenuFitSource=="Editor FOV simulation","Rokid menu reads the same projection source used by existing FOV adaptation");
                check(InMenuViews(originalCorners,views),"Authored material/menu radii fit the measured Rokid FOV without a depth zoom");
                var actualCorners=MenuCorners(group);var capturedProjection=views[0].projection*views[0].view;
                File.WriteAllText(Path.Combine(folder,"placement.json"),JsonUtility.ToJson(new RokidMenuMetrics{inside=ui.RokidMenuFitInside,head=head.position,forward=head.forward,anchor=origin,tableY=table.Layout.materialAnchor.position.y,shift=ui.RokidMenuShift,names=group.Select(p=>p.Root.name).ToArray(),corners=actualCorners.ToArray(),projected=actualCorners.Select(p=>{var v=capturedProjection*new Vector4(p.x,p.y,p.z,1);return new Vector3(v.x/v.w,v.y/v.w,v.w);}).ToArray()},true));
                check(ui.RokidMenuFitInside&&InMenuViews(MenuCorners(group),views),"Every menu control and label fits inside the narrow view's safe boundary after placement");
                var originalPoses=group.ToDictionary(p=>p,p=>p.Transform.position);
                try
                {
                    foreach(var surface in group){var point=origin+frame.rotation*(surface.Offset*.7f);point.y=table.Layout.materialAnchor.position.y;surface.Transform.position=point;}
                    CaptureRokidMenuProjection(s,views[0],Path.Combine(folder,"01-original-narrow-view.png"));
                }
                finally{foreach(var p in originalPoses)p.Key.Transform.position=p.Value;}
                CaptureRokidMenuProjection(s,views[0],Path.Combine(folder,"02-compact-narrow-view.png"));
                float Spread(IEnumerable<Vector3> points){var z=points.Select(p=>Vector3.Dot(p-origin,frame.forward)).ToArray();return z.Max()-z.Min();}
                check(Mathf.Abs(Spread(MenuCorners(group))-Spread(originalCorners))<.0002f,"Menu opening preserves the authored front/back depth and apparent size");
                check(group.Where(p=>fixedDock.ContainsKey(p.Root.name)).All(p=>Vector3.Distance(p.Transform.position,fixedDock[p.Root.name].position)<.0001f&&p.Transform.localScale==fixedDock[p.Root.name].localScale),"First-row controls never shift or scale when switching materials to menu");
                var itemOrder=materials.Where(p=>p.Key.StartsWith("part-")).OrderBy(p=>Vector3.Dot(p.Value.position-origin,frame.right)).ToArray();
                var menuOrder=group.Where(p=>p.Root.name is "ranking-open-plane" or "collection-open-plane" or "friends-open-plane" or "avatar-open-plane").OrderBy(p=>Vector3.Dot(p.Transform.position-origin,frame.right)).ToArray();
                for(int i=0;i<Mathf.Min(itemOrder.Length,menuOrder.Length);i++)
                {
                    var item=itemOrder[i].Value;var menu=menuOrder[i];
                    float itemDepth=Vector3.Dot(item.position-head.position,head.forward),menuDepth=Vector3.Dot(menu.Transform.position-head.position,head.forward);
                    check(Mathf.Abs(itemDepth-menuDepth)<.0001f&&menu.Transform.localScale==item.localScale&&menu.Size==item.Size,"Second-row menu/material controls have equal physical size and perspective depth at slot "+i);
                }
                check(group.All(p=>Vector3.Distance(p.Transform.localScale,Vector3.one*scale)<.0001f),"Button and pager physical scales retain the existing 70 percent Rokid size");
                check(group.Where(p=>p.Root.name!="menu-page-plane").All(p=>p.Size==new Vector2(88,98)),"Button documents and content sizes are unchanged");
                var titles=group.Where(p=>p.Root.name.EndsWith("-open-plane")||p.Root.name=="avatar-open-plane").OrderBy(p=>Vector3.Dot(p.Transform.position-origin,frame.right)).Select(p=>p.Root.name).ToArray();
                check(titles.SequenceEqual(new[]{"ranking-open-plane","collection-open-plane","friends-open-plane","avatar-open-plane"}),"First-page menu entries retain their original order and four-item limit");
                check(group.All(p=>Vector3.Dot(p.Transform.up,frame.forward)>.999f&&Mathf.Abs(p.Transform.position.y-table.Layout.materialAnchor.position.y)<.0001f),"All menu controls remain horizontal on the original tabletop plane");
                var footprints=group.Select(p=>{var corners=MenuCorners(new[]{p}).Select(v=>new Vector2(Vector3.Dot(v-origin,frame.right),Vector3.Dot(v-origin,frame.forward))).ToArray();return Rect.MinMaxRect(corners.Min(v=>v.x),corners.Min(v=>v.y),corners.Max(v=>v.x),corners.Max(v=>v.y));}).ToArray();
                // Primary controls retain the already-authored material-mode positions;
                // only the expanding row is subject to the menu placement guard.
                check(group.Select((surface,index)=>(surface,index)).Where(p=>!fixedDock.ContainsKey(p.surface.Root.name)).All(p=>{var bounds=footprints[p.index];return new Vector2(Mathf.Clamp(0,bounds.xMin,bounds.xMax),Mathf.Clamp(0,bounds.yMin,bounds.yMax)).magnitude>=XRToolkitRing.TabletopRadius(.7f)+.0019f;}),"The expanding menu row stays outside the interactable assembly disk with a gap");
                bool Concentric(XRToolkitWorkshopUI.Surface p)
                {
                    var delta=p.Transform.position-origin;var point=new Vector2(Vector3.Dot(delta,frame.right),Vector3.Dot(delta,frame.forward));
                    bool main=p.Root.name is "primary-plane" or "dock-materials-plane" or "dock-menu-plane";
                    if(!main)point-=ui.RokidMenuShift;
                    var authored=new Vector2(p.Offset.x,p.Offset.z);
                    return Mathf.Abs(point.magnitude-authored.magnitude*.7f)<.0001f&&(point.normalized-authored.normalized).sqrMagnitude<1e-8f;
                }
                check(group.All(Concentric),"Primary controls, menu entries and pager retain their original angular slots on two concentric arcs");
                bool separated=true;for(int i=0;i<footprints.Length;i++)for(int j=i+1;j<footprints.Length;j++)separated&=!footprints[i].Overlaps(footprints[j]);
                check(separated,"All button/pager documents including captions retain non-overlapping table footprints");
                check(Vector3.Distance(ring.Transform.position,ringPose.position)<.0001f&&Quaternion.Angle(ring.Transform.rotation,ringPose.rotation)<.01f&&ring.Transform.lossyScale.x==ringScale&&table.Assembly.Scale==rocketScale,"The assembly disk, rocket scale and scene anchor do not move to fit the menu");
                var captionSizes=group.SelectMany(p=>p.Root.Query<Label>(className:"tile-caption").ToList()).ToDictionary(p=>p,p=>p.resolvedStyle.fontSize);
                check(captionSizes.Values.All(v=>Mathf.Approximately(v,15)),"Opening the Rokid menu retains the original 15 px captions without a size jump");
                int revision=ui.RokidMenuPlacementRevision;var poses=group.ToDictionary(p=>p.Root.name,p=>(p.Transform.position,p.Transform.rotation));
                head.position+=frame.right*.045f;head.rotation*=Quaternion.Euler(-5,12,8);await Frames(30);
                check(ui.RokidMenuPlacementRevision==revision&&group.All(p=>Vector3.Distance(p.Transform.position,poses[p.Root.name].position)<.0001f&&Quaternion.Angle(p.Transform.rotation,poses[p.Root.name].rotation)<.01f),"Head motion and roll do not make the menu follow or rotate");
                check(captionSizes.All(p=>Mathf.Approximately(p.Key.resolvedStyle.fontSize,p.Value)),"Head motion does not resize captions beneath the user's finger");
                head.SetPositionAndRotation(menuHead.position,menuHead.rotation);
                CaptureUsabilityDetail(s,"01-compact-menu",origin+frame.forward*-.10f,frame.rotation*new Vector3(.03f,.42f,-.50f),folder,55);
                await tap("menu-next");await Until(()=>ui.Surfaces.Any(p=>p.Root.name=="goal-open-plane"&&p.InputReady),"Menu page two did not finish",8);await Frames(5);
                await Until(()=>MenuGroup(ui).All(p=>p.InputReady),"The complete second-page reveal did not finish",8);
                check(ui.RokidMenuPlacementRevision==revision&&ui.Buttons.ContainsKey("settings-open")&&ui.Buttons.ContainsKey("goal-open")&&ui.Buttons.ContainsKey("play-mode"),"Existing paging changes content without refitting or moving the menu group");
                check(InMenuViews(MenuCorners(MenuGroup(ui)),views),"The second page and its original pager remain inside the same safe view");
                check(ui.Surfaces.Where(p=>p.Root.name is "primary-plane" or "dock-materials-plane" or "dock-menu-plane").All(p=>Vector3.Distance(p.Transform.position,poses[p.Root.name].position)<.0001f),"Paging leaves the three primary controls fixed");
                await tap("dock-menu");await Until(()=>!ui.RokidMenuPlacementReady,"Menu placement did not release after close",8);await Task.Delay(700);
                check(!ui.MenuExpanded,"Native fingertip closes the compact menu through the existing control");
                head.rotation=frame.rotation*Quaternion.Euler(69.5f,0,0);
                await tap("dock-menu");await Until(()=>ui.RokidMenuPlacementReady,"Menu did not refit on the next explicit open",8);await Task.Delay(800);
                check(ui.MenuExpanded&&ui.RokidMenuPlacementRevision==revision+1,"Native fingertip reopening computes one fresh fixed placement");
                check(ui.RokidMenuFitInside&&group.Where(p=>fixedDock.ContainsKey(p.Root.name)).All(p=>Vector3.Distance(p.Transform.position,fixedDock[p.Root.name].position)<.0001f),"An explicit reopen retains fixed primary controls and never introduces a depth correction");
                await tap("dock-materials");await Until(()=>ui.Surfaces.Any(p=>p.Root.name=="part-B01-plane"&&p.Visible&&p.InputReady),"Material row did not return",8);await Task.Delay(700);
                check(materials.All(p=>ui.Surfaces.Any(n=>n.Root.name==p.Key&&Vector3.Distance(n.Transform.position,p.Value.position)<.0002f&&Quaternion.Angle(n.Transform.rotation,p.Value.rotation)<.01f&&Vector3.Distance(n.Transform.localScale,p.Value.localScale)<.0001f&&n.Size==p.Value.Size)),"Returning to materials preserves every original material-row pose, size and scale");
                check(!ui.RokidMenuPlacementReady&&!ui.Buttons.ContainsKey("all-stow")&&!ui.Buttons.ContainsKey("materials-back"),"Material mode has no Rokid menu fit and receives no new buttons");

                // The binocular solver also handles asymmetric eye projections,
                // a missing view, and an impossible fit without changing sizes.
                var eyeViews=new List<XRUIFieldOfView.View>();
                foreach(float v in new[]{14f,18f,24f})
                {
                    eyeViews.Clear();foreach(float side in new[]{-1f,1f})
                    {
                        var projection=Matrix4x4.Perspective(v,Mathf.Tan(25*Mathf.Deg2Rad)/Mathf.Tan(v*.5f*Mathf.Deg2Rad),.03f,30);projection.m02=side*.015f;
                        var position=head.position+frame.right*(side*.032f);var view=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(position,head.rotation,Vector3.one).inverse;eyeViews.Add(new XRUIFieldOfView.View(projection,view));
                    }
                    // Independent rigid-group projection/translation fixture.
                    var result=XRTabletopGroupFit.Fit(eyeViews,originalCorners.Select(p=>p+frame.forward*.008f).ToList(),frame.right,frame.forward,new Rect(-.035f,-.035f,.07f,.07f));
                    check(result.inside&&InMenuViews(originalCorners.Select(p=>p+frame.forward*.008f+frame.right*result.shift.x+frame.forward*result.shift.y),eyeViews),"The entire rigid group fits both asymmetric eyes at simulated vertical FOV "+v);
                }
                check(!XRTabletopGroupFit.Fit(Array.Empty<XRUIFieldOfView.View>(),originalCorners,frame.right,frame.forward,new Rect(-.01f,-.01f,.02f,.02f)).inside,"Unavailable eye data does not claim a successful fit");
                var impossible=XRTabletopGroupFit.Fit(eyeViews,originalCorners.Select(p=>p+frame.forward*5).ToList(),frame.right,frame.forward,new Rect(-.01f,-.01f,.02f,.02f));
                check(!impossible.inside&&impossible.shift==Vector2.zero,"An impossible gaze placement retains the safe authored position instead of chasing the head");
                var guarded=XRTabletopGroupFit.Fit(eyeViews,originalCorners,frame.right,frame.forward,new Rect(-.035f,-.035f,.07f,.07f),new[]{new Vector3(1,0,-.005f)});
                check(guarded.inside&&guarded.shift.x>=.00499f&&InMenuViews(originalCorners.Select(p=>p+frame.right*guarded.shift.x+frame.forward*guarded.shift.y),eyeViews),"Table safety guards and both-eye projection constraints are satisfied together");
                check(!XRTabletopGroupFit.Fit(eyeViews,originalCorners,frame.right,frame.forward,new Rect(-.035f,-.035f,.07f,.07f),new[]{new Vector3(1,0,-.04f)}).inside,"Infeasible assembly-clearance guards reject the fit without moving controls");

                if(ui.MaterialsExpanded)ui.ToggleMaterials();await Task.Delay(800);XRDisplayPolicy.RokidOverride=false;ui.Refresh();await Frames(5);ui.ToggleMenu();await Until(()=>ui.Surfaces.Any(p=>p.Root.name=="ranking-open-plane"&&p.InputReady),"Non-Rokid menu did not settle",8);await Frames(5);
                await Until(()=>MenuGroup(ui).All(p=>p.InputReady),"The complete non-Rokid reveal did not finish",8);await Frames(3);
                check(!ui.RokidMenuPlacementReady&&MenuGroup(ui).All(p=>{var point=origin+frame.rotation*p.Offset;point.y=table.Layout.materialAnchor.position.y;return Vector3.Distance(point,p.Transform.position)<.0002f;}),"Non-Rokid devices retain all original circular menu positions");
                check(MenuGroup(ui).All(p=>Vector3.Distance(p.Transform.localScale,Vector3.one*.32f)<.0001f),"Non-Rokid button sizes remain unchanged");
            }
            finally
            {
                if(ui.MenuExpanded)ui.ToggleMenu();if(ui.MaterialsExpanded)ui.ToggleMaterials();ui.ClosePopover();XRDisplayPolicy.RokidOverride=policy;s.progress.data.uiScale=oldScale;head.SetPositionAndRotation(oldHead.position,oldHead.rotation);
                if(hadH)EditorPrefs.SetFloat("JRC.XR.FOVPreview.H",oldH);else EditorPrefs.DeleteKey("JRC.XR.FOVPreview.H");if(hadV)EditorPrefs.SetFloat("JRC.XR.FOVPreview.V",oldV);else EditorPrefs.DeleteKey("JRC.XR.FOVPreview.V");ui.Refresh();
            }
        }
        [Serializable]sealed class RokidMenuMetrics {public bool inside;public Vector3 head,forward,anchor;public float tableY;public Vector2 shift;public string[] names;public Vector3[] corners,projected;}
        static void CaptureRokidMenuProjection(WorkshopSession session,XRUIFieldOfView.View view,string path)
        {
            var go=new GameObject("Rokid menu projection review");var camera=go.AddComponent<Camera>();camera.CopyFrom(session.rig.view);camera.stereoTargetEye=StereoTargetEyeMask.None;
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            camera.transform.SetPositionAndRotation(session.rig.view.transform.position,session.rig.view.transform.rotation);
            int width=1536,height=Mathf.Max(128,Mathf.RoundToInt(width*view.projection.m00/view.projection.m11));var texture=new RenderTexture(width,height,24){antiAliasing=4};var active=RenderTexture.active;
            try
            {
                camera.targetTexture=texture;camera.projectionMatrix=view.projection;camera.worldToCameraMatrix=view.view;camera.Render();RenderTexture.active=texture;
                var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
            }
            finally{RenderTexture.active=active;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
